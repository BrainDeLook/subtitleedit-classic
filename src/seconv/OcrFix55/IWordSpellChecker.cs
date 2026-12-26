// Adapted for .NET Framework from Subtitle Edit 5.5.0 (80fdaad).
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Interfaces;

namespace Nikse.SubtitleEdit.UiLogic.SpellCheck;

public sealed class WordSpellCheckLanguage(string name, int languageId) { public string Name { get; } = name; public int LanguageId { get; } = languageId; }

/// <summary>
/// Abstraction over the optional MS Word spell-check backend so the spell-check manager (moving to
/// libuilogic) does not have to reference the Windows-COM <c>WordSpellCheck</c> type, which stays in
/// the UI project. The UI injects a concrete <c>WordSpellCheck</c> instance.
/// </summary>
public interface IWordSpellChecker : IDoSpell
{
    WordSpellCheckLanguage? CurrentLanguage { get; set; }
    bool Initialize();
    List<WordSpellCheckLanguage> GetInstalledLanguages();
    List<string> GetSuggestions(string word);
}
