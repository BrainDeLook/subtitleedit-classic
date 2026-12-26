using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public partial class DurationsBridgeGaps : PositionAndSizeForm
    {
        private readonly Subtitle _subtitle;
        private Dictionary<string, string> _dic;
        private readonly Timer _refreshTimer = new Timer();
        public Subtitle FixedSubtitle { get; private set; }
        public int FixedCount { get; private set; }
        private readonly bool _frames = Configuration.Settings.General.UseTimeFormatHHMMSSFF;
        private readonly NikseUpDown _share = new NikseUpDown { Name = "previousShare", Minimum = 0, Maximum = 100, Width = 60 };
        private readonly RadioButton _custom = new RadioButton { Name = "customDistribution", AutoSize = true };
        public int PercentForPrevious => radioButtonProlongEndTime.Checked ? 100 : radioButtonDivideEven.Checked ? 50 : (int)_share.Value;
        public int MinMsBetweenLines
        {
            get => _frames ? SubtitleFormat.FramesToMilliseconds((double)numericUpDownMinMsBetweenLines.Value) : (int)numericUpDownMinMsBetweenLines.Value;
            set => UiUtil.SetNumericUpDownValue(numericUpDownMinMsBetweenLines, _frames ? SubtitleFormat.MillisecondsToFrames(value) : value);
        }

        public int MaxGapMs => _frames ? SubtitleFormat.FramesToMilliseconds((double)numericUpDownMaxMs.Value) : (int)numericUpDownMaxMs.Value;

        private static readonly Color ListViewGreen = Configuration.Settings.General.UseDarkTheme ? Color.Green : Color.LightGreen;

        public bool PreviousSubtitleTakesAllTime => radioButtonProlongEndTime.Checked;

        public DurationsBridgeGaps(Subtitle subtitle)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            UiUtil.FixLargeFonts(this, buttonOK);

            SubtitleListview1.HideColumn(SubtitleListView.SubtitleColumn.CharactersPerSeconds);
            SubtitleListview1.HideColumn(SubtitleListView.SubtitleColumn.WordsPerMinute);
            SubtitleListview1.SetCustomResize(SubtitleListView1_Resize);

            Text = LanguageSettings.Current.DurationsBridgeGaps.Title;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            SubtitleListview1.InitializeLanguage(LanguageSettings.Current.General, Configuration.Settings);
            UiUtil.InitializeSubtitleFont(SubtitleListview1);
            SubtitleListview1.ShowExtraColumn(Configuration.Settings.General.UseTimeFormatHHMMSSFF ? LanguageSettings.Current.DurationsBridgeGaps.GapToNextFrames : LanguageSettings.Current.DurationsBridgeGaps.GapToNext);
            SubtitleListview1.AutoSizeAllColumns(this);

            labelBridgePart1.Text = LanguageSettings.Current.DurationsBridgeGaps.BridgeGapsSmallerThanXPart1;
            labelMilliseconds.Text = LanguageSettings.Current.DurationsBridgeGaps.BridgeGapsSmallerThanXPart2;
            labelMinMsBetweenLines.Text = LanguageSettings.Current.DurationsBridgeGaps.MinMillisecondsBetweenLines;
            radioButtonProlongEndTime.Text = LanguageSettings.Current.DurationsBridgeGaps.ProlongEndTime;
            radioButtonDivideEven.Text = LanguageSettings.Current.DurationsBridgeGaps.DivideEven;
            groupBoxLinesFound.Text = string.Empty;

            var tools = Configuration.Settings.Tools;

            UiUtil.SetNumericUpDownValue(numericUpDownMaxMs, Configuration.Settings.Tools.BridgeGapMilliseconds);
            UiUtil.SetNumericUpDownValue(numericUpDownMinMsBetweenLines, Configuration.Settings.Tools.BridgeGapMillisecondsMinGap);

            if (Configuration.Settings.General.UseTimeFormatHHMMSSFF)
            {
                labelBridgePart1.Text = LanguageSettings.Current.DurationsBridgeGaps.BridgeGapsSmallerThanXPart1Frames;
                labelMilliseconds.Text = LanguageSettings.Current.DurationsBridgeGaps.BridgeGapsSmallerThanXPart2Frames;

                labelMinMsBetweenLines.Text = LanguageSettings.Current.DurationsBridgeGaps.MinFramesBetweenLines;

                UiUtil.SetNumericUpDownValue(numericUpDownMaxMs, tools.BridgeLimitFrames ?? SubtitleFormat.MillisecondsToFrames(tools.BridgeGapMilliseconds));

                numericUpDownMaxMs.Increment = 1;
                UiUtil.SetNumericUpDownValue(numericUpDownMinMsBetweenLines, tools.BridgeMinimumFrames ?? SubtitleFormat.MillisecondsToFrames(tools.BridgeGapMillisecondsMinGap));

                numericUpDownMinMsBetweenLines.Increment = 1;
            }

            numericUpDownMinMsBetweenLines.Left = labelMinMsBetweenLines.Left + labelMinMsBetweenLines.Width + 4;
            numericUpDownMaxMs.Left = labelBridgePart1.Left + labelBridgePart1.Width + 4;
            labelMilliseconds.Left = numericUpDownMaxMs.Left + numericUpDownMaxMs.Width + 4;

            var rowHeight = Math.Max(30, radioButtonDivideEven.Height + 10);
            var rowTop = groupBoxLinesFound.Top;
            groupBoxLinesFound.Top += rowHeight;
            groupBoxLinesFound.Height -= rowHeight;
            _custom.Text = ClassicLocalization.Text("Доля предыдущей реплики, %", "Previous subtitle share, %");
            _custom.Location = new Point(labelBridgePart1.Left, rowTop + 3);
            Controls.Add(_custom);
            _share.SetBounds(_custom.Right + 8, rowTop, 60, numericUpDownMaxMs.Height);
            Controls.Add(_share);
            _share.Value = tools.BridgePercentForPrevious;
            if (tools.BridgePercentForPrevious == 50)
            {
                radioButtonDivideEven.Checked = true;
            }
            else if (tools.BridgePercentForPrevious != 100)
            {
                _custom.Checked = true;
            }
            _share.Enabled = _custom.Checked;
            _custom.CheckedChanged += (sender, args) =>
            {
                _share.Enabled = _custom.Checked;
                GeneratePreview();
            };
            _share.ValueChanged += (sender, args) => GeneratePreview();

            if (!_frames)
            {
                AddCalculator(numericUpDownMaxMs, labelMilliseconds.Right, true);
                AddCalculator(numericUpDownMinMsBetweenLines, numericUpDownMinMsBetweenLines.Right, false);
            }

            _subtitle = subtitle;
            if (subtitle != null)
            {
                _refreshTimer.Interval = 400;
                _refreshTimer.Tick += RefreshTimerTick;
                GeneratePreview();
            }
        }

        private void AddCalculator(NikseUpDown target, int left, bool limit)
        {
            var button = new Button
            {
                Name = limit ? "calculateLimit" : "calculateMinimum",
                Text = "…",
                AccessibleName = limit ? labelBridgePart1.Text : labelMinMsBetweenLines.Text,
                Bounds = new Rectangle(left + 6, target.Top, 32, target.Height),
            };
            button.Click += (sender, args) =>
            {
                using var calculator = new Options.SettingsGapChoose();
                calculator.SetGap((int)target.Value, limit);
                if (calculator.ShowDialog(this) == DialogResult.OK)
                {
                    UiUtil.SetNumericUpDownValue(target, calculator.MinGapMs);
                }
            };
            Controls.Add(button);
        }

        private void RefreshTimerTick(object sender, EventArgs e)
        {
            _refreshTimer.Stop();
            GeneratePreviewReal();
        }

        public sealed override string Text
        {
            get => base.Text;
            set => base.Text = value;
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            var tools = Configuration.Settings.Tools;
            tools.BridgeGapMilliseconds = MaxGapMs;
            tools.BridgeGapMillisecondsMinGap = MinMsBetweenLines;
            tools.BridgePercentForPrevious = PercentForPrevious;
            if (_frames)
            {
                tools.BridgeLimitFrames = (int)numericUpDownMaxMs.Value;
                tools.BridgeMinimumFrames = (int)numericUpDownMinMsBetweenLines.Value;
            }

            _refreshTimer.Stop();
            if (_subtitle != null)
            {
                GeneratePreviewReal();
            }
            DialogResult = DialogResult.OK;
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void GeneratePreview()
        {
            if (_subtitle == null) return;
            if (_refreshTimer.Enabled)
            {
                _refreshTimer.Stop();
            }
            _refreshTimer.Start();
        }

        private void GeneratePreviewReal()
        {
            groupBoxLinesFound.Text = string.Empty;
            if (_subtitle == null)
            {
                return;
            }

            Cursor = Cursors.WaitCursor;
            SubtitleListview1.Items.Clear();
            SubtitleListview1.BeginUpdate();
            FixedSubtitle = new Subtitle(_subtitle);
            _dic = new Dictionary<string, string>();
            var fixedIndexes = new List<int>(FixedSubtitle.Paragraphs.Count);
            FixedCount = Core.Forms.DurationsBridgeGaps.BridgeGaps(FixedSubtitle, MinMsBetweenLines, PercentForPrevious, MaxGapMs, fixedIndexes, _dic, _frames);
            SubtitleListview1.Fill(FixedSubtitle);
            for (int i = 0; i < FixedSubtitle.Paragraphs.Count; i++)
            {
                var cur = FixedSubtitle.Paragraphs[i];
                if (_dic.ContainsKey(cur.Id))
                {
                    SubtitleListview1.SetExtraText(i, _dic[cur.Id], SubtitleListview1.ForeColor);
                }
                else
                {
                    var info = string.Empty;
                    var next = FixedSubtitle.GetParagraphOrDefault(i + 1);
                    if (next != null)
                    {
                        var gap = next.StartTime.TotalMilliseconds - cur.EndTime.TotalMilliseconds;
                        info = $"{ gap / TimeCode.BaseUnit:0.000}";
                        if (Configuration.Settings.General.UseTimeFormatHHMMSSFF)
                        {
                            info = $"{ SubtitleFormat.MillisecondsToFrames(gap)}";
                        }
                    }
                    SubtitleListview1.SetExtraText(i, info, SubtitleListview1.ForeColor);
                }

                SubtitleListview1.SetBackgroundColor(i, SubtitleListview1.BackColor);
            }

            foreach (var index in fixedIndexes)
            {
                SubtitleListview1.SetBackgroundColor(index, ListViewGreen);
            }

            SubtitleListview1.EndUpdate();
            groupBoxLinesFound.Text = string.Format(LanguageSettings.Current.DurationsBridgeGaps.GapsBridgedX, FixedCount);

            Cursor = Cursors.Default;
        }

        private void numericUpDownMaxMs_ValueChanged(object sender, EventArgs e)
        {
            GeneratePreview();
        }

        private void numericUpDownMinMsBetweenLines_ValueChanged(object sender, EventArgs e)
        {
            GeneratePreview();
        }

        private void DurationsBridgeGaps_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void DurationsBridgeGaps_Shown(object sender, EventArgs e)
        {
            SubtitleListview1.Focus();
        }

        private void numericUpDownMaxMs_Validated(object sender, EventArgs e)
        {
            GeneratePreview();
        }

        private void numericUpDownMaxMs_KeyUp(object sender, KeyEventArgs e)
        {
            GeneratePreview();
        }

        private void numericUpDownMinMsBetweenLines_Validated(object sender, EventArgs e)
        {
            GeneratePreview();
        }

        private void numericUpDownMinMsBetweenLines_KeyUp(object sender, KeyEventArgs e)
        {
            GeneratePreview();
        }

        private void SubtitleListView1_Resize(object sender, EventArgs e)
        {
            const int lastColumnWidth = 165;
            var columnsCount = SubtitleListview1.Columns.Count - 1;
            var width = 0;
            for (int i = 0; i < columnsCount - 1; i++)
            {
                width += SubtitleListview1.Columns[i].Width;
            }
            SubtitleListview1.Columns[columnsCount - 1].Width = SubtitleListview1.Width - (width + lastColumnWidth);
            SubtitleListview1.Columns[columnsCount].Width = -2;
        }

        public void InitializeSettingsOnly()
        {
            groupBoxLinesFound.Enabled = false;
            Height = MinimumSize.Height;
            MaximizeBox = false;
            MinimizeBox = false;
        }
    }
}
