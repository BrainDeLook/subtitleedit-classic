using Nikse.SubtitleEdit.Logic;
using System;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class StartNumberingFrom : PositionAndSizeForm
    {
        private int _startFromNumber;

        public StartNumberingFrom()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            Text = LanguageSettings.Current.StartNumberingFrom.Title;
            label1.Text = LanguageSettings.Current.StartNumberingFrom.StartFromNumber;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        private void FormStartNumberingFrom_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void TextBox1KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ButtonOkClick(sender, EventArgs.Empty);
            }
        }

        private void ButtonOkClick(object sender, EventArgs e)
        {
            if (int.TryParse(textBox1.Text, out _startFromNumber) && _startFromNumber >= 0 && _startFromNumber <= 99999)
            {
                DialogResult = DialogResult.OK;
            }
            else
            {
                MessageBox.Show(LanguageSettings.Current.StartNumberingFrom.PleaseEnterAValidNumber);
                textBox1.Focus();
                textBox1.SelectAll();
            }
        }

        public int StartFromNumber => _startFromNumber;
    }
}
