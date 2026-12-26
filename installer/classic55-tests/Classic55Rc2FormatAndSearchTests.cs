using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Xml;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Enums;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicEffects;
using Nikse.SubtitleEdit.Logic.ClassicImageExport;
using SkiaSharp;

namespace Classic54Tests;

public sealed class Classic55Rc2FormatAndSearchTests
{
    private const BindingFlags InternalStatic = BindingFlags.Static | BindingFlags.NonPublic;

    [Fact]
    public void WholeWordSearchUsesRealBoundariesAndTrimmedReplacementAcrossEntryPoints()
    {
        var type = new ReplaceType { FindType = FindType.Normal, WholeWord = true, SearchTranslation = true };
        var helper = new FindReplaceDialogHelper(type, "você ", null, "tu ", 0);
        const string text = "você, você! avocê você";
        var subtitle = new Subtitle { Paragraphs = { new Paragraph(text, 1000, 3000) } };

        Assert.Equal(3, helper.FindCount(subtitle, true));
        Assert.True(helper.FindNext(subtitle, null, 0, 1, false));
        Assert.Equal(6, helper.SelectedPosition);
        Assert.Equal(4, helper.FindTextLength);
        Assert.True(helper.FindNext(text, text.IndexOf("avocê", StringComparison.Ordinal)));
        Assert.Equal(18, helper.SelectedLineIndex);
        Assert.True(helper.FindPrevious(text, text.Length));
        Assert.Equal(18, helper.SelectedLineIndex);
        Assert.True(helper.FindPrevious(text, 18));
        Assert.Equal(6, helper.SelectedLineIndex);

        var replaceAll = typeof(ReplaceAllHelper).GetMethod("ReplaceAll", InternalStatic);
        Assert.Equal(3, (int)replaceAll.Invoke(null, new object[] { helper, subtitle, null, false, int.MaxValue }));
        Assert.Equal("tu, tu! avocê tu", subtitle.Paragraphs[0].Text);

        var symbols = new FindReplaceDialogHelper(type, " * ", null, " + ", 0);
        Assert.True(symbols.FindNext("*foo or bar*", -1));
        Assert.Equal(0, symbols.SelectedLineIndex);
        Assert.Equal("+", symbols.ReplaceText);

        var spaces = new FindReplaceDialogHelper(type, "  ", null, "_", 0);
        Assert.True(spaces.FindNext("a  b", -1));
        Assert.Equal(2, spaces.FindTextLength);
        Assert.Equal("  ", spaces.FindText);
    }

    [Fact]
    public void ImSc11TextDeclaresItsProfileAndReopensWithoutLosingItalic()
    {
        var subtitle = new Subtitle { Paragraphs = { new Paragraph("<i>Hello</i>", 1000, 3000) } };
        var format = new TimedTextImsc11();
        var xml = format.ToText(subtitle, "profile");
        AssertProfile(xml, "text");

        var loaded = new Subtitle();
        format.LoadSubtitle(loaded, new List<string>(xml.SplitToLines()), "profile.ttml");
        Assert.Equal(1, loaded.Paragraphs.Count);
        var cue = loaded.Paragraphs[0].Text;
        Assert.StartsWith("<i>", cue);
        Assert.EndsWith("</i>", cue);
        Assert.Equal("Hello", HtmlUtil.RemoveHtmlTags(cue));
    }

    [Fact]
    public void ImSc11ImageDeclaresItsProfileAndKeepsTheExternalPng()
    {
        var directory = Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rc2-imsc-" + Guid.NewGuid().ToString("N")));
        var document = Path.Combine(directory.FullName, "cue.ttml");
        var image = Path.Combine(directory.FullName, "cue_0001.png");
        using var bitmap = new SKBitmap(32, 16);
        bitmap.Erase(SKColors.White);
        try
        {
            var writer = new ExportHandlerImscImage();
            var parameters = new ImageParameter { Bitmap = bitmap, StartTime = TimeSpan.FromSeconds(1), EndTime = TimeSpan.FromSeconds(2) };
            writer.WriteHeader(document, parameters);
            writer.WriteParagraph(parameters);
            writer.WriteFooter();

            var xml = File.ReadAllText(document);
            AssertProfile(xml, "image");
            Assert.Contains("smpte:backgroundImage=\"cue_0001.png\"", xml);
            Assert.True(File.Exists(image));
        }
        finally
        {
            File.Delete(document);
            File.Delete(image);
            directory.Delete();
        }
    }

    [Fact]
    public void TurkishNamesPreserveDottedAndDotlessIAndCapitalizationUsesSubtitleCulture()
    {
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        Assert.Equal("<I>ırmak</I>. istanbul.", "<I>IRMAK</I>. İSTANBUL.".ToLowercaseButKeepTags(culture));
        var text = new StrippableText("ırmak ile istanbul, arı.");
        text.FixCasing(new NameListIndex(new[] { "Irmak", "İstanbul", "Ari" }), true, false, false, string.Empty);
        Assert.Equal("Irmak ile İstanbul, arı.", text.MergedString);

        var normalCasing = new StrippableText("istanbul. izmir.");
        normalCasing.FixCasing(new NameListIndex(Array.Empty<string>()), false, true, true, string.Empty, 10000, culture);
        Assert.Equal("İstanbul. İzmir.", normalCasing.MergedString);
        Assert.True(StrippedLine.StripForTranslation("<I>İstanbul</i>").HasWrappers);
    }

    [Fact]
    public void UppercaseCaptionsKeepMarkedGermanWordAndOriginalTiming()
    {
        var model = new SubtitleLineViewModel(new Paragraph("die <u>Straße</u>", 1000, 2500));
        var type = typeof(SubtitleLineViewModel).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicEffects.CaptionWords", true);
        var words = type.GetMethod("Parse").Invoke(null, new object[] { model, true, false });
        Assert.Equal(1, (int)type.GetProperty("MarkedWordIndex").GetValue(words));
        Assert.Equal("STRAẞE", ((List<string>)type.GetProperty("Words").GetValue(words))[1]);
        Assert.True((bool)type.GetProperty("UsesMarks").GetValue(words));
    }

    [Fact]
    public void MergingRulesKeepsFirstRuleMetadataAndDifferentSearchModes()
    {
        var first = new MultipleSearchAndReplaceSetting { FindWhat = "a", ReplaceWith = "b", SearchType = ReplaceExpression.SearchTypeNormal, Description = "Keep this" };
        var duplicate = new MultipleSearchAndReplaceSetting { FindWhat = "a", ReplaceWith = "b", SearchType = ReplaceExpression.SearchTypeNormal, Enabled = true };
        var distinct = new MultipleSearchAndReplaceSetting { FindWhat = "a", ReplaceWith = "b", SearchType = ReplaceExpression.SearchTypeCaseSensitive, Enabled = true };
        var rules = new List<MultipleSearchAndReplaceSetting> { first };
        var append = typeof(MultipleReplace).GetMethod("AppendUniqueRules", InternalStatic);
        var counts = ((int Added, int Skipped))append.Invoke(null, new object[] { rules, new[] { duplicate, distinct, distinct } });
        Assert.Equal(1, counts.Added);
        Assert.Equal(2, counts.Skipped);
        Assert.True(ReferenceEquals(first, rules[0]));
        Assert.True(ReferenceEquals(distinct, rules[1]));

        rules.Add(duplicate);
        var remove = typeof(MultipleReplace).GetMethod("RemoveDuplicateRules", InternalStatic);
        Assert.Equal(1, (int)remove.Invoke(null, new object[] { rules }));
        Assert.Equal(2, rules.Count);
        Assert.Equal("Keep this", rules[0].Description);
        Assert.False(rules[0].Enabled);
    }

    private static void AssertProfile(string xml, string profileType)
    {
        var document = new XmlDocument { XmlResolver = null };
        document.LoadXml(xml);
        const string ns = "http://www.w3.org/ns/ttml#parameter";
        var profile = "http://www.w3.org/ns/ttml/profile/imsc1.1/" + profileType;
        Assert.Equal(profile, document.DocumentElement.GetAttribute("profile", ns));
        Assert.Equal(profile, document.DocumentElement.GetAttribute("contentProfiles", ns));
    }
}
