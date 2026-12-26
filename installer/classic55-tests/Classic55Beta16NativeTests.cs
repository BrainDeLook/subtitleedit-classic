using System.Linq;
using System.Reflection;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Plugins;

namespace Classic54Tests
{
    public sealed class Classic55Beta16NativeTests
    {
        [Theory]
        [InlineData("--ff_track 2 --vad_filter true", 1, "--vad_filter true")]
        [InlineData("--ff_track=\"3\"", 2, "")]
        [InlineData("--initial_prompt \"literal --ff_track 3\" --ff_track=1", 0, "--initial_prompt \"literal --ff_track 3\"")]
        [InlineData("--initial_prompt \"literal --ff_track 3\"", null, "--initial_prompt \"literal --ff_track 3\"")]
        public void PurfviewExtractsTheRequestedTrackAndPassesASingleTrackWave(string args, int? index, string cleaned)
        {
            var type = typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Forms.AudioToText.WhisperAudioToText", true);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            Assert.Equal(index, (int?)type.GetMethod("PurfviewTrackIndex", flags).Invoke(null, new object[] { args }));
            Assert.Equal(cleaned, (string)type.GetMethod("PurfviewArgumentsForWave", flags).Invoke(null, new object[] { args }));
        }

        [Fact]
        public void PluginDescriptionCarriesTheColourOnlyForMarkedCues()
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("Marked", 0, 1000) { Bookmark = "Review", BookmarkColor = 2 });
            subtitle.Paragraphs.Add(new Paragraph("Plain", 1000, 2000) { BookmarkColor = 2 });
            var payload = ClassicBatchPlugin.DescribeSubtitle(subtitle, new SubRip(), "test.srt");
            Assert.Equal(2, payload.Paragraphs[0].BookmarkColor);
            Assert.Equal(0, payload.Paragraphs[1].BookmarkColor);
        }

        [Fact]
        public void PaletteRanksExactMatchesBeforeTypos()
        {
            var commands = new[]
            {
                new ClassicPaletteCommand { Id = "openFiles", Name = "Open files" },
                new ClassicPaletteCommand { Id = "openFields", Name = "Open fields" },
            };
            Assert.Equal("openFiles", ClassicCommandPalette.Filter(commands, "open files").First().Id);
            Assert.Equal("openFiles", ClassicCommandPalette.Filter(commands, "open fiiles").Single().Id);
        }
    }
}
