// Adapted for .NET Framework from Subtitle Edit 5.5.0 (80fdaad).
using System;
using System.IO;
using System.Collections.Generic;
using Nikse.SubtitleEdit.Logic.SpellCheck;
namespace Nikse.SubtitleEdit.UiLogic.SpellCheck;
internal sealed class VoikkoSpellChecker : IDisposable
{
    private readonly VoikkoSpellCheck _checker;
    public static string GetMarkerFile(string folder) => Path.Combine(folder, "Voikko", "fi_FI.voikko");
    public static bool IsAvailable(string folder) => File.Exists(GetMarkerFile(folder)) && File.Exists(Path.Combine(AppContext.BaseDirectory, "libvoikko-1.dll"));
    private VoikkoSpellChecker(string folder) => _checker = new VoikkoSpellCheck(AppContext.BaseDirectory, Path.Combine(folder, "Voikko"));
    public static VoikkoSpellChecker TryCreate(string folder, out string error)
    {
        error = "";
        return new VoikkoSpellChecker(folder);
    }
    public bool Spell(string word) => _checker.Spell(word);
    public List<string> Suggest(string word) => _checker.Suggest(word);
    public void Dispose() => _checker.Dispose();
}
