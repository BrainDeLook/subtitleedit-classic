using Nikse.SubtitleEdit.Logic;
using System;
using Nikse.SubtitleEdit.Core.Common;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ChangeFrameRate : PositionAndSizeForm
    {
        private double? _autoFrom;
        private double? _autoTo;
        public double OldFrameRate { get; set; }
        public double NewFrameRate { get; set; }

        public ChangeFrameRate()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            InitializeCombobox(comboBoxFrameRateFrom);
            InitializeCombobox(comboBoxFrameRateTo);
            comboBoxFrameRateFrom.Leave += CommitRate;
            comboBoxFrameRateTo.Leave += CommitRate;

            var language = LanguageSettings.Current.ChangeFrameRate;
            Text = language.Title;
            labelInfo.Text = language.ConvertFrameRateOfSubtitle;
            labelFromFrameRate.Text = language.FromFrameRate;
            labelToFrameRate.Text = language.ToFrameRate;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        private static void InitializeCombobox(NikseComboBox comboBox)
        {
            comboBox.BeginUpdate();
            comboBox.Items.Clear();
            foreach (var rate in FrameRateHelper.StandardRates)
            {
                comboBox.Items.Add(rate);
            }
            comboBox.EndUpdate();
        }

        private void IncludeRate(double rate)
        {
            var items = comboBoxFrameRateFrom.Items;
            int index = 0;
            while (index < items.Count && (double)items[index] < rate)
            {
                index++;
            }

            if (index == items.Count || (double)items[index] != rate)
            {
                items.Insert(index, rate);
                comboBoxFrameRateTo.Items.Insert(index, rate);
            }
        }

        private void CommitRate(object sender, EventArgs e)
        {
            var box = (NikseComboBox)sender;
            if (FrameRateHelper.TryParseTypedFrameRate(box.Text, out var rate))
            {
                IncludeRate(rate);
                box.Text = rate.ToString("0.###");
            }
        }

        private void FormChangeFrameRate_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        public void Initialize(string fromFrameRate, string videoFileName = null, double videoRate = 0)
        {
            var tools = Configuration.Settings.Tools;
            var from = tools.ChangeFrameRateFrom;
            if (FrameRateHelper.TryParseTypedFrameRate(fromFrameRate, out var current))
            {
                from = current;
                _autoFrom = current;
            }

            if (!string.IsNullOrEmpty(videoFileName) && videoRate > 0)
            {
                videoRate = Math.Round(videoRate, 3);
                if (!_autoFrom.HasValue)
                {
                    from = videoRate;
                    _autoFrom = from;
                }

                var lineHeight = Font.Height + 7;
                ClientSize = new System.Drawing.Size(ClientSize.Width, ClientSize.Height + lineHeight);
                foreach (Control control in Controls)
                {
                    if (control != labelInfo)
                    {
                        control.Top += lineHeight;
                    }
                }

                var video = new Label
                {
                    Name = "videoFrameRateInfo",
                    AutoEllipsis = true,
                    UseMnemonic = false,
                    Text = $"{videoRate:0.###} fps  ·  {System.IO.Path.GetFileName(videoFileName)}",
                };
                video.SetBounds(labelInfo.Left, labelInfo.Bottom, ClientSize.Width - 2 * labelInfo.Left, lineHeight);
                Controls.Add(video);
                IncludeRate(videoRate);
            }

            var to = tools.ChangeFrameRateTo;
            if (Math.Abs(from - to) < 0.001)
            {
                to = Math.Abs(from - 25) < 0.01 ? 23.976 : 25;
                _autoTo = to;
            }

            foreach (var rate in new[] { from, to })
            {
                IncludeRate(rate);
            }

            comboBoxFrameRateFrom.Text = from.ToString("0.###");
            comboBoxFrameRateTo.Text = to.ToString("0.###");
        }

        private string GetFrameRateFromVideoFile(string oldFrameRate)
        {
            openFileDialog1.Title = LanguageSettings.Current.General.OpenVideoFileTitle;
            openFileDialog1.FileName = string.Empty;
            openFileDialog1.Filter = UiUtil.GetVideoFileFilter(false);
            openFileDialog1.FileName = string.Empty;
            if (openFileDialog1.ShowDialog() == DialogResult.OK)
            {
                var info = UiUtil.GetVideoInfo(openFileDialog1.FileName);
                if (info?.Success == true)
                {
                    var rate = Math.Round(info.FramesPerSecond, 3);
                    if (rate > 0)
                    {
                        IncludeRate(rate);
                        return rate.ToString("0.###");
                    }
                }
            }
            return oldFrameRate;
        }

        private void ButtonGetFrameRateFromClick(object sender, EventArgs e)
        {
            comboBoxFrameRateFrom.Text = GetFrameRateFromVideoFile(comboBoxFrameRateFrom.Text);
        }

        private void ButtonGetFrameRateToClick(object sender, EventArgs e)
        {
            comboBoxFrameRateTo.Text = GetFrameRateFromVideoFile(comboBoxFrameRateTo.Text);
        }

        private void ButtonOkClick(object sender, EventArgs e)
        {
            if (FrameRateHelper.TryParseTypedFrameRate(comboBoxFrameRateFrom.Text, out var from) &&
                FrameRateHelper.TryParseTypedFrameRate(comboBoxFrameRateTo.Text, out var to))
            {
                if (from == to)
                {
                    MessageBox.Show(LanguageSettings.Current.ChangeFrameRate.FrameRateNotChanged);
                    return;
                }

                if (from != _autoFrom) Configuration.Settings.Tools.ChangeFrameRateFrom = from;
                if (to != _autoTo) Configuration.Settings.Tools.ChangeFrameRateTo = to;
                OldFrameRate = from;
                NewFrameRate = to;
                DialogResult = DialogResult.OK;
            }
            else
            {
                MessageBox.Show(LanguageSettings.Current.ChangeFrameRate.FrameRateNotCorrect);
            }
        }

        private void buttonSwap_Click(object sender, EventArgs e)
        {
            var oldFrameRate = comboBoxFrameRateFrom.Text;
            var newFrameRate = comboBoxFrameRateTo.Text;

            comboBoxFrameRateFrom.Text = newFrameRate;
            comboBoxFrameRateTo.Text = oldFrameRate;
        }
    }
}
