// Adapted for .NET Framework from Subtitle Edit 5.5.0 (80fdaad).
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace Nikse.SubtitleEdit.UiLogic.Ocr.FixEngine;

public class OcrFixLineResult
{
    public int LineIndex { get; set; }
    public List<OcrFixLinePartResult> Words { get; set; } = new();
    public ReplacementUsedItem ReplacementUsed { get; set; } = new();

    public OcrFixLineResult()
    {
    }

    public OcrFixLineResult(int index, string text)
    {
        LineIndex = index;
        Words = new List<OcrFixLinePartResult> { new() { Word = text, IsSpellCheckedOk = null } };
    }

    // Formatting must not run the OCR correction engine again: that can change the user's text.
    public OcrFixLineResult WithFormatting(int index, string tag, bool apply)
    {
        var start = $"<{tag}>";
        var end = $"</{tag}>";
        var result = new OcrFixLineResult { LineIndex = index, ReplacementUsed = ReplacementUsed };
        var position = apply ? start.Length : 0;
        foreach (var part in Words)
        {
            var display = string.IsNullOrEmpty(part.FixedWord) ? part.Word : part.FixedWord;
            var text = System.Text.RegularExpressions.Regex.Replace(display, System.Text.RegularExpressions.Regex.Escape(start) + "|" + System.Text.RegularExpressions.Regex.Escape(end), "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (text.Length == 0)
            {
                continue;
            }

            var copy = part.CopyAt(position);
            if (text != display)
            {
                // Unchecked lines can be a single part containing both text and tags.
                copy.Word = text;
                copy.FixedWord = string.Empty;
            }

            result.Words.Add(copy);
            position += text.Length;
        }

        if (apply && result.Words.Count > 0)
        {
            result.Words.Insert(0, new OcrFixLinePartResult { Word = start, LinePartType = OcrFixLinePartType.Tag });
            result.Words.Add(new OcrFixLinePartResult { Word = end, LinePartType = OcrFixLinePartType.Tag, WordIndex = position });
        }

        return result;
    }

    public string GetText()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var w in Words)
        {
            sb.Append(string.IsNullOrEmpty(w.FixedWord) ? w.Word : w.FixedWord);
        }

        return sb.ToString();
    }
}