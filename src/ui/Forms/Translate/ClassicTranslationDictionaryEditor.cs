using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms.Translate
{
    internal sealed class ClassicTranslationDictionaryEditor : PositionAndSizeForm
    {
        private readonly DataGridView _grid;
        private readonly ComboBox _language;
        private readonly ComboBox _importLanguage;
        private readonly string _preferredSource;
        private bool _loading;
        private bool _dirty;
        private string _target;

        private static string L(string russian, string english) => ClassicLocalization.Text(russian, english);

        public ClassicTranslationDictionaryEditor(string target = null, string source = null)
        {
            UiUtil.PreInitialize(this);
            Text = L("Словари обработки перевода", "Translation post-processing dictionaries");
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(960, 510);
            MinimumSize = new Size(660, 360);
            _preferredSource = source;
            var languages = ClassicTranslationDictionary.Languages.ToArray();
            _language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100, AccessibleName = L("Язык перевода", "Target language") };
            _language.Items.AddRange(languages);
            _importLanguage = new ComboBox { Name = "classicDictionaryImportLanguage", DropDownStyle = ComboBoxStyle.DropDownList, Width = 100, AccessibleName = L("Исходный язык импорта", "Import source language") };
            var import = new Button { Name = "classicDictionaryImport", Text = L("Импорт правил…", "Import rules…"), AutoSize = true };
            var export = new Button { Name = "classicDictionaryExport", Text = L("Экспорт правил…", "Export rules…"), AutoSize = true };
            var header = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(6), WrapContents = true };
            header.Controls.AddRange(new Control[] {
                new Label { Text = _language.AccessibleName, AutoSize = true, Margin = new Padding(4, 8, 4, 4) }, _language,
                new Label { Text = _importLanguage.AccessibleName, AutoSize = true, Margin = new Padding(4, 8, 4, 4) }, _importLanguage, import, export });

            _grid = new DataGridView { Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersWidth = 40,
                SelectionMode = DataGridViewSelectionMode.CellSelect, AllowUserToResizeRows = false, BackgroundColor = SystemColors.Window };
            var sourceColumn = new DataGridViewComboBoxColumn { HeaderText = L("Язык", "Source language"), FillWeight = 45 };
            sourceColumn.Items.AddRange(languages);
            _grid.Columns.Add(sourceColumn);
            _grid.Columns.Add("source", L("Оригинал", "Source cue"));
            _grid.Columns.Add("draft", L("Черновик движка", "Engine draft"));
            _grid.Columns.Add("replacement", L("Готовая замена", "Replacement"));
            _grid.Columns.Add("suggestions", L("Варианты через |", "Suggestions separated by |"));
            _grid.Columns.Add("note", L("Примечание", "Note"));
            _grid.CellValueChanged += (_, _) => { if (!_loading) _dirty = true; };
            _grid.UserDeletedRow += (_, _) => _dirty = true;
            _grid.DefaultValuesNeeded += (_, args) => args.Row.Cells[0].Value = languages.FirstOrDefault(code => code != _target &&
                code.Equals(_preferredSource, StringComparison.OrdinalIgnoreCase)) ?? languages.First(code => code != _target);

            var save = new Button { Text = L("Сохранить", "Save"), AutoSize = true };
            var close = new Button { Text = LanguageSettings.Current.General.Close, AutoSize = true };
            var remove = new Button { Text = L("Удалить правило", "Delete rule"), AutoSize = true };
            var reset = new Button { Text = L("Восстановить встроенные", "Restore bundled rules"), AutoSize = true };
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(6), FlowDirection = FlowDirection.RightToLeft };
            footer.Controls.AddRange(new Control[] { close, save, remove, reset });
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(header, 0, 0);
            layout.Controls.Add(_grid, 0, 1);
            layout.Controls.Add(footer, 0, 2);
            Controls.Add(layout);

            save.Click += (_, _) => SaveRules();
            import.Click += (_, _) => ImportRules();
            export.Click += (_, _) => ExportRules();
            close.Click += (_, _) => Close();
            remove.Click += (_, _) =>
            {
                if (!_grid.EndEdit() || _grid.CurrentRow is not DataGridViewRow row || row.IsNewRow) return;
                if (_dirty && MessageBox.Show(this, L("Удалить правило и сохранить все изменения словаря?", "Delete the rule and save all dictionary changes?"),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

                if (SaveRules(row)) _grid.Rows.Remove(row);
            };
            reset.Click += (_, _) => { if (CanLeave()) { LoadRules(_target, false); _dirty = true; } };
            CancelButton = close;
            FormClosing += (_, args) => args.Cancel = !CanLeave();
            _language.SelectedIndexChanged += (_, _) =>
            {
                if (_loading) return;
                if (!CanLeave())
                {
                    _loading = true;
                    _language.SelectedItem = _target;
                    _loading = false;
                    return;
                }
                LoadRules((string)_language.SelectedItem, true);
            };
            _language.SelectedItem = languages.FirstOrDefault(code => code.Equals(target ?? "", StringComparison.OrdinalIgnoreCase)) ??
                L("ru", "en");
            UiUtil.FixFonts(this);
        }

        private bool CanLeave()
        {
            _grid.EndEdit();
            return !_dirty || MessageBox.Show(this, L("Отменить несохранённые изменения словаря?", "Discard unsaved dictionary changes?"), Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        private void LoadRules(string target, bool includeUserFile)
        {
            _target = target;
            var preferred = _importLanguage.SelectedItem as string ?? _preferredSource;
            var sources = ClassicTranslationDictionary.Languages.Where(code => code != target).ToArray();
            _importLanguage.Items.Clear();
            _importLanguage.Items.AddRange(sources);
            _importLanguage.SelectedItem = sources.FirstOrDefault(code => code.Equals(preferred, StringComparison.OrdinalIgnoreCase)) ??
                sources.FirstOrDefault(code => code == "en") ?? sources.First();
            try
            {
                var rules = ClassicTranslationDictionary.Read(target, includeUserFile ? ClassicTranslationDictionary.UserFolder : null);
                PopulateRules(rules);
                _dirty = false;
            }
            catch (Exception error) when (ClassicTranslationDictionary.IsFileError(error))
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (includeUserFile) LoadRules(target, false);
            }
        }

        private void PopulateRules(Dictionary<string, List<ClassicTranslationDictionary.Rule>> rules)
        {
            _loading = true;
            try
            {
                _grid.Rows.Clear();
                foreach (var group in rules)
                {
                    foreach (var rule in group.Value)
                    {
                        var index = _grid.Rows.Add(group.Key, rule.Source, rule.Draft, rule.Replacement, ClassicTranslationDictionaryFile.FormatSuggestions(rule.Suggestions), rule.Note);
                        _grid.Rows[index].Tag = rule;
                    }
                }
            }
            finally
            {
                _loading = false;
            }
        }

        private Dictionary<string, List<ClassicTranslationDictionary.Rule>> CurrentRules(DataGridViewRow excluded = null)
        {
            _grid.EndEdit();
            var rules = new Dictionary<string, List<ClassicTranslationDictionary.Rule>>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.IsNewRow || row == excluded) continue;
                var source = Convert.ToString(row.Cells[0].Value);
                if (!rules.TryGetValue(source, out var group)) rules.Add(source, group = new List<ClassicTranslationDictionary.Rule>());
                var replacement = Convert.ToString(row.Cells[3].Value).Trim();
                var optionsText = Convert.ToString(row.Cells[4].Value);
                var original = row.Tag as ClassicTranslationDictionary.Rule;
                var options = original != null && optionsText == ClassicTranslationDictionaryFile.FormatSuggestions(original.Suggestions)
                    ? original.Suggestions : ClassicTranslationDictionaryFile.ParseSuggestions(optionsText);
                group.Add(new ClassicTranslationDictionary.Rule
                {
                    Source = Convert.ToString(row.Cells[1].Value).Trim(), Draft = Convert.ToString(row.Cells[2].Value).Trim(),
                    Replacement = replacement.Length == 0 ? null : replacement,
                    Suggestions = options?.Length > 0 ? options : null,
                    Note = Convert.ToString(row.Cells[5].Value),
                });
            }
            return rules;
        }

        private bool SaveRules(DataGridViewRow excluded = null)
        {
            try
            {
                ClassicTranslationDictionary.Save(_target, CurrentRules(excluded), ClassicTranslationDictionary.UserFolder);
                _dirty = false;
                return true;
            }
            catch (Exception error) when (ClassicTranslationDictionary.IsFileError(error))
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        private void ImportRules()
        {
            using var dialog = new OpenFileDialog
            {
                Filter = L("Файлы словарей", "Translation dictionary files") + " (*.json;*.tsv;*.csv;*.txt)|*.json;*.tsv;*.csv;*.txt",
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                var imported = ClassicTranslationDictionaryFile.Read(dialog.FileName, (string)_importLanguage.SelectedItem);
                if (imported.Target != null && !imported.Target.Equals(_target, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this, string.Format(L("Язык перевода в файле — {0}. Выберите его в списке.", "The file targets {0}. Select that language first."), imported.Target),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var languages = ClassicTranslationDictionary.Languages.ToDictionary(code => code, StringComparer.OrdinalIgnoreCase);
                var valid = new List<ClassicTranslationDictionaryFile.Entry>();
                foreach (var entry in imported.Entries)
                {
                    if (languages.TryGetValue(entry.SourceLanguage, out var language) && language != _target && ClassicTranslationDictionary.IsValidRuleContent(_target, entry.Rule))
                        valid.Add(new ClassicTranslationDictionaryFile.Entry(language, entry.Rule));
                }
                if (valid.Count == 0)
                {
                    MessageBox.Show(this, L("В файле нет подходящих правил.", "No valid rules were found in the file."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var answer = System.Windows.Forms.MessageBox.Show(this, L("Заменить текущие правила?\n«Нет» — объединить с текущими, заменив совпадения.", "Replace the current rules?\nChoose No to merge and replace matching entries."),
                    Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (answer == DialogResult.Cancel) return;

                var existing = answer == DialogResult.Yes ? new Dictionary<string, List<ClassicTranslationDictionary.Rule>>(StringComparer.OrdinalIgnoreCase) : CurrentRules();
                var merged = ClassicTranslationDictionaryFile.Merge(existing, valid);
                PopulateRules(merged);
                _dirty = true;
                var message = string.Format(L("Принято правил: {0}. Пропущено: {1}.", "Accepted rules: {0}. Skipped: {1}."), valid.Count, imported.Entries.Count - valid.Count);
                MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception error) when (ClassicTranslationDictionary.IsFileError(error))
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ExportRules()
        {
            var rules = CurrentRules();
            if (rules.Count == 0)
            {
                MessageBox.Show(this, L("Нет правил для экспорта.", "There are no rules to export."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dialog = new SaveFileDialog
            {
                FileName = "translation-dictionary-" + _target,
                Filter = "JSON (*.json)|*.json|TSV (*.tsv)|*.tsv|CSV (*.csv)|*.csv",
                AddExtension = true,
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                ClassicTranslationDictionaryFile.Write(dialog.FileName, _target, rules);
            }
            catch (Exception error) when (ClassicTranslationDictionary.IsFileError(error))
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
