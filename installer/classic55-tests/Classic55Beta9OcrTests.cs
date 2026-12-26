using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Ocr;

namespace Classic54Tests
{
    public sealed class Classic55Beta9OcrTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "nocr-beta9-" + Guid.NewGuid().ToString("N"));
        public Classic55Beta9OcrTests() { Directory.CreateDirectory(_folder); }
        public void Dispose() { Directory.Delete(_folder, true); }

        private static NikseBitmap Draw(int width, int height, Action<NikseBitmap> draw)
        { var bitmap = new NikseBitmap(width, height); draw(bitmap); return bitmap; }
        private static void Rect(NikseBitmap b, int x, int y, int width, int height)
        { for (var row = y; row < y + height; row++) for (var col = x; col < x + width; col++) b.SetPixel(col, row, Color.White); }
        private static void Ring(NikseBitmap b, int top)
        { Rect(b, 0, top, 20, 5); Rect(b, 0, top + 15, 20, 5); Rect(b, 0, top, 5, 20); Rect(b, 15, top, 5, 20); }
        private static void Acute(NikseBitmap b)
        { for (var y = 0; y < 6; y++) Rect(b, 10 - y, y, 5, 1); }
        private static NOcrChar Entry(string text, NikseBitmap bitmap, int top = 0, bool italic = false)
        {
            var result = new NOcrChar(text) { Width = bitmap.Width, Height = bitmap.Height, MarginTop = top, Italic = italic };
            NOcrChar.GenerateLineSegments(60, false, result, bitmap, NOcrLineAlgorithm.Random, new Random(1));
            return result;
        }
        private NOcrDb Database(params NOcrChar[] entries)
        { var db = new NOcrDb(Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".nocr")); foreach (var entry in entries) db.Add(entry); return db; }
        private static string Match(NOcrDb db, NikseBitmap bitmap)
        { var glyph = new ImageSplitterItem(0, 0, bitmap) { Top = 0 }; return db.GetMatch(new NikseBitmap(100, 60), new List<ImageSplitterItem> { glyph }, glyph, 0, true, 25)?.Text; }

        [Theory]
        [InlineData("acute", "é")]
        [InlineData("dot", "ė")]
        [InlineData("ogonek", "ę")]
        public void ComposedLettersWorkWithoutDedicatedTrainingEntries(string mark, string expected)
        {
            var body = Draw(20, 20, b => Ring(b, 0));
            var glyph = mark == "ogonek" ? Draw(24, 28, b => { Ring(b, 0); Rect(b, 14, 20, 4, 5); Rect(b, 14, 24, 10, 4); }) :
                Draw(20, 30, b => { if (mark == "acute") Acute(b); else Rect(b, 7, 0, 6, 6); Ring(b, 10); });
            Assert.Equal(expected, Match(Database(Entry("e", body, mark == "ogonek" ? 0 : 10)), glyph));
            Assert.Null(Match(Database(Entry("e", body, 10)), Draw(20, 30, b => { Acute(b); Rect(b, 0, 10, 20, 20); })));
        }

        [Fact]
        public void StrokedLDoesNotBecomeQuoteAndDoesNotMutateTraining()
        {
            var letter = Draw(10, 24, b => { Rect(b, 3, 0, 4, 24); Rect(b, 0, 13, 3, 2); Rect(b, 7, 8, 3, 2); });
            var tall = Draw(12, 24, b => Rect(b, 0, 0, 12, 24));
            var line = new List<ImageSplitterItem> { new(0, 0, tall), new(20, 0, letter), new(40, 0, tall) };
            var entry = Entry("e", Draw(20, 20, b => Ring(b, 0)));
            var db = Database(entry);
            Assert.Equal("ł", db.GetMatch(new NikseBitmap(100, 40), line, line[1], 0, true, 25)?.Text);
            Assert.Equal("e", entry.Text); Assert.False(entry.Italic);
        }

        [Theory]
        [InlineData("o")]
        [InlineData("?")]
        [InlineData("!")]
        public void TouchingLettersAndSentenceEndMarksAreSplitWithoutChangingTraining(string rightText)
        {
            var bar = Draw(6, 30, b => Rect(b, 0, 0, 6, 30));
            var right = Draw(20, 20, b => Ring(b, 0));
            var joined = Draw(27, 30, b => {
                Rect(b, 0, 0, 6, 30); Rect(b, 6, 15, 1, 1);
                for (var y = 0; y < 20; y++) for (var x = 0; x < 20; x++)
                    if (right.GetAlpha(x, y) > 0) b.SetPixel(x + 7, y + 10, Color.White);
            });
            var letter = Entry("l", bar); var end = Entry(rightText, right, 10);
            Assert.Equal("l" + rightText, Match(Database(letter, end), joined));
            Assert.Equal("l", letter.Text); Assert.Equal(rightText, end.Text);
            Assert.Null(Match(Database(Entry("1", bar), Entry("o", right, 10)), joined));
        }

        [Theory]
        [InlineData("acute", '\u0301')]
        [InlineData("grave", '\u0300')]
        [InlineData("dot", '\u0307')]
        [InlineData("diaeresis", '\u0308')]
        [InlineData("caron", '\u030c')]
        [InlineData("circumflex", '\u0302')]
        public void AccentClassifierTellsAllSixMarksApart(string mark, char expected)
        {
            var bitmap = Draw(20, 6, b => {
                if (mark == "acute") Acute(b);
                else if (mark == "grave") { for (var y = 0; y < 6; y++) Rect(b, y, y, 5, 1); }
                else if (mark == "dot") Rect(b, 0, 0, 5, 5);
                else if (mark == "diaeresis") { Rect(b, 0, 0, 4, 4); Rect(b, 10, 0, 4, 4); }
                else if (mark == "caron") { Rect(b, 0, 0, 3, 3); Rect(b, 11, 0, 3, 3); Rect(b, 3, 2, 8, 4); }
                else { Rect(b, 3, 0, 8, 4); Rect(b, 0, 3, 3, 3); Rect(b, 11, 3, 3, 3); }
            });
            var xs = new List<int>(); var ys = new List<int>();
            for (var y = 0; y < bitmap.Height; y++) for (var x = 0; x < bitmap.Width; x++) if (bitmap.GetAlpha(x, y) > 150) { xs.Add(x); ys.Add(y); }
            bitmap = bitmap.CopyRectangle(new Rectangle(xs.Min(), ys.Min(), xs.Max() - xs.Min() + 1, ys.Max() - ys.Min() + 1));
            var method = typeof(NOcrDb).GetMethod("ClassifyMark", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.Equal(expected, (char)method.Invoke(null, new object[] { bitmap, 20 }));
        }

        [Theory]
        [InlineData("a", "i", "ing", false, "l")]
        [InlineData("P", "e", "ease", false, "l")]
        [InlineData("H", "L", "L", false, "I")]
        [InlineData("", "", "", false, "I")]
        [InlineData("", "'", "'m", false, "I")]
        [InlineData("", "'", "'II", false, "I")]
        [InlineData("", "'", "'edificio", false, "l")]
        [InlineData("", "o", "ove", false, "l")]
        [InlineData("", "t", "t's", true, "I")]
        [InlineData("'", "", "", false, "l")]
        public void ItalicBarUsesWordAndSentenceContext(string previous, string next, string after, bool start, string expected)
        {
            var method = typeof(NOcrDb).GetMethod("ChooseBarLetter", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.Equal(expected, (string)method.Invoke(null, new object[] { previous, next, after, new Func<bool>(() => start) }));
        }

        private static NikseBitmap Shear(NikseBitmap source, double factor)
        {
            var shift = (int)Math.Round((source.Height - 1) * factor, MidpointRounding.AwayFromZero);
            var result = new NikseBitmap(source.Width + shift, source.Height);
            for (var y = 0; y < source.Height; y++) for (var x = 0; x < source.Width; x++)
                if (source.GetAlpha(x, y) > 0) result.SetPixel(x + shift - (int)Math.Round(y * factor, MidpointRounding.AwayFromZero), y, source.GetPixel(x, y));
            return result;
        }
        [Fact]
        public void ContextualItalicSlashCanRevertWithoutPoisoningCachedOrTrainedGlyphs()
        {
            const double slant = .3;
            var bar = Draw(6, 30, b => Rect(b, 0, 0, 6, 30)); var ring = Draw(20, 20, b => Ring(b, 0));
            var slashEntry = Entry("/", Shear(bar, slant)); var ringEntry = Entry("o", Shear(ring, slant), 10, true);
            var db = Database(slashEntry, Entry("l", bar), ringEntry);
            var line = new List<ImageSplitterItem> { new(0, 10, Shear(ring, slant)) { Top = 10 }, new(30, 0, Shear(bar, slant)) { Top = 0 }, new(50, 10, Shear(ring, slant)) { Top = 10 } };
            string Middle() => db.GetMatch(new NikseBitmap(100, 40), line, line[1], 0, true, 25, italicFactor: slant)?.Text;
            Assert.Equal("l", Middle()); Assert.Equal("/", slashEntry.Text); Assert.False(slashEntry.Italic);
            ringEntry.Italic = false; db.Save();
            Assert.Equal("/", Middle());
            ringEntry.Italic = true; db.Save();
            Assert.Equal("l", Middle()); Assert.Equal("/", slashEntry.Text); Assert.False(slashEntry.Italic);
        }

        [Theory]
        [InlineData("Ø", 25, "ø")]
        [InlineData("ø", 33, "Ø")]
        [InlineData("O", 21, "o")]
        [InlineData("o", 30, "O")]
        public void SlashHeightAndTallTDoNotPolluteLowercaseReference(string matched, int height, string expected)
        {
            ImageSplitterItem Glyph(int h) => new(0, 60 - h, new NikseBitmap(20, h)) { Top = 60 - h, Baseline = 60 };
            var fixer = new NOcrCaseFixer();
            for (var i = 0; i < 3; i++) { fixer.FixUppercaseLowercaseIssues(Glyph(20), new NOcrChar("e")); fixer.FixUppercaseLowercaseIssues(Glyph(20), new NOcrChar("a")); fixer.FixUppercaseLowercaseIssues(Glyph(30), new NOcrChar("E")); fixer.FixUppercaseLowercaseIssues(Glyph(30), new NOcrChar("H")); }
            for (var i = 0; i < 20; i++) fixer.FixUppercaseLowercaseIssues(Glyph(30), new NOcrChar("t"));
            Assert.Equal(expected, fixer.FixUppercaseLowercaseIssues(Glyph(height), new NOcrChar(matched)));
        }

        [Fact]
        public void BoldDiaeresisIsWholeButNearbyApostrophesStaySeparate()
        {
            var bitmap = Draw(120, 50, b => { Rect(b, 0, 8, 20, 21); Rect(b, 31, 0, 5, 5); Rect(b, 40, 0, 5, 5); Rect(b, 35, 8, 6, 21); Rect(b, 56, 8, 19, 21); });
            var parts = NikseBitmapImageSplitter.SplitBitmapToLettersNew(bitmap, 12, false, true, 25, true).Where(p => p.NikseBitmap != null).ToList();
            Assert.Equal(3, parts.Count); Assert.Equal(31, parts[1].X); Assert.Equal(14, parts[1].NikseBitmap.Width); Assert.Equal(29, parts[1].NikseBitmap.Height);
            foreach (var marked in new[] { false, true })
            {
                var separate = Draw(120, 50, b => { Rect(b, marked ? 31 : 20, 0, 5, marked ? 11 : 6); if (marked) Rect(b, 40, 0, 5, 5); Rect(b, marked ? 35 : 24, marked ? 14 : 10, marked ? 6 : 18, marked ? 33 : 22); });
                Assert.Equal(2, NikseBitmapImageSplitter.SplitBitmapToLettersNew(separate, 12, false, true, 25, true).Count(p => p.NikseBitmap != null));
            }
        }

        [Fact]
        public void BundledLatinUpgradeKeepsPersonalTrainingAndIsIdempotent()
        {
            var path = Path.Combine(_folder, "Latin.nocr");
            var local = new NOcrDb(path); var trained = Entry("PERSONAL", Draw(20, 20, b => Ring(b, 0))); local.Add(trained); local.Save();
            var originalBytes = File.ReadAllBytes(path);
            var upgraded = new NOcrDb(path);
            Assert.True(upgraded.TotalCharacterCount > 100); Assert.Equal("PERSONAL", upgraded.OcrCharacters[0].Text);
            Assert.True(upgraded.OcrCharactersCombined.Any(c => c.Text == "ï")); Assert.True(upgraded.OcrCharactersCombined.Any(c => c.Text == "œ"));
            Assert.Equal(originalBytes, File.ReadAllBytes(path));
            var count = upgraded.TotalCharacterCount; upgraded.LoadOcrCharacters(); Assert.Equal(count, upgraded.TotalCharacterCount);
            upgraded.Save(); var reloaded = new NOcrDb(path); Assert.Equal(count, reloaded.TotalCharacterCount); Assert.Equal("PERSONAL", reloaded.OcrCharacters[0].Text);
            Assert.Equal("PERSONAL", reloaded.GetMatchSingle(Draw(20, 20, b => Ring(b, 0)), 0, false, 25)?.Text);
            Assert.All("ïœÏŒ", c => Assert.Contains(c.ToString(), NOcrTrainer.DefaultTrainingCharacters));
            var glyph = Draw(14, 29, b => { Rect(b, 0, 0, 5, 5); Rect(b, 9, 0, 5, 5); Rect(b, 4, 8, 6, 21); });
            var item = new ImageSplitterItem(0, 0, glyph) { Top = 0 };
            Assert.Equal("ï", reloaded.GetMatch(glyph, new List<ImageSplitterItem> { item }, item, 0, true, 25, lastDitch: true)?.Text);
        }

        [Theory]
        [InlineData("still minus 5Ø degrees", "still minus 50 degrees")]
        [InlineData("Day 1Ø, and", "Day 10, and")]
        [InlineData("5ø%", "50%")]
        [InlineData("up by Øksfjord", "up by Øksfjord")]
        [InlineData("Ø is a letter", "Ø is a letter")]
        [InlineData("24/7", "24/7")]
        [InlineData("1O:3O", "10:30")]
        [InlineData("З000 долларов.", "З000 долларов.")]
        public void ActualImageMatcherOutputUsesBoundedDigitRepairs(string input, string expected)
        {
            var matches = input.Select(c => new VobSubOcr.CompareMatch(c.ToString(), false, 0, null)).ToList();
            Assert.Equal(expected, MatchesToItalicStringConverter.GetStringWithItalicTags(matches));
        }

        [Theory]
        [InlineData("slk", "Hád", "had")]
        [InlineData("bos", "Šime", "sime")]
        [InlineData("srp", "Šime", "sime")]
        [InlineData("slv", "Šime", "sime")]
        [InlineData("lit", "Ąžuolas", "azuolas")]
        [InlineData("lav", "Ābols", "abols")]
        [InlineData("est", "Õun", "oun")]
        [InlineData("eng", "café", "cafe")]
        public void RemainingNativeAlphabetsAndEnglishLoanwordsAreNotStripped(string language, string input, string plain)
        {
            var repairs = new OcrImageMatcherRepairs(word => string.Equals(word, plain, StringComparison.OrdinalIgnoreCase), language);
            Assert.Equal(input, repairs.RepairWord(input));
        }

        [Theory]
        [InlineData("ces", "Říkám kuš!", "říkám|kus")]
        [InlineData("ces", "To je Hád.", "to|je|had")]
        [InlineData("ces", "Hélios a Seléné.", "a|selene")]
        [InlineData("ces", "Přišla Afrodíté.", "přišla|afroditě")]
        [InlineData("pol", "To jest Łoś.", "to|jest|los")]
        [InlineData("hun", "Ez a Kürt.", "ez|a|kurt")]
        [InlineData("ron", "Este Câine.", "este|caine")]
        [InlineData("hrv", "To je Đurić.", "to|je|duric|đuric")]
        [InlineData("tur", "Bu Şeker.", "bu|seker")]
        [InlineData("pol", "Tàk jest.", "tak|jest")]
        [InlineData("ces", "Poëkej tady.", "počkej|tady")]
        public void RealOcrFixEnginePreservesNativeAccentsButRepairsForeignLookalikes(string language, string input, string words)
        {
            var name = "beta9_" + Guid.NewGuid().ToString("N"); var dictionary = Path.Combine(Configuration.DictionariesDirectory, name);
            File.WriteAllText(dictionary + ".aff", "SET UTF-8\n", new UTF8Encoding(false));
            var list = words.Split('|'); File.WriteAllText(dictionary + ".dic", list.Length + "\n" + string.Join("\n", list) + "\n", new UTF8Encoding(false));
            var rules = Path.Combine(_folder, language + "_OCRFixReplaceList.xml"); File.WriteAllText(rules, "<ReplaceList/>");
            var expected = input == "Tàk jest." ? "Tak jest." : input == "Poëkej tady." ? "Počkej tady." : input;
            using var owner = new Form(); using var engine = new OcrFixEngine(language, name, owner, true, new OcrFixReplaceList(rules));
            Assert.True(engine.IsDictionaryLoaded);
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph(input, 1000, 2000));
            Assert.Equal(expected, engine.FixOcrErrors(input, subtitle, 0, "", "", false, OcrFixEngine.AutoGuessLevel.None));
            File.Delete(dictionary + ".aff"); File.Delete(dictionary + ".dic");
        }
    }
}
