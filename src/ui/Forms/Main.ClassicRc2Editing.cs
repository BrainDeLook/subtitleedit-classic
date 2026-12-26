using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Nikse.SubtitleEdit.Forms
{
    public partial class Main
    {
        private string GetClassicAutoSaveEncodingWarning(string text, Encoding encoding, string fileName)
        {
            if (!_classicEditor55.WarnAboutEncodingLoss)
            {
                return null;
            }

            var lost = encoding.GetUnencodableCharacters(text);
            if (lost.Count == 0)
            {
                return null;
            }

            const int maxShown = 40;
            var characters = string.Join(" ", lost.Take(maxShown)) + (lost.Count > maxShown ? " …" : string.Empty);
            return string.Format(ClassicAssistedText.L(
                "Автосохранение {0}: кодировка {1} не сохраняет символы {2}",
                "Auto-save {0}: {1} cannot preserve these characters: {2}"),
                Path.GetFileName(fileName), encoding.EncodingName, characters);
        }

        private bool ConfirmClassicSaveEncoding(string text, bool allowsUtf8, ref Encoding encoding)
        {
            if (!_classicEditor55.WarnAboutEncodingLoss)
            {
                return true;
            }

            var lost = encoding.GetUnencodableCharacters(text);
            if (lost.Count == 0)
            {
                return true;
            }

            var characters = string.Join("  ", lost.Take(16)) + (lost.Count > 16 ? " …" : string.Empty);
            var message = string.Format(ClassicAssistedText.L(
                "Кодировка {0} не сохраняет следующие символы: {1}",
                "{0} cannot preserve these characters: {1}"),
                encoding.EncodingName, characters);
            using var dialog = new Form
            {
                Text = Title, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false,
            };
            UiUtil.PreInitialize(dialog);
            var layout = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12), Dock = DockStyle.Fill };
            var label = new Label { Text = message, AutoSize = true, MaximumSize = new Size(460, 0) };
            var remember = new CheckBox { Text = _language.DoNotDisplayMessageAgain, AutoSize = true };
            var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var unicode = new Button { Text = ClassicAssistedText.L("Сохранить в UTF-8", "Save as UTF-8"), AutoSize = true, DialogResult = DialogResult.Yes };
            var keep = new Button { Text = ClassicAssistedText.L("Всё равно сохранить", "Save anyway"), AutoSize = true, DialogResult = DialogResult.No };
            var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, AutoSize = true, DialogResult = DialogResult.Cancel };
            if (allowsUtf8)
            {
                actions.Controls.Add(unicode);
            }

            actions.Controls.AddRange(new Control[] { keep, cancel });
            layout.Controls.AddRange(new Control[] { label, remember, actions });
            dialog.Controls.Add(layout);
            dialog.AcceptButton = allowsUtf8 ? unicode : cancel;
            dialog.CancelButton = cancel;
            UiUtil.FixFonts(dialog);
            var result = dialog.ShowDialog(this);
            if (remember.Checked && (result == DialogResult.Yes || result == DialogResult.No))
            {
                _classicEditor55.WarnAboutEncodingLoss = false;
                _classicEditor55.Save();
            }
            if (result == DialogResult.Yes)
            {
                encoding = new UTF8Encoding(false);
            }

            return result == DialogResult.Yes || result == DialogResult.No;
        }

        internal static int MoveClassicDialogDashCaret(string oldText, string newText, int index)
        {
            if (oldText == newText)
            {
                return index;
            }

            var oldOffset = 0;
            var newOffset = 0;
            var oldLines = oldText.Split('\n');
            var newLines = newText.Split('\n');
            for (var line = 0; line < Math.Min(oldLines.Length, newLines.Length); line++)
            {
                var previous = oldLines[line];
                var updated = newLines[line];
                if (index <= oldOffset + previous.Length)
                {
                    var column = index - oldOffset;
                    var commonPrefix = 0;
                    while (commonPrefix < Math.Min(previous.Length, updated.Length) &&
                           previous[commonPrefix] == updated[commonPrefix])
                    {
                        commonPrefix++;
                    }

                    if (column < commonPrefix)
                    {
                        return newOffset + column;
                    }

                    var suffix = 0;
                    while (suffix < Math.Min(previous.Length, updated.Length) - commonPrefix &&
                           previous[previous.Length - suffix - 1] == updated[updated.Length - suffix - 1])
                    {
                        suffix++;
                    }

                    return newOffset + Math.Min(updated.Length, Math.Max(updated.Length - suffix, column + updated.Length - previous.Length));
                }

                oldOffset += previous.Length + 1;
                newOffset += updated.Length + 1;
            }

            return newText.Length;
        }
    }
}
