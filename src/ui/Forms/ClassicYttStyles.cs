using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed class ClassicYttStyles : Form
    {
        private readonly YttHead _head;
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly ListBox[] _lists = new ListBox[3];
        private readonly PropertyGrid[] _properties = new PropertyGrid[3];
        public string Header
        {
            get
            {
                foreach (var pen in _head.Pens) pen.Name = string.IsNullOrWhiteSpace(pen.Name) ? null : pen.Name.Trim();
                return _head.ToHeader();
            }
        }
        public int? PenId { get; private set; }
        public int? PositionId { get; private set; }
        public int? WindowStyleId { get; private set; }
        private readonly CheckBox _assign = new CheckBox { AutoSize = true };
        public bool AssignToSelection => _assign.Checked;

        public ClassicYttStyles(string header, Subtitle document = null)
        {
            UiUtil.PreInitialize(this); _head = YttHead.Parse(header);
            Text = "YouTube timed text — " + L("стили и позиции", "styles and positions");
            Size = new Size(830, 600); MinimumSize = new Size(660, 430); StartPosition = FormStartPosition.CenterParent;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = 2 };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var names = new[] { L("Стиль текста (pen)", "Text style (pen)"), L("Позиция окна", "Window position"), L("Стиль окна", "Window style") };
            for (int i = 0; i < 3; i++)
            {
                int pageIndex = i;
                var page = new TabPage(names[i]); var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 230 };
                Shown += (sender, e) => split.SplitterDistance = Math.Min(260, split.Width / 2);
                var list = new ListBox { Dock = DockStyle.Fill, DisplayMember = "Id", FormattingEnabled = true }; var grid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false };
                if (pageIndex == 0) list.Format += (s, e) => e.Value = ClassicYttPenDisplay.ListLabel((YttPen)e.ListItem);
                _lists[i] = list; _properties[i] = grid;
                list.SelectedIndexChanged += (s, e) => grid.SelectedObject = list.SelectedItem;
                grid.PropertyValueChanged += (s, e) => { if (list.SelectedIndex >= 0) list.Items[list.SelectedIndex] = grid.SelectedObject; };
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
                var add = new Button { Text = L("Добавить", "Add"), AutoSize = true, Name = "AddYtt" + pageIndex };
                var remove = new Button { Text = L("Удалить", "Delete"), AutoSize = true };
                var duplicate = new Button
                {
                    Text = L("Копировать", "Duplicate"), AutoSize = true,
                    Name = new[] { "DuplicatePen", "DuplicatePosition", "DuplicateWindowStyle" }[pageIndex]
                };
                var maxId = 0;
                void AddItem(object source)
                {
                    object item;
                    switch (pageIndex)
                    {
                        case 0:
                            maxId = Math.Max(maxId + 1, _head.GetNextPenId());
                            var pen = source is YttPen selected
                                ? ClassicYttPenDisplay.Duplicate(selected, maxId, _head.Pens.Select(p => p.Name))
                                : new YttPen { Id = maxId };
                            _head.Pens.Add(pen);
                            item = pen;
                            break;
                        case 1:
                            maxId = Math.Max(maxId + 1, _head.GetNextWindowPositionId());
                            var position = ((YttWindowPosition)source)?.Clone()
                                ?? new YttWindowPosition { AnchorPoint = 7, Horizontal = 50, Vertical = 100 };
                            position.Id = maxId;
                            _head.WindowPositions.Add(position);
                            item = position;
                            break;
                        default:
                            maxId = Math.Max(maxId + 1, _head.GetNextWindowStyleId());
                            var style = ((YttWindowStyle)source)?.Clone() ?? new YttWindowStyle { Justify = 2 };
                            style.Id = maxId;
                            _head.WindowStyles.Add(style);
                            item = style;
                            break;
                    }

                    list.Items.Add(item);
                    list.SelectedItem = item;
                }

                add.Click += (s, e) => AddItem(null);
                duplicate.Click += (s, e) =>
                {
                    if (list.SelectedItem != null) AddItem(list.SelectedItem);
                };
                buttons.Controls.Add(duplicate);
                void DeleteSelected()
                {
                    var item = list.SelectedItem;
                    if (item == null) return;
                    var id = pageIndex == 0 ? ((YttPen)item).Id : pageIndex == 1 ? ((YttWindowPosition)item).Id : ((YttWindowStyle)item).Id;
                    var used = document == null || document.Paragraphs.Any(cue => pageIndex == 0
                        ? cue.Extra == id.ToString(System.Globalization.CultureInfo.InvariantCulture) || YttText.Parse(cue.Text, out _).Any(run => run.PenId == id)
                        : (pageIndex == 1 ? cue.Region : cue.Effect) == id.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (used)
                    { MessageBox.Show(this, L("Этот ID используется репликами. Сначала назначьте им другой стиль или позицию.", "This ID is used by subtitle lines. Assign another style or position to those lines first."), Text); return; }
                    if (Configuration.Settings.General.PromptDeleteLines && MessageBox.Show(this, L("Удалить выбранный элемент?", "Delete the selected item?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    maxId = Math.Max(maxId, id);
                    var index = list.SelectedIndex;
                    if (pageIndex == 0) _head.Pens.Remove((YttPen)item);
                    else if (pageIndex == 1) _head.WindowPositions.Remove((YttWindowPosition)item);
                    else _head.WindowStyles.Remove((YttWindowStyle)item);
                    list.Items.Remove(item); if (list.Items.Count > 0) list.SelectedIndex = Math.Min(index, list.Items.Count - 1); else grid.SelectedObject = null;
                }
                remove.Click += (s,e) => DeleteSelected();
                list.KeyDown += (s,e) => { if (e.KeyData == Keys.Delete) { DeleteSelected(); e.SuppressKeyPress = true; } };
                buttons.Controls.Add(add); buttons.Controls.Add(remove); split.Panel1.Controls.Add(list); split.Panel1.Controls.Add(buttons); split.Panel2.Controls.Add(grid); page.Controls.Add(split); _tabs.TabPages.Add(page);
            }
            foreach (var pen in _head.Pens) _lists[0].Items.Add(pen);
            foreach (var position in _head.WindowPositions) _lists[1].Items.Add(position);
            foreach (var style in _head.WindowStyles) _lists[2].Items.Add(style);
            for (int i = 0; i < 3; i++) if (_lists[i].Items.Count > 0) _lists[i].SelectedIndex = 0;
            var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var ok = new Button { Text = L("Применить", "Apply"), AutoSize = true }; var cancel = new Button { Text = L("Отмена", "Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
            _assign.Text = L("Назначить выбранные значения выделенным репликам", "Assign selected values to selected cues");
            ok.Click += (s, e) =>
            {
                var ids = new[] { _head.Pens.Select(p => p.Id), _head.WindowPositions.Select(p => p.Id), _head.WindowStyles.Select(p => p.Id) };
                if (ids.Any(values => values.Any(id => id < 0) || values.Distinct().Count() != values.Count()))
                { MessageBox.Show(this, L("ID должны быть неотрицательными и уникальными внутри своей группы.", "IDs must be nonnegative and unique within their group.")); return; }
                PenId = (_lists[0].SelectedItem as YttPen)?.Id; PositionId = (_lists[1].SelectedItem as YttWindowPosition)?.Id; WindowStyleId = (_lists[2].SelectedItem as YttWindowStyle)?.Id;
                DialogResult = DialogResult.OK;
            };
            footer.Controls.AddRange(new Control[] { ok, cancel, _assign }); root.Controls.Add(_tabs, 0, 0); root.Controls.Add(footer, 0, 1); Controls.Add(root); CancelButton = cancel; UiUtil.FixFonts(this);
        }
        private static string L(string ru, string en) => ClassicAssistedText.L(ru, en);
    }
}
