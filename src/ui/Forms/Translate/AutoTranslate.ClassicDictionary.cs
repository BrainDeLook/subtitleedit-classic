using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms.Translate
{
    public sealed partial class AutoTranslate
    {
        private sealed class DictionaryMatch
        {
            public int Index { get; }
            public string Draft { get; }
            public ClassicTranslationDictionary.Rule Rule { get; }
            public string Choice { get; set; }
            public string Displayed { get; set; }
            public bool Checked { get; set; }

            public DictionaryMatch(int index, string draft, ClassicTranslationDictionary.Rule rule)
            {
                Index = index;
                Draft = draft;
                Rule = rule;
                Choice = rule.Choices[0];
                Displayed = draft;
                Checked = rule.Replacement != null;
            }
        }

        private readonly Dictionary<int, DictionaryMatch> _dictionaryMatches = new();
        private ClassicTranslationDictionary.CueRules _translationRules;
        private FlowLayoutPanel _dictionaryDock;
        private CheckBox _useDictionary;
        private Button _reviewDictionary;

        private static string DictionaryText(string russian, string english) => ClassicLocalization.Text(russian, english);

        private void InitializeTranslationDictionary()
        {
            if (!Configuration.Settings.Tools.AutoTranslateShowDictionary) return;

            _dictionaryDock = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false, Left = subtitleListViewSource.Left, Top = buttonStrategy.Top - 2,
                Anchor = AnchorStyles.Left | AnchorStyles.Bottom, Name = "classicTranslationDictionary" };
            _useDictionary = new CheckBox { Text = DictionaryText("Словарь перевода", "Translation dictionary"), AutoSize = true,
                Margin = new Padding(3, 7, 5, 3), Checked = Configuration.Settings.Tools.AutoTranslateUseDictionary };
            var edit = new Button { Text = DictionaryText("Правила…", "Rules…"), AutoSize = true };
            _reviewDictionary = new Button { AutoSize = true };
            _dictionaryDock.Controls.AddRange(new Control[] { _useDictionary, edit, _reviewDictionary });
            Controls.Add(_dictionaryDock);
            _dictionaryDock.BringToFront();
            _useDictionary.CheckedChanged += (_, _) =>
            {
                Configuration.Settings.Tools.AutoTranslateUseDictionary = _useDictionary.Checked;
                foreach (var match in _dictionaryMatches.Values)
                {
                    var paragraph = TranslatedSubtitle.Paragraphs[match.Index];
                    if (paragraph.Text != match.Displayed) continue;
                    match.Displayed = _useDictionary.Checked ? match.Choice : match.Draft;
                    paragraph.Text = match.Displayed;
                }
                RefreshDictionaryTranslation();
            };
            edit.Click += (_, _) =>
            {
                var source = comboBoxSource.SelectedItem as TranslationPair;
                var target = comboBoxTarget.SelectedItem as TranslationPair;
                using var editor = new ClassicTranslationDictionaryEditor(target == null ? null : ClassicTranslationDictionary.Language(target),
                    source == null ? null : ClassicTranslationDictionary.Language(source));
                editor.ShowDialog(this);
            };
            _reviewDictionary.Click += (_, _) => ReviewDictionaryMatches();
            RefreshDictionaryButton();
        }

        private void StartDictionaryTranslation(TranslationPair source, TranslationPair target)
        {
            if (_dictionaryDock == null) return;
            _translationRules = ClassicTranslationDictionary.ForPair(source, target);
            _dictionaryDock.Enabled = false;
        }

        private void ApplyDictionaryDraft(int index)
        {
            if (_translationRules == null) return;
            _dictionaryMatches.Remove(index);
            var paragraph = TranslatedSubtitle.Paragraphs[index];
            var rule = ClassicTranslationDictionary.Match(_translationRules, _subtitle.Paragraphs[index].Text, paragraph.Text);
            if (rule == null) return;
            var match = new DictionaryMatch(index, paragraph.Text, rule);
            if (_useDictionary.Checked) paragraph.Text = match.Displayed = match.Choice;
            _dictionaryMatches.Add(index, match);
        }

        private void EndDictionaryTranslation()
        {
            if (_dictionaryDock == null) return;
            _dictionaryDock.Enabled = true;
            _translationRules = null;
            RefreshDictionaryButton();
        }

        private void RefreshDictionaryButton()
        {
            var needsReview = _dictionaryMatches.Values.Count(match => !match.Checked && match.Displayed == TranslatedSubtitle.Paragraphs[match.Index].Text);
            _reviewDictionary.Enabled = _useDictionary.Checked && _dictionaryMatches.Values.Any(match => match.Displayed == TranslatedSubtitle.Paragraphs[match.Index].Text);
            _reviewDictionary.Text = needsReview == 0 ? DictionaryText("Проверить…", "Review…") :
                DictionaryText("Проверить ({0})…", "Review ({0})…").Replace("{0}", needsReview.ToString());
        }

        private void RefreshDictionaryTranslation()
        {
            var selection = subtitleListViewTarget.SelectedIndices.Cast<int>().ToArray();
            subtitleListViewTarget.Fill(TranslatedSubtitle, null);
            foreach (var index in selection) subtitleListViewTarget.Items[index].Selected = true;
            RefreshDictionaryButton();
        }

        private void ReviewDictionaryMatches()
        {
            using var form = new PositionAndSizeForm { Text = DictionaryText("Проверка правок словаря", "Review dictionary changes"),
                StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(850, 400), MinimumSize = new Size(650, 320) };
            UiUtil.PreInitialize(form);
            var rows = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
            rows.Columns.Add("line", "#");
            rows.Columns[0].FillWeight = 18;
            rows.Columns.Add("source", DictionaryText("Оригинал", "Source cue"));
            rows.Columns.Add("draft", DictionaryText("Черновик движка", "Engine draft"));
            rows.Columns.Add("result", DictionaryText("Текущий перевод", "Current translation"));
            rows.Columns.Add("status", DictionaryText("Статус", "Status"));
            rows.Columns[4].FillWeight = 50;
            var choices = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 245, AccessibleName = DictionaryText("Варианты перевода", "Translation suggestions") };
            var use = new Button { AutoSize = true, Text = DictionaryText("Принять вариант", "Use suggestion") };
            var undo = new Button { AutoSize = true, Text = DictionaryText("Вернуть черновик", "Restore draft") };
            var close = new Button { AutoSize = true, Text = LanguageSettings.Current.General.Close };
            var note = new Label { Dock = DockStyle.Bottom, Height = 30, AutoEllipsis = true, Padding = new Padding(6) };
            var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = true, Padding = new Padding(4) };
            actions.Controls.AddRange(new Control[] { choices, use, undo, close });
            form.Controls.AddRange(new Control[] { rows, note, actions });
            foreach (var match in _dictionaryMatches.Values.OrderBy(item => item.Index))
            {
                if (match.Displayed != TranslatedSubtitle.Paragraphs[match.Index].Text) continue;
                var row = rows.Rows[rows.Rows.Add(match.Index + 1, _subtitle.Paragraphs[match.Index].Text, match.Draft, match.Displayed, Status(match))];
                row.Tag = match;
            }

            string Status(DictionaryMatch match) => match.Checked ? DictionaryText("Проверено", "Checked") : DictionaryText("Проверить", "To review");
            void SelectRule()
            {
                choices.Items.Clear();
                if (!(rows.CurrentRow?.Tag is DictionaryMatch match)) return;
                choices.Items.AddRange(match.Rule.Choices.Cast<object>().ToArray());
                choices.SelectedItem = match.Displayed;
                if (choices.SelectedIndex < 0) choices.SelectedIndex = 0;
                note.Text = match.Rule.Note ?? string.Empty;
            }
            void Accept(bool restore)
            {
                if (!(rows.CurrentRow?.Tag is DictionaryMatch match) || (!restore && choices.SelectedItem == null)) return;
                match.Choice = restore ? match.Draft : (string)choices.SelectedItem;
                match.Displayed = match.Choice;
                match.Checked = true;
                TranslatedSubtitle.Paragraphs[match.Index].Text = match.Displayed;
                rows.CurrentRow.Cells[3].Value = match.Displayed;
                rows.CurrentRow.Cells[4].Value = Status(match);
            }
            rows.SelectionChanged += (_, _) => SelectRule();
            use.Click += (_, _) => Accept(false);
            undo.Click += (_, _) => Accept(true);
            close.Click += (_, _) => form.Close();
            form.CancelButton = close;
            SelectRule();
            UiUtil.FixFonts(form);
            form.ShowDialog(this);
            RefreshDictionaryTranslation();
        }
    }
}
