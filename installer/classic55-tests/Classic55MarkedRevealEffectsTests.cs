// Adapted pinned upstream 5.5 beta8 effect behavior; public Classic adapters.
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic.ClassicEffects;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Classic54Tests;

/// <summary>
/// Reveal effects on speech-to-text style input: one line per word with the active word
/// underlined, and lines with no marked word for the pauses.
/// </summary>
public class Classic55MarkedRevealEffectsTests
{
    private static readonly string Header = AdvancedSubStationAlpha.DefaultHeader;

    private static SubtitleLineViewModel Line(string text, double start, double end) =>
        new() { Text = text, StartTime = TimeSpan.FromSeconds(start), EndTime = TimeSpan.FromSeconds(end) };

    // pause, "Hi", pause, "there"
    private static List<SubtitleLineViewModel> Sequence() => new()
    {
        Line("Hi there", 9, 10),
        Line("<u>Hi</u> there", 10, 11),
        Line("Hi there", 11, 12),
        Line("Hi <u>there</u>", 12, 13),
    };





    [Fact]
    public void Typewriter_TypesOnlyTheMarkedWordWithinItsLine()
    {
        var result = new AdvancedEffectTypewriter().ApplyEffect(Header, Sequence(), 1920, 1080, null);

        // "Hi" = 2 steps, pause = 1, "there" = 5; the first pause shows nothing
        Assert.Equal(8, result.Count);
        Assert.Equal(new[] { "H", "Hi", "Hi", "Hi t", "Hi th", "Hi the", "Hi ther", "Hi there" }, result.Select(r => r.Text));
        Assert.Equal(TimeSpan.FromSeconds(10), result[0].StartTime);
        Assert.Equal(TimeSpan.FromSeconds(13), result[result.Count - 1].EndTime);
        Assert.All(result, r => Assert.DoesNotContain("<u>", r.Text));
    }

    [Fact]
    public void TypewriterWithHighlight_PauseHasNoGlowingCharacter()
    {
        var result = new AdvancedEffectTypewriterWithHighlight().ApplyEffect(Header, Sequence(), 1920, 1080, null);

        var pause = result.Single(r => r.StartTime == TimeSpan.FromSeconds(11));
        Assert.Equal("{\\r}Hi", pause.Text);
        Assert.EndsWith("{\\bord3\\blur8\\3c&HFFFFFF&\\1c&HFFFFFF&}e", result[result.Count - 1].Text);
    }

    [Fact]
    public void ScrambleReveal_KeepsPlaceholdersAcrossLines()
    {
        var result = new AdvancedEffectScrambleReveal().ApplyEffect(Header, Sequence(), 1920, 1080, null);

        Assert.Equal(9, result.Count); // pause 1 + "Hi" 2 + pause 1 + "there" 5
        Assert.Equal(result[0].Text.Substring(3), result[1].Text.Substring(3)); // "there" stays scrambled the same way
        Assert.StartsWith("Hi ", result[3].Text);
        Assert.Equal("Hi there", result[result.Count - 1].Text);
    }

    [Fact]
    public void Karaoke_ColorsOnlyTheMarkedWord()
    {
        var result = new AdvancedEffectKaraoke().ApplyEffect(Header, Sequence(), 1920, 1080, null);

        Assert.Equal(9, result.Count);
        Assert.Equal("{\\1c&H808080&}Hi there", result[0].Text);
        Assert.Equal("{\\1c&HFFFFFF&}Hi{\\1c&H808080&} there", result[3].Text);
    }

    [Fact]
    public void WordByWord_ShowsWordsThroughTheMarkedOne()
    {
        var result = new AdvancedEffectWordByWord().ApplyEffect(Header, Sequence(), 1920, 1080, null);

        Assert.Equal(new[] { "Hi", "Hi", "Hi there" }, result.Select(r => r.Text));
        Assert.Equal(TimeSpan.FromSeconds(10), result[0].StartTime);
    }

    [Fact]
    public void WordFlip3D_FlipsOnlyTheMarkedWord()
    {
        var result = new AdvancedEffectWordFlip3D().ApplyEffect(Header, Sequence(), 1920, 1080, null);

        Assert.Equal(3, result.Count); // the first pause has nothing to show
        Assert.Equal(TimeSpan.FromSeconds(10), result[0].StartTime);
        Assert.Equal(TimeSpan.FromSeconds(11), result[0].EndTime);
        Assert.StartsWith("{\\alpha&H00&\\frx90", result[0].Text);
        Assert.Equal("{\\alpha&H00&\\frx0\\fscy100}Hi {\\alpha&HFF&\\frx0\\fscy100}there", result[1].Text);
        Assert.StartsWith("{\\alpha&H00&\\frx0\\fscy100}Hi {\\alpha&H00&\\frx90", result[2].Text);
    }

    [Fact]
    public void SmoothFill_FillsOnlyTheMarkedWord()
    {
        var result = new AdvancedEffectSmoothFill().ApplyEffect(Header, Sequence(), 1920, 1080, null);

        Assert.Equal(4, result.Count);
        Assert.EndsWith("{\\k100}{\\k100}Hi {\\k100}there", result[0].Text); // pause: wait, then nothing fills
        Assert.EndsWith("{\\kf100}Hi {\\k100}there", result[1].Text);
        Assert.EndsWith("{\\kf0}Hi {\\k100}{\\k100}there", result[2].Text);
        Assert.EndsWith("{\\kf0}Hi {\\kf100}there", result[3].Text);
    }

    [Fact]
    public void Typewriter_WithoutMarks_IsUnchanged()
    {
        var result = new AdvancedEffectTypewriter().ApplyEffect(Header, new List<SubtitleLineViewModel> { Line("Hi", 1, 2) }, 1920, 1080, null);

        Assert.Equal(new[] { "H", "Hi" }, result.Select(r => r.Text));
    }
}
