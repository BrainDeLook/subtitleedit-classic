using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public partial class DvdStudioProProperties : Form
    {
        public DvdStudioProProperties(string formatName = null)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            var language = LanguageSettings.Current;
            Text = string.Format(language.Main.Menu.File.FormatXProperties, formatName ?? new DvdStudioPro().Name);
            labelHeader.Text = ClassicLocalization.Text("Заголовок", "Header");
            buttonOK.Text = language.General.Ok;
            buttonCancel.Text = language.General.Cancel;
            buttonReset.Text = language.General.Reset;
            textBoxHeader.AccessibleName = labelHeader.Text;
            textBoxHeader.Text = Configuration.Settings.SubtitleSettings.DvdStudioProHeader;
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            Configuration.Settings.SubtitleSettings.DvdStudioProHeader = textBoxHeader.Text;
            Configuration.Settings.Save();
            DialogResult = DialogResult.OK;
        }

        private void ButtonResetClick(object sender, EventArgs e)
        {
            textBoxHeader.Lines = SubtitleSettings.DefaultDvdStudioProHeader.SplitToLines().ToArray();
            textBoxHeader.Focus();
        }
    }
}
