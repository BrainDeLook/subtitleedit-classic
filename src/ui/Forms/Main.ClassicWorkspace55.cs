using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private ClassicTimelineOptions _classicTimelineOptions;
        private ClassicQualityPanel _classicQualityPanel;
        private ToolStripMenuItem _classicQualityMenu;
        private FlowLayoutPanel _classicWaveActions;
        private ToolStripMenuItem _classicOriginalTimingMenu;
        private ToolStripMenuItem _classicTracksMenu;
        private ToolStripStatusLabel _classicTimeCodeMode;
        private ToolStripStatusLabel _classicVideoOffsetStatus;
        private bool _classicOriginalReadOnly, _classicOriginalShowAll = true, _classicEditOriginalTiming;
        private string _classicTimelineProjectKey;
        private int _classicQcSignature, _classicQcPendingAt, _classicThumbnailSignature;
        private bool _classicThumbnailBusy;
        private int _classicWaveformOffset;
        private List<Paragraph> _classicLinkedMain, _classicLinkedOriginal;
        private string[] _classicMainOrder = Array.Empty<string>(), _classicOriginalOrder = Array.Empty<string>();
        private Dictionary<string, string> _classicOriginalLinks = new Dictionary<string, string>();
        private readonly Dictionary<string, int> _classicOriginalIndices = new Dictionary<string, int>();
        private readonly Dictionary<int, int> _classicOriginalReverse = new Dictionary<int, int>();

        [Flags]
        private enum ClassicUndockedPanel { None = 0, Video = 1, Waveform = 2, Both = Video | Waveform }
        private ClassicUndockedPanel _classicUndockedPanel;
        private bool IsClassicWaveformUndocked => (_classicUndockedPanel & ClassicUndockedPanel.Waveform) != 0;

        private void UndockClassicSinglePanel(ClassicUndockedPanel panel)
        {
            if (Configuration.Settings.General.Undocked)
            {
                RedockVideoControlsToolStripMenuItemClick(null, null);
            }

            var pending = panel & ~_classicUndockedPanel;
            _classicUndockedPanel |= panel;
            Configuration.Settings.General.UndockedSinglePanel = _classicUndockedPanel.ToString();
            if ((pending & ClassicUndockedPanel.Video) != 0) UnDockVideoPlayer();
            if ((pending & ClassicUndockedPanel.Waveform) != 0)
            {
                UnDockWaveform();
                audioVisualizer.Show();
                panelWaveformControls.Show();
                trackBarWaveformPosition.Show();
            }
            redockVideoControlsToolStripMenuItem.Visible = true;
            SetUndockedWindowsTitle();
            ShowClassicSinglePanel();
            MainResize();
        }

        private void ShowClassicSinglePanel()
        {
            void ShowPanel(Form window)
            {
                if (window == null || window.IsDisposed) return;
                if (!IsVideoVisible)
                {
                    window.Hide();
                    return;
                }

                if (!Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(window.Bounds)))
                {
                    window.Location = new Point(Left + 32, Top + 48);
                }
                if (!window.Visible) window.Show(this);
            }

            if ((_classicUndockedPanel & ClassicUndockedPanel.Video) != 0) ShowPanel(_videoPlayerUndocked);
            if (IsClassicWaveformUndocked) ShowPanel(_waveformUndocked);
        }

        internal bool RequestRedockClassicSinglePanel(Form window)
        {
            var panel = window == _videoPlayerUndocked ? ClassicUndockedPanel.Video : ClassicUndockedPanel.Waveform;
            if ((_classicUndockedPanel & panel) == 0) return false;

            BeginInvoke(new Action(() =>
            {
                if ((_classicUndockedPanel & panel) == 0) return;
                if (_classicUndockedPanel == panel)
                {
                    RedockVideoControlsToolStripMenuItemClick(null, null);
                    return;
                }

                SaveUndockedPositions();
                _classicUndockedPanel &= ~panel;
                Configuration.Settings.General.UndockedSinglePanel = _classicUndockedPanel.ToString();
                DockClassicPanelWindows(panel);
                ShowVideoPlayer();
                SetLayout(_layout, true);
                MainResize();
            }));
            return true;
        }

        internal static bool LooksLikeWrappedPaste(string text, int maxLines)
        {
            var lines = text.Trim().SplitToLines();
            return maxLines > 0 && lines.Count > maxLines && lines.All(line =>
            {
                var content = HtmlUtil.RemoveHtmlTags(line, true).TrimStart();
                return content.Length > 0 && content.IndexOf("-->", StringComparison.Ordinal) < 0 &&
                    "-‐–—".IndexOf(content[0]) < 0;
            });
        }

        internal static string ComposeWrappedPaste(string text, int start, int length, string pasted, string language)
        {
            var left = text.Substring(0, start);
            var right = text.Substring(start + length);
            var content = Utilities.UnbreakLine(pasted).Trim();
            if (content.Length == 0) return text;
            if (right.Length > 0 && !char.IsWhiteSpace(right[0]) && Utilities.NeedsSpaceBetweenSubtitleText(content, right)) content += " ";
            if (left.Length > 0 && !char.IsWhiteSpace(left[left.Length - 1]) && Utilities.NeedsSpaceBetweenSubtitleText(left, content)) content = " " + content;
            return Utilities.AutoBreakLine(Utilities.UnbreakLine(left + content + right), language);
        }

        private bool PasteWrappedSubtitleText(SETextBox textBox, bool force)
        {
            if (!textBox.Enabled || textBox.ReadOnly) return false;
            string pasted;
            try { pasted = Clipboard.GetText(); }
            catch (System.Runtime.InteropServices.ExternalException) { return false; }
            if (string.IsNullOrWhiteSpace(pasted)) return false;
            pasted = pasted.Replace('\u2028', '\n').Replace('\u2029', '\n').Replace('\u0085', '\n').Replace('\v', '\n').Replace('\f', '\n');
            if (!force && !LooksLikeWrappedPaste(pasted, Configuration.Settings.General.MaxNumberOfLines)) return false;

            var subtitle = textBox == textBoxListViewTextOriginal ? _subtitleOriginal : _subtitle;
            var language = LanguageAutoDetect.AutoDetectGoogleLanguage(subtitle);
            var text = ComposeWrappedPaste(textBox.Text, textBox.SelectionStart, textBox.SelectionLength, pasted, language);
            MakeHistoryForUndo(_language.BeforeColumnPaste);
            textBox.SelectAll();
            textBox.SelectedText = text;
            textBox.SelectionStart = textBox.Text.Length;
            return true;
        }

        private Paragraph GetClassicReferenceOnlyTrackCue()
        {
            if (_classicTracks?.Focused != true || _classicTracks.SelectedOriginalCue == null) return null;
            var original = _classicTracks.SelectedOriginalCue;
            return ClassicOriginalSelectionMap().ContainsKey(_subtitleOriginal.GetIndex(original)) ? null : original;
        }

        private void PromoteClassicReferenceCue(Paragraph original)
        {
            if (string.IsNullOrEmpty(original.Text))
            {
                return;
            }

            MakeHistoryForUndo(_language.BeforeColumnPaste);
            var cue = new Paragraph(original);
            EnsureClassicOriginalLinks();
            _classicOriginalLinks[cue.Id] = original.Id;
            var index = _subtitle.InsertParagraphInCorrectTimeOrder(cue);
            _subtitle.Renumber();
            RefreshClassicWorkspaceDocument(index);
        }

        private void ToggleClassicWaveformSelection(object sender, AudioVisualizer.ParagraphEventArgs e)
        {
            var index = audioVisualizer.ShowingOriginalText
                ? (ClassicOriginalSelectionMap().TryGetValue(_subtitleOriginal.Paragraphs.IndexOf(e.Paragraph), out var mapped) ? mapped : -1)
                : _subtitle.Paragraphs.IndexOf(e.Paragraph);
            if (index < 0 || index >= SubtitleListview1.Items.Count) return;
            var item = SubtitleListview1.Items[index];
            item.Selected = !item.Selected;
            if (item.Selected) item.EnsureVisible();
            SetWaveformPosition(audioVisualizer.StartPositionSeconds, mediaPlayer.CurrentPosition, FirstSelectedIndex);
        }
        private Paragraph ClassicOriginalForCurrent(int index, Paragraph current)
        {
            if (index < 0 || current == null || _subtitleOriginal?.Paragraphs.Count is not > 0)
            {
                return null;
            }

            EnsureClassicOriginalLinks();
            if (index < _classicMainOrder.Length && _classicMainOrder[index] != current.Id &&
                _subtitle.Paragraphs[index].Id == current.Id)
            {
                EnsureClassicOriginalLinks(verifyOrder: true);
            }

            if (!_classicOriginalLinks.TryGetValue(current.Id, out var originalId) || originalId == null)
            {
                return null;
            }

            var live = _subtitleOriginal.GetParagraphOrDefault(_classicOriginalIndices[originalId]);
            if (live?.Id == originalId)
            {
                return live;
            }

            EnsureClassicOriginalLinks(verifyOrder: true);
            return _classicOriginalLinks.TryGetValue(current.Id, out originalId) && originalId != null
                ? _subtitleOriginal.Paragraphs[_classicOriginalIndices[originalId]]
                : null;
        }

        private void EnsureClassicOriginalLinks(bool verifyOrder = false)
        {
            var working = _subtitle.Paragraphs;
            var originals = _subtitleOriginal?.Paragraphs;
            var originalCount = originals?.Count ?? 0;
            if (ReferenceEquals(_classicLinkedMain, working) && ReferenceEquals(_classicLinkedOriginal, originals) &&
                _classicMainOrder.Length == working.Count && _classicOriginalOrder.Length == originalCount &&
                (!verifyOrder || (_classicMainOrder.SequenceEqual(working.Select(p => p.Id)) &&
                    (originalCount == 0 || _classicOriginalOrder.SequenceEqual(originals.Select(p => p.Id))))))
            {
                return;
            }

            _classicLinkedMain = working;
            _classicLinkedOriginal = originals;
            _classicMainOrder = working.Select(p => p.Id).ToArray();
            _classicOriginalOrder = originalCount == 0 ? Array.Empty<string>() : originals.Select(p => p.Id).ToArray();
            var previousLinks = _classicOriginalLinks;
            _classicOriginalLinks = new Dictionary<string, string>(working.Count);
            _classicOriginalIndices.Clear();
            _classicOriginalReverse.Clear();
            if (originalCount == 0)
            {
                return;
            }

            for (var index = 0; index < originals.Count; index++)
            {
                _classicOriginalIndices[originals[index].Id] = index;
            }

            // Existing cue IDs keep their partner when either list is sorted, edited or copied.
            var pendingWorking = new List<(Paragraph Cue, int Index)>();
            for (var index = 0; index < working.Count; index++)
            {
                var cue = working[index];
                if (previousLinks.TryGetValue(cue.Id, out var id) && id != null &&
                    _classicOriginalIndices.TryGetValue(id, out var originalIndex) &&
                    !_classicOriginalReverse.ContainsKey(originalIndex))
                {
                    _classicOriginalLinks[cue.Id] = id;
                    _classicOriginalReverse[originalIndex] = index;
                }
                else
                {
                    pendingWorking.Add((cue, index));
                }
            }

            var pendingOriginals = new List<Paragraph>();
            for (var index = 0; index < originals.Count; index++)
            {
                if (!_classicOriginalReverse.ContainsKey(index))
                {
                    pendingOriginals.Add(originals[index]);
                }
            }

            var matches = ClassicOriginalAligner.Align(pendingWorking.Select(row => row.Cue).ToList(), pendingOriginals);
            for (var index = 0; index < matches.Length; index++)
            {
                var (cue, workingIndex) = pendingWorking[index];
                var match = matches[index];
                var id = match >= 0 ? pendingOriginals[match].Id : null;
                _classicOriginalLinks[cue.Id] = id;
                if (id != null)
                {
                    _classicOriginalReverse[_classicOriginalIndices[id]] = workingIndex;
                }
            }
        }
        private void UpdateClassicOriginalTimingFields()
        {
            if (!IsClassicOriginalTiming) return;
            var cue = ClassicOriginalForCurrent(FirstSelectedIndex, _subtitle.GetParagraphOrDefault(FirstSelectedIndex));
            if (cue == null) return;
            timeUpDownStartTime.MaskedTextBox.TextChanged -= MaskedTextBoxTextChanged;
            timeUpDownStartTime.TimeCode = cue.StartTime;
            timeUpDownStartTime.MaskedTextBox.TextChanged += MaskedTextBoxTextChanged;
            numericUpDownDuration.ValueChanged -= NumericUpDownDurationValueChanged;
            SetDurationInSeconds(cue.DurationTotalSeconds);
            numericUpDownDuration.ValueChanged += NumericUpDownDurationValueChanged;
        }
        private bool EditClassicOriginalFromFields(bool startChanged)
        {
            if (!IsClassicOriginalTiming) return false;
            var cue = ClassicOriginalForCurrent(FirstSelectedIndex, _subtitle.GetParagraphOrDefault(FirstSelectedIndex));
            if (cue == null) return true;
            double start = cue.StartTime.TotalMilliseconds, end = cue.EndTime.TotalMilliseconds;
            if (startChanged) { start = timeUpDownStartTime.TimeCode.TotalMilliseconds; end = start + cue.DurationTotalMilliseconds; }
            else end = start + GetDurationInMilliseconds();
            CommitClassicTimeline(true, _subtitleOriginal.Paragraphs.IndexOf(cue), start / 1000, end / 1000);
            return true;
        }
        private CancellationTokenSource _classicThumbnailJob;
        private bool CanClassicEditOriginal => Configuration.Settings.General.AllowEditOfOriginalSubtitle && !_classicOriginalReadOnly;
        private string ClassicTimelineOptionsPath => Path.Combine(Configuration.DataDirectory, "ClassicTimeline.json");
        private bool IsClassicOriginalTiming => _classicEditOriginalTiming && _subtitleOriginal?.Paragraphs.Count > 0 && CanClassicEditOriginal;

        private void InitializeClassicWorkspace55(ToolStripMenuItem tracks)
        {
            SubtitleListview1.OriginalCueResolver = ClassicOriginalForCurrent;
            _classicTracksMenu = tracks;
            _classicTimelineOptions = ClassicTimelineOptions.Load(ClassicTimelineOptionsPath);
            InitializeClassicEmptyArtwork();
            _classicTimeCodeMode = new ToolStripStatusLabel { Name = "classicTimeCodeModeStatus", Visible = _classicTimelineOptions.ShowTimeCodeMode };
            statusStrip1.Items.Add(_classicTimeCodeMode);
            _classicVideoOffsetStatus = new ToolStripStatusLabel { Name = "classicVideoOffsetStatus", IsLink = true, Visible = false };
            _classicVideoOffsetStatus.Click += SetVideoOffsetToolStripMenuItemClick;
            statusStrip1.Items.Add(_classicVideoOffsetStatus);
            var showMode = new ToolStripMenuItem(ClassicTextTools.L("Режим времени в строке состояния", "Show time code mode in status bar"))
                { Name = "classicShowTimeCodeMode", CheckOnClick = true, Checked = _classicTimelineOptions.ShowTimeCodeMode };
            showMode.CheckedChanged += (s, e) => _classicTimeCodeMode.Visible = _classicTimelineOptions.ShowTimeCodeMode = showMode.Checked;
            var showOffset = new ToolStripMenuItem(ClassicTextTools.L("Показывать нулевое смещение видео", "Show zero video offset"))
                { Name = "classicShowVideoOffset", CheckOnClick = true, Checked = _classicTimelineOptions.AlwaysShowVideoOffset };
            showOffset.CheckedChanged += (s, e) => _classicTimelineOptions.AlwaysShowVideoOffset = showOffset.Checked;
            ((ToolStripMenuItem)FindClassicMenu(menuStrip1.Items, "classicTimeDisplay")).DropDownItems.AddRange(new ToolStripItem[] { showMode, showOffset });
            _classicTracks.Parent = groupBoxVideo;
            _classicTracks.Dock = DockStyle.None;
            _classicTracks.Visible = tracks.Checked = _classicTimelineOptions.ShowTracks;
            tracks.CheckedChanged += (s, e) => { _classicTimelineOptions.ShowTracks = tracks.Checked; MainResize(); };
            _classicTracks.CommitTime = (index, start, end) => CommitClassicTimeline(false, index, start, end);
            _classicTracks.CommitOriginalTime = (index, start, end) => CommitClassicTimeline(true, index, start, end);
            _classicTracks.SelectOriginalCue = index => SelectClassicOriginalCue(index);
            _classicTracks.OriginalSelectionMap = ClassicOriginalSelectionMap;
            _classicOriginalTimingMenu = new ToolStripMenuItem(ClassicTextTools.L("Править тайминги оригинала", "Edit original subtitle timing"))
                { Name = "classicEditOriginalTiming", CheckOnClick = true };
            _classicOriginalTimingMenu.CheckedChanged += (s, e) =>
            {
                _classicEditOriginalTiming = _classicOriginalTimingMenu.Checked;
                _classicTracks.EditOriginal = IsClassicOriginalTiming;
                _subtitleListViewIndex = -1;
                RefreshSelectedParagraph();
                UpdateClassicOriginalTimingFields();
                SetWaveformPosition(audioVisualizer.StartPositionSeconds, mediaPlayer.CurrentPosition, FirstSelectedIndex);
                _classicTracks.Invalidate();
            };
            var qc = new ToolStripMenuItem(ClassicTextTools.L("Панель контроля качества", "Quality control panel"))
                { Name = "classicQualityPanel", CheckOnClick = true, Checked = _classicTimelineOptions.ShowQualityControl, ShortcutKeys = Keys.Control | Keys.Shift | Keys.F9 };
            _classicQualityMenu = qc;
            _classicQualityPanel = new ClassicQualityPanel { Dock = DockStyle.Right, Visible = qc.Checked };
            Controls.Add(_classicQualityPanel);
            qc.CheckedChanged += (s, e) => { _classicQualityPanel.Visible = _classicTimelineOptions.ShowQualityControl = qc.Checked; MainResize(); RefreshClassicQuality(); };
            _classicQualityPanel.NavigateIssue = issue => NavigateClassicError(issue);
            _classicQualityPanel.FixIssue = ApplyClassicQualityFix;
            _classicQualityPanel.NavigateBookmark = index => SubtitleListview1.SelectIndexAndEnsureVisible(index, true);
            _classicQualityPanel.ReplaceTag = (cue, before, after) =>
            {
                if (!_subtitle.Paragraphs.Contains(cue) || cue.Text != before || before == after) return;
                MakeHistoryForUndo(ClassicTextTools.L("До изменения тега ASS", "Before editing an ASS tag"));
                cue.Text = after; RefreshClassicWorkspaceDocument();
            };
            var thumbnails = new ToolStripMenuItem(ClassicTextTools.L("Миниатюры видео на дорожках", "Video thumbnails on tracks"))
                { Name = "classicTimelineThumbnails", CheckOnClick = true, Checked = _classicTimelineOptions.ShowThumbnails };
            _classicTracks.ShowThumbnails = thumbnails.Checked;
            audioVisualizer.WaveformAvailabilityChanged += (_, _) => LayoutClassicWorkspace55();
            thumbnails.CheckedChanged += (s, e) => { _classicTimelineOptions.ShowThumbnails = _classicTracks.ShowThumbnails = thumbnails.Checked; MainResize(); };
            toolStripMenuItemVideo.DropDownItems.AddRange(new ToolStripItem[] { _classicOriginalTimingMenu, thumbnails });
            optionsToolStripMenuItem.DropDownItems.Add(qc);
            _classicWaveActions = new FlowLayoutPanel { Parent = groupBoxVideo, AutoSize = false, Height = 30, WrapContents = false };
            var generate = new Button { AutoSize = true, Text = ClassicTextTools.L("Создать осциллограмму", "Generate waveform"), Name = "classicGenerateWaveform" };
            generate.Click += (s, e) =>
            {
                if (!File.Exists(_videoFileName) || !RequireFfmpegOk()) return;
                _classicTimelineOptions.ForProject(_fileName, _videoFileName).EmptyWaveform = false;
                BeginClassicWaveform(_videoFileName, ClassicSelectedAudioIndex());
            };
            var empty = new Button { AutoSize = true, Text = ClassicTextTools.L("Использовать пустую", "Use empty waveform"), Name = "classicUseEmptyWaveform" };
            empty.Click += (s, e) => UseClassicEmptyWaveform(true);
            _classicWaveActions.Controls.AddRange(new Control[] { generate, empty });
            FormClosed += (s, e) => { _classicThumbnailJob?.Cancel(); _classicTimelineOptions.Save(ClassicTimelineOptionsPath); };
            Disposed += (s, e) => _classicThumbnailJob?.Cancel();
        }

        private void LayoutClassicWorkspace55()
        {
            if (_classicTracks == null || _classicWaveActions == null) return;
            _classicTracks.ShowCueRows = _classicTracksMenu.Checked && audioVisualizer.WavePeaks != null;
            if (audioVisualizer.ShowParagraphText == _classicTracks.ShowCueRows)
            {
                audioVisualizer.ShowParagraphText = !_classicTracks.ShowCueRows;
                audioVisualizer.Invalidate();
            }
            var showTimeline = _classicTracks.ShowCueRows || (_classicTracks.ShowThumbnails && !string.IsNullOrEmpty(_videoFileName));
            if (audioVisualizer.Parent != groupBoxVideo)
            {
                _classicTracks.EmptyArtworkSource = null;
                audioVisualizer.EmptyArtworkTrackHeight = 0;
                _classicWaveActions.Visible = false;
                _classicWaveformOffset = 0;
                _classicTracks.Visible = showTimeline && IsClassicWaveformUndocked && IsVideoVisible;
                if (_classicTracks.Visible)
                {
                    var left = tabControlModes.Visible ? tabControlModes.Right + 5 : 5;
                    _classicTracks.SetBounds(left, 30, Math.Max(0, groupBoxVideo.ClientSize.Width - left - 10),
                        Math.Max(0, groupBoxVideo.ClientSize.Height - 40));
                    _classicTracks.BringToFront();
                }
                return;
            }

            var area = audioVisualizer.Bounds;
            area.Y -= _classicWaveformOffset;
            area.Height += _classicWaveformOffset;
            _classicTracks.Visible = showTimeline && audioVisualizer.Visible;
            _classicWaveActions.Visible = audioVisualizer.Visible && audioVisualizer.WavePeaks == null;
            var available = Math.Max(0, area.Height - 20);
            var minimumTracks = _classicTracks.Visible ? (_classicTracks.ShowThumbnails ? 100 : 54) : 0;
            var actionsHeight = _classicWaveActions.Visible && available >= minimumTracks + 31 ? 31 : 0;
            _classicWaveActions.SetBounds(area.Left, area.Top, area.Width, actionsHeight);
            if (_classicWaveActions.Visible) _classicWaveActions.BringToFront();
            var rowsHeight = _classicTracks.Visible ? Math.Min(Math.Max(minimumTracks, Math.Min(_classicTracks.ShowThumbnails ? 156 : 112, area.Height / 2)), available - actionsHeight) : 0;
            _classicTracks.SetBounds(area.Left, area.Top + actionsHeight, area.Width, rowsHeight);
            _classicTracks.EmptyArtworkSource = rowsHeight > 0 ? audioVisualizer : null;
            audioVisualizer.EmptyArtworkTrackHeight = rowsHeight;
            if (_classicTracks.Visible) _classicTracks.BringToFront();
            var offset = rowsHeight + actionsHeight;
            audioVisualizer.SetBounds(area.Left, area.Top + offset, area.Width, area.Height - offset);
            _classicWaveformOffset = offset;
        }

        private void TickClassicWorkspace55()
        {
            _classicTimeCodeMode.Text = Configuration.Settings.General.UseAbsoluteFrameNumbers ? ClassicTextTools.L("Кадры", "Frames") :
                Configuration.Settings.General.UseTimeFormatHHMMSSFF ? "HH:MM:SS:FF" : "HH:MM:SS,mmm";
            var offset = Configuration.Settings.General.CurrentVideoOffsetInMs;
            _classicVideoOffsetStatus.Visible = offset != 0 ||
                (_classicTimelineOptions.AlwaysShowVideoOffset && !string.IsNullOrEmpty(_videoFileName));
            if (_classicVideoOffsetStatus.Visible)
            {
                _classicVideoOffsetStatus.Text = ClassicTextTools.L("Смещение видео ", "Video offset ") + new TimeCode(offset).ToShortDisplayString();
            }
            var key = (_fileName ?? "") + "\n" + (_videoFileName ?? "");
            if (key != _classicTimelineProjectKey)
            {
                _classicTimelineProjectKey = key;
                _classicTracks.ClearThumbnails();
                _classicThumbnailJob?.Cancel(); _classicThumbnailJob = new CancellationTokenSource();
                var project = _classicTimelineOptions.ForProject(_fileName, _videoFileName);
                if (project.EmptyWaveform && File.Exists(_videoFileName)) UseClassicEmptyWaveform(false);
            }
            _classicOriginalTimingMenu.Enabled = _subtitleOriginal?.Paragraphs.Count > 0 && CanClassicEditOriginal;
            if (!_classicOriginalTimingMenu.Enabled && _classicOriginalTimingMenu.Checked) _classicOriginalTimingMenu.Checked = false;
            if (_classicTracks.Visible)
            {
                _classicTracks.Subtitle = _subtitle; _classicTracks.OriginalSubtitle = _subtitleOriginal;
                _classicTracks.ShowAllOriginal = _classicOriginalShowAll;
                _classicTracks.OriginalReadOnly = !CanClassicEditOriginal;
                _classicTracks.SelectedIndex = FirstSelectedIndex;
                _classicTracks.Position = mediaPlayer.CurrentPosition;
                _classicTracks.RefreshContent();
                if (_classicTracks.ShowThumbnails)
                {
                    var signature = _subtitle.GetFastHashCode(_subtitle.Header ?? "");
                    if (signature != _classicThumbnailSignature)
                    {
                        _classicThumbnailSignature = signature; _classicTracks.ClearThumbnails();
                        _classicThumbnailJob.Cancel(); _classicThumbnailJob = new CancellationTokenSource();
                    }
                    RequestClassicThumbnail();
                }
            }
            if (_classicWaveActions.Visible != (audioVisualizer.Visible && audioVisualizer.WavePeaks == null)) MainResize();
            if (_classicQualityPanel.Visible)
            {
                _classicQualityPanel.ShowTags(_subtitle.GetParagraphOrDefault(FirstSelectedIndex));
                var signature = _subtitle.GetFastHashCode(_subtitle.Header ?? "");
                unchecked { foreach (var cue in _subtitle.Paragraphs) signature = (signature * 31 + (cue.Bookmark?.GetHashCode() ?? 0)) * 31 + cue.BookmarkColor; }
                if (signature != _classicQcSignature) { _classicQcSignature = signature; _classicQcPendingAt = Environment.TickCount; }
                if (_classicQcPendingAt != 0 && unchecked(Environment.TickCount - _classicQcPendingAt) > 300)
                { _classicQcPendingAt = 0; RefreshClassicQuality(); }
            }
        }

        private void UseClassicEmptyWaveform(bool remember)
        {
            var duration = Math.Max(mediaPlayer.Duration, _subtitle.Paragraphs.Select(p => p.EndTime.TotalSeconds).DefaultIfEmpty(60).Max());
            if ((double.IsNaN(duration) || double.IsInfinity(duration)) || duration < 0) duration = 60;
            // Empty peaks stay in memory; they never replace a real waveform cache.
            var count = checked((int)Math.Min(10000000, Math.Ceiling(duration) + 1));
            var peaks = Enumerable.Repeat(new WavePeak(1, -1), count).ToArray();
            audioVisualizer.WavePeaks = new WavePeakData(1, peaks);
            SetWaveformPosition(0, mediaPlayer.CurrentPosition, FirstSelectedIndex);
            if (remember) _classicTimelineOptions.ForProject(_fileName, _videoFileName).EmptyWaveform = true;
            MainResize();
        }

        private async void RequestClassicThumbnail()
        {
            if (_classicThumbnailBusy || !File.Exists(_videoFileName) || !File.Exists(Configuration.Settings.General.FFmpegLocation)) return;
            var cueIndex = _subtitle.Paragraphs.Select((cue, index) => new { Cue = cue, Index = index })
                .Where(p => p.Cue.EndTime.TotalSeconds >= _classicTracks.ViewStart && p.Cue.StartTime.TotalSeconds <= _classicTracks.ViewStart + _classicTracks.SecondsVisible)
                .Take(24).Where(p => !_classicTracks.HasThumbnail(p.Index)).Select(p => p.Index).DefaultIfEmpty(-1).First();
            if (cueIndex < 0) return;
            var source = _videoFileName; var document = _subtitle; _classicThumbnailBusy = true;
            var token = _classicThumbnailJob.Token;
            var output = Path.Combine(Path.GetTempPath(), "se-track-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                await ClassicMediaJobs.Render("-ss " + MediaTimeline.ForFile(source).ToFfmpeg(_subtitle.Paragraphs[cueIndex].StartTime.TotalSeconds).ToString(CultureInfo.InvariantCulture) + " -i " + ClassicMediaJobs.Q(source) + " -frames:v 1 -vf scale=160:-2 -an", output, token);
                if (IsDisposed || token.IsCancellationRequested || source != _videoFileName || !ReferenceEquals(document, _subtitle)) return;
                using (var image = Image.FromFile(output)) _classicTracks.SetThumbnail(cueIndex, new Bitmap(image));
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is ArgumentException)
            { System.Diagnostics.Debug.WriteLine(ex.Message); }
            finally { _classicThumbnailBusy = false; if (File.Exists(output)) File.Delete(output); }
        }

        private void CommitClassicTimeline(bool original, int index, double start, double end)
        {
            if (original && !CanClassicEditOriginal) return;
            var target = original ? _subtitleOriginal : _subtitle;
            // Capture links before changing an original interval away from the translation.
            if (original) for (int i = 0; i < _subtitle.Paragraphs.Count; i++) ClassicOriginalForCurrent(i, _subtitle.Paragraphs[i]);
            var cue = target.GetParagraphOrDefault(index);
            start = Math.Round(start * 1000); end = Math.Round(end * 1000);
            if (cue == null || start < 0 || end <= start || end > TimeCode.MaxTimeTotalMilliseconds) return;
            if (cue.StartTime.TotalMilliseconds == start && cue.EndTime.TotalMilliseconds == end) return;
            MakeHistoryForUndo(ClassicTextTools.L("До изменения таймингов дорожки", "Before track timeline edit"));
            cue.StartTime.TotalMilliseconds = start; cue.EndTime.TotalMilliseconds = end;
            RefreshClassicWorkspaceDocument();
        }

        private IReadOnlyDictionary<int, int> ClassicOriginalSelectionMap()
        {
            EnsureClassicOriginalLinks(verifyOrder: true);
            return _classicOriginalReverse;
        }

        private int ClassicOriginalIndexForCurrent(int index)
        {
            var cue = ClassicOriginalForCurrent(index, _subtitle.GetParagraphOrDefault(index));
            return cue == null ? -1 : _classicOriginalIndices[cue.Id];
        }

        private void SelectClassicOriginalCue(int index)
        {
            var cue = _subtitleOriginal.GetParagraphOrDefault(index);
            if (cue == null) return;
            if (ClassicOriginalSelectionMap().TryGetValue(index, out var translationIndex)) SubtitleListview1.SelectIndexAndEnsureVisible(translationIndex);
            mediaPlayer.CurrentPosition = cue.StartTime.TotalSeconds;
        }

        private bool HandleClassicOriginalWaveformTime(AudioVisualizer.ParagraphEventArgs args)
        {
            if (!IsClassicOriginalTiming || args.Paragraph == null || !_subtitleOriginal.Paragraphs.Contains(args.Paragraph)) return false;
            var cue = args.Paragraph; var before = args.BeforeParagraph;
            // The visualizer has already changed this cue; link against its pre-drag times below.
            if (before == null) return true;
            var start = Math.Round(cue.StartTime.TotalMilliseconds); var end = Math.Round(cue.EndTime.TotalMilliseconds);
            cue.StartTime.TotalMilliseconds = before.StartTime.TotalMilliseconds; cue.EndTime.TotalMilliseconds = before.EndTime.TotalMilliseconds;
            for (int i = 0; i < _subtitle.Paragraphs.Count; i++) ClassicOriginalForCurrent(i, _subtitle.Paragraphs[i]);
            if (start < 0 || end <= start || end > TimeCode.MaxTimeTotalMilliseconds) return true;
            MakeHistoryForUndoOnlyIfNotRecent(ClassicTextTools.L("До изменения таймингов оригинала", "Before original subtitle timing edit"));
            cue.StartTime.TotalMilliseconds = start; cue.EndTime.TotalMilliseconds = end;
            RefreshClassicWorkspaceDocument();
            return true;
        }

        private void OffsetClassicOriginal(int index, double seconds, bool whole)
        {
            if (!CanClassicEditOriginal || double.IsNaN(seconds) || double.IsInfinity(seconds)) return;
            var cue = _subtitleOriginal.GetParagraphOrDefault(index);
            if (cue == null || cue.StartTime.IsMaxTime) return;
            var offset = Math.Round(seconds * 1000) - cue.StartTime.TotalMilliseconds;
            var targets = _subtitleOriginal.Paragraphs.Skip(whole ? 0 : index).Where(p => !p.StartTime.IsMaxTime).ToList();
            if (offset == 0 || targets.Any(p => p.StartTime.TotalMilliseconds + offset < 0 ||
                p.EndTime.TotalMilliseconds + offset > TimeCode.MaxTimeTotalMilliseconds)) return;
            for (int i = 0; i < _subtitle.Paragraphs.Count; i++) ClassicOriginalForCurrent(i, _subtitle.Paragraphs[i]);
            MakeHistoryForUndo(ClassicTextTools.L("До сдвига таймингов оригинала", "Before shifting original subtitle timing"));
            foreach (var target in targets)
            {
                target.StartTime.TotalMilliseconds = Math.Round(target.StartTime.TotalMilliseconds + offset);
                target.EndTime.TotalMilliseconds = Math.Round(target.EndTime.TotalMilliseconds + offset);
            }
            RefreshClassicWorkspaceDocument();
        }

        private void ApplyClassicQualityFix(ClassicLineError issue)
        {
            var proposal = ClassicQualityFix.Propose(_subtitle, issue);
            if (proposal == null) { ShowStatus(ClassicTextTools.L("Автоматическое исправление недоступно: поправьте реплику вручную.", "No safe automatic fix; edit the cue manually.")); return; }
            var cue = _subtitle.Paragraphs.First(p => p.Id == issue.Cue.Id);
            MakeHistoryForUndo(ClassicTextTools.L("До исправления QC", "Before QC fix"));
            cue.Text = proposal.Text; cue.StartTime.TotalMilliseconds = proposal.StartTime.TotalMilliseconds; cue.EndTime.TotalMilliseconds = proposal.EndTime.TotalMilliseconds;
            RefreshClassicWorkspaceDocument();
            var remains = ClassicErrorReport.Analyze(_subtitle, GetCurrentSubtitleFormat()).Any(p => p.Cue.Id == cue.Id && p.Type == issue.Type);
            ShowStatus(remains ? ClassicTextTools.L("Реплика улучшена; замечание ещё осталось.", "Cue improved; the issue still remains.") : ClassicTextTools.L("Исправлено.", "Fixed."));
        }
        private void RefreshClassicQuality()
        {
            if (_classicQualityPanel?.Visible == true) _classicQualityPanel.ShowResults(ClassicErrorReport.Analyze(_subtitle, GetCurrentSubtitleFormat(), _fileName), _subtitle);
        }

        internal bool ClassicQualityPanelEnabled
        {
            get => _classicQualityMenu?.Checked == true;
            set
            {
                if (_classicQualityMenu != null)
                {
                    _classicQualityMenu.Checked = value;
                }
            }
        }
        private void RefreshClassicWorkspaceDocument(int? selectedIndex = null)
        {
            var index = selectedIndex ?? FirstSelectedIndex;
            SubtitleListview1.Fill(_subtitle, _subtitleOriginal);
            SubtitleListview1.SelectIndexAndEnsureVisible(index, selectedIndex.HasValue);
            _subtitleListViewIndex = -1; RefreshSelectedParagraph();
            _classicTracks.RefreshContent();
            UpdateClassicOriginalTimingFields();
            SetWaveformPosition(audioVisualizer.StartPositionSeconds, mediaPlayer.CurrentPosition, index);
            RefreshClassicQuality(); UpdateSourceView();
        }
    }
}
