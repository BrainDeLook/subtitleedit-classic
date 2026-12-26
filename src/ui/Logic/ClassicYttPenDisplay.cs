using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Nikse.SubtitleEdit.Logic
{
    /// <summary>Classic list/menu labels and localized duplicate names for YTT pens.</summary>
    public static class ClassicYttPenDisplay
    {
        public static string Description(YttPen pen)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(pen.Name)) parts.Add(pen.Name.Trim());
            if (pen.Bold == true) parts.Add(LanguageSettings.Current.General.Bold);
            if (pen.Italic == true) parts.Add(LanguageSettings.Current.General.Italic);
            if (pen.Underline == true) parts.Add(LanguageSettings.Current.General.Underline);
            if (pen.ForeColor != null) parts.Add(pen.ForeColor);
            if (pen.FontStyle > 0 && pen.FontStyle < YttPen.FontStyleNames.Length) parts.Add(YttPen.FontStyleNames[pen.FontStyle.Value]);
            if (pen.Size.HasValue && pen.Size != 100) parts.Add(Math.Round(YttPen.GetRealScale(pen.Size) * 100).ToString(CultureInfo.InvariantCulture) + "%");
            return parts.Count == 0 ? ClassicAssistedText.L("По умолчанию", "Default") : string.Join(", ", parts);
        }

        // WinForms interprets '&', while Avalonia interprets '_'. Underscores stay literal here.
        public static string MenuHeader(YttPen pen) => ListLabel(pen).Replace("&", "&&");

        public static string ListLabel(YttPen pen) => ClassicAssistedText.L("Стиль ", "Pen ") + pen.Id.ToString(CultureInfo.InvariantCulture) + " — " + Description(pen);

        public static YttPen Duplicate(YttPen source, int id, IEnumerable<string> takenNames)
        {
            var pen = source.Clone();
            pen.Id = id;
            pen.Name = string.IsNullOrWhiteSpace(pen.Name) ? null : pen.Name.Trim();
            if (pen.Name != null)
            {
                var copy = ClassicAssistedText.L("Копия", "Copy");
                var match = Regex.Match(pen.Name, "^(.*) \\(" + Regex.Escape(copy) + "(?: \\d+)?\\)$");
                var baseName = match.Success && match.Groups[1].Value.Length > 0 ? match.Groups[1].Value : pen.Name;
                var taken = new HashSet<string>(takenNames.Where(n => n != null).Select(n => n.Trim()), StringComparer.Ordinal);
                var candidate = baseName + " (" + copy + ")";
                for (var i = 2; taken.Contains(candidate); i++) candidate = baseName + " (" + copy + " " + i.ToString(CultureInfo.InvariantCulture) + ")";
                pen.Name = candidate;
            }
            return pen;
        }
    }
}
