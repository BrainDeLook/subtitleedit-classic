using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic;

internal static class TranslationLineBreaks
{
    private static readonly char[] ProtectedCharacters = ['<', '>', '{', '[', '♪', '♫', '\u00a0'];
    private static readonly Regex SpeakerMarker = new(@"(?:^|(?<= ))[-–—−](?= )");
    private static readonly Regex SpeakerBoundary = new(@"(?<=[.!?…]) (?=[-–—−] )");
    private static readonly Regex StyleWrapper = new(@"\A(?:[ \t]*</?[ibu]>)*[ \t]*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static string LanguageCode(string target)
    {
        if (target.StartsWith("Chinese", StringComparison.OrdinalIgnoreCase))
        {
            return "zh";
        }

        if (target.Length == 2 || target.Length > 3 && target[2] is '-' or '_')
        {
            return target.Substring(0, 2).ToLowerInvariant();
        }

        if (target.Length == 3 || target.Length > 4 && (target[3] == '_' || target[3] == '-'))
        {
            return Iso639Dash2LanguageCode.GetTwoLetterCodeFromThreeLetterCode(target.Substring(0, 3));
        }

        return Iso639Dash2LanguageCode.GetTwoLetterCodeFromEnglishName(target);
    }

    internal static string Restore(StrippedLine source, string translation, int maximumLength, string language = "")
    {
        if (string.IsNullOrWhiteSpace(source.Prefix) && string.IsNullOrWhiteSpace(source.Suffix))
        {
            return source.Restore(Repair(source.Text, translation, maximumLength, language));
        }

        var restored = source.Restore(translation);
        if (!source.HasWrappers || !source.HasSpeakerLabel && (!StyleWrapper.IsMatch(source.Prefix) || !StyleWrapper.IsMatch(source.Suffix)))
        {
            return restored;
        }

        // Verify that stripping the restored cue still finds the same whole-cue tags.
        var target = StrippedLine.StripForTranslation(restored);
        if (target.Prefix != source.Prefix || target.Suffix != source.Suffix)
        {
            return restored;
        }

        return target.Prefix + Repair(source.Text, target.Text, maximumLength, language) + target.Suffix;
    }

    internal static string PreserveDialogue(string source, string translation) =>
        Configuration.Settings.Tools.AutoBreakDashEarly ? DialogueMarkers.SpeakerPerLine(translation, source) ?? translation : translation;

    internal static string BreakTranslation(string source, string translation, string language) =>
        (Configuration.Settings.Tools.AutoBreakDashEarly ? DialogueMarkers.SpeakerPerLine(translation, source) : null) ??
        Utilities.AutoBreakLine(translation, language);

    internal static string Repair(string source, string translation, int maximumLength, string language = "")
    {
        var dialogue = DialogueMarkers.SpeakerPerLine(translation, source);
        if (dialogue != null)
        {
            return dialogue;
        }

        if (source.IndexOfAny(ProtectedCharacters) >= 0 ||
            translation.IndexOfAny(ProtectedCharacters) >= 0)
        {
            return translation;
        }

        var sourceLines = source.SplitToLines();
        var translatedLines = translation.SplitToLines();
        if (sourceLines.Count == translatedLines.Count)
        {
            return translation;
        }
        var flattened = Utilities.JoinSubtitleLines(translatedLines);
        string repaired = null;
        var sourceHasSpeakers = sourceLines.Any(StartsWithSpeakerMarker);
        if (sourceHasSpeakers)
        {
            if (sourceLines.All(HasExplicitSpeakerMarker) &&
                translatedLines.Count == 1 && HasExplicitSpeakerMarker(translation) &&
                SpeakerMarker.Matches(translation).Count == sourceLines.Count &&
                SpeakerBoundary.Matches(translation).Count == sourceLines.Count - 1)
            {
                repaired = SpeakerBoundary.Replace(translation, Environment.NewLine);
            }
        }
        else if (!translatedLines.Any(StartsWithSpeakerMarker))
        {
            if (sourceLines.Count == 1)
            {
                repaired = flattened;
            }
            else if (sourceLines.Count == 2 && translatedLines.Count == 1)
            {
                repaired = Utilities.AutoBreakLinePrivate(flattened, maximumLength, 0, language, true);
            }
        }

        if (repaired == null)
        {
            return translation;
        }

        var repairedLines = repaired.SplitToLines();
        // AutoBreakLine may normalize spaces, so accept only substitutions between spaces and line breaks.
        return repairedLines.Count == sourceLines.Count &&
            repairedLines.All(line => StartsWithSpeakerMarker(line) == sourceHasSpeakers) &&
            repairedLines.All(line => !string.IsNullOrWhiteSpace(line) && line.Length <= maximumLength) &&
            Utilities.JoinSubtitleLines(repairedLines) == flattened
            ? repaired
            : translation;
    }

    private static bool StartsWithSpeakerMarker(string line)
    {
        var trimmed = line.TrimStart();
        return trimmed.Length > 0 && trimmed[0] is '-' or '–' or '—' or '−';
    }

    private static bool HasExplicitSpeakerMarker(string line)
    {
        return line.Length > 2 && line[1] == ' ' && StartsWithSpeakerMarker(line);
    }
}
