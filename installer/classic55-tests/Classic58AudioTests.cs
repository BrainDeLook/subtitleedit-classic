using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Forms;

namespace Classic54Tests;

public class Classic58AudioTests
{
    [Fact]
    public void OffsetButtonsAndReset()
    {
        using var form = new ClassicSyncAudioTrack("", 0, 0);
        var shift = (NumericUpDown)form.Controls[0].Controls.OfType<NumericUpDown>().First();
        foreach (var delta in new[] { -1000, -100, -10, 10, 100, 1000, 100, 0 })
        {
            var before = shift.Value;
            var button = (Button)form.Controls.Find("offset" + delta, true).Single();
            typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(button, new object[] { EventArgs.Empty });
            Assert.Equal(delta == 0 ? 0m : before + delta, shift.Value);
        }
    }

    [Theory]
    [InlineData(-0.4)]
    [InlineData(0.4)]
    public async Task ShiftSecondAudioOnly(double seconds)
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N"));
        var source = path + ".mkv";
        var output = path + "-shift.mkv";
        var token = CancellationToken.None;
        await ClassicMediaJobs.Render("-f lavfi -i color=s=160x90:d=2 -f lavfi -i sine=frequency=300:d=2 -f lavfi -i sine=frequency=600:d=2 -map 0:v -map 1:a -map 2:a -c:v libx264 -c:a pcm_s16le", source, token);
        var media = await ClassicMediaJobs.Probe(source, token);
        media.Streams.Insert(1, new ClassicMediaStream { Index = 17, Type = "data" });
        await ClassicVideoTools.ShiftAudioTrack(source, output, media, 2, seconds, null, token);
        Assert.Equal(3, (await ClassicMediaJobs.Probe(output, token)).Streams.Count);
        foreach (var track in new[] {0, 1})
        {
            var result = await ClassicMediaJobs.Capture(ClassicMediaJobs.ProbePath,
                "-v error -select_streams a:" + track + " -show_entries packet=pts_time -of csv=p=0 " + ClassicMediaJobs.Q(output), token);
            var first = double.Parse(result.Split('\n')[0], System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(Math.Abs(first - (track == 1 ? Math.Max(0, seconds) : 0)) < 0.03);
        }
    }
}
