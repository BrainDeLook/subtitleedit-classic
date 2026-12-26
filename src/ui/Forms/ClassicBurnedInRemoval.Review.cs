using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using Nikse.SubtitleEdit.Logic.VideoOcr;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ClassicBurnedInRemoval
    {
        private readonly AudioVisualizer _wave = new AudioVisualizer
        {
            Name = "removalTimeline", Dock = DockStyle.Fill, AllowNewSelection = true,
            AllowOverlap = true, ShowWaveform = true, ShowGridLines = true,
            BackgroundColor = Color.Black, Color = Color.YellowGreen, SelectedColor = Color.OrangeRed,
            ParagraphColor = Color.DimGray, TextColor = Color.White, CursorColor = Color.Cyan,
            GridColor = Color.FromArgb(45, 45, 45), TextSize = 9
        };
        private readonly Label _previewStatus = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label _waveStatus = new Label { AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        private readonly HScrollBar _waveScroll = new HScrollBar { Name = "removalTimelineScroll", Dock = DockStyle.Bottom, SmallChange = 1000 };
        private readonly TextBox _output = new TextBox { Dock = DockStyle.Fill };
        private readonly System.Windows.Forms.Timer _previewTimer = new System.Windows.Forms.Timer { Interval = 250 };
        private readonly List<DataGridViewRow> _waveRows = new List<DataGridViewRow>();
        private Subtitle _waveLines = new Subtitle();
        private CancellationTokenSource _previewOperation, _waveOperation;
        private bool _reviewReady, _syncReview;
        private ContextMenuStrip _waveMenu;

        private void InitializeReviewWorkflow(TableLayoutPanel layout)
        {
            KeyPreview = true;
            _method.SelectedIndex = _ocr.RemovalMethod == ProPainterIndex && _method.Items.Count <= ProPainterIndex
                ? (int)BurnedInMethod.Inpaint
                : BurnedInRuntime.Clamp(_ocr.RemovalMethod, 0, _method.Items.Count - 1);
            _expandDarkEdges.Checked = _ocr.RemovalExpandDarkEdges;
            _growth.Value = _ocr.RemovalGrow < 0 ? BurnedInMaskBuilder.DefaultGrow(_info.Height) : BurnedInRuntime.Clamp(_ocr.RemovalGrow, 0, 100);
            _extra.Value = BurnedInRuntime.Clamp(_ocr.RemovalExtraWidth, 0, 200); _blur.Value = BurnedInRuntime.Clamp(_ocr.RemovalBlurStrength, 1, 100);
            _crf.Value = BurnedInRuntime.Clamp(_ocr.RemovalCrf, 0, 51); _outline.Checked = _ocr.RemovalRequireOutline; _temporal.Checked = _ocr.RemovalTemporal;
            var navigation = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
            var previousLine = new Button { Name = "previousRemovalLine", Text = L("◀ Реплика", "◀ Line"), AutoSize = true };
            var previousFrame = new Button { Name = "previousRemovalFrame", Text = L("◀ Кадр", "◀ Frame"), AutoSize = true };
            var nextFrame = new Button { Name = "nextRemovalFrame", Text = L("Кадр ▶", "Frame ▶"), AutoSize = true };
            var nextLine = new Button { Name = "nextRemovalLine", Text = L("Реплика ▶", "Line ▶"), AutoSize = true };
            var zoomOut = new Button { Text = "−", Width = 30 };
            var zoomIn = new Button { Text = "+", Width = 30 };
            navigation.Controls.AddRange(new Control[] { previousLine, previousFrame, _seconds, nextFrame, nextLine, zoomOut, zoomIn, _waveStatus });
            var timeline = new Panel { Dock = DockStyle.Fill };
            timeline.Controls.Add(_wave); timeline.Controls.Add(_waveScroll);
            _waveScroll.AccessibleName = L("Прокрутка шкалы удаления субтитров", "Subtitle removal timeline scroll");
            layout.Controls.Add(navigation, 0, 2); layout.Controls.Add(timeline, 0, 3); layout.Controls.Add(_previewStatus, 0, 4);
            _waveScroll.Scroll += (_, e) => { _wave.StartPositionSeconds = e.NewValue / 1000.0; RefreshReviewTimeline(false); };
            _wave.OnZoomedChanged += (_, __) => RefreshReviewTimeline(false);
            _wave.SizeChanged += (_, __) => RefreshReviewTimeline(false);
            var output = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            output.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); output.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); output.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _output.Text = Path.Combine(Path.GetDirectoryName(_video), Path.GetFileNameWithoutExtension(_video) + "_clean.mkv");
            var browse = new Button { Text = "…", Width = 34, Dock = DockStyle.Fill };
            output.Controls.Add(new Label { Text = L("Выходное видео", "Output video"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, 0, 0);
            output.Controls.Add(_output, 1, 0); output.Controls.Add(browse, 2, 0); layout.Controls.Add(output, 0, 7);
            _output.TextChanged += (_, __) => _confirmedVideoOutput = null;
            browse.Click += (_, __) =>
            {
                using var dialog = CreateVideoOutputDialog();
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                _output.Text = dialog.FileName;
                _confirmedVideoOutput = dialog.FileName;
            };
            previousFrame.Click += (_, __) => StepFrame(-1); nextFrame.Click += (_, __) => StepFrame(1);
            previousLine.Click += (_, __) => StepLine(-1); nextLine.Click += (_, __) => StepLine(1);
            zoomIn.Click += (_, __) => _wave.ZoomIn(); zoomOut.Click += (_, __) => _wave.ZoomOut();
            _seconds.ValueChanged += (_, __) =>
            {
                var position = (double)_seconds.Value;
                if (position < _wave.StartPositionSeconds || position >= _wave.EndPositionSeconds)
                    _wave.StartPositionSeconds = Math.Max(0, position - 2);
                RefreshReviewTimeline(false); SchedulePreview();
            };
            _method.SelectedIndexChanged += (_, __) => { UpdateMethodSettings(); SchedulePreview(); };
            _view.SelectedIndexChanged += (_, __) => SchedulePreview(); _variant.SelectedIndexChanged += (_, __) => SchedulePreview();
            foreach (var number in new[] { _brightness, _growth, _extra, _blur }) number.ValueChanged += (_, __) => SchedulePreview();
            _outline.CheckedChanged += (_, __) => SchedulePreview(); _temporal.CheckedChanged += (_, __) => SchedulePreview();
            _expandDarkEdges.CheckedChanged += (_, __) => SchedulePreview();
            _intervals.SelectionChanged += (_, __) => FocusReviewRow();
            _intervals.CellValueChanged += (_, __) => { if (!_syncReview) { RefreshReviewTimeline(true); SchedulePreview(); } };
            _intervals.CurrentCellDirtyStateChanged += (_, __) => { if (_intervals.IsCurrentCellDirty && _intervals.CurrentCell is DataGridViewCheckBoxCell) _intervals.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            _intervals.RowsRemoved += (_, __) => { RefreshReviewTimeline(true); SchedulePreview(); };
            _intervals.RowsAdded += (_, __) => { RefreshReviewTimeline(true); SchedulePreview(); };
            _intervals.Sorted += (_, __) => RefreshReviewTimeline(true);
            _wave.OnSingleClick += (_, e) => { if (e.Paragraph != null) SelectTimelineParagraph(e.Paragraph); SeekPreview(e.Seconds); };
            _wave.OnPositionSelected += (_, e) => { RefreshReviewTimeline(false); };
            _wave.OnTimeChanged += (_, e) => ApplyTimelineEdit(e.Paragraph);
            _wave.OnStartTimeChanged += (_, e) => ApplyTimelineEdit(e.Paragraph);
            _wave.MouseUp += (_, __) => RefreshReviewTimeline(true);
            _waveMenu = new ContextMenuStrip();
            _waveMenu.Items.Add(L("Добавить область в выделенном интервале", "Add rectangle in selected interval"), null, (_, __) =>
            {
                var selection = _wave.NewSelectionParagraph;
                if (selection != null) AddRow("Rectangle", Math.Max(_timeline.OffsetSeconds, selection.StartTime.TotalSeconds), Math.Min(_playerEndSeconds, selection.EndTime.TotalSeconds), ScanRegion(), "");
                _wave.NewSelectionParagraph = null;
            });
            _waveMenu.Items.Add(L("Удалить выбранные области", "Delete selected regions"), null, (_, __) => _delete.PerformClick());
            _wave.OnNewSelectionRightClicked += (_, __) => _waveMenu.Show(Cursor.Position);
            _wave.OnParagraphRightClicked += (_, e) => { SelectTimelineParagraph(e.Paragraph); _waveMenu.Show(Cursor.Position); };
            _wave.OnInsertAtVideoPosition += (_, __) => _add.PerformClick();
            _wave.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete && e.Modifiers == Keys.None) { _delete.PerformClick(); e.SuppressKeyPress = true; } };
            _previewTimer.Tick += async (_, __) => { _previewTimer.Stop(); await RefreshPreviewAsync(); };
            FormClosing += (_, e) =>
            {
                _previewTimer.Stop(); _reviewReady = false;
                if (_operation != null || _previewOperation != null || _waveOperation != null)
                {
                    _closeWhenStopped = true; _operation?.Cancel(); _previewOperation?.Cancel(); _waveOperation?.Cancel(); e.Cancel = true;
                }
            };
            FormClosed += (_, __) =>
            {
                _ocr.RemovalMethod = _method.SelectedIndex; _ocr.RemovalGrow = (int)_growth.Value; _ocr.RemovalExtraWidth = (int)_extra.Value;
                _ocr.RemovalBlurStrength = (int)_blur.Value; _ocr.RemovalCrf = (int)_crf.Value; _ocr.RemovalRequireOutline = _outline.Checked; _ocr.RemovalTemporal = _temporal.Checked;
                _ocr.RemovalExpandDarkEdges = _expandDarkEdges.Checked;
                try { _ocr.Save(); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { SeLogger.WhisperInfo("Cannot save removal settings: " + ex.Message); }
            };
            Shown += async (_, __) =>
            {
                _reviewReady = true;
                // The timeline is usable before audio extraction completes, including silent videos.
                _wave.WavePeaks = new WavePeakData(10, new WavePeak[Math.Max(1, (int)Math.Ceiling(_playerEndSeconds * 10))]);
                _wave.ZoomFactor = Math.Max(AudioVisualizer.ZoomMinimum, _wave.Width / 100.0);
                if (_intervals.Rows.Count > 0) { _intervals.CurrentCell = _intervals.Rows[0].Cells[1]; FocusReviewRow(); }
                RefreshReviewTimeline(true); SchedulePreview();
                await LoadReviewAudioAsync();
            };
            UpdateMethodSettings();
        }

        private void UpdateMethodSettings()
        {
            var inpaint = SelectedMethod == BurnedInMethod.Inpaint;
            _variant.Parent.Visible = _temporal.Visible = inpaint && !UsesProPainter;
            _blur.Parent.Visible = SelectedMethod == BurnedInMethod.Blur;
            _expandDarkEdges.Visible = _download.Visible = inpaint;
            _download.Text = UsesProPainter
                ? L("Скачать ProPainter", "Download ProPainter")
                : L("Скачать MI-GAN (18 МБ) и движок", "Download MI-GAN (18 MB) and runtime");

            // ProPainter uses multiple frames. Its preview modes are Original and Mask.
            if (UsesProPainter && _view.Items.Count == 3)
            {
                if (_view.SelectedIndex == 2)
                    _view.SelectedIndex = 1;
                _view.Items.RemoveAt(2);
            }
            else if (!UsesProPainter && _view.Items.Count == 2)
            {
                _view.Items.Add(L("Результат", "Result"));
            }
        }

        private void SeekPreview(double seconds)
        {
            _seconds.Value = Math.Max(_seconds.Minimum, Math.Min(_seconds.Maximum, (decimal)seconds));
        }

        private void StepFrame(int direction)
        {
            if (_operation != null) return;
            var rate = _info.FramesPerSecond > 0 ? _info.FramesPerSecond : 25;
            var position = ((double)_seconds.Value - _timeline.OffsetSeconds) * rate;
            var frame = direction > 0 ? Math.Floor(position + .000001) + 1 : Math.Ceiling(position - .000001) - 1;
            SeekPreview(_timeline.OffsetSeconds + Math.Max(0, frame) / rate);
        }

        private void StepLine(int direction)
        {
            if (_operation != null || _intervals.Rows.Count == 0) return;
            var index = Math.Max(0, Math.Min(_intervals.Rows.Count - 1, (_intervals.CurrentRow?.Index ?? -1) + direction));
            _intervals.ClearSelection(); _intervals.CurrentCell = _intervals.Rows[index].Cells[1]; _intervals.Rows[index].Selected = true;
            FocusReviewRow();
        }

        private void FocusReviewRow()
        {
            if (!_reviewReady || _syncReview || _intervals.CurrentRow == null) return;
            var row = _intervals.CurrentRow;
            if (double.TryParse(Convert.ToString(row.Cells["Start"].Value), out var start) && double.TryParse(Convert.ToString(row.Cells["End"].Value), out var end))
            {
                SeekPreview((start + end) / 2);
                _wave.StartPositionSeconds = Math.Max(0, start - 2);
            }
            RefreshReviewTimeline(true); _picture.Invalidate(); SchedulePreview();
        }

        private void RefreshReviewTimeline(bool rebuild)
        {
            if (!_reviewReady || _syncReview) return;
            if (rebuild)
            {
                _waveLines = new Subtitle(); _waveRows.Clear();
                foreach (DataGridViewRow row in _intervals.Rows)
                {
                    if (!Convert.ToBoolean(row.Cells["Include"].Value)) continue;
                    if (!double.TryParse(Convert.ToString(row.Cells["Start"].Value), out var start) || !double.TryParse(Convert.ToString(row.Cells["End"].Value), out var end) || end <= start) continue;
                    _waveLines.Paragraphs.Add(new Paragraph(Convert.ToString(row.Cells["Text"].Value), start * 1000, end * 1000)); _waveRows.Add(row);
                }
            }
            _wave.SetPosition(_wave.StartPositionSeconds, _waveLines, (double)_seconds.Value, _waveRows.IndexOf(_intervals.CurrentRow), null);
            // WinForms includes LargeChange in Maximum; keep the thumb proportional to the visible interval.
            var duration = _wave.WavePeaks?.LengthInSeconds ?? _playerEndSeconds;
            var visible = Math.Max(.001, _wave.EndPositionSeconds - _wave.StartPositionSeconds);
            var maximumStart = Math.Max(0, duration - visible);
            _wave.StartPositionSeconds = Math.Min(_wave.StartPositionSeconds, maximumStart);
            _waveScroll.LargeChange = Math.Max(1, (int)Math.Ceiling(Math.Min(duration, visible) * 1000));
            _waveScroll.Maximum = (int)Math.Ceiling(maximumStart * 1000) + _waveScroll.LargeChange - 1;
            _waveScroll.Value = Math.Min(_waveScroll.Maximum - _waveScroll.LargeChange + 1, (int)Math.Round(_wave.StartPositionSeconds * 1000));
            _waveScroll.Enabled = _operation == null && maximumStart > .001;
            _picture.Invalidate();
        }

        private void SelectTimelineParagraph(Paragraph paragraph)
        {
            var index = _waveLines.Paragraphs.IndexOf(paragraph);
            if (index < 0) return;
            _intervals.ClearSelection(); _intervals.CurrentCell = _waveRows[index].Cells[1]; _waveRows[index].Selected = true;
        }

        private void ApplyTimelineEdit(Paragraph paragraph)
        {
            var index = _waveLines.Paragraphs.IndexOf(paragraph);
            if (_operation != null || index < 0) return;
            var start = Math.Max(_timeline.OffsetSeconds, paragraph.StartTime.TotalSeconds);
            var end = Math.Min(_playerEndSeconds, paragraph.EndTime.TotalSeconds);
            if (end > start)
            {
                _syncReview = true;
                var row = _waveRows[index];
                row.Cells["Start"].Value = start.ToString("0.###", CultureInfo.CurrentCulture); row.Cells["End"].Value = end.ToString("0.###", CultureInfo.CurrentCulture);
                paragraph.StartTime.TotalSeconds = start; paragraph.EndTime.TotalSeconds = end;
                _intervals.CurrentCell = row.Cells[1];
                _syncReview = false;
            }
            RefreshReviewTimeline(false); SchedulePreview();
        }

        private void SchedulePreview()
        {
            if (!_reviewReady || _operation != null) return;
            _previewOperation?.Cancel(); _previewTimer.Stop(); _previewTimer.Start();
        }

        private async Task RefreshPreviewAsync()
        {
            if (!_reviewReady || _operation != null) return;
            if (_previewOperation != null) { SchedulePreview(); return; }
            _previewTimer.Stop(); _previewOperation = new CancellationTokenSource();
            _previewStatus.Text = L("Подготовка кадра…", "Preparing preview…");
            try { await PreviewAsync(_previewOperation.Token); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { _previewStatus.Text = ex.Message; SeLogger.WhisperInfo("Burned-in preview: " + ex); }
            finally { _previewOperation.Dispose(); _previewOperation = null; CloseAfterOperations(); }
        }

        private async Task LoadReviewAudioAsync()
        {
            _waveOperation = new CancellationTokenSource(); var token = _waveOperation.Token;
            _waveStatus.Text = L("Загрузка звука…", "Loading audio…");
            var folder = Path.Combine(Path.GetTempPath(), "se-removal-wave-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            try
            {
                var path = Path.Combine(folder, "audio.wav");
                var args = "-nostdin -y -i " + ClassicSpeechRunner.Quote(_video) + " -map 0:a:0 -vn -af aresample=async=1:first_pts=0" + _timeline.PadFilter + " -ar 16000 -ac 1 -c:a pcm_s16le " + ClassicSpeechRunner.Quote(path);
                await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation, args), token, null);
                var peaks = await Task.Run(() => { using var generator = new WavePeakGenerator(path); return generator.GeneratePeaks(0, Path.Combine(folder, "peaks.dat")); }, token);
                token.ThrowIfCancellationRequested();
                _wave.WavePeaks = peaks; _wave.ZoomFactor = Math.Max(AudioVisualizer.ZoomMinimum, _wave.Width / (peaks.SampleRate * 12.0));
                RefreshReviewTimeline(true); _waveStatus.Text = L("Границы — мышью; выделение → ПКМ", "Drag boundaries; select a span → right-click");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { _waveStatus.Text = L("Шкала без звука", "Timeline without audio"); SeLogger.WhisperInfo("Burned-in waveform: " + ex); }
            finally { Directory.Delete(folder, true); _waveOperation.Dispose(); _waveOperation = null; CloseAfterOperations(); }
        }

        private void CloseAfterOperations()
        {
            if (_closeWhenStopped && _operation == null && _previewOperation == null && _waveOperation == null) Close();
        }

        private void OpenResult(bool folder)
        {
            if (!File.Exists(_result)) { _status.Text = L("Файл результата не найден", "Result file not found"); return; }
            try
            {
                Process.Start(folder ? new ProcessStartInfo("explorer.exe", "/select," + VideoOcrProcess.Quote(_result)) { UseShellExecute = true } : new ProcessStartInfo(_result) { UseShellExecute = true });
            }
            catch (System.ComponentModel.Win32Exception ex) { _status.Text = ex.Message; }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_operation == null && !(ActiveControl is TextBoxBase) && !(ActiveControl is NumericUpDown) && !_intervals.IsCurrentCellInEditMode)
            {
                if (keyData == Keys.Left || keyData == Keys.Right) { StepFrame(keyData == Keys.Left ? -1 : 1); return true; }
                if (keyData == Keys.PageUp || keyData == Keys.PageDown) { StepLine(keyData == Keys.PageUp ? -1 : 1); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
