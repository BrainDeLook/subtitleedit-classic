using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms.AudioToText
{
    internal sealed class ClassicSpeechModelsForm : Form
    {
        internal ClassicSpeechModelsForm(SpeechEngine engine, SpeechModel selectedModel)
        {
            UiUtil.PreInitialize(this);
            Text = ClassicSpeechSettings.L("Скачанные модели", "Downloaded models") + " — " + engine.Name;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(620, 340);
            MinimumSize = new Size(520, 285);
            var list = new ListBox
            {
                Name = "downloadedSpeechModels", Left = 12, Top = 12, Width = 596, Height = 272,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
                IntegralHeight = false, AccessibleName = ClassicSpeechSettings.L("Скачанные модели", "Downloaded models"),
            };
            var note = new Label
            {
                Name = "speechModelStorageStatus", Left = 12, Top = 303, Width = 300, Height = 21,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom, AutoEllipsis = true,
                Text = ClassicSpeechSettings.L("Скачанных моделей нет.", "No downloaded models."),
            };
            var delete = new Button
            {
                Name = "deleteSpeechModel", Left = 326, Top = 299, Width = 156, Height = 26,
                Anchor = AnchorStyles.Right | AnchorStyles.Bottom,
                Text = ClassicSpeechSettings.L("Удалить модель…", "Delete model…"),
            };
            var close = new Button
            {
                Left = 494, Top = 299, Width = 114, Height = 26, Anchor = AnchorStyles.Right | AnchorStyles.Bottom,
                Text = ClassicSpeechSettings.L("Закрыть", "Close"), DialogResult = DialogResult.Cancel,
            };
            void RefreshFiles()
            {
                var previous = list.SelectedItem as SpeechModel ?? selectedModel;
                var downloaded = engine.Models.Where(model => ClassicSpeechModelStorage.DownloadedFiles(engine, model).Count > 0).ToArray();
                list.Items.Clear();
                list.Items.AddRange(downloaded);
                var index = Array.IndexOf(downloaded, previous);
                if (downloaded.Length > 0) list.SelectedIndex = Math.Max(index, 0);
                delete.Enabled = list.SelectedIndex >= 0;
                note.Visible = downloaded.Length == 0;
            }

            list.SelectedIndexChanged += (_, _) => delete.Enabled = list.SelectedIndex >= 0;
            delete.Click += (_, _) =>
            {
                var model = (SpeechModel)list.SelectedItem;
                var confirmation = string.Format(ClassicSpeechSettings.L("Удалить скачанные файлы модели «{0}»?", "Delete the downloaded files for “{0}”?"), model.Name);
                if (System.Windows.Forms.MessageBox.Show(this, confirmation, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    return;
                }

                try
                {
                    foreach (var path in ClassicSpeechModelStorage.DownloadedFiles(engine, model))
                    {
                        File.Delete(path);
                    }
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    RefreshFiles();
                }
            };
            Controls.AddRange(new Control[] { list, note, delete, close });
            AcceptButton = close;
            CancelButton = close;
            UiUtil.FixFonts(this);
            RefreshFiles();
        }
    }
}
