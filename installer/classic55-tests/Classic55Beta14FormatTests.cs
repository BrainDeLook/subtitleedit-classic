using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Classic54Tests
{
    public sealed class Classic55Beta14FormatTests : IDisposable
    {
        private readonly string _directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta14-formats-" + Guid.NewGuid().ToString("N"));

        public Classic55Beta14FormatTests()
        {
            Directory.CreateDirectory(_directory);
        }

        public void Dispose()
        {
            Directory.Delete(_directory, true);
        }

        [Fact]
        public void FastTextReaderMatchesStreamReaderAcrossPreamblesAndDecoders()
        {
            var encodings = new[] { Encoding.UTF8, new UTF8Encoding(false), Encoding.GetEncoding(1251), Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF32 };
            var prefixes = new[]
            {
                new byte[0],
                new byte[] { 0xef },
                new byte[] { 0xef, 0xbb },
                Encoding.UTF8.GetPreamble(),
                new byte[] { 0xff, 0xfe, 0x00 },
                Encoding.Unicode.GetPreamble(),
                Encoding.BigEndianUnicode.GetPreamble(),
                Encoding.UTF32.GetPreamble(),
                new UTF32Encoding(true, true).GetPreamble(),
            };
            var payloads = new[]
            {
                new byte[0],
                Encoding.UTF8.GetBytes("1\r\n00:00:01,000 --> 00:00:02,000\r\nHej, мир, 世界\r\n"),
                new byte[] { 0x41, 0x42, 0xc3 },
                new byte[] { 0x41, 0xff, 0x42, 0x80 },
            };
            var path = Path.Combine(_directory, "encoding.txt");
            foreach (var encoding in encodings)
            foreach (var prefix in prefixes)
            foreach (var payload in payloads)
            {
                File.WriteAllBytes(path, prefix.Concat(payload).ToArray());
                using (var reader = new StreamReader(path, encoding, true))
                {
                    var expected = reader.ReadToEnd();
                    var actual = FileUtil.ReadAllTextShared(path, encoding, out var actualEncoding);
                    var label = $"{encoding.WebName} prefix {BitConverter.ToString(prefix)} payload {BitConverter.ToString(payload)}";
                    Assert.True(expected == actual, label);
                    Assert.True(reader.CurrentEncoding.CodePage == actualEncoding.CodePage, label);
                }
            }
        }

        [Fact]
        public void DefaultEncodingCacheTracksChangedSettingAndLoadsLegacyText()
        {
            var path = Path.Combine(_directory, "russian.srt");
            var settings = Configuration.Settings.General;
            var previousEncoding = settings.DefaultEncoding;
            var previousAutoGuess = settings.AutoGuessAnsiEncoding;
            try
            {
                var encoding = Encoding.GetEncoding(1251);
                File.WriteAllText(path, "1\n00:00:01,000 --> 00:00:02,000\nПривет, мир!\n", encoding);
                settings.AutoGuessAnsiEncoding = false;
                settings.DefaultEncoding = Encoding.GetEncoding(1252).WebName;
                Assert.Equal(1252, LanguageAutoDetect.GetEncodingFromFile(path).CodePage);
                settings.DefaultEncoding = encoding.WebName;
                var subtitle = new Subtitle();
                Assert.Equal(typeof(SubRip), subtitle.LoadSubtitle(path, out var actualEncoding, null).GetType());
                Assert.Equal(1251, actualEncoding.CodePage);
                Assert.Equal("Привет, мир!", Assert.Single(subtitle.Paragraphs).Text);
            }
            finally
            {
                settings.DefaultEncoding = previousEncoding;
                settings.AutoGuessAnsiEncoding = previousAutoGuess;
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void KeepsValidSrtCuesBeforeAndAfterMalformedTiming(bool badFirst)
        {
            const string malformed = "44\nNaN --> NaN\n123\nOrphaned text\n\n";
            const string first = "1\n00:00:01,234 --> 00:00:03,456\nFirst\n\n";
            const string last = "2\n00:00:04,567 --> 00:00:06,789\nLast\n";
            var subtitle = Open(".srt", badFirst ? malformed + first + last : first + malformed + last, typeof(SubRip));
            Assert.Equal(new[] { "First", "Last" }, subtitle.Paragraphs.Select(cue => cue.Text));
            Assert.Equal(1234d, subtitle.Paragraphs[0].StartTime.TotalMilliseconds);
            Assert.Equal(6789d, subtitle.Paragraphs[1].EndTime.TotalMilliseconds);
        }

        [Theory]
        [InlineData("NaN")]
        [InlineData("1e309")]
        [InlineData("999999999:59:59,999")]
        [InlineData("36000001.1")]
        public void GenericCsvDropsUnrepresentableTimesAndKeepsValidSeconds(string invalid)
        {
            var lines = new List<string>
            {
                "start,end,text",
                "1.234,3.456,First",
                $"\"{invalid}\",\"{invalid}\",Bad row",
                "4.567,6.789,Last",
            };
            var subtitle = new UnknownFormatImporter().AutoGuessImport(lines, "test.csv");
            Assert.Equal(new[] { "First", "Last" }, subtitle.Paragraphs.Select(cue => cue.Text));
            Assert.Equal(new[] { 1234d, 4567d }, subtitle.Paragraphs.Select(cue => cue.StartTime.TotalMilliseconds));
            Assert.Equal(new[] { 3456d, 6789d }, subtitle.Paragraphs.Select(cue => cue.EndTime.TotalMilliseconds));
        }

        [Fact]
        public void GenericCsvKeepsUnrecognizedTimesAndRecognizedMillisecondHeaders()
        {
            var lines = new List<string>
            {
                "start_ms,end_ms,text",
                "1200,2400,First",
                "Infinity,3400,Invalid",
                "01:23,1.5s,Unrecognized",
                "4200,5400,Last",
            };
            var subtitle = new UnknownFormatImporter().AutoGuessImport(lines, "test.csv");
            Assert.Equal(new[] { "First", "Unrecognized", "Last" }, subtitle.Paragraphs.Select(cue => cue.Text));
            Assert.Equal(new[] { 1200d, 0d, 4200d }, subtitle.Paragraphs.Select(cue => cue.StartTime.TotalMilliseconds));
            Assert.Equal(new[] { 2400d, 0d, 5400d }, subtitle.Paragraphs.Select(cue => cue.EndTime.TotalMilliseconds));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void NuendoDropsBrokenContinuationAndKeepsValidMultilineCue(bool previous)
        {
            const string header = "\"Character\",\"Timecode In\",\"Timecode Out\",\"Dialogue\"\n";
            const string first = ",00:00:00:00,00:00:01:00,\"Previous cue\"\n";
            const string malformed = ",00:00:01:00,00:00:03:05,\"Hello\"00:04:00,00:00:06:00,\"Second line\nThird line\"\n";
            const string last = ",00:00:07:00,00:00:10:00,\"Keep me\nAnd this line\"";
            var subtitle = Open(".csv", header + (previous ? first : string.Empty) + malformed + last, typeof(CsvNuendo));
            var kept = "Keep me" + Environment.NewLine + "And this line";
            Assert.Equal(previous ? new[] { "Previous cue", kept } : new[] { kept }, subtitle.Paragraphs.Select(cue => cue.Text));
        }

        [Fact]
        public void LoadsTtmlWithBothAnUnescapedAmpersandAndAnInvalidControlCharacter()
        {
            const string content = "<tt xmlns=\"http://www.w3.org/ns/ttml\"><body><div>" +
                "<p begin=\"00:00:01.000\" end=\"00:00:03.\u001c000\">Tom & Jerry</p></div></body></tt>";
            var cue = Assert.Single(Open(".ttml", content, typeof(TimedText10)).Paragraphs);
            Assert.Equal("Tom & Jerry", cue.Text);
            Assert.Equal(1000d, cue.StartTime.TotalMilliseconds);
            Assert.Equal(3000d, cue.EndTime.TotalMilliseconds);
        }

        [Fact]
        public void DropsNonFiniteYouTubeTimedTextCuesWithoutDroppingValidCues()
        {
            Nikse.SubtitleEdit.Logic.ClassicFormats.ClassicFormatRegistry.Register();
            const string content = "<timedtext format=\"3\"><body>" +
                "<p t=\"1000\" d=\"750\">First</p><p t=\"NaN\" d=\"1000\">Invalid</p>" +
                "<p t=\"2000\" d=\"Infinity\">Also invalid</p><p t=\"3000\" d=\"500\">Last</p>" +
                "</body></timedtext>";
            var subtitle = Open(".ytt", content, typeof(YouTubeTimedText));
            Assert.Equal(new[] { "First", "Last" }, subtitle.Paragraphs.Select(cue => cue.Text));
            Assert.Equal(new[] { 1750d, 3500d }, subtitle.Paragraphs.Select(cue => cue.EndTime.TotalMilliseconds));
        }

        private Subtitle Open(string extension, string content, Type expectedFormat)
        {
            var path = Path.Combine(_directory, "fixture" + extension);
            File.WriteAllText(path, content);
            var subtitle = new Subtitle();
            var format = subtitle.LoadSubtitle(path, out _, null);
            Assert.NotNull(format);
            Assert.Equal(expectedFormat, format.GetType());
            return subtitle;
        }
    }
}
