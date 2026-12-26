// Cases adapted from Subtitle Edit 5.5 RC8 for the Classic WinForms runner.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SpellCheck;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
namespace Classic54Tests;
public class SpellFixture : Nikse.SubtitleEdit.Core.Interfaces.IDoSpell { public bool DoSpell(string word)=>false; }
public class NameListRemoveTest : IDisposable
{
    private readonly string _folder;

    public NameListRemoveTest()
    {
        _folder = Path.Combine(Path.GetTempPath(), "SeNameListRemoveTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        File.WriteAllText(
            Path.Combine(_folder, "en_names.xml"),
            "<names><name>Shipped</name><blacklist></blacklist></names>");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private NameList Load() => new NameList(_folder, "en_US", false, string.Empty);

    private string[] UserFileBlacklist() => XDocument.Load(Path.Combine(_folder, "en_names_user.xml"))
        .Root!.Elements("blacklist").Elements("name").Select(e => e.Value).ToArray();

    private string[] UserFileNames() => XDocument.Load(Path.Combine(_folder, "en_names_user.xml"))
        .Root!.Elements("name").Select(e => e.Value).ToArray();

    [Fact]
    public void Remove_UserAddedName_IsNotBlacklisted()
    {
        Assert.True(Load().Add("Zorbulon"));

        Assert.True(Load().Remove("Zorbulon"));

        Assert.DoesNotContain("Zorbulon", UserFileBlacklist());
        Assert.DoesNotContain("Zorbulon", UserFileNames());
        Assert.DoesNotContain("Zorbulon", Load().GetNames());
    }

    [Fact]
    public void Add_AfterRemove_IsSaved()
    {
        Load().Add("Zorbulon");
        Load().Remove("Zorbulon");

        Assert.True(Load().Add("Zorbulon"));

        Assert.Contains("Zorbulon", Load().GetNames());
    }

    [Fact]
    public void Remove_ShippedName_IsBlacklisted()
    {
        Assert.True(Load().Remove("Shipped"));

        Assert.Equal(new[] { "Shipped" }, UserFileBlacklist());
        Assert.DoesNotContain("Shipped", Load().GetNames());
    }

    [Fact]
    public void Add_BlacklistedShippedName_ClearsBlacklistEntry()
    {
        Load().Remove("Shipped");

        Assert.True(Load().Add("Shipped"));

        Assert.Empty(UserFileBlacklist());
        Assert.Contains("Shipped", Load().GetNames());
    }

    [Fact]
    public void AdjacentNodesAndUserOverridesSurviveReload()
    {
        File.WriteAllText(Path.Combine(_folder, "names.xml"),
            "<names><name>Bill</name><name>John</name><name>Mary</name></names>");
        File.WriteAllText(Path.Combine(_folder, "en_names.xml"),
            "<names><blacklist><name>Bill</name></blacklist><name>Local</name></names>");
        File.WriteAllText(Path.Combine(_folder, "en_names_user.xml"),
            "<names><blacklist><name>John</name><name>Mary</name></blacklist><name>First</name><name>Second</name></names>");

        var names = Load();
        Assert.Equal(new[]{"First", "Local", "Second"}, names.GetNames().OrderBy(n => n).ToArray());
        Assert.True(names.Add("Bill"));
        Assert.Contains("Bill", Load().GetNames());
        Assert.True(names.Remove("Bill"));
        Assert.DoesNotContain("Bill", Load().GetNames());
    }

    [Fact]
    public void MissingBlacklistAndRepeatedPaddedEntries()
    {
        File.WriteAllText(Path.Combine(_folder, "en_names_user.xml"),
            "<names><name> Padded </name><name>Padded</name></names>");
        var names = Load();
        Assert.True(names.Remove("Padded"));
        Assert.True(names.Remove("Shipped"));
        Assert.Empty(Load().GetAllNames());
        Assert.Equal(new[]{"Shipped"}, UserFileBlacklist());
    }

    [Fact]
    public void SingleLetterAndLookupIndexesFollowEdits()
    {
        var names = Load();
        Assert.False(names.ContainsCaseInsensitive("x", out _));
        Assert.True(names.Add("X"));
        Assert.True(names.ContainsCaseInsensitive("x", out var spelling));
        Assert.Equal("X", spelling);
        Assert.True(names.Remove("X"));
        Assert.False(names.ContainsCaseInsensitive("x", out _));
        Assert.DoesNotContain("X", Load().GetNames());

        Assert.True(names.Add("New York"));
        Assert.True(names.IsInNamesMultiWordList("NEW YORK", "NEW YORK"));
        Assert.False(names.IsInNamesMultiWordList("New Yorkshire", "New"));
        Assert.False(names.IsInNamesMultiWordList("NotNew York", "York"));
        Assert.True(names.IsInNamesMultiWordList("New Yorkshire and (New York).", "New"));
        Assert.True(names.Remove("New York"));
        Assert.False(names.IsInNamesMultiWordList("NEW YORK", "NEW YORK"));
    }
}

public class HyphenatedNameSpellCheckTests : IDisposable
{
    private const string LanguageName = "en_US";
    private readonly string _tempDictionariesFolder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose() => Directory.Delete(_tempDictionariesFolder,true);
    [Fact]
    public void HyphenatedNameInNamesList_RecognizesEachPart()
    {
        var wordLists = new SpellCheckWordLists(_tempDictionariesFolder,LanguageName,new SpellFixture());
        wordLists.AddName("Soo-bin");

        const string line = "I met Soo-bin today.";
        Assert.True(wordLists.HasNameExtended("Soo", line));
        Assert.True(wordLists.HasNameExtended("bin", line));
    }

    [Fact]
    public void DashNamePart_NotMatched_WhenCombinedNameAbsentFromLine()
    {
        var wordLists = new SpellCheckWordLists(_tempDictionariesFolder,LanguageName,new SpellFixture());
        wordLists.AddName("Soo-bin");

        // "Soo" on its own (no "Soo-bin" in the line) must not be treated as a name.
        Assert.False(wordLists.HasNameExtended("Soo", "I met Soo today."));
    }

    // #16472: AddName indexed plain names for the dash/period part lookup and RemoveName never took
    // them out, so after spell-check Undo of "Add to names list" the word still counted as a name.
    [Fact]
    public void RemoveName_PlainName_NoLongerRecognized()
    {
        var wordLists = new SpellCheckWordLists(_tempDictionariesFolder,LanguageName,new SpellFixture());
        wordLists.AddName("Zorbulon");

        const string line = "Zorbulon came home.";
        Assert.True(wordLists.HasName("Zorbulon"));

        wordLists.RemoveName("Zorbulon");

        Assert.False(wordLists.HasName("Zorbulon"));
        Assert.False(wordLists.HasNameExtended("Zorbulon", line));
    }

    [Fact]
    public void RemoveName_HyphenatedName_PartsNoLongerRecognized()
    {
        var wordLists = new SpellCheckWordLists(_tempDictionariesFolder,LanguageName,new SpellFixture());
        wordLists.AddName("Soo-bin");
        wordLists.RemoveName("Soo-bin");

        const string line = "I met Soo-bin today.";
        Assert.False(wordLists.HasNameExtended("Soo", line));
        Assert.False(wordLists.HasNameExtended("bin", line));
    }

    // #16472: Undo wrote the removed name to the blacklist, so adding it again later was refused
    // on disk and the name was lost on the next start.
    [Fact]
    public void AddName_AfterRemove_IsSavedAgain()
    {
        var wordLists = new SpellCheckWordLists(_tempDictionariesFolder,LanguageName,new SpellFixture());
        wordLists.AddName("Zorbulon");
        wordLists.RemoveName("Zorbulon");
        wordLists.AddName("Zorbulon");

        var reloaded = new SpellCheckWordLists(_tempDictionariesFolder,LanguageName,new SpellFixture());
        Assert.True(reloaded.HasName("Zorbulon"));
    }

    [Theory]
    [InlineData("en_US", true)]
    [InlineData("de_DE", false)]
    public void NameFormsMatchReloadedLists(string culture, bool english)
    {
        var live = new SpellCheckWordLists(_tempDictionariesFolder,culture,new SpellFixture());
        Assert.True(live.AddName("Zetaron"));
        Assert.True(live.AddName("Zed Novak"));
        Assert.True(live.AddName("Zetarons"));
        Assert.True(live.AddName("X"));
        live.RemoveName("X");
        foreach (var list in new[] { live, new SpellCheckWordLists(_tempDictionariesFolder,culture,new SpellFixture()) })
        {
            Assert.True(list.HasNameExtended("Novak", "Zed Novak arrived."));
            Assert.False(list.HasNameExtended("Novak", "Zed Novakov arrived."));
            Assert.Equal(english, list.HasNameExtended("Zetaron’s", "Zetaron’s"));
            Assert.Equal(english, list.HasNameExtended("Zetaron's", "Zetaron's"));
            Assert.False(list.HasName("X"));
        }

        live.RemoveName("Zetaron");
        Assert.True(live.HasName("Zetarons"));
        Assert.False(live.HasNameExtended("Zetaron’s", "Zetaron’s"));
        live.RemoveName("Zed Novak");
        Assert.False(live.HasNameExtended("Novak", "Zed Novak arrived."));
    }
}

public class Rc835Split {
    [Theory]
    [InlineData(@"{\an8\pos(100,200)}A|B", @"{\an8\pos(100,200)}A", @"{\an8}{\pos(100,200)}B")]
    [InlineData(@"A|{\an7\pos(10.5,20)}B", @"{\an7}{\pos(10.5,20)}A", @"{\an7\pos(10.5,20)}B")]
    [InlineData(@"{\an8\b1\pos(1,2)}A{\r}|B", @"{\an8\b1\pos(1,2)}A{\r}", @"{\an8}{\pos(1,2)}B")]
    [InlineData(@"{\an9\i1}A{\rAlt}|B", @"{\an9\i1}A{\rAlt}", @"{\an9}B")]
    [InlineData(@"{\an8\an2\pos(1,2)\move(1,2,3,4)}A|B", @"{\an8\an2\pos(1,2)\move(1,2,3,4)}A", @"{\an8}{\pos(1,2)}B")]
    [InlineData(@"{\move(1,2,3,4,0,500)\pos(1,2)}A|B", @"{\move(1,2,3,4,0,500)\pos(1,2)}A", "B")]
    [InlineData(@"{\an8}A|{\an2}B", @"{\an8}A", @"{\an8}{\an2}B")]
    [InlineData(@"{\pos(bad)\pos(1,2)}A|B", @"{\pos(bad)\pos(1,2)}A", @"{\pos(1,2)}B")]
    [InlineData(@"{\an8}A|{\an8}B", @"{\an8}A", @"{\an8}B")]
    [InlineData(@"{\t(\clip(1,2,3,4)\b1\c&HFF&\an9\pos(1,2)\fs30)\an7}A|B", @"{\t(\clip(1,2,3,4)\b1\c&HFF&\an9\pos(1,2)\fs30)\an7}A", @"{\an7}B")]
    [InlineData(@"{\fnTest (\an6}A|B", @"{\fnTest (\an6}A", @"{\an6}{\fnTest (}B")]
    public void Split_AssPlacement_PreservesEventTags(string marked, string first, string second)
    {
        var subtitle = new ClassicAssistedLine(new Paragraph(marked.Replace("|", ""), 1000, 5000));
        var subtitles = new ObservableCollection<ClassicAssistedLine> { subtitle };

        new ClassicAssistedSplitManager().Split(subtitles, subtitle, marked.IndexOf('|'), "en");

        Assert.Equal(first, subtitle.Text);
        Assert.Equal(second, subtitles[1].Text);
    }
}
public class ShippedOcrFixReplaceListsTests
{
    // The section names OcrFixReplaceList2/SpellCheckRegex read. Anything else in a shipped
    // file is dead weight the loaders never look at.
    private static readonly string[] PairSections =
    {
        "WholeWords", "PartialWordsAlways", "PartialWords", "PartialLines",
        "PartialLinesAlways", "BeginLines", "EndLines", "WholeLines",
    };

    private static readonly string[] RegexSections =
    {
        "RegularExpressions", "RegularExpressionsIfSpelledCorrectly",
    };

    // PartialWords is loaded as a pair list where several readings of the same OCR artifact are
    // by design (deu ships i->t and i->l); every other pair section is a first-wins dictionary.
    private static readonly string[] MultiReadingSections = { "PartialWords" };


    [Fact] public void ValidateShippedRules() => CheckFiles();
    private void CheckFiles([System.Runtime.CompilerServices.CallerFilePath] string file = "")
    {
        foreach (var dir in new[]{"Dictionaries","src/ui/Logic/VideoOcr/Rules"})
        {
            var files = Directory.GetFiles(Path.Combine(Path.GetDirectoryName(file), "../../", dir), "*.xml");
            Assert.NotEmpty(files);
            foreach(var path in files)
                if (dir != "Dictionaries" || path.EndsWith("_OCRFixReplaceList.xml",StringComparison.OrdinalIgnoreCase))
                    EveryEntryIsLoadableAndReachable(path);
        }
    }
    public void EveryEntryIsLoadableAndReachable(string fileName)
    {
        var root = XDocument.Load(fileName).Root;
        Assert.NotNull(root);
        Assert.Equal("OCRFixReplaceList", root!.Name.LocalName);

        var knownSections = PairSections.Concat(RegexSections).ToHashSet();
        foreach (var section in root.Elements())
        {
            Assert.True(knownSections.Contains(section.Name.LocalName),
                $"{fileName}: unknown section <{section.Name.LocalName}> is never read by the loader");
        }

        // Duplicate same-name sections are legal (the loaders merge them), so all checks run on
        // the merged per-name view - a duplicate hiding in a second section block must still fail.
        foreach (var name in PairSections)
        {
            CheckPairSection(fileName, name, root.Elements(name).SelectMany(s => s.Elements()));
        }

        foreach (var name in RegexSections)
        {
            CheckRegexSection(fileName, name, root.Elements(name).SelectMany(s => s.Elements()));
        }
    }

    private static void CheckPairSection(string fileName, string sectionName, IEnumerable<XElement> items)
    {
        var seenPairs = new HashSet<(string From, string To)>();
        var seenKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var where = $"{fileName} <{sectionName}>";
            var from = item.Attribute("from")?.Value;
            var to = item.Attribute("to")?.Value;
            Assert.True(from != null && to != null, $"{where}: entry without from/to is skipped: {item}");
            Assert.False(from!.Length == 0, $"{where}: empty from: {item}");
            if (sectionName == "WholeWords")
            {
                Assert.False(from.Any(char.IsWhiteSpace),
                    $"{where}: '{from}' spans multiple tokens. Use PartialLines for phrases.");
            }

            Assert.False(from == to, $"{where}: from==to '{from}' is a no-op the loader skips");
            Assert.True(seenPairs.Add((from, to!)),
                $"{where}: exact duplicate '{from}' -> '{to}'");

            if (!MultiReadingSections.Contains(sectionName))
            {
                Assert.False(seenKeys.TryGetValue(from, out var firstTo),
                    $"{where}: '{from}' -> '{to}' is dead, first-wins already maps it to '{firstTo}'");
                seenKeys[from] = to!;
            }
        }
    }

    private static void CheckRegexSection(string fileName, string sectionName, IEnumerable<XElement> items)
    {
        var gated = sectionName == "RegularExpressionsIfSpelledCorrectly";
        var seenFinds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var where = $"{fileName} <{sectionName}>";
            var find = item.Attribute("find")?.Value;
            var replaceWith = item.Attribute("replaceWith")?.Value;
            var spellCheck = item.Attribute("spellCheck")?.Value;
            Assert.False(string.IsNullOrEmpty(find), $"{where}: entry without find is skipped: {item}");
            Assert.NotNull(replaceWith);
            if (gated)
            {
                // SpellCheckRegex.LoadRegExNodes requires all three attributes and skips the
                // rule silently otherwise - 11 shipped rules were dead this way for months.
                Assert.False(string.IsNullOrEmpty(spellCheck),
                    $"{where}: gated rule without spellCheck is silently skipped: {item}");
            }

            Regex regex;
            try
            {
                regex = new Regex(find!);
            }
            catch (ArgumentException e)
            {
                throw new Exception($"{where}: find='{find}' does not compile and is silently dropped: {e.Message}");
            }

            // An unmatched $N in a .NET replacement is emitted literally, so a bad group
            // reference corrupts the subtitle text instead of fixing it.
            var groups = regex.GetGroupNumbers();
            foreach (var (attrName, value) in new[] { ("replaceWith", replaceWith), ("spellCheck", spellCheck) })
            {
                if (value == null)
                {
                    continue;
                }

                foreach (Match reference in Regex.Matches(value.Replace("$$", string.Empty), @"\$(\d+)"))
                {
                    var n = int.Parse(reference.Groups[1].Value);
                    Assert.True(groups.Contains(n),
                        $"{where}: {attrName}='{value}' references ${n} but find='{find}' has no group {n}");
                }
            }

            if (gated)
            {
                // Gated rules are a list, so several fixes for the same find are legal (each
                // candidate is dictionary-checked) - only an identical rule is a defect.
                var signature = find + "\n" + spellCheck + "\n" + replaceWith + "\n"
                    + item.Attribute("replaceAllFrom")?.Value + "\n" + item.Attribute("replaceAllTo")?.Value;
                Assert.True(seenFinds.Add(signature),
                    $"{where}: identical duplicate rule find='{find}' is applied twice");
            }
            else
            {
                // RegularExpressions is a first-wins dictionary - a repeated find is dead.
                Assert.True(seenFinds.Add(find!),
                    $"{where}: duplicate find='{find}' - the later entry is dead");
            }
        }
    }
}
