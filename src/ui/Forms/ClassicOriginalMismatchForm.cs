using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed class ClassicOriginalMismatchForm : Form
    {
        private readonly CheckBox _edit = new CheckBox { AutoSize = true };
        private readonly RadioButton _all = new RadioButton { AutoSize = true, Checked = true };
        public bool AllowEdit => _edit.Checked;
        public bool ShowAll => _all.Checked;
        public ClassicOriginalMismatchForm(int currentCount, int originalCount, bool edit)
        {
            Text = ClassicTextTools.L("Число реплик оригинала отличается", "Original subtitle has a different line count");
            AutoScaleMode = AutoScaleMode.Font; MinimumSize = new Size(490, 260); Size = new Size(620, 300);
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            var content = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(12) };
            content.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(550, 0), Text = string.Format(ClassicTextTools.L(
                "В редакторе: {0}; в оригинале: {1}. Исходный файл сохранится полностью. В основной таблице текст сопоставляется по времени.",
                "Editor: {0}; original: {1}. The complete source is retained. The main grid matches original text by time."), currentCount, originalCount) });
            _all.Text = ClassicTextTools.L("Показать все реплики оригинала на дорожках", "Show all original cues on the track timeline");
            var matched = new RadioButton { AutoSize = true, Text = ClassicTextTools.L("Показать только сопоставленные реплики", "Show matching original cues only") };
            _edit.Text = ClassicTextTools.L("Разрешить редактирование оригинала", "Allow editing the original"); _edit.Checked = edit;
            content.Controls.AddRange(new Control[] { _all, matched, _edit, new Label { AutoSize = true, MaximumSize = new Size(550, 0),
                Text = ClassicTextTools.L("Выбор запоминается для этой пары файлов. Новые пустые реплики автоматически не добавляются.", "This choice is remembered for this file pair. No empty cues are inserted automatically.") } });
            var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = ClassicTextTools.L("Отмена", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
            actions.Controls.AddRange(new Control[] { cancel, ok }); Controls.Add(content); Controls.Add(actions);
            AcceptButton = ok; CancelButton = cancel;
        }
    }
}
