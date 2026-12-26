using System;
using System.IO;
using System.Text;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Logic.SpellCheck;
using Nikse.SubtitleEdit.Logic.VideoOcr;

namespace Classic54Tests
{
    public class Classic55Beta19OcrTests
    {
        [Theory]
        [InlineData("microsoft-cp1251", "\r\n")]
        [InlineData("cp1251", "\n")]
        [InlineData("WINDOWS-1251", "\r\n")]
        public void NativeHunspellReadsMacedonianCodePage1251(string encoding, string newline)
        {
            var dictionary = Path.Combine(Configuration.DictionariesDirectory, "mk_MK_" + Guid.NewGuid().ToString("N"));
            var codePage = Encoding.GetEncoding(1251);
            var affix = codePage.GetBytes("SET " + encoding + newline + "TRY сакамповеќ" + newline);
            File.WriteAllBytes(dictionary + ".aff", affix);
            File.WriteAllText(dictionary + ".dic", "2" + newline + "сакам" + newline + "повеќе" + newline, codePage);

            try
            {
                using (var hunspell = Hunspell.GetHunspell(dictionary))
                {
                    Assert.True(hunspell.Spell("сакам"));
                    Assert.True(hunspell.Spell("повеќе"));
                    Assert.False(hunspell.Spell("сакамм"));
                    Assert.Contains("сакам", hunspell.Suggest("сакамм"));
                }

                Assert.Equal(affix, File.ReadAllBytes(dictionary + ".aff"));
            }
            finally
            {
                File.Delete(dictionary + ".aff");
                File.Delete(dictionary + ".dic");
            }
        }

        [Fact]
        public void CroatianRulesAreUsedInBitmapAndVideoOcr()
        {
            using (var videoRules = new ClassicVideoOcrRules("hrv"))
            {
                Assert.NotNull(videoRules.ReplaceList);
                foreach (var rules in new[] { OcrFixReplaceList.FromLanguageId("hrv"), videoRules.ReplaceList })
                {
                    Assert.Equal("jesu", rules.FixCommonWordErrors("jeus"));
                    Assert.Equal("Super", rules.FixCommonWordErrors("Suoer"));
                    Assert.Equal("nok put", rules.FixOcrErrorViaLineReplaceList("npk pzt", new Subtitle(), 0));
                }
            }
        }
    }
}
