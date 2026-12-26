using System;

namespace Nikse.SubtitleEdit.Logic;

internal static class SearchQuery
{
    public static string[] Tokenize(string text) =>
        text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

    public static bool Matches(string text, string[] tokens, bool allowTypos = false)
    {
        if (text == null)
        {
            return false;
        }

        foreach (var token in tokens)
        {
            if (text.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0 &&
                !(allowTypos && token.Length >= 4 && ContainsSimilarWord(text, token)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsSimilarWord(string text, string token)
    {
        var start = 0;
        while (start < text.Length)
        {
            if (!char.IsLetterOrDigit(text[start]))
            {
                start++;
                continue;
            }

            var end = start + 1;
            while (end < text.Length && char.IsLetterOrDigit(text[end]))
            {
                end++;
            }

            var word = text.AsSpan(start, end - start);
            if (IsWithinOneEdit(word, token))
            {
                return true;
            }

            start = end;
        }

        return false;
    }

    private static bool IsWithinOneEdit(ReadOnlySpan<char> word, ReadOnlySpan<char> token)
    {
        if (Math.Abs(word.Length - token.Length) > 1)
        {
            return false;
        }

        while (!word.IsEmpty && !token.IsEmpty &&
               char.ToUpperInvariant(word[0]) == char.ToUpperInvariant(token[0]))
        {
            word = word.Slice(1);
            token = token.Slice(1);
        }

        if (word.Length > token.Length)
        {
            return word.Slice(1).Equals(token, StringComparison.OrdinalIgnoreCase);
        }

        if (token.Length > word.Length)
        {
            return word.Equals(token.Slice(1), StringComparison.OrdinalIgnoreCase);
        }

        return word.IsEmpty ||
               word.Slice(1).Equals(token.Slice(1), StringComparison.OrdinalIgnoreCase) ||
               (word.Length >= 2 &&
                char.ToUpperInvariant(word[0]) == char.ToUpperInvariant(token[1]) &&
                char.ToUpperInvariant(word[1]) == char.ToUpperInvariant(token[0]) &&
                word.Slice(2).Equals(token.Slice(2), StringComparison.OrdinalIgnoreCase));
    }
}
