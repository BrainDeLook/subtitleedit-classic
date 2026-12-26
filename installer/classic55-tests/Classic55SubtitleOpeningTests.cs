using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Classic54Tests
{
    public class Classic55SubtitleOpeningTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "subtitle-opening-" + Guid.NewGuid().ToString("N"));

        [Theory]
        [InlineData(typeof(SubRip), ".srt")]
        [InlineData(typeof(AdvancedSubStationAlpha), ".ass")]
        [InlineData(typeof(SubStationAlpha), ".ssa")]
        [InlineData(typeof(WebVTT), ".webvtt")]
        [InlineData(typeof(YouTubeSbv), ".sbv")]
        [InlineData(typeof(Json), ".json")]
        public void OpensCommonFormatsAndPreservesCues(Type formatType, string extension)
        {
            var format = (SubtitleFormat)Activator.CreateInstance(formatType);
            var source = new Subtitle(new List<Paragraph> { new Paragraph("Test subtitle", 1200, 3200) });
            var fileName = WriteFixture(extension, format.ToText(source, "Fixture"));
            var subtitle = Subtitle.Parse(fileName);

            Assert.Equal(formatType, subtitle.OriginalFormat.GetType());
            var cue = Assert.Single(subtitle.Paragraphs);
            Assert.Equal("Test subtitle", cue.Text);
            Assert.Equal(1200d, cue.StartTime.TotalMilliseconds);
            Assert.Equal(3200d, cue.EndTime.TotalMilliseconds);
        }

        [Fact]
        public void DetectionRetainsSamiStyles()
        {
            var sami = Subtitle.Parse(WriteFixture(".smi", "<SAMI>\n<HEAD>\n<STYLE>.ENCC { lang: en; }</STYLE>\n</HEAD>\n<BODY>\n<SYNC Start=1200><P Class=ENCC>Test subtitle\n<SYNC Start=3200><P Class=ENCC>&nbsp;\n</BODY>\n</SAMI>"));
            Assert.NotNull(sami);
            Assert.Equal(typeof(Sami), sami.OriginalFormat.GetType());
            Assert.Contains(".ENCC", sami.Header);
            Assert.Equal("Test subtitle", Assert.Single(sami.Paragraphs).Text);
        }

        [Fact]
        public void OpensAssStyleTemplateWithoutDialogue()
        {
            var template = new AdvancedSubStationAlpha().ToText(new Subtitle(), "Fixture");
            var ass = Subtitle.Parse(WriteFixture(".ass", template));
            Assert.NotNull(ass);
            Assert.Equal(typeof(AdvancedSubStationAlpha), ass.OriginalFormat.GetType());
            Assert.Contains("[V4+ Styles]", ass.Header);
            Assert.Empty(ass.Paragraphs);
        }

        [Theory]
        [InlineData(".ttml")]
        [InlineData(".dfxp")]
        public void DetectsTimedTextWithItsAlternateExtension(string extension)
        {
            const string text = "<tt xmlns=\"http://www.w3.org/ns/ttml\"><body><div><p begin=\"1.2s\" end=\"3.2s\">Test subtitle</p></div></body></tt>";
            var oldFrameRate = Configuration.Settings.General.CurrentFrameRate;
            try
            {
                var subtitle = Subtitle.Parse(WriteFixture(extension, text));
                Assert.Equal(typeof(TimedText10), subtitle.OriginalFormat.GetType());
                Assert.Equal("Test subtitle", Assert.Single(subtitle.Paragraphs).Text);
            }
            finally
            {
                Configuration.Settings.General.CurrentFrameRate = oldFrameRate;
            }
        }

        [Fact]
        public void FailedProbeLeavesFallbackFormatAndFrameRateUsable()
        {
            var fileName = WriteFixture(".probe", "1\n00:00:01,200 --> 00:00:03,200\nTest subtitle\n");
            var oldFrameRate = Configuration.Settings.General.CurrentFrameRate;
            var subtitle = Subtitle.Parse(fileName, new List<SubtitleFormat> { new BrokenProbe(), new SubRip() });

            Assert.Equal(oldFrameRate, Configuration.Settings.General.CurrentFrameRate);
            Assert.Equal(typeof(SubRip), subtitle.OriginalFormat.GetType());
            Assert.Equal("Test subtitle", Assert.Single(subtitle.Paragraphs).Text);
        }

        [Fact]
        public void FinalCutTitleNamesKeepStylesFromTheirOwnParent()
        {
            const string xml = "<fcpxml><sequence><gap><style bold=\"1\"/><title name=\"A\" offset=\"1s\" duration=\"2s\"/><title name=\"B\" offset=\"3s\" duration=\"2s\"/></gap><gap><style italic=\"1\"/><title name=\"C\" offset=\"5s\" duration=\"2s\"/></gap></sequence></fcpxml>";
            var subtitle = Subtitle.Parse(WriteFixture(".fcpxml", xml), new FinalCutProXmlName());

            Assert.Equal(3, subtitle.Paragraphs.Count);
            Assert.Equal("<b>A</b>", subtitle.Paragraphs[0].Text);
            Assert.Equal("<b>B</b>", subtitle.Paragraphs[1].Text);
            Assert.Equal("<i>C</i>", subtitle.Paragraphs[2].Text);
        }

        private string WriteFixture(string extension, string text)
        {
            Directory.CreateDirectory(_folder);
            var fileName = Path.Combine(_folder, Guid.NewGuid().ToString("N") + extension);
            File.WriteAllText(fileName, text, Encoding.UTF8);
            return fileName;
        }

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        private sealed class BrokenProbe : SubtitleFormat
        {
            public override string Extension => ".probe";
            public override string Name => "Broken probe";
            public override string ToText(Subtitle subtitle, string title) => throw new NotSupportedException();

            public override void LoadSubtitle(Subtitle subtitle, List<string> lines, string fileName)
            {
                Configuration.Settings.General.CurrentFrameRate = 60;
                subtitle.Paragraphs.Add(new Paragraph("Discard this", 0, 1000));
                throw new FormatException("Invalid input");
            }
        }
    }
}
