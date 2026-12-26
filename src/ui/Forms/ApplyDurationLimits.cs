using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ApplyDurationLimits : PositionAndSizeForm
    {
        private int _totalFixes;
        private int _totalErrors;
        private Subtitle _subtitle;
        private Subtitle _working;
        internal HashSet<int> SelectedRows { get; set; }
        private bool InvalidRange => checkBoxMinDuration.Checked && checkBoxMaxDuration.Checked &&
                                     numericUpDownDurationMin.Value >= numericUpDownDurationMax.Value;
        private string RangeWarning => ClassicLocalization.Text("Минимум должен быть меньше максимума.", "Minimum must be less than maximum.");
        private bool _onlyListFixes = true;
        private readonly bool _frames = Configuration.Settings.General.UseTimeFormatHHMMSSFF;
        private readonly int _minMs, _maxMs;
        private readonly HashSet<int> _excluded = new HashSet<int>();

        private int DisplayUnits(int ms) => _frames ? Math.Max(1, SubtitleFormat.MillisecondsToFrames(ms)) : ms;
        private int LimitMs(decimal value, int original) => !_frames ? (int)value :
            value == DisplayUnits(original) ? original : SubtitleFormat.FramesToMilliseconds((double)value);

        private void CaptureExclusions()
        {
            foreach (ListViewItem row in listViewFixes.Items)
            {
                var index = (int)row.Tag;
                if (row.Checked) _excluded.Remove(index);
                else _excluded.Add(index);
            }
        }
        private readonly Timer _refreshTimer = new Timer();
        private readonly Color _warningColor = Color.FromArgb(255, 253, 145);
        private Subtitle _unfixables = new Subtitle();
        private List<double> _shotChanges = new List<double>();

        public ApplyDurationLimits()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            Text = LanguageSettings.Current.ApplyDurationLimits.Title;
            checkBoxMinDuration.Text = LanguageSettings.Current.Settings.DurationMinimumMilliseconds;
            checkBoxMaxDuration.Text = LanguageSettings.Current.Settings.DurationMaximumMilliseconds;
            checkBoxCheckShotChanges.Text = LanguageSettings.Current.ApplyDurationLimits.CheckShotChanges;
            checkBoxMinDuration.Checked = Configuration.Settings.Tools.ApplyMinimumDurationLimit;
            checkBoxMaxDuration.Checked = Configuration.Settings.Tools.ApplyMaximumDurationLimit;
            checkBoxCheckShotChanges.Checked = Configuration.Settings.Tools.ApplyMinimumDurationLimitCheckShotChanges;
            labelNote.Text = LanguageSettings.Current.AdjustDisplayDuration.Note;
            var settings = Configuration.Settings.Tools;
            _minMs = settings.DurationLimitMinimumMs > 0 ? settings.DurationLimitMinimumMs : Configuration.Settings.General.SubtitleMinimumDisplayMilliseconds;
            _maxMs = settings.DurationLimitMaximumMs > 0 ? settings.DurationLimitMaximumMs : Configuration.Settings.General.SubtitleMaximumDisplayMilliseconds;
            numericUpDownDurationMax.Minimum = 1;
            numericUpDownDurationMin.Minimum = 1;
            numericUpDownDurationMin.Maximum = numericUpDownDurationMax.Maximum;
            if (_frames)
            {
                numericUpDownDurationMin.Increment = numericUpDownDurationMax.Increment = 1;
                checkBoxMinDuration.Text = ClassicLocalization.Text("Минимум (кадры)", "Minimum (frames)");
                checkBoxMaxDuration.Text = ClassicLocalization.Text("Максимум (кадры)", "Maximum (frames)");
            }
            numericUpDownDurationMin.Value = DisplayUnits(_minMs);
            numericUpDownDurationMax.Value = DisplayUnits(_maxMs);
            Disposed += (_, _) => _refreshTimer.Dispose();
            toolStripMenuItemInverseSelection.Text = LanguageSettings.Current.Main.Menu.Edit.InverseSelection;
            toolStripMenuItemSelectAll.Text = LanguageSettings.Current.Main.Menu.ContextMenu.SelectAll;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            subtitleListView1.InitializeLanguage(LanguageSettings.Current.General, Configuration.Settings);
            UiUtil.InitializeSubtitleFont(subtitleListView1);
            subtitleListView1.AutoSizeAllColumns(this);
            listViewFixes.Columns[0].Text = LanguageSettings.Current.General.Apply;
            listViewFixes.Columns[1].Text = LanguageSettings.Current.General.LineNumber;
            listViewFixes.Columns[2].Text = LanguageSettings.Current.General.Before;
            listViewFixes.Columns[3].Text = LanguageSettings.Current.General.After;
            numericUpDownDurationMin.Left = checkBoxMinDuration.Left + checkBoxMinDuration.Width + 6;
            numericUpDownDurationMax.Left = checkBoxMaxDuration.Left + checkBoxMaxDuration.Width + 6;
            if (Math.Abs(numericUpDownDurationMin.Left - numericUpDownDurationMax.Left) < 10)
            {
                numericUpDownDurationMin.Left = Math.Max(numericUpDownDurationMin.Left, numericUpDownDurationMax.Left);
                numericUpDownDurationMax.Left = Math.Max(numericUpDownDurationMin.Left, numericUpDownDurationMax.Left);
            }

            checkBoxCheckShotChanges.Left = numericUpDownDurationMin.Left + numericUpDownDurationMin.Width + 16;
            FixLargeFonts();
            _refreshTimer.Interval = 400;
            _refreshTimer.Tick += RefreshTimerTick;
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        private void RefreshTimerTick(object sender, EventArgs e)
        {
            _refreshTimer.Stop();
            GeneratePreviewReal();
        }

        private void FixLargeFonts()
        {
            if (labelNote.Right + 5 > Width)
            {
                Width = labelNote.Right + 5;
            }

            UiUtil.FixLargeFonts(this, buttonOK);
        }

        public void Initialize(Subtitle subtitle, List<double> shotChanges = null)
        {
            _subtitle = subtitle;
            _excluded.Clear();
            listViewFixes.Items.Clear();

            if (shotChanges != null)
            {
                _shotChanges = new List<double>(shotChanges);
                _shotChanges.Sort();
                checkBoxCheckShotChanges.Enabled = true;
            }
            else
            {
                checkBoxCheckShotChanges.Enabled = false;
            }

            GeneratePreview();
        }

        private void GeneratePreview()
        {
            if (_refreshTimer.Enabled)
            {
                _refreshTimer.Stop();
            }
            _refreshTimer.Start();
        }

        private void GeneratePreviewReal()
        {
            CaptureExclusions();
            _totalFixes = 0;
            _totalErrors = 0;
            _onlyListFixes = true;

            _working = new Subtitle(_subtitle);
            listViewFixes.BeginUpdate();
            listViewFixes.Items.Clear();
            if (InvalidRange)
            {
                listViewFixes.EndUpdate();
                groupBoxFixesAvailable.Text = RangeWarning;
                groupBoxUnfixable.Text = string.Empty;
                subtitleListView1.Items.Clear();
                return;
            }
            if (checkBoxMinDuration.Checked)
            {
                FixShortDisplayTimes();
            }
            if (checkBoxMaxDuration.Checked)
            {
                FixLongDisplayTimes();
            }
            listViewFixes.EndUpdate();

            groupBoxFixesAvailable.Text = string.Format(LanguageSettings.Current.ApplyDurationLimits.FixesAvailable, _totalFixes);
            groupBoxUnfixable.Text = string.Format(LanguageSettings.Current.ApplyDurationLimits.UnableToFix, _totalErrors);
        }

        private void AddFixToListView(int index, Paragraph p, string before, string after, Color backgroundColor)
        {
            if (_onlyListFixes)
            {
                var item = new ListViewItem(string.Empty) { Checked = !_excluded.Contains(index), Tag = index, BackColor = backgroundColor };
                item.SubItems.Add(p.Number.ToString());
                item.SubItems.Add(UiUtil.GetListViewTextFromString(before));
                item.SubItems.Add(UiUtil.GetListViewTextFromString(after));
                listViewFixes.Items.Add(item);
            }
        }

        private void FixShortDisplayTimes()
        {
            _unfixables = new Subtitle();
            var minDisplayTime = LimitMs(numericUpDownDurationMin.Value, _minMs);
            for (int i = 0; i < _working.Paragraphs.Count; i++)
            {
                if (SelectedRows != null && !SelectedRows.Contains(i)) continue;
                var p = _working.Paragraphs[i];
                var displayTime = p.DurationTotalMilliseconds;
                if (_frames ? SubtitleFormat.MillisecondsToFrames(displayTime) < numericUpDownDurationMin.Value : displayTime < minDisplayTime)
                {
                    var next = _working.GetParagraphOrDefault(i + 1);
                    var wantedEndMs = p.StartTime.TotalMilliseconds + minDisplayTime;
                    var bestEndMs = double.MaxValue;
                    
                    // First check for next subtitle
                    if (next != null)
                    {
                        bestEndMs = next.StartTime.TotalMilliseconds - Configuration.Settings.General.MinimumMillisecondsBetweenLines;
                    }

                    // Then check for next shot change (if option is checked, and if any are supplied) -- keeping earliest time
                    if (checkBoxCheckShotChanges.Checked && _shotChanges.Count > 0)
                    {
                        // Cap at the first cut strictly after the current end. Beautify's out-cue gap is unrelated.
                        int low = 0, high = _shotChanges.Count;
                        while (low < high)
                        {
                            var mid = low + (high - low) / 2;
                            if (_shotChanges[mid] * 1000 <= p.EndTime.TotalMilliseconds) low = mid + 1;
                            else high = mid;
                        }
                        if (low < _shotChanges.Count)
                            bestEndMs = Math.Min(bestEndMs, _shotChanges[low] * 1000);
                    }
                    
                    if (wantedEndMs <= bestEndMs)
                    {
                        AddFix(i, p, wantedEndMs, DefaultBackColor);
                    }
                    else
                    {
                        if (bestEndMs > p.EndTime.TotalMilliseconds)
                        {
                            AddFix(i, p, bestEndMs, _warningColor);
                            _unfixables.Paragraphs.Add(new Paragraph(p) { Extra = "Warning" });
                        }
                        else
                        {
                            _unfixables.Paragraphs.Add(new Paragraph(p));
                        }
                        _totalErrors++;
                    }
                }
            }
            subtitleListView1.Fill(_unfixables);
            for (int index = 0; index < _unfixables.Paragraphs.Count; index++)
            {
                var p = _unfixables.Paragraphs[index];
                subtitleListView1.SetBackgroundColor(index, p.Extra == "Warning" ? _warningColor : Configuration.Settings.Tools.ListViewSyntaxErrorColor);
            }
        }

        private void AddFix(int index, Paragraph p, double endMs, Color backgroundColor)
        {
            if (!_onlyListFixes && _excluded.Contains(index))
            {
                return;
            }

            var before = p.StartTime.ToShortString() + " --> " + p.EndTime.ToShortString() + " - " + p.Duration.ToShortString();
            p.EndTime.TotalMilliseconds = endMs;
            var after = p.StartTime.ToShortString() + " --> " + p.EndTime.ToShortString() + " - " + p.Duration.ToShortString();
            _totalFixes++;
            AddFixToListView(index, p, before, after, backgroundColor);
        }

        public void FixLongDisplayTimes()
        {
            var maxDisplayTime = LimitMs(numericUpDownDurationMax.Value, _maxMs);
            for (int i = 0; i < _working.Paragraphs.Count; i++)
            {
                if (SelectedRows != null && !SelectedRows.Contains(i)) continue;
                var p = _working.Paragraphs[i];
                var displayTime = p.DurationTotalMilliseconds;
                if (_frames ? SubtitleFormat.MillisecondsToFrames(displayTime) > numericUpDownDurationMax.Value : displayTime > maxDisplayTime)
                {
                    AddFix(i, p, p.StartTime.TotalMilliseconds + maxDisplayTime, DefaultBackColor);
                }
            }
        }

        private void ApplyDurationLimits_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void numericUpDownDurationMin_ValueChanged(object sender, EventArgs e)
        {
            GeneratePreview();
        }

        private void numericUpDownDurationMax_ValueChanged(object sender, EventArgs e)
        {
            GeneratePreview();
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            if (InvalidRange)
            {
                DialogResult = DialogResult.None;
                groupBoxFixesAvailable.Text = RangeWarning;
                numericUpDownDurationMin.Focus();
                return;
            }
            Configuration.Settings.Tools.ApplyMinimumDurationLimit = checkBoxMinDuration.Checked;
            Configuration.Settings.Tools.ApplyMaximumDurationLimit = checkBoxMaxDuration.Checked;
            Configuration.Settings.Tools.ApplyMinimumDurationLimitCheckShotChanges = checkBoxCheckShotChanges.Checked;

            _refreshTimer.Stop();
            CaptureExclusions();
            Configuration.Settings.Tools.DurationLimitMinimumMs = LimitMs(numericUpDownDurationMin.Value, _minMs);
            Configuration.Settings.Tools.DurationLimitMaximumMs = LimitMs(numericUpDownDurationMax.Value, _maxMs);
            _onlyListFixes = false;
            _working = new Subtitle(_subtitle);
            if (checkBoxMinDuration.Checked)
            {
                FixShortDisplayTimes();
            }
            if (checkBoxMaxDuration.Checked)
            {
                FixLongDisplayTimes();
            }
            DialogResult = DialogResult.OK;
        }

        public Subtitle FixedSubtitle => _working;

        private void numericUpDownDurationMin_KeyUp(object sender, KeyEventArgs e)
        {
            GeneratePreview();
        }

        private void numericUpDownDurationMax_KeyUp(object sender, KeyEventArgs e)
        {
            GeneratePreview();
        }

        private void numericUpDownDurationMin_MouseUp(object sender, MouseEventArgs e)
        {
            GeneratePreview();
        }

        private void numericUpDownDurationMax_MouseUp(object sender, MouseEventArgs e)
        {
            GeneratePreview();
        }

        private void ApplyDurationLimits_ResizeEnd(object sender, EventArgs e)
        {
            listViewFixes.AutoSizeLastColumn();
        }

        private void ApplyDurationLimits_Shown(object sender, EventArgs e)
        {
            ApplyDurationLimits_ResizeEnd(sender, e);
            listViewFixes.Focus();
        }

        private void checkBoxMinDuration_CheckedChanged(object sender, EventArgs e)
        {
            numericUpDownDurationMin.Enabled = checkBoxMinDuration.Checked;
            GeneratePreview();

        }

        private void checkBoxMaxDuration_CheckedChanged(object sender, EventArgs e)
        {
            numericUpDownDurationMax.Enabled = checkBoxMaxDuration.Checked;
            GeneratePreview();
        }

        private void listViewFixes_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listViewFixes.SelectedIndices.Count > 0)
            {
                int index = listViewFixes.SelectedIndices[0];
                ListViewItem item = listViewFixes.Items[index];
                var number = int.Parse(item.SubItems[1].Text);
                foreach (var p in _unfixables.Paragraphs)
                {
                    if (p.Number == number)
                    {
                        index = _unfixables.GetIndex(p);
                        subtitleListView1.SelectIndexAndEnsureVisible(index);
                        return;
                    }
                }
            }
        }

        private void toolStripMenuItemSelectAll_Click(object sender, EventArgs e) => listViewFixes.CheckAll();

        private void toolStripMenuItemInverseSelection_Click(object sender, EventArgs e) => listViewFixes.InvertCheck();

        private void checkBoxCheckShotChanges_CheckedChanged(object sender, EventArgs e)
        {
            GeneratePreview();
        }
    }
}