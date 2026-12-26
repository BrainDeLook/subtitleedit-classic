// Adapted for .NET Framework from Subtitle Edit 5.5.0 (80fdaad).
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

namespace Nikse.SubtitleEdit.UiLogic.Ocr.FixEngine;

[DebuggerDisplay("'{Word}' - {LinePartType} - pos {WordIndex} - spellcheck: {IsSpellCheckedOk}")]
public class OcrFixLinePartResult
{
    internal OcrFixLinePartResult CopyAt(int index)
    {
        var copy = (OcrFixLinePartResult)MemberwiseClone();
        copy.WordIndex = index;
        return copy;
    }

    public OcrFixLinePartType LinePartType { get; set; }
    public int WordIndex { get; set; }
    public string Word { get; set; } = string.Empty;
    public string FixedWord { get; set; } = string.Empty;
    public bool? IsSpellCheckedOk { get; set; }
    public List<string> Suggestions { get; set; } = new();
    public bool GuessUsed { get; internal set; }
    public ReplacementUsedItem ReplacementUsed { get; internal set; } = new();
}