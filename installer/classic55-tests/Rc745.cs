using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests;

public sealed class Rc745
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void RuntimePins()
    {
        Assert.Equal("https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe", DownloadYouTubeDl.Url);
        Assert.Equal("b13494", ClassicLlamaServer.Release);
        var engine = new SpeechEngine { Family = "crisp" };
        foreach (var build in new[] { "cpu", "cpu-legacy", "vulkan", "cuda", "cuda13" })
            Assert.Equal("https://github.com/CrispStrobe/CrispASR/releases/download/v0.8.61/crispasr-windows-x86_64-" + build + ".zip",
                ClassicSpeechCatalog.RuntimeUrl(engine, build));
    }

    [Fact]
    public void UpdatedLanguages()
    {
        const string label = "Merge cues with identical time codes on load";
        Assert.Equal("Spoji linije s istim vremenskim kodovima pri učitavanju", ClassicLocalization.ForCulture("hr-HR", "", label));
        Assert.Equal("読み込み時にタイムコードが同一の字幕を統合する", ClassicLocalization.ForCulture("ja-JP", "", label));
        Assert.Equal("Dışa aktarılmamış değişiklikler", ClassicLocalization.ForCulture("tr-TR", "", "Unexported changes"));
    }

    [Fact]
    public void CinemaStars()
    {
        using var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -25000 };
        using var view = new VideoPlayerContainer { Dock = DockStyle.Fill };
        form.Controls.Add(view);
        form.Show();
        using var art = new Bitmap(100, 100);
        var type = typeof(VideoPlayerContainer);
        type.GetProperty("EmptyArtwork", Private).SetValue(view, art);
        type.GetProperty("EmptyBackdropTheme", Private).SetValue(view, "Dark");
        var animate = type.GetProperty("AnimateEmptyBackdrop", Private);
        var panel = (Control)type.GetProperty("PanelPlayer").GetValue(view);
        panel.Size = new Size(320, 180);
        using var bmp = new Bitmap(320, 180);
        using var graphics = Graphics.FromImage(bmp);
        int Render()
        {
            graphics.Clear(Color.Transparent);
            type.GetMethod("DrawEmptyBackdrop", Private).Invoke(view, new object[] { graphics, false });
            int sum = 0;
            for (int x = 0; x < bmp.Width; x++)
                for (int y = 0; y < bmp.Height; y++)
                    sum += bmp.GetPixel(x, y).A * (x + 1);
            return sum;
        }
        animate.SetValue(view, true);
        int first = Render();
        System.Threading.Thread.Sleep(150);
        Assert.True(first > 0 && Render() != first);
        animate.SetValue(view, false);
        Assert.Equal(0, Render());
        Assert.False(((Timer)type.GetField("_emptyBackdropTimer", Private).GetValue(view)).Enabled);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void InactiveGridSelection(bool dark, bool rtl)
    {
        var settings = Configuration.Settings.General;
        var saved = (settings.UseDarkTheme, settings.RightToLeftMode);
        using var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -25000 };
        using var list = new SubtitleListView { Dock = DockStyle.Fill };
        var editor = new TextBox { Dock = DockStyle.Bottom };
        form.Controls.AddRange(new Control[] { list, editor });
        form.Show();
        editor.Focus();
        try
        {
            settings.UseDarkTheme = dark;
            settings.RightToLeftMode = rtl;
            var row = list.Items.Add("");
            while (row.SubItems.Count < list.Columns.Count) row.SubItems.Add("");
            row.Selected = true;
            row.BackColor = list.BackColor;
            using var bmp = new Bitmap(140, 25);
            using var g = Graphics.FromImage(bmp);
            var draw = typeof(SubtitleListView).GetMethod("SubtitleListView_DrawSubItem", Private);
            int Pixel(int column)
            {
                g.Clear(Color.Magenta);
                var args = new DrawListViewSubItemEventArgs(g, new Rectangle(0, 0, 140, 25), row,
                    row.SubItems[column], 0, column, list.Columns[column], ListViewItemStates.Selected);
                draw.Invoke(list, new object[] { list, args });
                return bmp.GetPixel(125, 10).ToArgb();
            }
            list.GridFormattingMode = ClassicGridFormattingMode.ShowFormatting;
            var idle = Pixel(list.ColumnIndexText);
            var number = Pixel(0);
            typeof(SubtitleListView).GetMethod("SetHoverSelection", Private).Invoke(list, new object[] { 0 });
            var hover = Pixel(list.ColumnIndexText);
            var numberOver = Pixel(0);
            Console.WriteLine($"dark={dark} rtl={rtl} idle={idle:X8}/{number:X8} hover={hover:X8}/{numberOver:X8}");
            Assert.True(idle != hover);
            Assert.Equal(idle, number);
            Assert.Equal(hover, numberOver);
            list.GridFormattingMode = ClassicGridFormattingMode.ShowTags;
            Assert.Equal(hover, Pixel(list.ColumnIndexText));
            typeof(SubtitleListView).GetMethod("SetHoverSelection", Private).Invoke(list, new object[] { -1 });
            Assert.Equal(idle, Pixel(list.ColumnIndexText));
        }
        finally
        {
            (settings.UseDarkTheme, settings.RightToLeftMode) = saved;
        }
    }
}
