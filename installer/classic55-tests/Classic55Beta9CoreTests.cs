using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Classic54Tests
{
    public sealed class Classic55Beta9CoreTests
    {
        [Theory]
        [InlineData("ass")]
        [InlineData("ssa")]
        public void CommasInEffectCannotShiftIntoSubtitleText(string extension)
        {
            SubtitleFormat format = extension == "ass" ? (SubtitleFormat)new AdvancedSubStationAlpha() : new SubStationAlpha();
            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph("Hello", 1000, 2000) { Effect = "a=rgb(1,2,3)" });
            var result = new Subtitle();
            format.LoadSubtitle(result, source.ToText(format).SplitToLines(), null);
            var cue = Assert.Single(result.Paragraphs);
            Assert.Equal("Hello", cue.Text);
            Assert.Equal("a=rgb(1;2;3)", cue.Effect);
        }

        [Theory]
        [InlineData("itt")]
        [InlineData("ttml")]
        public void ParagraphColorAndNestedOverrideStayInTextInsteadOfEffect(string extension)
        {
            SubtitleFormat format = extension == "itt" ? (SubtitleFormat)new ItunesTimedText() : new TimedText10();
            var xml = "<tt xmlns=\"http://www.w3.org/ns/ttml\" xmlns:tts=\"http://www.w3.org/ns/ttml#styling\" xml:lang=\"en\"><head><layout><region xml:id=\"bottom\"/></layout></head><body region=\"bottom\"><div>" +
                      "<p begin=\"00:00:01.000\" end=\"00:00:02.000\" tts:color=\"rgb(205,205,255)\">[phaser]<span tts:color=\"white\"> and voice</span></p></div></body></tt>";
            var result = new Subtitle();
            format.LoadSubtitle(result, xml.SplitToLines(), null);
            var cue = Assert.Single(result.Paragraphs);
            Assert.Equal("<font color=\"rgb(205,205,255)\">[phaser]<font color=\"white\"> and voice</font></font>", cue.Text);
            Assert.Equal("region=bottom", cue.Effect);
            var ass = new Subtitle();
            new AdvancedSubStationAlpha().LoadSubtitle(ass, result.ToText(new AdvancedSubStationAlpha()).SplitToLines(), null);
            Assert.DoesNotContain("rgb(205", ass.Paragraphs[0].Text);
            Assert.Contains("[phaser]", ass.Paragraphs[0].Text);
            var roundtrip = new Subtitle();
            format.LoadSubtitle(roundtrip, result.ToText(format).SplitToLines(), null);
            Assert.Contains("[phaser]", roundtrip.Paragraphs[0].Text);
            Assert.Contains("color=", roundtrip.Paragraphs[0].Text);
        }

        [Theory]
        [InlineData(1256, "ساکت باش!")]
        [InlineData(1256, "دکتر گفت بايد استراحت کند.")]
        [InlineData(1256, "ديگر نمي‌توانم تحمل کنم.\r\nتو کي هستي؟")]
        [InlineData(1256, "أمي تنتظرنا.")]
        [InlineData(1256, "تم يہاں کيا کر رہے ہو؟")]
        [InlineData(1256, "چاوترووکاندن\r\nهاوشانکراو\r\nزمان\r\nئاگر\r\nزووم")]
        [InlineData(1253, "ΠΟΥ ΗΣΟΥΝ ΟΛΗ ΤΗ ΝΥΧΤΑ;\r\nΓΙΑΤΙ ΜΟΥ ΕΙΠΕΣ ΨΕΜΑΤΑ;")]
        [InlineData(1250, "ŽÁDNÝ PROBLÉM.\r\nČEKÁM TADY UŽ DVĚ HODINY.")]
        public void ShortArabicScriptEncodingDoesNotStealOtherCapitalAlphabets(int codePage, string text)
        {
            var encoding = Encoding.GetEncoding(codePage);
            var srt = "1\r\n00:00:01,000 --> 00:00:02,000\r\n" + text + "\r\n";
            var bytes = encoding.GetBytes(srt);
            var detected = LanguageAutoDetect.DetectAnsiEncoding(bytes);
            if (codePage == 1256) Assert.Equal(1256, detected.CodePage);
            else Assert.NotEqual(1256, detected.CodePage);
            Assert.Equal(srt, detected.GetString(bytes));
        }
    }
}
