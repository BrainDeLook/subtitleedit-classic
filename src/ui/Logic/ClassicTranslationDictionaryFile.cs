using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic;

internal static class ClassicTranslationDictionaryFile
{
    internal sealed class Entry
    {
        public string SourceLanguage { get; }
        public ClassicTranslationDictionary.Rule Rule { get; }

        public Entry(string sourceLanguage, ClassicTranslationDictionary.Rule rule)
        {
            SourceLanguage = sourceLanguage;
            Rule = rule;
        }
    }

    private enum Column
    {
        Language, Source, Draft, Replacement, Suggestions, Note,
    }

    private static readonly Dictionary<string, Column> Header = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Source language"] = Column.Language,
        ["source_language"] = Column.Language,
        ["language"] = Column.Language,
        ["Source"] = Column.Source,
        ["source cue"] = Column.Source,
        ["Engine translation"] = Column.Draft,
        ["draft"] = Column.Draft,
        ["Replacement"] = Column.Replacement,
        ["output"] = Column.Replacement,
        ["Suggestions"] = Column.Suggestions,
        ["Note"] = Column.Note,
    };

    public static (string Target, List<Entry> Entries) Read(string fileName, string defaultSourceLanguage)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension == ".json")
        {
            ClassicGlossaryFile.EnsureImportSize(fileName);
            using var stream = File.OpenRead(fileName);
            var data = ClassicTranslationDictionary.ReadFile(stream);
            return (data.Target, data.Rules.SelectMany(group => group.Value.Select(rule => new Entry(group.Key, rule))).ToList());
        }

        var text = ClassicGlossaryFile.ReadText(fileName).TrimStart('\uFEFF');
        var separator = extension == ".csv" ? ClassicGlossaryFile.DetectCsvSeparator(text) : '\t';
        var rows = ClassicGlossaryFile.SplitRows(text, separator, quoted: true)
            .Where(row => row.Any(cell => !string.IsNullOrWhiteSpace(cell))).ToList();
        var columns = new Dictionary<Column, int>
        {
            [Column.Source] = 0, [Column.Draft] = 1, [Column.Replacement] = 2, [Column.Note] = 3,
        };
        if (rows.Count > 0)
        {
            var header = new Dictionary<Column, int>();
            for (var i = 0; i < rows[0].Count; i++)
            {
                if (Header.TryGetValue(rows[0][i].Trim(), out var column) && !header.ContainsKey(column)) header.Add(column, i);
            }
            if (header.ContainsKey(Column.Source) && header.ContainsKey(Column.Draft))
            {
                columns = header;
                rows.RemoveAt(0);
            }
        }

        var entries = new List<Entry>();
        foreach (var row in rows)
        {
            string Cell(Column column) => columns.TryGetValue(column, out var index) && index < row.Count ? row[index].Trim() : string.Empty;
            var source = Cell(Column.Source);
            if (source.StartsWith("#", StringComparison.Ordinal)) continue;

            var language = Cell(Column.Language);
            var replacement = Cell(Column.Replacement);
            var suggestions = ParseSuggestions(Cell(Column.Suggestions));
            entries.Add(new Entry(language.Length > 0 ? language.Replace('_', '-') : defaultSourceLanguage, new ClassicTranslationDictionary.Rule
            {
                Source = source,
                Draft = Cell(Column.Draft),
                Replacement = replacement.Length == 0 ? null : replacement,
                Suggestions = replacement.Length > 0 || suggestions.Length == 0 ? null : suggestions,
                Note = Cell(Column.Note),
            }));
        }
        return (null, entries);
    }

    public static void Write(string fileName, string target, Dictionary<string, List<ClassicTranslationDictionary.Rule>> rules)
    {
        ClassicTranslationDictionary.Validate(target, rules);
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension == ".json")
        {
            ClassicTranslationDictionary.WriteFile(fileName, target, rules);
            return;
        }

        var delimiter = extension == ".csv" ? ',' : '\t';
        var text = new StringBuilder();
        string Quote(string field)
        {
            field = field ?? string.Empty;
            return field.IndexOfAny(new[] { delimiter, '"', '\r', '\n' }) >= 0 || field != field.Trim()
                ? "\"" + field.Replace("\"", "\"\"") + "\""
                : field;
        }
        void Row(params string[] cells) => text.AppendLine(string.Join(delimiter.ToString(), cells.Select(Quote)));

        Row("Source language", "Source", "Engine translation", "Replacement", "Suggestions", "Note");
        foreach (var group in rules)
        {
            foreach (var rule in group.Value)
                Row(group.Key, rule.Source, rule.Draft, rule.Replacement, FormatSuggestions(rule.Suggestions), rule.Note);
        }
        File.WriteAllText(fileName, text.ToString(), new UTF8Encoding(true));
    }

    public static Dictionary<string, List<ClassicTranslationDictionary.Rule>> Merge(
        Dictionary<string, List<ClassicTranslationDictionary.Rule>> existing, IEnumerable<Entry> added)
    {
        var entries = new Dictionary<(string Language, string Source, string Draft), Entry>();
        foreach (var group in existing)
        {
            foreach (var rule in group.Value)
                entries[ClassicTranslationDictionary.RuleKey(group.Key, rule)] = new Entry(group.Key, rule);
        }
        foreach (var entry in added)
            entries[ClassicTranslationDictionary.RuleKey(entry.SourceLanguage, entry.Rule)] = entry;
        return entries.Values.GroupBy(entry => entry.SourceLanguage, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Select(entry => entry.Rule).ToList(), StringComparer.OrdinalIgnoreCase);
    }

    internal static string FormatSuggestions(string[] suggestions) => suggestions == null ? string.Empty : string.Join(" | ", suggestions);

    internal static string[] ParseSuggestions(string text) =>
        text.Split('|').Select(item => item.Trim()).Where(item => item.Length > 0).ToArray();
}
