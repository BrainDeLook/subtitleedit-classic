using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
using Nikse.SubtitleEdit.Logic.VideoPlayers;

namespace Nikse.SubtitleEdit.Forms
{
    internal sealed class ClassicRenameActors : Form
    {
        private readonly Subtitle _subtitle;
        private readonly bool _webVtt;
        private readonly Func<Paragraph, IEnumerable<string>> _actorNames;
        private readonly Action<string, string> _renameActor;
        private readonly ListBox _actors = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, Name = "renameActorsNames" };
        private readonly ListView _cues = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false, ShowItemToolTips = true, Name = "renameActorsCues"
        };
        private readonly TextBox _name = new TextBox { Dock = DockStyle.Fill, Name = "renameActorName" };
        private readonly Button _rename = new Button { AutoSize = true, Name = "renameActorApply" };
        private readonly VideoPlayerContainer _preview = new VideoPlayerContainer { Dock = DockStyle.Fill, Name = "renameActorsPreview" };
        private readonly Timer _previewTimer = new Timer { Interval = 100 };
        private readonly Label _videoLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private bool _videoReady;

        public ClassicRenameActors(Subtitle subtitle, bool webVtt, Func<Paragraph, IEnumerable<string>> actorNames,
            string initialActor, string videoPath, int audioTrack, Action<string, string> renameActor)
        {
            UiUtil.PreInitialize(this);
            _subtitle = subtitle;
            _webVtt = webVtt;
            _actorNames = actorNames;
            _renameActor = renameActor;

            Text = L("Переименовать актёров", "Rename actors");
            ClientSize = new Size(1080, 610);
            MinimumSize = new Size(750, 430);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = 2, ColumnCount = 3 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 39));

            var actorsGroup = new GroupBox { Dock = DockStyle.Fill, Text = L("Актёры", "Actors") };
            actorsGroup.Controls.Add(_actors);
            layout.Controls.Add(actorsGroup, 0, 0);

            var cuesGroup = new GroupBox { Dock = DockStyle.Fill, Text = L("Реплики актёра", "Actor's cues") };
            _cues.Columns.Add(L("Начало", "Start"), 105);
            _cues.Columns.Add(L("Текст", "Text"), 240);
            _cues.Resize += (s, e) => _cues.Columns[1].Width = Math.Max(40, _cues.ClientSize.Width - _cues.Columns[0].Width - SystemInformation.VerticalScrollBarWidth);
            cuesGroup.Controls.Add(_cues);
            layout.Controls.Add(cuesGroup, 1, 0);

            var videoGroup = new GroupBox { Dock = DockStyle.Fill, Text = L("Предпросмотр видео", "Video preview") };
            var videoLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 2 };
            videoLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            videoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            videoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            videoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var open = new Button { AutoSize = true, Text = L("Открыть видео…", "Open video…"), Name = "renameActorsOpenVideo" };
            _videoLabel.Text = L("Откройте видео для предпросмотра", "Open a video to preview the cues");
            open.Click += (s, e) =>
            {
                using (var picker = new OpenFileDialog { Filter = UiUtil.GetVideoFileFilter(true), Title = LanguageSettings.Current.General.OpenVideoFileTitle })
                {
                    if (picker.ShowDialog(this) == DialogResult.OK)
                    {
                        OpenVideo(picker.FileName, -1);
                    }
                }
            };
            videoLayout.Controls.Add(open, 0, 0);
            videoLayout.Controls.Add(_videoLabel, 1, 0);
            videoLayout.Controls.Add(_preview, 0, 1);
            videoLayout.SetColumnSpan(_preview, 2);
            videoGroup.Controls.Add(videoLayout);
            layout.Controls.Add(videoGroup, 2, 0);

            var close = new Button { AutoSize = true, Text = LanguageSettings.Current.General.Close, DialogResult = DialogResult.Cancel };
            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, RowCount = 1 };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _name.AccessibleName = L("Новое имя", "New name");
            footer.Controls.Add(new Label { AutoSize = true, Anchor = AnchorStyles.Left, Text = _name.AccessibleName }, 0, 0);
            footer.Controls.Add(_name, 1, 0);
            _rename.Text = L("Переименовать", "Rename");
            footer.Controls.Add(_rename, 2, 0);
            footer.Controls.Add(close, 4, 0);
            layout.Controls.Add(footer, 0, 1);
            layout.SetColumnSpan(footer, 3);
            Controls.Add(layout);

            AcceptButton = _rename;
            CancelButton = close;
            _actors.SelectedIndexChanged += (s, e) => RefreshCues();
            _cues.SelectedIndexChanged += (s, e) => SeekToCue();
            _name.TextChanged += (s, e) => UpdateRenameButton();
            _rename.Click += (s, e) => RenameSelectedActor();
            _preview.TryLoadGfx();
            _previewTimer.Tick += (s, e) => _preview.RefreshProgressBar();
            Shown += (s, e) =>
            {
                RefreshActors(initialActor);
                if (File.Exists(videoPath))
                {
                    OpenVideo(videoPath, audioTrack);
                }
            };
            UiUtil.FixFonts(this);
        }

        private static string L(string ru, string en) => ClassicAssistedText.L(ru, en);

        private void RefreshActors(string selected)
        {
            var names = _subtitle.Paragraphs.SelectMany(_actorNames)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct().OrderBy(name => name, StringComparer.CurrentCulture).ToArray();
            _actors.BeginUpdate();
            _actors.Items.Clear();
            _actors.Items.AddRange(names);
            _actors.SelectedIndex = names.Length == 0 ? -1 : Math.Max(0, Array.IndexOf(names, selected));
            _actors.EndUpdate();
            if (names.Length == 0)
            {
                RefreshCues();
            }
        }

        private void RefreshCues()
        {
            var actor = _actors.SelectedItem as string;
            _name.Text = actor ?? string.Empty;
            _name.Enabled = actor != null;
            UpdateRenameButton();
            _cues.BeginUpdate();
            _cues.Items.Clear();
            if (actor != null)
            {
                foreach (var cue in _subtitle.Paragraphs.Where(cue => _actorNames(cue).Contains(actor)))
                {
                    var text = HtmlUtil.RemoveHtmlTags(Utilities.RemoveSsaTags(cue.Text), true);
                    var item = new ListViewItem(cue.StartTime.ToString()) { Tag = cue, ToolTipText = text };
                    item.SubItems.Add(string.Join(" ", text.SplitToLines()));
                    _cues.Items.Add(item);
                }
            }
            _cues.EndUpdate();
            if (_cues.Items.Count > 0)
            {
                _cues.Items[0].Selected = true;
            }
        }

        private void UpdateRenameButton()
        {
            var newName = _name.Text.Trim();
            _rename.Enabled = _actors.SelectedItem is string actor && actor != newName && newName.Length > 0;
        }

        private void RenameSelectedActor()
        {
            var oldName = (string)_actors.SelectedItem;
            var newName = _name.Text.Trim();
            var validName = _webVtt
                ? newName.IndexOfAny(new[] { '<', '>', '\r', '\n' }) < 0
                : ClassicCuePickerData.ValidName(newName);
            if (!validName)
            {
                MessageBox.Show(this, _webVtt
                    ? L("Имя не может содержать угловые скобки и переносы строк.", "A name cannot contain angle brackets or line breaks.")
                    : L("Имя не может содержать запятые и управляющие символы или быть длиннее 200 символов.", "A name cannot contain commas or control characters or exceed 200 characters."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _renameActor(oldName, newName);
            RefreshActors(newName);
        }

        private void SeekToCue()
        {
            if (_videoReady && _cues.SelectedItems.Count > 0)
            {
                var cue = (Paragraph)_cues.SelectedItems[0].Tag;
                _preview.Pause();
                _preview.CurrentPosition = cue.StartTime.TotalSeconds;
            }
        }

        private void OpenVideo(string path, int audioTrack)
        {
            _videoReady = false;
            _previewTimer.Stop();
            if (_preview.VideoPlayer != null)
            {
                _preview.PauseAndDisposePlayer();
            }

            _videoLabel.Text = Path.GetFileName(path);
            UiUtil.InitializeVideoPlayerAndContainer(path, UiUtil.GetVideoInfo(path), _preview, (s, e) =>
            {
                if (Disposing || IsDisposed)
                {
                    return;
                }

                _preview.Pause();
                if (audioTrack >= 0)
                {
                    if (_preview.VideoPlayer is LibMpvDynamic mpv) mpv.AudioTrackNumber = audioTrack;
                    else if (_preview.VideoPlayer is LibVlcDynamic vlc) vlc.AudioTrackNumber = audioTrack;
                    else if (_preview.VideoPlayer is ClassicFfmpegPlayer ffmpeg) ffmpeg.AudioTrackNumber = audioTrack;
                }

                _videoReady = true;
                SeekToCue();
                _previewTimer.Start();
            }, (s, e) => _preview.Pause());
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _previewTimer.Stop();
                _previewTimer.Dispose();
                if (_preview.VideoPlayer != null)
                {
                    _preview.Pause();
                    var player = _preview.VideoPlayer;
                    _preview.VideoPlayer = null;
                    player.DisposeVideoPlayer();
                }
            }
            base.Dispose(disposing);
        }
    }
}
