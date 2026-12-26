using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Logic
{
    internal enum ClassicSourceTokenKind
    {
        Header, Key, Time, Value, Markup, Comment, Command, Special, Padding, Property, Number
    }

    internal static class ClassicSourceSyntax
    {
        private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
        private static readonly Regex Ass = new Regex(@"(?<header>^\s*\[[^\]]+\]\s*$)|(?<comment>^\s*;.*$)|(?<keyword>^(?:Dialogue|Comment|Style|Format)\s*:)|(?<property>^[A-Za-z][A-Za-z0-9 ]*)(?<colon>\s*:\s*)(?<propertyvalue>.*$)|(?<time>\d{1,2}:\d{2}:\d{2}\.\d{2})|(?<tag>\{\\[^}]*\})", Options);
        private static readonly Regex AssLayer = new Regex(@"^(?:Dialogue|Comment)\s*:\s*(?<layer>(?:Marked=)?-?\d+)\s*,", Options);
        private static readonly Regex AssNumber = new Regex(@"^[+-]?\d+(?:\.\d+)?$", Options);
        private static readonly Regex Json = new Regex(@"(?<key>""(?:\\.|[^""\\])*""(?=\s*:))|(?<value>""(?:\\.|[^""\\])*"")|(?<time>-?\d+(?:\.\d+)?(?:e[+\-]?\d+)?)|(?<key>\b(?:true|false|null)\b)|(?<tag>[{}\[\]:,])", Options);
        private static readonly Regex MicroDvd = new Regex(@"(?<time>\{\d+\})|(?<tag>\{[a-z]:[^}]*\}|\|)", Options);
        private static readonly Regex Scc = new Regex(@"(?<header>^Scenarist_SCC\s+\S+)|(?<time>^\d{2}:\d{2}:\d{2}[:;.,]\d{2})|(?<word>(?<=\s)[0-9a-f]{4}(?=\s|$))", Options);

        internal static bool Supports(string extension) => extension == ".ass" || extension == ".ssa" ||
            extension == ".json" || extension == ".sub" || extension == ".scc";

        internal static IEnumerable<(int Start, int Length, ClassicSourceTokenKind Kind)> Tokenize(string line, string extension)
        {
            var regex = extension switch
            {
                ".ass" or ".ssa" => Ass,
                ".json" => Json,
                ".sub" => MicroDvd,
                ".scc" => Scc,
                _ => null,
            };
            if (regex == null) yield break;

            if (regex == Ass)
            {
                var layer = AssLayer.Match(line).Groups["layer"];
                if (layer.Success) yield return (layer.Index, layer.Length, ClassicSourceTokenKind.Number);
            }

            for (var match = regex.Match(line); match.Success; match = match.NextMatch())
            {
                if (match.Groups["word"].Success)
                {
                    if (TryClassifyScc(match.Value, out var kind)) yield return (match.Index, match.Length, kind);
                    continue;
                }

                var property = match.Groups["property"];
                if (property.Success)
                {
                    yield return (property.Index, property.Length, ClassicSourceTokenKind.Property);
                    var value = match.Groups["propertyvalue"];
                    if (value.Length > 0) yield return (value.Index, value.Length,
                        AssNumber.IsMatch(value.Value) ? ClassicSourceTokenKind.Number : ClassicSourceTokenKind.Value);
                    continue;
                }

                var type = match.Groups["header"].Success ? ClassicSourceTokenKind.Header :
                    (match.Groups["key"].Success || match.Groups["keyword"].Success) ? ClassicSourceTokenKind.Key :
                    match.Groups["time"].Success ? ClassicSourceTokenKind.Time :
                    match.Groups["value"].Success ? ClassicSourceTokenKind.Value :
                    match.Groups["comment"].Success ? ClassicSourceTokenKind.Comment : ClassicSourceTokenKind.Markup;
                yield return (match.Index, match.Length, type);
            }
        }

        private static bool TryClassifyScc(string hex, out ClassicSourceTokenKind kind)
        {
            var word = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var first = word >> 8 & 0x7f;
            var second = word & 0x7f;
            var code = first & 0x77;
            var range = second >= 0x20 && second <= 0x2f;
            if (first == 0 && second == 0) kind = ClassicSourceTokenKind.Padding;
            else if (first < 0x10 || first >= 0x20) { kind = default; return false; }
            else if (((code == 0x14 || code == 0x15) && range) ||
                (code == 0x17 && second >= 0x21 && second <= 0x23)) kind = ClassicSourceTokenKind.Command;
            else if ((code == 0x10 || code == 0x11 || code == 0x17) && range) kind = ClassicSourceTokenKind.Key;
            else if ((code == 0x11 && second >= 0x30 && second <= 0x3f) ||
                ((code == 0x12 || code == 0x13) && second >= 0x20 && second <= 0x3f)) kind = ClassicSourceTokenKind.Special;
            else if (second >= 0x40) kind = ClassicSourceTokenKind.Header;
            else { kind = default; return false; }
            return true;
        }
    }
}
