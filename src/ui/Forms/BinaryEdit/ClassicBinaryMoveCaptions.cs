using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms.BinaryEdit
{
    public sealed class ClassicBinaryMoveCaptions : Form
    {
        private readonly NumericUpDown _barHeight = new NumericUpDown { Name = "BarHeight", Width = 110 };
        private readonly NumericUpDown _offset = new NumericUpDown { Name = "EdgeOffset", Width = 110, Maximum = 9999, Value = 10 };
        private readonly ComboBox _ratio = new ComboBox { Name = "LetterboxRatio", DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        private readonly RadioButton _intoBars = new RadioButton { AutoSize = true, Checked = true, Name = "IntoBars" };
        private readonly RadioButton _intoPicture = new RadioButton { AutoSize = true };
        private readonly RadioButton _baseline = new RadioButton { AutoSize = true, Name = "AlignBaseline" };
        private readonly RadioButton _relative = new RadioButton { AutoSize = true, Name = "AlignRelative" };
        private readonly Label _info = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 8) };
        private readonly IReadOnlyList<BinaryCaptionPosition> _captions;
        private readonly int _screenHeight;
        private readonly Func<int[]> _findDescents;
        private int[] _descents;
        public int[] NewYs { get; private set; }

        public ClassicBinaryMoveCaptions(IReadOnlyList<BinaryCaptionPosition> captions, int screenWidth, int screenHeight, Func<int[]> findDescents)
        {
            UiUtil.PreInitialize(this);
            _captions = captions; _screenHeight = screenHeight; _findDescents = findDescents;
            Text = L("Переместить реплики", "Move captions");
            Size = new Size(690, 490); MinimumSize = new Size(620, 460); StartPosition = FormStartPosition.CenterParent;
            _barHeight.Maximum = Math.Max(0, (screenHeight - 1) / 2);
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var settings = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var ratios = new[] { 1.66, 1.85, 2.00, 2.20, 2.35, 2.39, 2.40 };
            _ratio.Items.AddRange(ratios.Select(r => r.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ":1").Cast<object>().Concat(new[] { L("Своя высота полос", "Custom bar height") }).ToArray());
            var row = 0;
            settings.Controls.Add(new Label { Text = L("Соотношение сторон", "Letterbox ratio"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); settings.Controls.Add(_ratio, 1, row++);
            settings.Controls.Add(new Label { Text = L("Высота полосы (px)", "Bar height (px)"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); settings.Controls.Add(_barHeight, 1, row++);
            _intoBars.Text = L("В чёрные полосы, за пределы изображения", "Into the letterbox bars (outside the picture)");
            _intoPicture.Text = L("Внутрь изображения, из чёрных полос", "Inside the picture (out of the bars)");
            var move = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
            move.Controls.AddRange(new Control[] { _intoBars, _intoPicture });
            settings.Controls.Add(new Label { Text = L("Куда переместить", "Move to"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); settings.Controls.Add(move, 1, row++);
            settings.Controls.Add(new Label { Text = L("Отступ от края (px)", "Offset from edge (px)"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); settings.Controls.Add(_offset, 1, row++);
            _baseline.Text = L("По базовой линии текста", "Text baseline"); _relative.Text = L("Сохранять взаимное расположение", "Keep relative positions");
            _relative.Checked = Configuration.Settings.Tools.BinEditMoveCaptionsKeepRelativePositions; _baseline.Checked = !_relative.Checked;
            var align = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
            align.Controls.AddRange(new Control[] { _baseline, _relative });
            settings.Controls.Add(new Label { Text = L("Выравнивание", "Align by"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); settings.Controls.Add(align, 1, row++);
            var help = new Label { AutoSize = true, MaximumSize = new Size(600, 0), Text = L("Базовая линия учитывает нижние элементы букв (у, р, g, j). Сохранение расположения сдвигает все верхние и все нижние реплики на одинаковое расстояние.", "Text baseline compensates for descenders (g, j, p, q, y). Keep relative positions moves all top captions and all bottom captions by a common offset."), Margin = new Padding(0, 12, 0, 5) };
            settings.Controls.Add(help, 0, row); settings.SetColumnSpan(help, 2);
            scroll.Controls.Add(settings); root.Controls.Add(scroll, 0, 0); root.Controls.Add(_info, 0, 1);
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, AutoSize = true, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = LanguageSettings.Current.General.Ok, AutoSize = true, Name = "ApplyMovement" };
            ok.Click += (s, e) => { UpdateInfo(); Configuration.Settings.Tools.BinEditMoveCaptionsKeepRelativePositions = _relative.Checked; DialogResult = DialogResult.OK; };
            buttons.Controls.AddRange(new Control[] { cancel, ok }); root.Controls.Add(buttons, 0, 2); Controls.Add(root); AcceptButton = ok; CancelButton = cancel;
            _ratio.SelectedIndexChanged += (s, e) =>
            {
                _barHeight.Enabled = _ratio.SelectedIndex == ratios.Length;
                if (!_barHeight.Enabled) _barHeight.Value = Math.Min(_barHeight.Maximum, (decimal)Math.Max(0, Math.Round((screenHeight - screenWidth / ratios[_ratio.SelectedIndex]) / 2.0)));
                UpdateInfo();
            };
            _barHeight.ValueChanged += (s, e) => UpdateInfo(); _offset.ValueChanged += (s, e) => UpdateInfo();
            _intoBars.CheckedChanged += (s, e) => UpdateInfo(); _intoPicture.CheckedChanged += (s, e) => UpdateInfo();
            _relative.CheckedChanged += (s, e) => UpdateInfo(); _baseline.CheckedChanged += (s, e) => UpdateInfo();
            _ratio.SelectedIndex = 5;
            UiUtil.FixFonts(this);
        }

        private void UpdateInfo()
        {
            if (_baseline.Checked && _descents == null) _descents = _findDescents();
            NewYs = BinaryCaptionMover.GetNewYs(_captions, _screenHeight, (int)_barHeight.Value, (int)_offset.Value,
                _intoPicture.Checked ? MoveCaptionsMode.IntoPicture : MoveCaptionsMode.IntoBars,
                _relative.Checked ? MoveCaptionsAlignment.KeepRelativePositions : MoveCaptionsAlignment.Baseline, _descents);
            _info.Text = string.Format(L("Высота полосы: {0} px. Будет перемещено реплик: {1} из {2}.", "Bar height: {0} px. {1} of {2} captions will move."), _barHeight.Value, _captions.Where((c, i) => c.Y != NewYs[i]).Count(), _captions.Count);
        }

        private static string L(string ru, string en) => ClassicLocalization.Text(ru, en);
    }
}
