using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Nikse.SubtitleEdit.Forms.AudioToText
{
    public sealed class ClassicGeneratedFilesForm : PositionAndSizeForm
    {
        public ClassicGeneratedFilesForm(IReadOnlyList<string> files)
        {
            UiUtil.PreInitialize(this);
            Name = "ClassicGeneratedFilesForm";
            Text = ClassicSpeechSettings.L("Сохранённые файлы распознавания", "Saved transcription files");
            ClientSize = new Size(850, 440);
            MinimumSize = new Size(560, 300);
            StartPosition = FormStartPosition.CenterParent;
            var list = new ListView { Name = "generatedFiles", Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = true };
            list.Columns.Add(ClassicSpeechSettings.L("Имя файла", "File name"), 290);
            list.Columns.Add(ClassicSpeechSettings.L("Папка", "Folder"), 530);
            list.BeginUpdate();
            foreach (var file in files) list.Items.Add(new ListViewItem(new[] { Path.GetFileName(file), Path.GetDirectoryName(file) }) { Tag = file });
            list.EndUpdate();
            var count = new Label { Dock = DockStyle.Top, Height = 30, Padding = new Padding(6), Text = ClassicSpeechSettings.L("Сохранено файлов: ", "Files saved: ") + files.Count };
            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(5), WrapContents = false };
            var folder = new Button { AutoSize = true, Text = ClassicSpeechSettings.L("Показать в папке", "Show in folder"), Enabled = files.Count > 0 };
            var copy = new Button { AutoSize = true, Text = ClassicSpeechSettings.L("Копировать пути", "Copy paths"), Enabled = files.Count > 0 };
            var close = new Button { AutoSize = true, Text = LanguageSettings.Current.General.Close, DialogResult = DialogResult.OK };
            folder.Click += (sender, args) =>
            {
                if (list.SelectedItems.Count == 0) return;
                var file = (string)list.SelectedItems[0].Tag;
                if (File.Exists(file)) Process.Start(new ProcessStartInfo("explorer.exe", "/select," + ClassicSpeechRunner.Quote(file)) { UseShellExecute = true });
            };
            list.SelectedIndexChanged += (sender, args) => folder.Enabled = list.SelectedItems.Count > 0;
            copy.Click += (sender, args) => Clipboard.SetText(string.Join(System.Environment.NewLine,
                list.SelectedItems.Count > 0 ? list.SelectedItems.Cast<ListViewItem>().Select(item => (string)item.Tag) : files));
            footer.Controls.AddRange(new Control[] { folder, copy, close });
            Controls.AddRange(new Control[] { list, count, footer });
            AcceptButton = close;
            CancelButton = close;
            Shown += (sender, args) => { if (list.Items.Count > 0) list.Items[0].Selected = true; list.Focus(); };
            UiUtil.FixFonts(this);
        }
    }
}
