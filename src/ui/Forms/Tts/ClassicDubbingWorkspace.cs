using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Timer = System.Windows.Forms.Timer;

namespace Nikse.SubtitleEdit.Forms.Tts
{
    internal sealed class ClassicDubbingWorkspace : Form
    {
        private readonly TextToSpeech _speech;
        private readonly ListView _script;
        private readonly Label _summary;
        private readonly ProgressBar _progress;
        private readonly Button _cast, _voiceNew, _voiceSelected, _approve, _original, _play, _review, _stop;
        private readonly Timer _timer;
        private readonly SoundPlayer _player = new SoundPlayer();
        private IReadOnlyList<TextToSpeech.DubbingRow> _rows = Array.Empty<TextToSpeech.DubbingRow>();
        private CancellationTokenSource _generation;
        private bool _closeWhenIdle;
        private double? _originalEnd;

        private static string L(string russian, string english) => TextToSpeech.SessionLabel(russian, english);

        internal ClassicDubbingWorkspace(TextToSpeech speech)
        {
            _speech = speech;
            UiUtil.PreInitialize(this);
            Name = "classicDubbingWorkspace";
            Text = L("Студия дубляжа", "Dubbing workspace");
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1080, 575);
            MinimumSize = new Size(780, 400);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, Padding = new Padding(6) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);

            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(3), WrapContents = true };
            layout.Controls.Add(toolbar, 0, 0);
            _cast = Command(toolbar, "dubbingCast", L("Голоса актёров…", "Actor voices…"));
            _voiceNew = Command(toolbar, "dubbingVoicePending", L("Озвучить новые и изменённые", "Voice new and changed"));
            _voiceSelected = Command(toolbar, "dubbingVoiceSelected", L("Переозвучить выбранные", "Re-voice selected"));
            _stop = Command(toolbar, "dubbingStop", L("Остановить", "Stop"));

            _script = new ListView
            {
                Name = "dubbingScript", Dock = DockStyle.Fill, View = View.Details,
                FullRowSelect = true, HideSelection = false, MultiSelect = true,
                AccessibleName = L("Реплики дубляжа", "Dubbing script"),
            };
            _script.Columns.Add("#", 44);
            _script.Columns.Add(L("Начало", "Start"), 90);
            _script.Columns.Add(L("Актёр", "Actor"), 100);
            _script.Columns.Add(L("Голос", "Voice"), 125);
            _script.Columns.Add(L("Статус", "Status"), 125);
            _script.Columns.Add(L("Текст", "Text"), 545);
            layout.Controls.Add(_script, 0, 1);
            _script.Resize += (_, _) =>
            {
                var left = _script.Columns.Cast<ColumnHeader>().Take(5).Sum(column => column.Width);
                _script.Columns[5].Width = Math.Max(170, _script.ClientSize.Width - left - 20);
            };

            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(3), WrapContents = true };
            layout.Controls.Add(footer, 0, 2);
            _original = Command(footer, "dubbingOriginal", L("Слушать оригинал", "Play original"));
            _play = Command(footer, "dubbingPlay", L("Слушать озвучку", "Play dub"));
            _approve = Command(footer, "dubbingApprove", L("Одобрить", "Approve"));
            _review = Command(footer, "dubbingReview", L("Проверка и сохранение сессии…", "Review and save session…"));
            var close = Command(footer, "dubbingClose", LanguageSettings.Current.General.Close);
            close.Click += (_, _) => Close();

            var status = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, RowCount = 2, ColumnCount = 1 };
            _progress = new ProgressBar { Name = "dubbingProgress", Dock = DockStyle.Fill, Height = 14, Visible = false };
            _summary = new Label { Name = "dubbingSummary", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(3) };
            status.Controls.Add(_progress, 0, 0);
            status.Controls.Add(_summary, 0, 1);
            layout.Controls.Add(status, 0, 3);

            _timer = new Timer { Interval = 100 };
            _timer.Tick += (_, _) => Tick();
            _cast.Click += (_, _) => { StopPlayback(); _speech.EditDubbingCast(); RefreshScript(); };
            _voiceNew.Click += async (_, _) => await GenerateAsync(_rows.Where(row => row.Speakable && !row.Current).ToArray());
            _voiceSelected.Click += async (_, _) => await GenerateAsync(SelectedRows().Where(row => row.Speakable).ToArray());
            _original.Click += (_, _) => PlayOriginal();
            _play.Click += (_, _) => PlayDub();
            var menu = new ContextMenuStrip();
            var remove = menu.Items.Add(L("Удалить дубль выбранных реплик", "Delete selected dubbing clips"));
            var copy = menu.Items.Add(L("Скопировать сценарий", "Copy script"));
            menu.Opening += (_, _) =>
            {
                var selected = SelectedRows();
                remove.Enabled = _generation == null && selected.Any(row => row.Take != null);
                copy.Enabled = selected.Any(row => !row.Cue.IsComment && !string.IsNullOrWhiteSpace(row.SpokenText));
            };
            remove.Click += (_, _) =>
            {
                if (MessageBox.Show(this, L("Удалить озвучку выбранных реплик?", "Delete the dubbing clips for the selected lines?"),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    return;
                }

                StopPlayback();
                _speech.DeleteDubbingTakes(SelectedRows());
                RefreshScript();
            };
            copy.Click += (_, _) =>
            {
                var script = string.Join(Environment.NewLine, SelectedRows()
                    .Where(row => !row.Cue.IsComment && !string.IsNullOrWhiteSpace(row.SpokenText))
                    .Select(row => string.IsNullOrWhiteSpace(row.Cue.Actor) ? row.SpokenText : row.Cue.Actor + ": " + row.SpokenText));
                if (!string.IsNullOrWhiteSpace(script))
                {
                    Clipboard.SetText(script);
                }
            };
            _script.ContextMenuStrip = menu;
            Disposed += (_, _) => menu.Dispose();
            _script.DoubleClick += (_, _) => PlayDub();
            _script.SelectedIndexChanged += (_, _) => UpdateCommands();
            _approve.Click += (_, _) =>
            {
                var selected = SelectedRows().Where(row => row.Current).ToArray();
                var approve = selected.Any(row => !row.Take.Approved);
                foreach (var row in selected) _speech.SetDubbingApproval(row, approve);
                RefreshScript();
            };
            _review.Click += (_, _) =>
            {
                StopPlayback();
                _speech.ReviewDubbingRows(_rows);
                RefreshScript();
            };
            _stop.Click += (_, _) => { _generation?.Cancel(); StopPlayback(); };
            FormClosing += (_, e) =>
            {
                if (_generation == null) return;
                _closeWhenIdle = true;
                _generation.Cancel();
                e.Cancel = true;
            };
            FormClosed += (_, _) =>
            {
                StopPlayback();
                _timer.Stop();
                _timer.Dispose();
                _player.Dispose();
            };
            RefreshScript();
            Shown += (_, _) =>
            {
                _timer.Start();
                if (_script.Items.Count > 0) _script.Items[Math.Min(Math.Max(0, _speech.PlaybackFromIndex), _script.Items.Count - 1)].Selected = true;
                _script.Focus();
            };
            UiUtil.FixFonts(this);
        }

        private static Button Command(Control parent, string name, string label)
        {
            var button = new Button { Name = name, Text = label, AutoSize = true };
            parent.Controls.Add(button);
            return button;
        }

        private TextToSpeech.DubbingRow[] SelectedRows() =>
            _script.SelectedIndices.Cast<int>().Select(index => _rows[index]).ToArray();

        private void RefreshScript()
        {
            var selected = new HashSet<string>(_script.SelectedItems.Cast<ListViewItem>().Select(item => (string)item.Tag));
            _rows = _speech.GetDubbingRows();
            _script.BeginUpdate();
            _script.Items.Clear();
            foreach (var row in _rows)
            {
                var cue = row.Cue;
                var status = !row.Speakable ? L("Пропуск", "Skipped")
                    : row.Current ? row.Take.Approved ? L("Одобрено", "Approved") : L("Озвучено", "Voiced")
                    : row.Take != null ? L("Изменено", "Changed") : L("Ожидает", "Pending");
                var item = new ListViewItem(new[]
                {
                    (row.Index + 1).ToString(), cue.StartTime.ToDisplayString(), cue.Actor ?? "", row.Voice, status,
                    Utilities.UnbreakLine(HtmlUtil.RemoveHtmlTags(cue.Text ?? "", true)),
                }) { Tag = cue.Id };
                _script.Items.Add(item);
                item.Selected = selected.Contains(cue.Id);
            }

            _script.EndUpdate();
            var voiced = _rows.Count(row => row.Speakable && row.Current);
            var approved = _rows.Count(row => row.Speakable && row.Current && row.Take.Approved);
            _summary.Text = string.Format(L("Озвучено {0} из {1} · одобрено {2}", "Voiced {0} of {1} · approved {2}"),
                voiced, _rows.Count(row => row.Speakable), approved);
            UpdateCommands();
        }

        private void UpdateCommands()
        {
            var idle = _generation == null;
            var selected = SelectedRows();
            _cast.Enabled = idle && _rows.Count > 0;
            _voiceNew.Enabled = idle && _rows.Any(row => row.Speakable && !row.Current);
            _voiceSelected.Enabled = idle && selected.Any(row => row.Speakable);
            _play.Enabled = idle && selected.Length == 1 && selected[0].Current;
            _approve.Enabled = idle && selected.Any(row => row.Current);
            _approve.Text = selected.Any(row => row.Current && !row.Take.Approved)
                ? L("Одобрить", "Approve") : L("Снять одобрение", "Unapprove");
            _original.Enabled = idle && selected.Length == 1 && _speech.PlaybackVideo?.HasVideo == true && _speech.SeekPlaybackVideo != null;
            _review.Enabled = idle && _rows.Any(row => row.Speakable && row.Current);
            _stop.Enabled = !idle || _originalEnd.HasValue || !string.IsNullOrEmpty(_player.SoundLocation);
        }

        private async Task GenerateAsync(IReadOnlyList<TextToSpeech.DubbingRow> rows)
        {
            if (rows.Count == 0 || _generation != null) return;
            StopPlayback();
            _generation = new CancellationTokenSource();
            _progress.Style = ProgressBarStyle.Marquee;
            _progress.Visible = true;
            _summary.Text = string.Format(L("Озвучка реплик: {0}", "Voicing cues: {0}"), rows.Count);
            UpdateCommands();
            string error = null;
            try
            {
                await _speech.GenerateDubbingRowsAsync(rows, _generation.Token);
            }
            catch (OperationCanceledException) { error = L("Озвучка остановлена", "Voicing stopped"); }
            catch (Exception exception) { error = exception.Message; }
            finally
            {
                _generation.Dispose();
                _generation = null;
                _progress.Visible = false;
                RefreshScript();
                if (error != null) _summary.Text += " · " + error;
                if (_closeWhenIdle) Close();
            }
        }

        private void Tick()
        {
            if (_originalEnd.HasValue && _speech.PlaybackVideo.Position >= _originalEnd.Value) StopPlayback();
            if (_generation == null) return;
            if (!string.IsNullOrWhiteSpace(_speech.DubbingProgressText)) _summary.Text = _speech.DubbingProgressText;
            var (current, total) = _speech.DubbingProgress;
            if (total <= 0 || current <= 0) return;
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Maximum = total;
            _progress.Value = Math.Min(current, total);
        }

        private void PlayOriginal()
        {
            if (!_original.Enabled) return;
            var cue = SelectedRows()[0].Cue;
            StopPlayback();
            _speech.SeekPlaybackVideo(cue.StartTime.TotalSeconds);
            _originalEnd = cue.EndTime.TotalSeconds;
            _speech.PlaybackVideo.Play();
            UpdateCommands();
        }

        private void PlayDub()
        {
            if (!_play.Enabled) return;
            var clip = SelectedRows()[0].Take.Audio.Filename;
            StopPlayback();
            try
            {
                _player.SoundLocation = clip;
                _player.Play();
                UpdateCommands();
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or TimeoutException)
            {
                _summary.Text = exception.Message;
            }
        }

        private void StopPlayback()
        {
            _player.Stop();
            _player.SoundLocation = "";
            if (_originalEnd.HasValue) _speech.PlaybackVideo.Pause();
            _originalEnd = null;
            UpdateCommands();
        }
    }
}
