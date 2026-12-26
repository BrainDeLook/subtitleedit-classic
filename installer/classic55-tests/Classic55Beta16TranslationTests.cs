using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Forms.Translate;

namespace Classic54Tests
{
    public sealed class Classic55Beta16TranslationTests
    {
        [Theory]
        [InlineData("[SPEAKER_00] : ")]
        [InlineData("(Speaker 2) ")]
        [InlineData("SPEAKER-003: ")]
        public void FormattingProtectsDiarizationLabelWithOrWithoutTags(string label)
        {
            var formatter = new Formatting();
            Assert.Equal("Listen to me.", formatter.SetTagsAndReturnTrimmed(label + "<i>Listen to me.</i>", "en"));
            Assert.Equal(label + "<i>Écoutez-moi.</i>", formatter.ReAddFormatting("Écoutez-moi."));

            formatter = new Formatting();
            Assert.Equal("Listen to me.", formatter.SetTagsAndReturnTrimmed("<i>" + label + "Listen to me.</i>", "en"));
            Assert.Equal("<i>" + label + "Écoutez-moi.</i>", formatter.ReAddFormatting("Écoutez-moi."));

            formatter = new Formatting();
            Assert.Equal("...", formatter.SetTagsAndReturnTrimmed(label.TrimEnd(), "en"));
            Assert.Equal(label.TrimEnd(), formatter.ReAddFormatting("ignored"));
            Assert.False(SpeakerLabelPrefix.TrySplit("A line about [Speaker 2]", out _, out _));
        }

        [Theory]
        [InlineData("\u2028")]
        [InlineData("\u2029")]
        [InlineData("\u0085")]
        public void DiarizationLabelsStopAtLineSeparators(string separator)
        {
            Assert.False(SpeakerLabelPrefix.TrySplit(separator + "[SPEAKER_01] Hello.", out _, out _));
            Assert.True(SpeakerLabelPrefix.TrySplit("[SPEAKER_01]" + separator + "Hello.", out var label, out var dialogue));
            Assert.Equal("[SPEAKER_01]", label);
            Assert.Equal(separator + "Hello.", dialogue);
        }

        [Theory]
        [InlineData("Speaker 2: مرحبًا (يا صديقي)", false)]
        [InlineData("مرحبًا (يا صديقي)", true)]
        [InlineData("Speaker 2: مرحبًا [يا صديقي]", false)]
        [InlineData("مرحبًا [يا صديقي]", true)]
        public void RightToLeftDictionaryOutputAllowsLiteralBracketsWithoutSpeakerLabels(string output, bool expected)
        {
            var dictionary = typeof(MergeAndSplitHelper).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicTranslationDictionary", true);
            var validate = dictionary.GetMethod("IsValidRuleOutput", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.Equal(expected, (bool)validate.Invoke(null, new object[] { output, true }));
        }

        [Theory]
        [InlineData("Inspector: I can hear it quite clearly, the wall is thin. Erik: Don't open that door.", "Inspector: I can hear it quite clearly, the wall is thin.|Erik: Don't open that door.")]
        [InlineData("Dr. Jones: The results came back this morning. Mrs. Meier: And what do they say?", "Dr. Jones: The results came back this morning.|Mrs. Meier: And what do they say?")]
        [InlineData("Inspector: Fine. Dr. Jones: I think we need to talk about what happened at the lab.", "Inspector: Fine.|Dr. Jones: I think we need to talk about what happened at the lab.")]
        public void AutoBreakPrefersASecondNamedSpeaker(string text, string expected)
        {
            var result = new TextSplit(text, 43, "en").AutoBreak(true, true, false, false);
            Assert.Equal(expected, result.Replace(Environment.NewLine, "|"));
        }

        [Fact]
        public void BatchCutsRequireNearBudgetNaturalBoundariesAndUseStableSpeakerNumbers()
        {
            var rows = Enumerable.Range(0, 14).Select(i => new Paragraph("[SPEAKER_00] " + new string('a', 70) + ".", i * 1000, i * 1000 + 800)).ToList();
            rows[10].Text = "(Speaker 1) " + new string('b', 70) + ".";
            for (var i = 11; i < rows.Count; i++) rows[i].Text = rows[i].Text.Replace("[SPEAKER_00]", "Speaker 001:");

            Assert.Equal(10, TranslationBatchBoundary.ChooseCount(rows, 0, 11));
            Assert.Equal(12, TranslationBatchBoundary.ChooseCount(rows, 0, 12));
            Assert.Equal(10, TranslationBatchBoundary.ChooseCount(rows, 0, 10));
            Assert.Equal(0, TranslationBatchBoundary.FindPreferredCut(rows, 0, 11, new HashSet<int> { 8, 11 }));

            rows[10].Text = rows[9].Text;
            rows[10].StartTime.TotalMilliseconds = 41000;
            rows[10].EndTime.TotalMilliseconds = 41800;
            for (var i = 11; i < rows.Count; i++)
            {
                rows[i].Text = rows[9].Text;
                rows[i].StartTime.TotalMilliseconds = 41000 + (i - 10) * 1000;
                rows[i].EndTime.TotalMilliseconds = rows[i].StartTime.TotalMilliseconds + 800;
            }
            Assert.Equal(10, TranslationBatchBoundary.ChooseCount(rows, 0, 11));
        }

        [Theory]
        [InlineData("J'ai attendu un peu; puis je suis parti vers la gare et j'ai pris le train.", ";")]
        [InlineData("J'ai attendu un peu； puis je suis parti vers la gare et j'ai pris le train.", "；")]
        public void RetainedSemicolonAnchorsTheCorrespondingCue(string translated, string semicolon)
        {
            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph("I waited a little;", 0, 1500));
            source.Paragraphs.Add(new Paragraph("then I went to the station", 1600, 3100));
            source.Paragraphs.Add(new Paragraph("and I caught the train.", 3200, 4700));
            var merged = MergeAndSplitHelper.MergeMultipleLines(source, 0, 1000, false, false);
            Assert.Equal(3, merged.ParagraphCount);
            var parts = MergeAndSplitHelper.SplitMultipleLines(merged, translated, "fr");
            Assert.Equal(3, parts.Count);
            Assert.Equal("J'ai attendu un peu" + semicolon, parts[0]);
            Assert.Equal(translated, string.Join(" ", parts.Select(Utilities.UnbreakLine)));
        }

        [Theory]
        [InlineData("German", "de", "Vielen\nDank.")]
        [InlineData("Arabic", "ar", "شكرًا\nجزيلًا.\u200f")]
        public void DictionaryPreservesSpeakerLabelAndRewrapsReplacement(string name, string code, string expected)
        {
            var dictionary = typeof(MergeAndSplitHelper).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicTranslationDictionary", true);
            var from = new TranslationPair("English", "en");
            var to = new TranslationPair(name, code);
            var rules = dictionary.GetMethod("ForPair").Invoke(null, new object[] { from, to });
            const string label = "[SPEAKER_00] : ";
            var match = dictionary.GetMethod("Match");
            var rule = match.Invoke(null, new[] { rules, label + "Thank you very much.", label + "Thank you\nvery much." });
            Assert.NotNull(rule);
            Assert.Equal(label + expected, (string)rule.GetType().GetProperty("Replacement").GetValue(rule));
            Assert.Null(match.Invoke(null, new[] { rules, "Thank you very much.", label + "Thank you\nvery much." }));
            Assert.Null(match.Invoke(null, new[] { rules, label + "Thank you very much.", label + "Thank you\n[Speaker 1] very much." }));
        }

        [Theory]
        [InlineData("pa_PK", "pa-arab")]
        [InlineData("pnb_Arab", "pa-arab")]
        [InlineData("fa_AF", "prs")]
        [InlineData("prs_Arab", "prs")]
        [InlineData("hin_Deva", "hi")]
        [InlineData("urs", "")]
        public void DictionarySelectsCorrectRegionalVariants(string language, string expected)
        {
            var dictionary = typeof(MergeAndSplitHelper).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicTranslationDictionary", true);
            Assert.Equal(expected, (string)dictionary.GetMethod("Language").Invoke(null, new object[] { new TranslationPair("", language) }));
        }
    }
}
