using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.NetflixQualityCheck;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Classic54Tests
{
    public sealed class Classic55Beta17UiTests
    {
        [Theory]
        [InlineData(24, "", 0)]
        [InlineData(24, "1000  1001", 0)]
        [InlineData(27, "", 1)]
        [InlineData(24, "1  0", 1)]
        public void NetflixTtmlUsesNamespacesAndValidatesMultipliers(int rate, string multiplier, int expected)
        {
            var attribute = multiplier.Length == 0 ? "" : $" t:frameRateMultiplier='{multiplier}'";
            var subtitle = new Subtitle
            {
                Header = $"<tt xmlns='http://www.w3.org/ns/ttml' xmlns:t='http://www.w3.org/ns/ttml#parameter' t:frameRate = '{rate}'{attribute}/>"
            };
            var controller = new NetflixQualityController();
            controller.RunChecks(subtitle, new List<INetflixQualityChecker> { new NetflixCheckTimedTextFrameRate() });
            Assert.Equal(expected, controller.Records.Count);
            foreach (var record in controller.Records) Assert.False(record.CanBeFixed);
        }

        [Theory]
        [InlineData(1040, false)]
        [InlineData(1080, false)]
        [InlineData(1120, true)]
        public void NetflixKeepsInvalidGapRepairsReportOnly(int nextStart, bool canRepair)
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("First", 1000, nextStart));
            subtitle.Paragraphs.Add(new Paragraph("Second", nextStart, 2040));
            var controller = new NetflixQualityController { FrameRate = 25 };
            controller.RunChecks(subtitle, new List<INetflixQualityChecker> { new NetflixCheckTwoFramesGap() });
            var record = Assert.Single(controller.Records);
            Assert.Equal(canRepair, record.CanBeFixed);
            var result = controller.ApplyFixes(subtitle, controller.Records);
            Assert.Equal(canRepair ? nextStart - 80 : nextStart, result.Paragraphs[0].EndTime.TotalMilliseconds);
        }

        [Theory]
        [InlineData(false, "I have 5 apples…", 1000)]
        [InlineData(true, "I have five apples…", 920)]
        public void NetflixAppliesSelectedTextAndTimingFixesWithoutChangingOriginal(bool selectRest, string text, int end)
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("I have 5 apples...", 0, 1000));
            subtitle.Paragraphs.Add(new Paragraph("Next", 1000, 2000));
            var controller = new NetflixQualityController { FrameRate = 25 };
            controller.RunChecks(subtitle, new List<INetflixQualityChecker>
            {
                new NetflixCheckEllipsesNotThreeDots(), new NetflixCheckNumbersOneToTenSpellOut(), new NetflixCheckTwoFramesGap(),
            });
            Assert.Equal(3, controller.Records.Count);
            var result = controller.ApplyFixes(subtitle, selectRest ? controller.Records : controller.Records.Take(1));
            Assert.Equal(text, result.Paragraphs[0].Text);
            Assert.Equal(end, result.Paragraphs[0].EndTime.TotalMilliseconds);
            Assert.Equal("I have 5 apples...", subtitle.Paragraphs[0].Text);
            Assert.Equal(1000, subtitle.Paragraphs[0].EndTime.TotalMilliseconds);
        }

        [Fact]
        public void NetflixFormRendersAndReportsDocumentWarningsWithoutThrowing()
        {
            var subtitle = new Subtitle
            {
                Header = "<tt xmlns='http://www.w3.org/ns/ttml' xmlns:t='http://www.w3.org/ns/ttml#parameter' t:frameRate='27'/>"
            };
            subtitle.Paragraphs.Add(new Paragraph("Two  spaces.", 0, 2000));
            using var form = new NetflixFixErrors(subtitle, new TimedText10(), "", "", 24);
            var list = (ListView)form.Controls.Find("listViewFixes", true).Single();
            Assert.True(list.Items.Cast<ListViewItem>().Any(item => item.Text.Length == 0 && !item.Checked &&
                item.SubItems[1].Text.Contains("Frame rate")));
            var controller = (NetflixQualityController)typeof(NetflixFixErrors)
                .GetField("_netflixQualityController", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
            Assert.True(controller.ExportCsv().Contains("Frame rate"));
        }

        [Theory]
        [InlineData("Classic")]
        [InlineData("Pastel")]
        public void EmptyPanelArtUsesPackagedBitmaps(string theme)
        {
            foreach (var file in new[] { "VideoBackground.jpg", "WaveformBackground.png" })
            {
                using var stream = typeof(Main).Assembly.GetManifestResourceStream("EmptyPanels/" + theme + "/" + file);
                Assert.NotNull(stream);
                using var image = Image.FromStream(stream);
                Assert.True(image.Width > 64 && image.Height > 64);
            }
        }
    }
}
