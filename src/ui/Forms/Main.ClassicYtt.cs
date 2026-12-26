using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private bool _classicYttMenusInitialized;

        private void InitializeClassicYttMenus()
        {
            if (_classicYttMenusInitialized) return;
            _classicYttMenusInitialized = true;
            var linePen = new ToolStripMenuItem { Name = "classicYttLinePen", Text = ClassicAssistedText.L("YouTube: стиль выбранных реплик", "YouTube: selected cues' pen"), Visible = false };
            var textPen = new ToolStripMenuItem { Name = "classicYttTextPen", Text = ClassicAssistedText.L("YouTube: стиль выделенного текста", "YouTube: selected text's pen"), Visible = false };
            contextMenuStripListView.Items.Add(linePen); contextMenuStripTextBoxListView.Items.Add(textPen);
            contextMenuStripListView.Opening += (s, e) =>
            {
                linePen.Visible = GetCurrentSubtitleFormat() is YouTubeTimedText;
                linePen.Enabled = SubtitleListview1.SelectedIndices.Count > 0;
                if (!linePen.Visible) return;
                linePen.DropDownItems.Clear();
                var defaultPen = new ToolStripMenuItem(ClassicAssistedText.L("По умолчанию", "Default"));
                defaultPen.Click += (sender, args) => ApplyClassicYttLinePen(null);
                linePen.DropDownItems.Add(defaultPen);
                foreach (var pen in YttHead.Parse(_subtitle.Header).Pens.Where(p => p.Id != 0).OrderBy(p => p.Id))
                {
                    var id = pen.Id;
                    var item = new ToolStripMenuItem(ClassicYttPenDisplay.MenuHeader(pen));
                    item.Click += (sender, args) => ApplyClassicYttLinePen(id);
                    linePen.DropDownItems.Add(item);
                }
            };
            contextMenuStripTextBoxListView.Opening += (s, e) =>
            {
                var textBox = GetFocusedTextBox();
                textPen.Visible = GetCurrentSubtitleFormat() is YouTubeTimedText && ReferenceEquals(textBox, textBoxListViewText);
                textPen.Enabled = textBox.SelectionLength > 0;
                if (!textPen.Visible) return;
                textPen.DropDownItems.Clear();
                foreach (var pen in YttHead.Parse(_subtitle.Header).Pens.Where(p => p.Id != 0).OrderBy(p => p.Id))
                {
                    var id = pen.Id;
                    var item = new ToolStripMenuItem(ClassicYttPenDisplay.MenuHeader(pen));
                    item.Click += (sender, args) => textBox.SelectedText = "<s p=\"" + id.ToString(CultureInfo.InvariantCulture) + "\">" + textBox.SelectedText + "</s>";
                    textPen.DropDownItems.Add(item);
                }
            };
        }

        private void ApplyClassicYttLinePen(int? id)
        {
            var indices = SubtitleListview1.GetSelectedIndices();
            var value = id?.ToString(CultureInfo.InvariantCulture);
            if (indices.Length == 0 || indices.All(i => _subtitle.Paragraphs[i].Extra == value)) return;
            MakeHistoryForUndo(ClassicAssistedText.L("Изменение стиля YouTube", "Change YouTube pen"));
            foreach (var index in indices) _subtitle.Paragraphs[index].Extra = value;
            SaveSubtitleListviewIndices(); SubtitleListview1.Fill(_subtitle, _subtitleOriginal); RestoreSubtitleListviewIndices();
            RefreshSelectedParagraph(); UpdateSourceView(); SetTitle(); mediaPlayer.LastParagraph = null;
            UiUtil.ShowSubtitle(_subtitle, mediaPlayer, GetCurrentSubtitleFormat());
        }
    }
}
