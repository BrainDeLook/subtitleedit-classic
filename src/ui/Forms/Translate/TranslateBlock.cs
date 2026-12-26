using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Forms.AudioToText;
using System;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms.Translate
{
    public sealed partial class TranslateBlock : Form
    {
        private readonly CopyPasteBlock _sourceBlock;
        private readonly string _previousTranslation;
        public string TargetText { get; set; }

        public TranslateBlock(CopyPasteBlock source, string title, bool autoCopy, string previousTranslation = "")
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            labelInfo.Text = LanguageSettings.Current.GoogleTranslate.TranslateBlockInfo;
            buttonGetTargetGet.Text = LanguageSettings.Current.GoogleTranslate.TranslateBlockGetFromClipboard;
            buttonCopySourceTextToClipboard.Text = LanguageSettings.Current.GoogleTranslate.TranslateBlockCopySourceText;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;

            _sourceBlock = source;
            _previousTranslation = previousTranslation;
            Text = title;
            if (autoCopy)
            {
                buttonCopySourceTextToClipboard_Click(null, null);
                buttonCopySourceTextToClipboard.Font = new Font(Font.FontFamily.Name, buttonCopySourceTextToClipboard.Font.Size, FontStyle.Regular);
            }
            else
            {
                buttonCopySourceTextToClipboard.Font = new Font(Font.FontFamily.Name, buttonCopySourceTextToClipboard.Font.Size, FontStyle.Bold);
            }
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void buttonGetTargetGet_Click(object sender, EventArgs e)
        {
            var text = Clipboard.GetText(TextDataFormat.UnicodeText);
            if (string.IsNullOrWhiteSpace(text))
            {
                MessageBox.Show(ClassicSpeechSettings.L("Скопируйте перевод текущего блока в буфер обмена.", "Copy the current block's translation to the clipboard."));
                return;
            }

            if (IsSameClipboardText(text, _sourceBlock.TargetText))
            {
                MessageBox.Show(LanguageSettings.Current.GoogleTranslate.TranslateBlockClipboardError1 + Environment.NewLine +
                    Environment.NewLine + LanguageSettings.Current.GoogleTranslate.TranslateBlockClipboardError2);
                return;
            }

            if (_previousTranslation.Length > 0 && IsSameClipboardText(text, _previousTranslation))
            {
                MessageBox.Show(ClassicSpeechSettings.L("В буфере обмена перевод предыдущего блока. Скопируйте перевод текущего блока.",
                    "The clipboard holds the previous block's translation. Copy the translation of the current block."));
                return;
            }

            TargetText = text;
            DialogResult = DialogResult.OK;
        }

        internal static bool IsSameClipboardText(string first, string second)
        {
            return string.Equals(first.Trim().Replace("\r\n", "\n").Replace('\r', '\n'),
                second.Trim().Replace("\r\n", "\n").Replace('\r', '\n'), StringComparison.Ordinal);
        }

        private void buttonCopySourceTextToClipboard_Click(object sender, EventArgs e)
        {
            Retry.Do(() => Clipboard.SetText(_sourceBlock.TargetText), TimeSpan.FromMilliseconds(100), 3);
            buttonCopySourceTextToClipboard.Font = new Font(Font.FontFamily.Name, buttonCopySourceTextToClipboard.Font.Size, FontStyle.Regular);
        }

        private void TranslateBlock_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
            else if (e.Control && e.KeyCode == Keys.V)
            {
                buttonGetTargetGet_Click(sender, e);
            }
        }
    }
}
