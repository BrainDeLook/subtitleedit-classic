using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.Ocr;

namespace Classic54Tests
{
    public sealed class Classic55Beta10OcrTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "nocr-beta10-" + Guid.NewGuid().ToString("N"));

        public Classic55Beta10OcrTests() { Directory.CreateDirectory(_folder); }
        public void Dispose() { Directory.Delete(_folder, true); }

        private static NikseBitmap Draw(int width, int height, Action<NikseBitmap> draw)
        { var bitmap = new NikseBitmap(width, height); draw(bitmap); return bitmap; }

        private static void Rect(NikseBitmap bitmap, int x, int y, int width, int height)
        { for (var row = y; row < y + height; row++) for (var column = x; column < x + width; column++) bitmap.SetPixel(column, row, Color.White); }

        private static void Ring(NikseBitmap bitmap, int top)
        { Rect(bitmap, 0, top, 20, 5); Rect(bitmap, 0, top + 15, 20, 5); Rect(bitmap, 0, top, 5, 20); Rect(bitmap, 15, top, 5, 20); }

        private static NOcrChar Entry(string text, NikseBitmap bitmap, int top = 0)
        {
            var entry = new NOcrChar(text) { Width = bitmap.Width, Height = bitmap.Height, MarginTop = top };
            NOcrChar.GenerateLineSegments(60, false, entry, bitmap, NOcrLineAlgorithm.Random, new Random(1));
            return entry;
        }

        private NOcrDb Database(params NOcrChar[] entries)
        { var db = new NOcrDb(Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".nocr")); foreach (var entry in entries) db.Add(entry); return db; }

        [Theory]
        [InlineData("f", 2)]
        [InlineData("f", 5)]
        [InlineData("t", 2)]
        [InlineData("t", 5)]
        [InlineData("l", 2)]
        [InlineData("I", 5)]
        [InlineData("|", 2)]
        [InlineData("1", 5)]
        public void StrokedLChallengesBarLikeMatchesAtBothStrokeWeights(string mistakenText, int stemWidth)
        {
            var glyph = Draw(12, 30, b => { Rect(b, 3, 0, stemWidth, 30); Rect(b, 0, 16, 3, 3); Rect(b, 3 + stemWidth, 10, 9 - stemWidth, 3); });
            var trained = Entry(mistakenText, glyph);
            var db = Database(trained);
            var item = new ImageSplitterItem(0, 0, glyph) { Top = 0, Baseline = 30 };
            var line = new List<ImageSplitterItem> { item };

            Assert.Equal(mistakenText, db.GetMatchSingle(glyph, 0, true, 25)?.Text);
            Assert.Equal("ł", db.GetMatch(glyph, line, item, 0, true, 25)?.Text);
            Assert.Equal("ł", db.GetMatch(glyph, line, item, 0, true, 25)?.Text); // cache does not bypass the line-level repair
            Assert.Equal(mistakenText, trained.Text);
        }

        [Fact]
        public void StrokedLNextToDescenderUsesAscentInsteadOfTotalHeight()
        {
            var stroked = Draw(10, 24, b => { Rect(b, 3, 0, 4, 24); Rect(b, 0, 13, 3, 2); Rect(b, 7, 8, 3, 2); });
            var tall = Draw(12, 24, b => Rect(b, 0, 0, 12, 24));
            var descender = Draw(6, 34, b => Rect(b, 0, 0, 6, 34));
            var line = new List<ImageSplitterItem>
            {
                new(0, 0, tall) { Top = 0, Baseline = 24 },
                new(20, 0, stroked) { Top = 0, Baseline = 24 },
                new(40, 0, descender) { Top = 0, Baseline = 24 },
            };
            var db = Database(Entry("e", Draw(20, 20, b => Ring(b, 0))));

            Assert.Equal("ł", db.GetMatch(new NikseBitmap(100, 40), line, line[1], 0, true, 25)?.Text);
        }

        [Theory]
        [InlineData("f")]
        [InlineData("t")]
        public void HorizontalCrossbarsKeepTheirTrainedLetter(string text)
        {
            var glyph = Draw(12, 30, b => { Rect(b, 3, 0, 4, 30); Rect(b, 0, 11, 12, 3); });
            var item = new ImageSplitterItem(0, 0, glyph) { Top = 0, Baseline = 30 };
            Assert.Equal(text, Database(Entry(text, glyph)).GetMatch(glyph, new List<ImageSplitterItem> { item }, item, 0, true, 25)?.Text);
        }

        [Theory]
        [InlineData("a", 4, "ą")]
        [InlineData("e", 4, "ę")]
        [InlineData("u", 4, "ų")]
        [InlineData("a", 14, "ą")]
        [InlineData("e", 14, "ę")]
        [InlineData("u", 14, "ų")]
        public void DetachedOgonekCanHangBelowMiddleOrRightOfTrainedLetter(string baseLetter, int hookX, string expected)
        {
            var body = Draw(20, 20, b => Ring(b, 0));
            var glyph = Draw(20, 29, b => { Ring(b, 0); Rect(b, hookX, 22, 4, 7); });
            var item = new ImageSplitterItem(0, 0, glyph) { Top = 0 };
            var trained = Entry(baseLetter, body);
            var db = Database(trained);

            Assert.Equal(expected, db.GetMatch(glyph, new List<ImageSplitterItem> { item }, item, 0, true, 25)?.Text);
            Assert.Equal(baseLetter, trained.Text);
        }

        [Fact]
        public void DetachedMarkOffLeftEdgeDoesNotBecomeOgonek()
        {
            var body = Draw(20, 20, b => Ring(b, 0));
            var glyph = Draw(20, 29, b => { Ring(b, 0); Rect(b, 0, 22, 4, 7); });
            var item = new ImageSplitterItem(0, 0, glyph) { Top = 0 };

            Assert.NotEqual("ę", Database(Entry("e", body)).GetMatch(glyph, new List<ImageSplitterItem> { item }, item, 0, true, 25)?.Text);
        }

        [Theory]
        [InlineData(0, "k")]
        [InlineData(4, "k")]
        [InlineData(6, "k")]
        [InlineData(7, "ż")]
        [InlineData(8, "ż")]
        public void ComposedAccentChallengesOnlyVeryLooseUnaccentedMatches(int wrongPoints, string expected)
        {
            var body = Draw(20, 20, b => Ring(b, 0));
            var glyph = Draw(20, 30, b => { Rect(b, 7, 0, 5, 5); Ring(b, 10); });
            var loose = new NOcrChar("k") { Width = 20, Height = 30, Italic = true };
            for (var i = 0; i < 60; i++)
            {
                var point = i < wrongPoints ? new Point(10, 15) : new Point(1, 11);
                loose.LinesForeground.Add(new NOcrPoint(point, point));
            }
            var db = Database(Entry("z", body, 10), loose);
            var item = new ImageSplitterItem(0, 0, glyph) { Top = 0 };

            Assert.Equal("k", db.GetMatchSingle(glyph, 0, true, 25)?.Text);
            var match = db.GetMatch(glyph, new List<ImageSplitterItem> { item }, item, 0, true, 25);
            Assert.Equal(expected, match?.Text);
            Assert.True(match.Italic);
            Assert.Equal("k", loose.Text);
        }

        [Fact]
        public void EmbeddedLatinContainsNewHandLabeledEntriesWithoutRewritingPersonalDatabase()
        {
            var path = Path.Combine(_folder, "Latin.nocr");
            var db = new NOcrDb(path);
            db.Add(Entry("PERSONAL", Draw(20, 20, b => Ring(b, 0))));
            db.Save();
            var personalBytes = File.ReadAllBytes(path);
            var upgraded = new NOcrDb(path);

            Assert.True(upgraded.TotalCharacterCount >= 2372);
            var combinedCount = upgraded.TotalCharacterCount;
            Assert.Equal("PERSONAL", upgraded.OcrCharactersCombined.First().Text);
            foreach (var expected in new[] { ("yt", 22, 32), ("ts", 42, 41), ("wy", 32, 23), ("'r", 26, 42), ("i", 3, 26), ("ft", 33, 40) })
                Assert.Contains(upgraded.OcrCharactersCombined, c => c.Text == expected.Item1 && c.Width == expected.Item2 && c.Height == expected.Item3);
            Assert.Equal(personalBytes, File.ReadAllBytes(path));
            upgraded.LoadOcrCharacters();
            Assert.Equal(combinedCount, upgraded.TotalCharacterCount);
        }
    }
}
