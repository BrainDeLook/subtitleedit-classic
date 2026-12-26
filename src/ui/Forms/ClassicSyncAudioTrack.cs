using System;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Logic.VideoPlayers;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed class ClassicSyncAudioTrack : Form
    {
        private readonly string _input;
        private readonly int _initialTrack;
        private readonly ComboBox _tracks = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly NumericUpDown _shift = new NumericUpDown { Minimum = -3600000, Maximum = 3600000, Increment = 10, Width = 150 };
        private readonly NumericUpDown _position = new NumericUpDown { Minimum = 0, Maximum = 1000000, DecimalPlaces = 3, Width = 150 };
        private readonly Button _preview = new Button { AutoSize = true };
        private readonly Button _export = new Button { AutoSize = true };
        private readonly Button _cancel = new Button { AutoSize = true };
        private readonly Label _status = new Label { Dock = DockStyle.Fill, AutoSize = true };
        private ClassicMediaInfo _media;
        private CancellationTokenSource _operation;
        private readonly FlowLayoutPanel _steps = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        private readonly ProgressBar _progress = new ProgressBar { Dock = DockStyle.Top, Style = ProgressBarStyle.Marquee, Visible = false, Height = 6 };
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 80 };
        private VideoPlayerContainer _player;
        private bool _updatingPosition;
        private bool _closeWhenStopped;

        public ClassicSyncAudioTrack(string input, int initialTrack, double position)
        {
            UiUtil.PreInitialize(this); _input = input; _initialTrack = initialTrack;
            Text = L("Синхронизировать аудиодорожку", "Sync audio track"); Size = new Size(780, 400); MinimumSize = new Size(620, 380); StartPosition = FormStartPosition.CenterParent;
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 9 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.Controls.Add(new Label { Text = L("Аудиодорожка", "Audio track"), AutoSize = true }, 0, 0); table.Controls.Add(_tracks, 1, 0);
            table.Controls.Add(new Label { Text = L("Сдвиг, мс (+ = позже)", "Offset, ms (+ = later)"), AutoSize = true }, 0, 1); table.Controls.Add(_shift, 1, 1);
            table.Controls.Add(new Label { Text = L("Предпросмотр с секунды", "Preview from second"), AutoSize = true }, 0, 2); table.Controls.Add(_position, 1, 2); _position.Value = (decimal)Math.Max(0, Math.Min(1000000, position));
            var hint = new Label { AutoSize = true, MaximumSize = new Size(650, 0), Text = L("Экспорт меняет временное смещение только выбранной дорожки. Потоки копируются без смешивания. Предпросмотр создаёт короткий перекодированный фрагмент.", "Export shifts only the selected track. Streams are copied without mixing. Preview renders a short encoded clip.") };
            table.Controls.Add(hint, 0, 3); table.SetColumnSpan(hint, 2);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            _preview.Text = L("Предпросмотр 12 секунд", "Preview 12 seconds"); _export.Text = L("Экспорт…", "Export…"); _cancel.Text = L("Закрыть", "Close"); _export.Enabled = _preview.Enabled = false;
            buttons.Controls.AddRange(new Control[] { _preview, _export, _cancel }); table.Controls.Add(buttons, 0, 4); table.SetColumnSpan(buttons, 2); table.Controls.Add(_status, 0, 5); table.SetColumnSpan(_status, 2); Controls.Add(table);
            for (var row = 0; row < 8; row++) table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foreach (var delta in new[] { -1000, -100, -10, 10, 100, 1000, 0 })
            {
                var step = new Button { AutoSize = true, Name = "offset" + delta, Text = delta == 0 ? L("Сброс", "Reset") : delta.ToString("+0;-0", CultureInfo.InvariantCulture) };
                step.Click += (_, _) => _shift.Value = delta == 0 ? 0 : Math.Max(_shift.Minimum, Math.Min(_shift.Maximum, _shift.Value + delta));
                _steps.Controls.Add(step);
            }
            table.Controls.Add(_steps, 0, 6);
            table.SetColumnSpan(_steps, 2);
            table.Controls.Add(_progress, 0, 7);
            table.SetColumnSpan(_progress, 2);
            _tracks.SelectedIndexChanged += (_, _) =>
            {
                if (_player?.VideoPlayer is LibMpvDynamic mpv && _tracks.SelectedIndex >= 0)
                {
                    mpv.AudioTrackNumber = _tracks.SelectedIndex;
                    mpv.SetAudioDelay((int)_shift.Value);
                }
            };
            _shift.ValueChanged += (_, _) =>
            {
                if (_player?.VideoPlayer is LibMpvDynamic mpv && !mpv.SetAudioDelay((int)_shift.Value))
                    _status.Text = L("Используйте предпросмотр 12 секунд.", "Use the 12 second preview.");
            };
            _position.ValueChanged += (_, _) =>
            {
                if (!_updatingPosition && _player?.VideoPlayer != null) _player.CurrentPosition = (double)_position.Value;
            };
            _timer.Tick += (_, _) =>
            {
                _player.RefreshProgressBar();
                if (_position.ContainsFocus) return;
                _updatingPosition = true;
                _position.Value = Math.Min(_position.Maximum, Math.Max(0, (decimal)_player.CurrentPosition));
                _updatingPosition = false;
            };
            Disposed += (_, _) =>
            {
                _timer.Dispose();
                _player?.VideoPlayer?.DisposeVideoPlayer();
            };
            _preview.Click += PreviewClick;
            _export.Click += ExportClick;
            _cancel.Click += CancelClick;
            FormClosing += (s, e) => { if (_operation != null) { e.Cancel = true; _closeWhenStopped = true; _operation.Cancel(); } };
            Shown += async (s, e) =>
            {
                _status.Text = L("Чтение дорожек; при необходимости загружается FFprobe…", "Reading tracks; FFprobe is downloaded if needed…");
                _operation = new CancellationTokenSource();
                try
                {
                    _media = await ClassicMediaJobs.Probe(_input, _operation.Token);
                    _operation.Token.ThrowIfCancellationRequested();
                    foreach (var track in _media.Streams.Where(t => t.Type == "audio")) _tracks.Items.Add(track);
                    if (_tracks.Items.Count == 0)
                    {
                        _status.Text = L("Аудиодорожки не найдены.", "No audio tracks found.");
                        return;
                    }

                    _tracks.SelectedIndex = Math.Min(_tracks.Items.Count - 1, Math.Max(0, _initialTrack));
                    _export.Enabled = _preview.Enabled = true;
                    _status.Text = L("Выберите дорожку и величину сдвига.", "Select a track and an offset.");
                    if (!LibMpvDynamic.IsInstalled) return;
                    _player = new VideoPlayerContainer { Dock = DockStyle.Fill };
                    table.Controls.Add(_player, 0, 8);
                    table.SetColumnSpan(_player, 2);
                    Height = Math.Min(Screen.FromControl(this).WorkingArea.Height, 740);
                    CenterToParent();
                    _player.TryLoadGfx();
                    _player.InitializeVolume(Configuration.Settings.General.VideoPlayerDefaultVolume);
                    var mpv = new LibMpvDynamic { InitialPositionSeconds = (double)_position.Value };
                    _player.VideoPlayer = mpv;
                    mpv.Initialize(_player.PanelPlayer, _input, (_, _) =>
                    {
                        mpv.AudioTrackNumber = _tracks.SelectedIndex;
                        mpv.SetAudioDelay((int)_shift.Value);
                        _timer.Start();
                    }, (_, _) => mpv.Pause());
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Net.Http.HttpRequestException || ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { _status.Text = ex.Message; }
                finally { _operation.Dispose(); _operation = null; if (_closeWhenStopped) Close(); }
            };
            UiUtil.FixFonts(this);
            KeyPreview = true;
            KeyDown += (sender, args) => { if (args.KeyData == UiUtil.HelpKeys) { using (var help = new ClassicEditorHelp55(ClassicEditorHelpTopic55.SyncAudioTrack)) help.ShowDialog(this); args.SuppressKeyPress = true; } };
        }
        private static string L(string ru, string en) => ClassicAssistedText.L(ru, en);
        private async void PreviewClick(object sender, EventArgs e) => await Run(true);
        private async void ExportClick(object sender, EventArgs e) => await Run(false);
        private void CancelClick(object sender, EventArgs e)
        {
            if (_operation != null) _operation.Cancel();
            else Close();
        }

        private async Task Run(bool preview)
        {
            if (_operation != null || !(_tracks.SelectedItem is ClassicMediaStream stream)) return;
            _player?.Pause();
            string output;
            if (preview) output = Path.Combine(Path.GetTempPath(), "se-audio-sync-" + Guid.NewGuid().ToString("N") + ".mp4");
            else using (var dialog = new SaveFileDialog { Filter = "Matroska|*.mkv|MP4|*.mp4|MOV|*.mov", FileName = Path.GetFileNameWithoutExtension(_input) + "_synced.mkv", InitialDirectory = Path.GetDirectoryName(_input) }) { if (dialog.ShowDialog(this) != DialogResult.OK) return; output = dialog.FileName; }
            _timer.Stop();
            _steps.Enabled = false;
            _progress.Visible = true;
            _cancel.Text = L("Отменить", "Cancel");
            _operation = new CancellationTokenSource(); _tracks.Enabled = _shift.Enabled = _position.Enabled = _preview.Enabled = _export.Enabled = false; _status.Text = L("Обработка…", "Processing…");
            try
            {
                var operation = _operation;
                var duration = preview ? Math.Min(12, _media.Seconds - (double)_position.Value) : _media.Seconds;
                _progress.Value = 0;
                _progress.Style = duration > 0 ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee;
                var progress = new Progress<Nikse.SubtitleEdit.Logic.SpeechToText.SpeechProgress>(update =>
                {
                    const string prefix = "out_time_us=";
                    if (operation != _operation || duration <= 0 || !update.Message.StartsWith(prefix, StringComparison.Ordinal)) return;
                    if (long.TryParse(update.Message.Substring(prefix.Length), out var us))
                        _progress.Value = (int)Math.Max(0, Math.Min(100, us / (duration * 10000)));
                });
                await ClassicVideoTools.ShiftAudioTrack(_input, output, _media, stream.Index, (double)_shift.Value / 1000, preview ? (double?)_position.Value : null, _operation.Token, progress);
                if (preview) { using (var player = new PreviewVideo(output, null, new Subtitle())) player.ShowDialog(this); }
                _status.Text = preview ? L("Предпросмотр завершён", "Preview finished") : output;
            }
            catch (OperationCanceledException) { _status.Text = L("Отменено", "Cancelled"); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Net.Http.HttpRequestException || ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is ArgumentException) { _status.Text = ex.Message; }
            finally
            {
                _operation.Dispose();
                _operation = null;
                _tracks.Enabled = _shift.Enabled = _position.Enabled = _preview.Enabled = _export.Enabled = _steps.Enabled = true;
                _progress.Visible = false;
                _cancel.Text = L("Закрыть", "Close");
                if (_player != null) _timer.Start();
                if (preview && File.Exists(output)) File.Delete(output);
                if (_closeWhenStopped) Close();
            }
        }
    }
}
