using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ChangeSpeedInPercent : PositionAndSizeForm
    {

        private readonly Dictionary<Paragraph, (double Start, double End)> _originalTimes = new Dictionary<Paragraph, (double, double)>();
        public event EventHandler SpeedApplied;
        private readonly RadioButton _selectedAndForward = new RadioButton { Name = "radioButtonSelectedAndForward", AutoSize = true };

        public IEnumerable<int> SelectedIndices(IEnumerable<int> selection, int total)
        {
            if (!_selectedAndForward.Checked) return selection;
            var first = selection.First();
            return Enumerable.Range(first, total - first);
        }

        public double AdjustFactor { get; private set; }
        public bool AdjustAllLines { get; private set; }
        public decimal Percentage { get; private set; }

        public ChangeSpeedInPercent(int numberOfSelectedLines)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            Text = LanguageSettings.Current.ChangeSpeedInPercent.Title;
            groupBoxInfo.Text = LanguageSettings.Current.ChangeSpeedInPercent.Info;
            radioButtonAllLines.Text = LanguageSettings.Current.ShowEarlierLater.AllLines;
            radioButtonSelectedLinesOnly.Text = LanguageSettings.Current.ShowEarlierLater.SelectedLinesOnly;
            radioButtonSpeedCustom.Text = LanguageSettings.Current.ChangeSpeedInPercent.Custom;
            radioButtonSpeedFromDropFrame.Text = LanguageSettings.Current.ChangeSpeedInPercent.FromDropFrame;
            radioButtonToDropFrame.Text = LanguageSettings.Current.ChangeSpeedInPercent.ToDropFrame;
            checkBoxAllowOverlap.Text = LanguageSettings.Current.ChangeSpeedInPercent.AllowOverlap;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;

            if (string.IsNullOrEmpty(LanguageSettings.Current.ChangeSpeedInPercent.ToDropFrame))
            {
                radioButtonSpeedCustom.Visible = false;
                radioButtonSpeedFromDropFrame.Visible = false;
                radioButtonToDropFrame.Visible = false;
            }

            var row = radioButtonSelectedLinesOnly.Top - radioButtonAllLines.Top;
            ClientSize = new System.Drawing.Size(ClientSize.Width, ClientSize.Height + row * 2);
            checkBoxAllowOverlap.Top += row;
            _selectedAndForward.Text = LanguageSettings.Current.ShowEarlierLater.SelectedLinesAndForward;
            _selectedAndForward.Location = new System.Drawing.Point(radioButtonAllLines.Left, radioButtonSelectedLinesOnly.Top + row);
            _selectedAndForward.TabIndex = radioButtonSelectedLinesOnly.TabIndex + 1;
            Controls.Add(_selectedAndForward);
            var apply = new Button
            {
                Name = "buttonApplySpeed",
                Text = LanguageSettings.Current.General.Apply,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Location = new System.Drawing.Point(radioButtonAllLines.Left, buttonOK.Top),
                Size = new System.Drawing.Size(buttonOK.Left - radioButtonAllLines.Left - 8, buttonOK.Height),
                UseVisualStyleBackColor = true
            };
            apply.Click += (sender, args) =>
            {
                ApplySpeed();
                buttonCancel.Text = LanguageSettings.Current.General.Close;
            };
            Controls.Add(apply);
            UiUtil.FixLargeFonts(this, buttonOK);

            numericUpDownPercent.Value = Configuration.Settings.Tools.ChangeSpeedPercent;
            _selectedAndForward.Enabled = radioButtonSelectedLinesOnly.Enabled = numberOfSelectedLines > 0;
            var scope = numberOfSelectedLines > 0 ? Configuration.Settings.Tools.ChangeSpeedScope : "All";
            radioButtonAllLines.Checked = scope == "All";
            radioButtonSelectedLinesOnly.Checked = scope == "Selected";
            _selectedAndForward.Checked = scope == "SelectedAndForward";
            checkBoxAllowOverlap.Checked = Configuration.Settings.Tools.ChangeSpeedAllowOverlap;
        }

        private void ChangeSpeedInPercent_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
            else if (e.KeyData == UiUtil.HelpKeys)
            {
                UiUtil.ShowHelp("#sync");
                e.SuppressKeyPress = true;
            }
        }

        public Subtitle AdjustAllParagraphs(Subtitle subtitle)
        {
            foreach (Paragraph p in subtitle.Paragraphs)
            {
                AdjustParagraph(p);
            }

            if (!checkBoxAllowOverlap.Checked)
            {
                for (int i = 0; i < subtitle.Paragraphs.Count; i++)
                {
                    Paragraph p = subtitle.Paragraphs[i];
                    Paragraph next = subtitle.GetParagraphOrDefault(i + 1);
                    if (next != null)
                    {
                        if (next.StartTime.TotalMilliseconds > p.StartTime.TotalMilliseconds + 1 && p.EndTime.TotalMilliseconds > next.StartTime.TotalMilliseconds)
                        {
                            p.EndTime.TotalMilliseconds = next.StartTime.TotalMilliseconds - 1;
                        }
                    }
                }
            }

            return subtitle;
        }

        public void AdjustParagraph(Paragraph p)
        {
            if (_originalTimes.TryGetValue(p, out var original))
            {
                p.StartTime.TotalMilliseconds = original.Start;
                p.EndTime.TotalMilliseconds = original.End;
            }
            else
            {
                _originalTimes.Add(p, (p.StartTime.TotalMilliseconds, p.EndTime.TotalMilliseconds));
            }

            p.ScaleTimes(AdjustFactor);
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            ApplySpeed();
            DialogResult = DialogResult.OK;
        }

        private void ApplySpeed()
        {
            Percentage = numericUpDownPercent.Value;
            AdjustFactor = 100.0 / (double)Percentage;
            Configuration.Settings.Tools.ChangeSpeedPercent = Percentage;
            if (_selectedAndForward.Enabled)
            {
                Configuration.Settings.Tools.ChangeSpeedScope = radioButtonAllLines.Checked ? "All" :
                    _selectedAndForward.Checked ? "SelectedAndForward" : "Selected";
            }
            AdjustAllLines = radioButtonAllLines.Checked;
            Configuration.Settings.Tools.ChangeSpeedAllowOverlap = checkBoxAllowOverlap.Checked;
            SpeedApplied?.Invoke(this, EventArgs.Empty);
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void radioButtonSpeedCustom_CheckedChanged(object sender, EventArgs e)
        {
            if (radioButtonSpeedCustom.Checked) numericUpDownPercent.Enabled = true;
        }

        private void radioButtonSpeedFromDropFrame_CheckedChanged(object sender, EventArgs e)
        {
            if (!radioButtonSpeedFromDropFrame.Checked) return;
            numericUpDownPercent.Value = 100.1001m;
            numericUpDownPercent.Enabled = false;
        }

        private void radioButtonToDropFrame_CheckedChanged(object sender, EventArgs e)
        {
            if (!radioButtonToDropFrame.Checked) return;
            numericUpDownPercent.Value = 99.9001m;
            numericUpDownPercent.Enabled = false;
        }

    }
}
