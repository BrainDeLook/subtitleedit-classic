using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.Tts
{
    public sealed partial class TextToSpeech
    {
        private readonly Dictionary<string, string> _spokenTextOverrides = new Dictionary<string, string>(StringComparer.Ordinal);

        internal string SpokenTextOverride(Paragraph paragraph) => _spokenTextOverrides.TryGetValue(paragraph.Id, out var value) ? value : null;

        internal void SetSpokenTextOverride(Paragraph paragraph, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                _spokenTextOverrides.Remove(paragraph.Id);
            }
            else
            {
                _spokenTextOverrides[paragraph.Id] = value.Trim();
            }
        }

        private static string CleanSpokenText(string text) =>
            Utilities.UnbreakLine(HtmlUtil.RemoveHtmlTags(text ?? string.Empty, true));

        private void MergeSpokenTextOverrides(ISet<int> merges)
        {
            if (_spokenTextOverrides.Count == 0) return;
            var paragraphs = _subtitle.Paragraphs;
            for (var i = 0; i < paragraphs.Count; i++)
            {
                if (!merges.Contains(i)) continue;
                var first = paragraphs[i];
                var usesOverride = SpokenTextOverride(first) != null;
                var parts = new List<string> { SpokenTextOverride(first) ?? CleanSpokenText(first.Text) };
                while (i + 1 < paragraphs.Count && merges.Contains(i))
                {
                    var next = paragraphs[++i];
                    var spoken = SpokenTextOverride(next);
                    usesOverride |= spoken != null;
                    parts.Add(spoken ?? CleanSpokenText(next.Text));
                    _spokenTextOverrides.Remove(next.Id);
                }
                if (usesOverride) SetSpokenTextOverride(first, Utilities.UnbreakLine(string.Join(Environment.NewLine, parts)));
            }
        }

        private void EditSpokenText()
        {
            if (SpeechWorkIsActive) return;
            SynchronizeMainSubtitle();
            if (_subtitle.Paragraphs.Count == 0) return;

            using var dialog = new Form
            {
                Text = CL("Текст для озвучки", "Spoken text"),
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(820, 465),
                MinimumSize = new Size(620, 350),
                ShowInTaskbar = false,
            };
            UiUtil.PreInitialize(dialog);
            var grid = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
                HideSelection = false, AccessibleName = CL("Реплики субтитров", "Subtitle cues"),
            };
            grid.Columns.Add("#", 60);
            grid.Columns.Add(CL("Начало", "Start"), 120);
            grid.Columns.Add(LanguageSettings.Current.General.Text, 615);
            var paragraphs = _subtitle.Paragraphs;
            var draft = paragraphs.Select(SpokenTextOverride).ToArray();
            grid.BeginUpdate();
            foreach (var paragraph in paragraphs)
            {
                grid.Items.Add(new ListViewItem(new[]
                {
                    paragraph.Number.ToString(), paragraph.StartTime.ToString(), CleanSpokenText(paragraph.Text),
                }));
            }
            grid.EndUpdate();

            var label = new Label
            {
                Text = CL("Текст для озвучки выбранной реплики. Пустое поле использует текст субтитра.",
                    "Spoken text for the selected cue. Leave empty to use the subtitle text."),
                AutoSize = true,
            };
            var edit = new TextBox
            {
                Name = "spokenTextInput", AccessibleName = dialog.Text, Dock = DockStyle.Fill,
                Multiline = true, ScrollBars = ScrollBars.Vertical,
            };
            var ok = new Button { Text = LanguageSettings.Current.General.Ok, AutoSize = true, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, AutoSize = true, DialogResult = DialogResult.Cancel };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 1, RowCount = 4 };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(grid, 0, 0);
            root.Controls.Add(label, 0, 1);
            root.Controls.Add(edit, 0, 2);
            root.Controls.Add(buttons, 0, 3);
            dialog.Controls.Add(root);
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
            var active = -1;
            grid.SelectedIndexChanged += (_, _) =>
            {
                if (active >= 0) draft[active] = edit.Text;
                active = grid.SelectedIndices.Count > 0 ? grid.SelectedIndices[0] : -1;
                edit.Enabled = active >= 0;
                edit.Text = active >= 0 ? draft[active] : string.Empty;
            };
            var start = Math.Max(0, Math.Min(paragraphs.Count - 1, ResolvePlaybackIndex()));
            dialog.Shown += (_, _) =>
            {
                grid.Items[start].Selected = true;
                grid.Items[start].EnsureVisible();
                edit.Focus();
            };
            UiUtil.FixFonts(dialog);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (active >= 0) draft[active] = edit.Text;
            for (var i = 0; i < paragraphs.Count; i++) SetSpokenTextOverride(paragraphs[i], draft[i]);
        }
    }
}
