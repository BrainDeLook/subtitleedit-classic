using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private void ShowClassicTeletextAlignmentPicker()
        {
            ReloadFromSourceView();
            var indices = SubtitleListview1.GetSelectedIndices();
            if (indices.Length == 0) return;
            using (var dialog = new ClassicTeletextAlignmentPicker(_subtitle.Paragraphs[indices[0]], indices.Length, SubtitleListview1.ColumnIndexTeletext >= 0))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                ApplyClassicTeletextAlignment(indices, dialog.Result);
                if (dialog.ShowTeletextColumn != (SubtitleListview1.ColumnIndexTeletext >= 0))
                {
                    var columns = CaptureClassicColumns();
                    columns.Single(p => p.Key == Nikse.SubtitleEdit.Controls.SubtitleListView.SubtitleColumn.Teletext.ToString()).Visible = dialog.ShowTeletextColumn;
                    try { ApplyClassicColumns(columns, true); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    { MessageBox.Show(this, ex.Message, dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                }
            }
        }

        private bool ApplyClassicTeletextAlignment(int[] indices, ClassicTeletextAlignment change)
        {
            var edits = indices.Select(index => new { Index = index, Cue = new Core.Common.Paragraph(_subtitle.Paragraphs[index]) }).Where(edit => change.Apply(edit.Cue)).ToArray();
            if (edits.Length == 0) return false;
            MakeHistoryForUndo(ClassicAssistedText.L("Выравнивание телетекста", "Teletext alignment"));
            foreach (var edit in edits)
            {
                var cue = _subtitle.Paragraphs[edit.Index];
                cue.Text = edit.Cue.Text; cue.MarginV = edit.Cue.MarginV;
                SubtitleListview1.SetTimeAndText(edit.Index, cue, _subtitle.GetParagraphOrDefault(edit.Index + 1));
            }
            RefreshSelectedParagraph(); UpdateSourceView(); audioVisualizer.Invalidate(); SetTitle();
            return true;
        }
    }
}
