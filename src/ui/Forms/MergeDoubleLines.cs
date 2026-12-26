using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public partial class MergeDoubleLines : PositionAndSizeForm
    {
        private Subtitle _subtitle;
        private readonly CheckBox _rollUp = new CheckBox { AutoSize = true, Name = "checkBoxRollUp" };
        private bool _loading = true;
        private readonly bool _frames = Configuration.Settings.General.UseTimeFormatHHMMSSFF;
        private readonly int _storedGap = Configuration.Settings.Tools.MergeLinesWithSameTextMaxMs;
        private int MaxGapMs => MsOrFrames.ToMaxGapMilliseconds((int)numericUpDownMaxMillisecondsBetweenLines.Value, _frames);
        private readonly Timer _previewTimer = new Timer();
        private List<FixListItem> _fixItems;

        public class FixListItem
        {
            public List<int> LineNumbers { get; set; }
            public bool Checked { get; set; }

            public FixListItem()
            {
                LineNumbers = new List<int>();
            }
        }

        public int NumberOfMerges { get; private set; }
        public Subtitle MergedSubtitle { get; private set; }

        public MergeDoubleLines()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            Controls.Add(_rollUp);
            _rollUp.Text = ClassicLocalization.Text("Бегущие строки (Roll-up)", "Include roll-up captions");
            _rollUp.Checked = Configuration.Settings.Tools.MergeLinesWithSameTextRollUp;
            _rollUp.CheckedChanged += checkBoxFixIncrementing_CheckedChanged;
            UiUtil.FixFonts(this);
            _fixItems = new List<FixListItem>();
            _previewTimer.Tick += previewTimer_Tick;
            _previewTimer.Interval = 250;
            Disposed += (_, __) => _previewTimer.Dispose();
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        public void Initialize(Subtitle subtitle)
        {
            if (subtitle.Paragraphs.Count > 0)
            {
                subtitle = new Subtitle(subtitle);
                subtitle.Renumber(1);
            }

            Text = LanguageSettings.Current.MergeDoubleLines.Title;
            labelMaxMillisecondsBetweenLines.Text = _frames ? ClassicLocalization.Text("Макс. интервал, кадров", "Max gap in frames") : LanguageSettings.Current.MergeDoubleLines.MaxMillisecondsBetweenLines;
            checkBoxIncludeIncrementing.Text = LanguageSettings.Current.MergeDoubleLines.IncludeIncrementing;
            numericUpDownMaxMillisecondsBetweenLines.Left = labelMaxMillisecondsBetweenLines.Left + labelMaxMillisecondsBetweenLines.Width + 3;
            checkBoxIncludeIncrementing.Left = numericUpDownMaxMillisecondsBetweenLines.Left + numericUpDownMaxMillisecondsBetweenLines.Width + 10;

            listViewFixes.Columns[0].Text = LanguageSettings.Current.General.Apply;
            listViewFixes.Columns[1].Text = LanguageSettings.Current.General.LineNumber;
            listViewFixes.Columns[2].Text = LanguageSettings.Current.MergedShortLines.MergedText;

            toolStripMenuItemInverseSelection.Text = LanguageSettings.Current.Main.Menu.Edit.InverseSelection;
            toolStripMenuItemSelectAll.Text = LanguageSettings.Current.Main.Menu.ContextMenu.SelectAll;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            SubtitleListview1.InitializeLanguage(LanguageSettings.Current.General, Configuration.Settings);
            UiUtil.InitializeSubtitleFont(SubtitleListview1);
            SubtitleListview1.AutoSizeAllColumns(this);
            NumberOfMerges = 0;
            _subtitle = subtitle;

            _rollUp.Location = new Point(checkBoxIncludeIncrementing.Right + 12, checkBoxIncludeIncrementing.Top);
            MinimumSize = new Size(Math.Max(MinimumSize.Width, _rollUp.Right + Width - ClientSize.Width + 12), MinimumSize.Height);
            var m = MsOrFrames.FromMilliseconds(_storedGap, _frames);
            if (m >= numericUpDownMaxMillisecondsBetweenLines.Minimum && m <= numericUpDownMaxMillisecondsBetweenLines.Maximum)
            {
                numericUpDownMaxMillisecondsBetweenLines.Value = m;
            }

            checkBoxIncludeIncrementing.Checked = Configuration.Settings.Tools.MergeLinesWithSameTextIncrement;
        }

        private ListViewItem MakeListViewItem(Paragraph p, List<int> lineNumbers, string newText)
        {
            var fixItem = new FixListItem { Checked = true };
            fixItem.LineNumbers.AddRange(lineNumbers);
            _fixItems.Add(fixItem);

            var item = new ListViewItem(string.Empty) { Tag = p, Checked = true };
            item.SubItems.Add(string.Join(",", lineNumbers));
            item.SubItems.Add(UiUtil.GetListViewTextFromString(newText));
            return item;
        }

        private void GeneratePreview()
        {
            _previewTimer.Stop();
            if (_subtitle == null)
            {
                return;
            }

            NumberOfMerges = 0;
            SubtitleListview1.Items.Clear();
            SubtitleListview1.BeginUpdate();
            MergedSubtitle = MergeLinesWithSameTextInSubtitle(_subtitle, out var count, true, checkBoxIncludeIncrementing.Checked, true, MaxGapMs);
            NumberOfMerges = count;

            SubtitleListview1.Fill(_subtitle);

            UpdateBackgroundColor();

            SubtitleListview1.EndUpdate();
            groupBoxLinesFound.Text = string.Format(LanguageSettings.Current.MergedShortLines.NumberOfMergesX, NumberOfMerges);
        }

        public Subtitle MergeLinesWithSameTextInSubtitle(Subtitle subtitle, out int numberOfMerges, bool clearFixes, bool fixIncrementing, bool lineAfterNext, int maxMsBetween)
        {
            var result = new Subtitle(subtitle);
            result.Paragraphs.Clear();
            if (clearFixes)
            {
                listViewFixes.ItemChecked -= listViewFixes_ItemChecked;
                listViewFixes.Items.Clear();
                _fixItems.Clear();
            }

            var blocked = new HashSet<int>(_fixItems.Where(item => !item.Checked).SelectMany(item => item.LineNumbers));
            var source = subtitle.Paragraphs;
            var maxLines = Math.Max(1, Configuration.Settings.General.MaxNumberOfLines);
            var items = new List<ListViewItem>();
            numberOfMerges = 0;
            for (var i = 0; i < source.Count; i++)
            {
                var current = new Paragraph(source[i]);
                if (blocked.Contains(current.Number))
                {
                    result.Paragraphs.Add(current);
                    continue;
                }

                if (_rollUp.Checked && MergeLinesSameTextUtils.TryGetRollUpChain(source, i, maxMsBetween, maxLines, out var end, out var chunks))
                {
                    if (clearFixes)
                    {
                        var numbers = source.GetRange(i, end - i + 1).Select(p => p.Number).ToList();
                        var preview = string.Join(" | ", chunks.Select(p => p.Text.Replace(Environment.NewLine, " / ")));
                        items.Add(MakeListViewItem(current, numbers, preview));
                    }
                    result.Paragraphs.AddRange(chunks);
                    numberOfMerges += Math.Max(1, end - i + 1 - chunks.Count);
                    i = end;
                    continue;
                }

                var first = i;
                while (i + 1 < source.Count)
                {
                    var next = source[i + 1];
                    var increment = string.Empty;
                    if (blocked.Contains(next.Number) ||
                        !(MergeLinesSameTextUtils.QualifiesForMerge(current, next, maxMsBetween) ||
                          fixIncrementing && MergeLinesSameTextUtils.QualifiesForMergeIncrement(current, next, maxMsBetween, out increment)))
                    {
                        break;
                    }
                    current.Text = string.IsNullOrEmpty(increment) ? next.Text : increment;
                    current.EndTime.TotalMilliseconds = next.EndTime.TotalMilliseconds;
                    i++;
                    numberOfMerges++;
                }
                if (clearFixes && i > first)
                {
                    items.Add(MakeListViewItem(current, source.GetRange(first, i - first + 1).Select(p => p.Number).ToList(), current.Text));
                }
                result.Paragraphs.Add(current);
            }

            if (clearFixes)
            {
                listViewFixes.Items.AddRange(items.ToArray());
                if (!_loading)
                {
                    listViewFixes.ItemChecked += listViewFixes_ItemChecked;
                }
            }
            result.Renumber();
            return result;
        }

        private void ButtonCancelClick(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void ButtonOkClick(object sender, EventArgs e)
        {
            if (_previewTimer.Enabled)
            {
                GeneratePreview();
            }
            Configuration.Settings.Tools.MergeLinesWithSameTextRollUp = _rollUp.Checked;
            DialogResult = DialogResult.OK;
        }

        private void listViewFixes_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listViewFixes.SelectedIndices.Count <= 0)
            {
                return;
            }

            var index = listViewFixes.SelectedIndices[0];
            foreach (var number in _fixItems[index].LineNumbers)
            {
                foreach (var p in _subtitle.Paragraphs)
                {
                    if (p.Number == number)
                    {
                        index = _subtitle.GetIndex(p);
                        SubtitleListview1.EnsureVisible(index);
                    }
                }
            }
        }

        private void listViewFixes_ItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            _fixItems[e.Item.Index].Checked = e.Item.Checked;
            NumberOfMerges = 0;
            SubtitleListview1.Items.Clear();
            SubtitleListview1.BeginUpdate();
            MergedSubtitle = MergeLinesWithSameTextInSubtitle(_subtitle, out var count, false, checkBoxIncludeIncrementing.Checked, true, MaxGapMs);
            NumberOfMerges = count;
            SubtitleListview1.Fill(_subtitle);
            UpdateBackgroundColor();
            SubtitleListview1.EndUpdate();
            groupBoxLinesFound.Text = string.Format(LanguageSettings.Current.MergedShortLines.NumberOfMergesX, NumberOfMerges);
        }

        private void UpdateBackgroundColor()
        {
            var colorIdx = 0;
            var colors = new List<Color>
            {
                Color.Green,
                Color.LimeGreen,
                Color.GreenYellow,
            };

            foreach (var fixItem in _fixItems.Where(p => p.Checked))
            {
                foreach (var number in fixItem.LineNumbers)
                {
                    SubtitleListview1.SetBackgroundColor(number - 1, colors[colorIdx]);
                }

                colorIdx++;
                if (colorIdx >= colors.Count)
                {
                    colorIdx = 0;
                }
            }
        }

        private void MergeDoubleLines_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void MergeDoubleLines_Shown(object sender, EventArgs e)
        {
            MergeDoubleLines_ResizeEnd(sender, e);

            GeneratePreview();
            listViewFixes.Focus();
            if (listViewFixes.Items.Count > 0)
            {
                listViewFixes.Items[0].Selected = true;
            }

            _loading = false;
            listViewFixes.ItemChecked += listViewFixes_ItemChecked;
        }

        private void checkBoxFixIncrementing_CheckedChanged(object sender, EventArgs e)
        {
            Cursor = Cursors.WaitCursor;
            GeneratePreview();
            Cursor = Cursors.Default;
        }

        private void numericUpDownMaxMillisecondsBetweenLines_ValueChanged(object sender, EventArgs e)
        {
            _previewTimer.Stop();
            _previewTimer.Start();
        }

        private void previewTimer_Tick(object sender, EventArgs e)
        {
            _previewTimer.Stop();
            Cursor = Cursors.WaitCursor;
            GeneratePreview();
            Cursor = Cursors.Default;
        }

        private void MergeDoubleLines_ResizeEnd(object sender, EventArgs e)
        {
            columnHeaderText.Width = -2;
        }

        private void toolStripMenuItemSelectAll_Click(object sender, EventArgs e)
        {
            foreach (ListViewItem item in listViewFixes.Items)
            {
                _fixItems[item.Index].Checked = true;
                item.Checked = true;
            }
        }

        private void toolStripMenuItemInverseSelection_Click(object sender, EventArgs e)
        {
            foreach (ListViewItem item in listViewFixes.Items)
            {
                _fixItems[item.Index].Checked = !item.Checked;
                item.Checked = !item.Checked;
            }
        }

        private void MergeDoubleLines_FormClosing(object sender, FormClosingEventArgs e)
        {
            _previewTimer.Stop();
            if (DialogResult != DialogResult.OK)
            {
                return;
            }
            Configuration.Settings.Tools.MergeLinesWithSameTextMaxMs = MsOrFrames.ToMillisecondsForSave((int)numericUpDownMaxMillisecondsBetweenLines.Value, _frames, _storedGap);
            Configuration.Settings.Tools.MergeLinesWithSameTextIncrement = checkBoxIncludeIncrementing.Checked;
        }
    }
}
