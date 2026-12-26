// Adapted for .NET Framework from Subtitle Edit 5.5.0 (80fdaad).
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace Nikse.SubtitleEdit.UiLogic.SpellCheck;

public class SpellCheckWord
{
    public int Index { get; set; }
    public string Text { get; set; } = string.Empty;
    public int Length => Text.Length;
}
