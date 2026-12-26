using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using Nikse.SubtitleEdit.Logic.VideoOcr;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    // Native Classic review workflow for the final 5.5 removal pipeline.
    public sealed partial class ClassicBurnedInRemoval : Form
    {
        private readonly string _video;
        private readonly VideoInfo _info;
        private readonly MediaTimeline _timeline;
        private readonly double _playerEndSeconds;
        private readonly ClassicVideoOcrOptions _ocr;
        private readonly PictureBox _picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
        private readonly DataGridView _intervals = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true, BackgroundColor = SystemColors.Window };
        private readonly ComboBox _method = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        private readonly ComboBox _variant = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 85 };
        private readonly ComboBox _view = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 135 };
        private readonly NumericUpDown _seconds = new NumericUpDown { DecimalPlaces = 3, Width = 105 };
        private readonly NumericUpDown _growth = new NumericUpDown { Minimum = 0, Maximum = 100, Width = 55 };
        private readonly NumericUpDown _extra = new NumericUpDown { Minimum = 0, Maximum = 200, Value = 5, Width = 55 };
        private readonly NumericUpDown _blur = new NumericUpDown { Minimum = 1, Maximum = 100, Value = 20, Width = 55 };
        private readonly NumericUpDown _crf = new NumericUpDown { Minimum = 0, Maximum = 51, Value = 18, Width = 55 };
        private readonly NumericUpDown _brightness = new NumericUpDown { Minimum = 0, Maximum = 255, Width = 65 };
        private readonly CheckBox _outline = new CheckBox { AutoSize = true, Checked = true };
        private readonly CheckBox _temporal = new CheckBox { AutoSize = true, Checked = true };
        private readonly CheckBox _expandDarkEdges = new CheckBox { AutoSize = true, Checked = true };
        private readonly Label _status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly ProgressBar _progress = new ProgressBar { Dock = DockStyle.Fill };
        private readonly Button _preview = new Button { AutoSize = true };
        private readonly Button _export = new Button { AutoSize = true };
        private readonly Button _boxes = new Button { AutoSize = true };
        private readonly Button _download = new Button { AutoSize = true };
        private readonly Button _openResult = new Button { AutoSize = true, Enabled = false };
        private readonly Button _showResult = new Button { AutoSize = true, Enabled = false };
        private readonly Button _cancel = new Button { AutoSize = true };
        private readonly FlowLayoutPanel _commands = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false };
        private readonly FlowLayoutPanel _settings = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true };
        private readonly Button _add = new Button { AutoSize = true };
        private readonly Button _delete = new Button { AutoSize = true };
        private readonly Button _duplicate = new Button { AutoSize = true };
        private Point? _dragStart;
        private Point? _dragCurrent;
        private CancellationTokenSource _operation;
        private bool _closeWhenStopped;
        private string _result;
        // The first four indices are persisted by older Classic builds.
        private const int ProPainterIndex = 4;
        private bool UsesProPainter => _method.SelectedIndex == ProPainterIndex;
        private BurnedInMethod SelectedMethod => UsesProPainter ? BurnedInMethod.Inpaint : (BurnedInMethod)_method.SelectedIndex;
        private static string L(string ru, string en) => ClassicLocalization.Text(ru, en);

        public ClassicBurnedInRemoval(string video, VideoInfo info, ClassicVideoOcrOptions ocr, Subtitle lines)
        {
            _video = video; _info = info; _ocr = ocr;
            _timeline = MediaTimeline.ForFile(video); _playerEndSeconds = _timeline.GetPlayerEnd(info.TotalSeconds);
            UiUtil.PreInitialize(this);
            Text = L("Удаление вшитых субтитров", "Remove burned-in subtitles");
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(1120, 800); MinimumSize = new Size(940, 690);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 10, ColumnCount = 1, Padding = new Padding(10) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.Controls.Add(new Label { Text = Path.GetFileName(video) + " · " + L("Мышью — область выбранной строки; Ctrl + мышь — новая область. Границы времени — на шкале.", "Drag to edit the selected region; Ctrl + drag to add one. Drag time boundaries on the timeline."), Dock = DockStyle.Fill, AutoEllipsis = true }, 0, 0);
            var previewArea = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            previewArea.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            previewArea.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));
            previewArea.Controls.Add(_picture, 0, 0); previewArea.Controls.Add(_settings, 1, 0);
            layout.Controls.Add(previewArea, 0, 1);
            _settings.FlowDirection = FlowDirection.TopDown; _settings.WrapContents = false;
            _method.Items.AddRange(new object[] { "MI-GAN 512", L("Чёрная плашка", "Black box"), L("Размытие", "Blur"), "Delogo" }); _method.SelectedIndex = 2;
            if (ClassicProPainterPackage.IsSupported)
                _method.Items.Add("ProPainter");
            _variant.Items.AddRange(new object[] { "cpu", "vulkan", "cuda" }); _variant.SelectedItem = ocr.CrispVariant; if (_variant.SelectedIndex < 0) _variant.SelectedIndex = 0;
            _view.Items.AddRange(new object[] { L("Оригинал", "Original"), L("Маска", "Mask"), L("Результат", "Result") }); _view.SelectedIndex = 1;
            _growth.Value = Math.Min(100, BurnedInMaskBuilder.DefaultGrow(info.Height)); _seconds.Maximum = (decimal)Math.Max(_timeline.OffsetSeconds, _playerEndSeconds - .001); _seconds.Minimum = (decimal)_timeline.OffsetSeconds;
            _outline.Text = L("Учитывать контур", "Require outline"); _temporal.Text = L("Временная связность AI", "AI temporal consistency");
            _expandDarkEdges.Text = L("Захватывать тёмные края букв", "Expand into dark edges");
            _brightness.Value = ocr.BrightnessMinimum;
            AddSetting(L("Метод", "Method"), _method); AddSetting(L("Сборка", "Build"), _variant); AddSetting(L("Просмотр", "View"), _view);
            _settings.Controls.Add(_download);
            _settings.Controls.Add(_expandDarkEdges);
            AddSetting(L("Яркость ≥", "Brightness ≥"), _brightness); AddSetting(L("Рост маски", "Mask growth"), _growth); AddSetting(L("Ширина +", "Extra width"), _extra); AddSetting(L("Размытие", "Blur"), _blur); AddSetting(L("Качество CRF", "Quality CRF"), _crf);
            _settings.Controls.Add(_outline); _settings.Controls.Add(_temporal);
            var edit = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
            _add.Text = L("Добавить область", "Add rectangle"); _delete.Text = L("Удалить", "Delete"); _duplicate.Text = L("Дублировать", "Duplicate");
            edit.Controls.AddRange(new Control[] { _add, _duplicate, _delete, new Label { Text = L("OCR: область поиска; Rectangle: вся область. Начало включено, конец исключён.", "OCR detects text; Rectangle fills the whole area. Start inclusive, end exclusive."), AutoSize = true, Padding = new Padding(0, 6, 0, 0) } });
            layout.Controls.Add(edit, 0, 5);
            var type = new DataGridViewComboBoxColumn { Name = "Type", HeaderText = L("Тип", "Type"), Width = 100 }; type.Items.AddRange("OCR", "Rectangle"); _intervals.Columns.Add(type);
            foreach (var pair in new[] { ("Start", L("Начало, сек", "Start, sec")), ("End", L("Конец, сек", "End, sec")), ("X", "X"), ("Y", "Y"), ("Width", L("Ширина", "Width")), ("Height", L("Высота", "Height")) })
                _intervals.Columns.Add(new DataGridViewTextBoxColumn { Name = pair.Item1, HeaderText = pair.Item2, Width = pair.Item1 == "Start" || pair.Item1 == "End" ? 105 : 75 });
            _intervals.Columns.Add(new DataGridViewTextBoxColumn { Name = "Text", HeaderText = L("Текст / описание", "Text / description"), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            _intervals.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Include", HeaderText = L("Вкл.", "Use"), Width = 48, DisplayIndex = 0 });
            var region = ScanRegion();
            foreach (var cue in lines.Paragraphs) AddRow("OCR", cue.StartTime.TotalSeconds, cue.EndTime.TotalSeconds, region, HtmlUtil.RemoveHtmlTags(cue.Text, true));
            layout.Controls.Add(_intervals, 0, 6);
            var status = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 }; status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 75)); status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25)); status.Controls.Add(_status); status.Controls.Add(_progress); layout.Controls.Add(status, 0, 8);
            _preview.Text = L("Проверить кадр", "Preview frame"); _export.Text = L("Создать видео…", "Export video…"); _boxes.Text = L("Сохранить плашки ASS…", "Save boxes ASS…"); _download.Text = L("Скачать MI-GAN (18 МБ) и движок", "Download MI-GAN (18 MB) and runtime"); _openResult.Text = L("Показать результат", "Show result"); _cancel.Text = L("Закрыть", "Close");
            _openResult.Text = L("Открыть результат", "Open result"); _showResult.Text = L("Показать в папке", "Show in folder");
            _commands.Controls.AddRange(new Control[] { _preview, _export, _boxes, _openResult, _showResult, _cancel }); layout.Controls.Add(_commands, 0, 9); Controls.Add(layout);
            _preview.Click += async (_, __) => await RefreshPreviewAsync();
            _export.Click += async (_, __) => await ExportAsync(false);
            _boxes.Click += async (_, __) => await ExportAsync(true);
            _download.Click += async (_, __) =>
            {
                if (UsesProPainter && !ClassicProPainterPackage.IsInstalled &&
                    MessageBox.Show(this, L("Скачать ProPainter? Веса модели предназначены для некоммерческого использования.", "Download ProPainter? The model weights are for non-commercial use."),
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;

                await RunAsync(async token =>
                {
                    var progress = new Progress<SpeechProgress>(p => _status.Text = p.Message);
                    if (UsesProPainter)
                    {
                        await ClassicProPainterPackage.InstallAsync(token, progress);
                        _status.Text = L("ProPainter готов", "ProPainter ready");
                    }
                    else
                    {
                        await BurnedInRuntime.DownloadAsync(_variant.Text, token, progress);
                        _status.Text = L("MI-GAN готов", "MI-GAN ready");
                    }
                });
            };
            _openResult.Click += (_, __) => OpenResult(false);
            _showResult.Click += (_, __) => OpenResult(true);
            _cancel.Click += (_, __) => { if (_operation != null) _operation.Cancel(); else Close(); };
            _add.Click += (_, __) => AddRow("Rectangle", (double)_seconds.Value, Math.Min(_playerEndSeconds, (double)_seconds.Value + 2), ScanRegion(), "");
            _delete.Click += (_, __) => { foreach (var row in _intervals.SelectedRows.Cast<DataGridViewRow>().ToArray()) _intervals.Rows.Remove(row); _picture.Invalidate(); };
            _duplicate.Click += (_, __) => { foreach (var row in _intervals.SelectedRows.Cast<DataGridViewRow>().ToArray()) _intervals.Rows.Add(row.Cells.Cast<DataGridViewCell>().Select(c => c.Value).ToArray()); };
            _intervals.DataError += (_, e) => { e.ThrowException = false; _status.Text = L("Некорректное значение ячейки", "Invalid cell value"); };
            _picture.MouseDown += (_, e) => { if (_operation == null && e.Button == MouseButtons.Left) _dragStart = _dragCurrent = ImagePoint(e.Location); };
            _picture.MouseMove += (_, e) => { if (_dragStart.HasValue) { _dragCurrent = ImagePoint(e.Location); _picture.Invalidate(); } };
            _picture.MouseUp += (_, e) =>
            {
                if (!_dragStart.HasValue) return;
                var end = ImagePoint(e.Location);
                var box = Rectangle.FromLTRB(Math.Min(_dragStart.Value.X, end.X), Math.Min(_dragStart.Value.Y, end.Y), Math.Max(_dragStart.Value.X, end.X), Math.Max(_dragStart.Value.Y, end.Y));
                if (box.Width > 1 && box.Height > 1)
                {
                    if (_intervals.CurrentRow != null && ModifierKeys != Keys.Control)
                    {
                        _syncReview = true;
                        var row = _intervals.CurrentRow;
                        row.Cells["X"].Value = box.X; row.Cells["Y"].Value = box.Y; row.Cells["Width"].Value = box.Width; row.Cells["Height"].Value = box.Height;
                        _syncReview = false; SchedulePreview();
                    }
                    else AddRow("Rectangle", (double)_seconds.Value, Math.Min(_playerEndSeconds, (double)_seconds.Value + 2), box, "");
                }
                _dragStart = _dragCurrent = null; _picture.Invalidate();
            };
            _picture.Paint += PaintRegions;
            InitializeReviewWorkflow(layout);
            UiUtil.FixFonts(this);
        }

        private void AddSetting(string text, Control control) { var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 2) }; row.Controls.Add(new Label { Text = text, Width = 110, Padding = new Padding(0, 6, 0, 0) }); row.Controls.Add(control); _settings.Controls.Add(row); }
        private Rectangle ScanRegion() => new Rectangle((int)(_ocr.CropXPercent * _info.Width / 100), (int)(_ocr.CropYPercent * _info.Height / 100), Math.Max(2, (int)(_ocr.CropWidthPercent * _info.Width / 100)), Math.Max(2, (int)(_ocr.CropHeightPercent * _info.Height / 100)));
        private void AddRow(string type, double start, double end, Rectangle box, string text) { var row = _intervals.Rows.Add(type, start.ToString("0.###", CultureInfo.CurrentCulture), end.ToString("0.###", CultureInfo.CurrentCulture), box.X, box.Y, box.Width, box.Height, text, true); _intervals.ClearSelection(); _intervals.Rows[row].Selected = true; _intervals.CurrentCell = _intervals.Rows[row].Cells[1]; }
        private RectangleF ImageBounds()
        { var scale = Math.Min((float)_picture.ClientSize.Width / _info.Width, (float)_picture.ClientSize.Height / _info.Height); return new RectangleF((_picture.ClientSize.Width - _info.Width * scale) / 2, (_picture.ClientSize.Height - _info.Height * scale) / 2, _info.Width * scale, _info.Height * scale); }
        private Point ImagePoint(Point point) { var bounds = ImageBounds(); return new Point(BurnedInRuntime.Clamp((int)((point.X - bounds.X) / bounds.Width * _info.Width), 0, _info.Width), BurnedInRuntime.Clamp((int)((point.Y - bounds.Y) / bounds.Height * _info.Height), 0, _info.Height)); }
        private void PaintRegions(object sender, PaintEventArgs args)
        {
            var bounds = ImageBounds(); var scale = bounds.Width / _info.Width;
            using var pen = new Pen(Color.LimeGreen, 1.5f);
            foreach (DataGridViewRow row in _intervals.SelectedRows)
                if (int.TryParse(Convert.ToString(row.Cells[3].Value), out var x) && int.TryParse(Convert.ToString(row.Cells[4].Value), out var y) && int.TryParse(Convert.ToString(row.Cells[5].Value), out var w) && int.TryParse(Convert.ToString(row.Cells[6].Value), out var h)) args.Graphics.DrawRectangle(pen, bounds.X + x * scale, bounds.Y + y * scale, Math.Max(0, w * scale), Math.Max(0, h * scale));
            if (_dragStart.HasValue && _dragCurrent.HasValue) args.Graphics.DrawRectangle(pen, bounds.X + Math.Min(_dragStart.Value.X, _dragCurrent.Value.X) * scale, bounds.Y + Math.Min(_dragStart.Value.Y, _dragCurrent.Value.Y) * scale, Math.Abs(_dragCurrent.Value.X - _dragStart.Value.X) * scale, Math.Abs(_dragCurrent.Value.Y - _dragStart.Value.Y) * scale);
        }

        private BurnedInRemovalOptions Options()
        {
            _intervals.EndEdit();
            var lines = new List<(TimeSpan Start, TimeSpan End)>(); var rectangles = new List<BurnedInRectangle>();
            var scan = ScanRegion(); Rectangle? editedScan = null;
            foreach (DataGridViewRow row in _intervals.Rows)
            {
                if (!Convert.ToBoolean(row.Cells["Include"].Value)) continue;
                if (!double.TryParse(Convert.ToString(row.Cells[1].Value), NumberStyles.Float, CultureInfo.CurrentCulture, out var start) || !double.TryParse(Convert.ToString(row.Cells[2].Value), NumberStyles.Float, CultureInfo.CurrentCulture, out var end) || double.IsNaN(start) || double.IsNaN(end) || start < 0 || end <= start || end > _playerEndSeconds + .001)
                    throw new ArgumentException(L("Проверь начало и конец в строке ", "Check start and end in row ") + (row.Index + 1));
                var coordinates = new int[4];
                for (var i = 0; i < coordinates.Length; i++) if (!int.TryParse(Convert.ToString(row.Cells[i + 3].Value), out coordinates[i])) throw new ArgumentException(L("Некорректная область в строке ", "Invalid region in row ") + (row.Index + 1));
                var box = Rectangle.Intersect(new Rectangle(coordinates[0], coordinates[1], coordinates[2], coordinates[3]), new Rectangle(0, 0, _info.Width, _info.Height));
                if (box.Width < 1 || box.Height < 1) throw new ArgumentException(L("Пустая область в строке ", "Empty region in row ") + (row.Index + 1));
                if (Convert.ToString(row.Cells[0].Value) == "OCR") { lines.Add((TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end))); editedScan = editedScan.HasValue ? Rectangle.Union(editedScan.Value, box) : box; }
                else rectangles.Add(new BurnedInRectangle(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), box.X, box.Y, box.Width, box.Height));
            }
            if (editedScan.HasValue) scan = editedScan.Value;
            return new BurnedInRemovalOptions
            {
                Method = SelectedMethod,
                VideoFileName = _video,
                Timeline = _timeline,
                VideoWidth = _info.Width,
                VideoHeight = _info.Height,
                DurationSeconds = _playerEndSeconds - _timeline.OffsetSeconds,
                FrameRate = _info.FramesPerSecond > 0 ? _info.FramesPerSecond : 25,
                RegionX = scan.X, RegionY = scan.Y, RegionWidth = scan.Width, RegionHeight = scan.Height,
                Lines = lines,
                Rectangles = rectangles,
                OcrFramesPerSecond = _ocr.FramesPerSecond,
                BrightnessMinimum = (int)_brightness.Value,
                RequireOutline = _outline.Checked,
                ExpandDarkEdges = SelectedMethod != BurnedInMethod.Inpaint || _expandDarkEdges.Checked,
                Grow = (int)_growth.Value,
                ExtraWidth = (int)_extra.Value,
                BlurStrength = (int)_blur.Value,
                Temporal = _temporal.Checked,
                Crf = (int)_crf.Value,
                ModelFileName = BurnedInRuntime.ModelPath,
                CrispEmbedExecutable = ClassicCrispVideoOcr.Executable(_variant.Text, "crispembed"),
                ProPainterExecutable = UsesProPainter ? ClassicProPainterPackage.Executable : string.Empty
            };
        }

        private async Task PreviewAsync(CancellationToken token)
        {
            var options = Options(); var seconds = Math.Max(options.Timeline.OffsetSeconds, (double)_seconds.Value); var mode = _view.SelectedIndex;
            var maskedPixels = 0;
            var image = await Task.Run(async () =>
            {
                var rgb = BurnedInPreviewRenderer.DecodeFrame(options, seconds, token);
                if (rgb == null) throw new InvalidDataException("FFmpeg returned no preview frame.");
                if (mode == 0 || options.Lines.Count + options.Rectangles.Count == 0) return BurnedInPreviewRenderer.Compose(rgb, null, options, false);
                var offset = Math.Max(options.Timeline.OffsetSeconds, seconds - .7); var windowEnd = Math.Min(_playerEndSeconds, seconds + .7);
                var nearby = options.Lines.Where(l => l.End.TotalSeconds > offset && l.Start.TotalSeconds < windowEnd).Select(l => (TimeSpan.FromSeconds(Math.Max(0, l.Start.TotalSeconds - offset)), TimeSpan.FromSeconds(Math.Min(windowEnd, l.End.TotalSeconds) - offset))).ToArray();
                var builder = BurnedInSubtitleRemover.MakeMaskBuilder(options, nearby.Select(l => ((long)Math.Floor(l.Item1.TotalSeconds * options.FrameRate), (long)Math.Ceiling(l.Item2.TotalSeconds * options.FrameRate))));
                var remover = new BurnedInSubtitleRemover();
                if (nearby.Length > 0 && !await remover.BuildMasksAsync(options, builder, offset, null, token, windowEnd - offset).ConfigureAwait(false)) throw new InvalidDataException(remover.Log);
                var mask = new byte[options.VideoWidth * options.VideoHeight]; var localFrame = (long)Math.Round((seconds - offset) * options.FrameRate); var frame = (long)Math.Floor(options.Timeline.ToFfmpeg(seconds) * options.FrameRate);
                builder.GetFrameMask(localFrame, rgb, mask); BurnedInSubtitleRemover.FillBoxes(BurnedInSubtitleRemover.GetRectangleBoxes(options), frame, options.VideoWidth, mask);
                maskedPixels = mask.Count(pixel => pixel != 0);
                if (mode == 1) return BurnedInPreviewRenderer.Compose(rgb, mask, options, true);
                if (maskedPixels == 0) return BurnedInPreviewRenderer.Compose(rgb, null, options, false);
                if (options.Method == BurnedInMethod.Inpaint)
                {
                    if (!BurnedInRuntime.HasVerifiedModel(options.ModelFileName)) throw new InvalidDataException(L("Сначала скачай MI-GAN кнопкой внизу.", "Download MI-GAN using the button below first."));
                    rgb = await BurnedInPreviewRenderer.InpaintAsync(options, rgb, mask, token).ConfigureAwait(false);
                    if (rgb == null) throw new InvalidDataException("MI-GAN returned no preview.");
                }
                else
                {
                    var boxes = builder.GetLineBoxes().Where(b => localFrame >= b.StartFrame && localFrame <= b.EndFrame).Concat(BurnedInSubtitleRemover.GetRectangleBoxes(options).Where(b => frame >= b.StartFrame && frame <= b.EndFrame));
                    foreach (var box in boxes)
                    { if (options.Method == BurnedInMethod.BlackBox) BurnedInPreviewRenderer.FillBlack(rgb, options.VideoWidth, box.X, box.Y, box.Width, box.Height); else if (options.Method == BurnedInMethod.Blur) BurnedInPreviewRenderer.BlurRect(rgb, options.VideoWidth, box.X, box.Y, box.Width, box.Height, options.BlurStrength); else BurnedInPreviewRenderer.DelogoRect(rgb, options.VideoWidth, box.X, box.Y, box.Width, box.Height); }
                }
                return BurnedInPreviewRenderer.Compose(rgb, null, options, false);
            }, token);
            if (token.IsCancellationRequested || _closeWhenStopped) { image.Dispose(); token.ThrowIfCancellationRequested(); return; }
            var previous = _picture.Image; _picture.Image = image; previous?.Dispose();
            _previewStatus.Text = L("Кадр: ", "Frame: ") + TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss\.fff") + " · " + (mode == 0 ? L("Оригинал", "Original") : maskedPixels == 0 ? L("В этом кадре текст не найден — уточни область, время или яркость", "No text found in this frame — adjust region, time or brightness") : L("Пикселей маски: ", "Masked pixels: ") + maskedPixels);
        }

        private string _confirmedVideoOutput;

        private SaveFileDialog CreateVideoOutputDialog()
        {
            var output = _output.Text.Trim();
            return new SaveFileDialog
            {
                Filter = "Matroska video|*.mkv",
                DefaultExt = "mkv",
                AddExtension = true,
                InitialDirectory = Path.GetDirectoryName(_video),
                FileName = string.IsNullOrEmpty(output) ? Path.GetFileNameWithoutExtension(_video) + "_clean.mkv" : output,
            };
        }

        private async Task ExportAsync(bool assOnly)
        {
            if (!assOnly && UsesProPainter && !ClassicProPainterPackage.IsInstalled)
            {
                _status.Text = L("Сначала нажми «Скачать ProPainter».", "Download ProPainter before exporting.");
                _download.Focus();
                return;
            }
            var output = assOnly ? null : _confirmedVideoOutput;
            if (!assOnly) _confirmedVideoOutput = null;
            if (output == null)
            {
                using var dialog = assOnly
                    ? new SaveFileDialog { Filter = "Advanced Sub Station Alpha|*.ass", DefaultExt = "ass", AddExtension = true, InitialDirectory = Path.GetDirectoryName(_video), FileName = Path.GetFileNameWithoutExtension(_video) + "_boxes.ass" }
                    : CreateVideoOutputDialog();
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                output = dialog.FileName;
            }
            if (string.Equals(Path.GetFullPath(_video), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
            {
                _status.Text = L("Выходной файл должен отличаться от исходного.", "Output file must differ from the source.");
                return;
            }
            if (!assOnly)
            {
                if (!Path.GetExtension(output).Equals(".mkv", StringComparison.OrdinalIgnoreCase))
                {
                    _status.Text = L("Выбери выходной файл MKV: он сохраняет дорожки и вложения оригинала", "Choose an MKV output to preserve source streams and attachments");
                    return;
                }
                _output.Text = output;
            }
            await RunAsync(async token =>
            {
                var options = Options(); options.OutputFileName = output;
                var remover = new BurnedInSubtitleRemover();
                var progress = new Progress<BurnedInSubtitleRemover.ProgressInfo>(p => { _progress.Value = (int)Math.Max(0, Math.Min(100, p.Percent)); _status.Text = L("Проход ", "Pass ") + p.Pass + " · " + p.Percent.ToString("0.0") + "% · " + p.FramesPerSecond.ToString("0.0") + " fps"; });
                if (assOnly)
                {
                    var ass = await Task.Run(() => remover.MakeBoxesAssaAsync(options, progress, token), token);
                    token.ThrowIfCancellationRequested();
                    if (ass == null) throw new InvalidDataException(L("Нет областей для удаления.", "No removal regions found."));
                    var temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try { File.WriteAllText(temporary, ass, new UTF8Encoding(false)); if (File.Exists(output)) File.Replace(temporary, output, null, true); else File.Move(temporary, output); }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                }
                else if (!await Task.Run(() => remover.RunAsync(options, progress, token), token)) throw new InvalidDataException(remover.Log);
                _result = output; _openResult.Enabled = _showResult.Enabled = true; _status.Text = L("Готово: ", "Completed: ") + _result; _progress.Value = 100;
            });
        }

        private async Task RunAsync(Func<CancellationToken, Task> action)
        {
            if (_operation != null) return;
            using var taskbarWork = new ClassicTaskbarWork(this);
            using var preventSleep = ClassicPowerRequest.Acquire("Removing burned-in subtitles");
            _previewTimer.Stop(); _previewOperation?.Cancel();
            _operation = new CancellationTokenSource(); var token = _operation.Token;
            _wave.Parent.Enabled = _seconds.Parent.Enabled = _output.Parent.Enabled = false;
            _settings.Enabled = _intervals.Enabled = _add.Enabled = _delete.Enabled = _duplicate.Enabled = false;
            foreach (Control button in _commands.Controls) if (button != _cancel) button.Enabled = false;
            _cancel.Text = L("Отменить", "Cancel");
            try { await action(token); }
            catch (OperationCanceledException) { _status.Text = L("Отменено", "Cancelled"); }
            catch (Exception exception) { _status.Text = exception.Message; SeLogger.WhisperInfo("Burned-in removal: " + exception); MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally
            {
                _operation.Dispose(); _operation = null;
                _wave.Parent.Enabled = _seconds.Parent.Enabled = _output.Parent.Enabled = true;
                _settings.Enabled = _intervals.Enabled = _add.Enabled = _delete.Enabled = _duplicate.Enabled = true;
                foreach (Control button in _commands.Controls) button.Enabled = (button != _openResult && button != _showResult) || _result != null;
                _cancel.Text = L("Закрыть", "Close");
                CloseAfterOperations();
            }
        }
        protected override void Dispose(bool disposing) { if (disposing) { _reviewReady = false; _previewTimer.Dispose(); _waveMenu?.Dispose(); _operation?.Cancel(); _previewOperation?.Cancel(); _waveOperation?.Cancel(); _picture.Image?.Dispose(); } base.Dispose(disposing); }
    }
}
