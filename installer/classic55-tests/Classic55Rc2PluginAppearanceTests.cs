using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Http;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Plugins;

namespace Classic54Tests;

public sealed class Classic55Rc2PluginAppearanceTests
{
    [Fact]
    public void PluginProgressFooterFitsAtMinimumAndDefaultSizes()
    {
        using var form = new PluginsGet();
        foreach (var size in new[] { form.Size, form.MinimumSize })
        {
            form.Size = size;
            form.PerformLayout();
            var tabs = (TabControl)form.Controls["tabControlPlugins"];
            var status = form.Controls["labelPleaseWait"];
            var progress = form.Controls["pluginDownloadProgress"];
            var cancel = form.Controls["cancelPluginDownload"];
            var ok = form.Controls["buttonOK"];
            Assert.True(tabs.Bottom < status.Top);
            Assert.True(status.Bottom < progress.Top);
            Assert.True(status.Right < cancel.Left);
            Assert.True(progress.Bottom < ok.Top);
            Assert.True(cancel.Right <= form.ClientSize.Width);
        }
    }

    [Fact]
    public void ThemeMessagesAlwaysUseOpaqueColorsAndPresetKeepsCustomColors()
    {
        var getTheme = typeof(ClassicBatchPlugin).GetMethod("GetThemeColors", BindingFlags.Static | BindingFlags.NonPublic);
        var theme = getTheme.Invoke(null, new object[] { true, Color.FromArgb(0, 10, 20, 30), Color.FromArgb(1, 200, 201, 202), Color.FromArgb(2, 255, 0, 0) });
        var colorStrings = theme.GetType().GetProperties().Where(property => property.PropertyType == typeof(string));
        Assert.NotEmpty(colorStrings);
        Assert.All(colorStrings, property => Assert.StartsWith("#FF", (string)property.GetValue(theme)));

        var general = Configuration.Settings.General;
        var oldDark = general.UseDarkTheme;
        var oldPreset = general.UseBrownForestTheme;
        var back = general.DarkThemeBackColor;
        try
        {
            general.UseDarkTheme = true;
            general.UseBrownForestTheme = true;
            Assert.Equal(Color.FromArgb(0x21, 0x1C, 0x17), DarkTheme.BackColor);
            Assert.Equal(Color.FromArgb(0xFA, 0xED, 0xDA), DarkTheme.ForeColor);
            general.UseBrownForestTheme = false;
            Assert.Equal(back, DarkTheme.BackColor);
        }
        finally
        {
            general.UseDarkTheme = oldDark;
            general.UseBrownForestTheme = oldPreset;
        }
    }

    [Fact]
    public void RtlItalicReservesSpaceAndFormattingRemainsLegible()
    {
        using var image = new Bitmap(100, 100);
        using var graphics = Graphics.FromImage(image);
        using var font = new Font("Segoe UI", 13);
        var bearing = typeof(ClassicGridPainter).GetMethod("GetHorizontalBearing", BindingFlags.Static | BindingFlags.NonPublic);
        var runs = ClassicGridMarkup.Parse("<i>סוף</i>", ClassicGridFormattingMode.ShowFormatting);
        var ltr = (int)bearing.Invoke(null, new object[] { graphics, font, false, runs, false });
        var rtl = (int)bearing.Invoke(null, new object[] { graphics, font, true, runs, false });
        Assert.True(rtl > ltr);

        const string text = "<font color=\"#F5F5F5\">first</font> <font color=\"#0000FF\">second</font>";
        using var textbox = new AdvancedTextBox { BackColor = Color.White, ForeColor = Color.Black };
        var handle = textbox.Handle;
        textbox.Text = text;
        textbox.Select(text.IndexOf("#F5F5F5", StringComparison.Ordinal), 7);
        Assert.Equal(Color.Black.ToArgb(), textbox.SelectionColor.ToArgb());
        textbox.Select(text.IndexOf("#0000FF", StringComparison.Ordinal), 7);
        Assert.Equal(Color.Blue.ToArgb(), textbox.SelectionColor.ToArgb());
    }

    [Fact]
    public void DownloadRejectsErrorResponsesBeforeWritingDestination()
    {
        using var downloader = new HttpClientDownloader(new HttpClient(new MissingPackageHandler()));
        using var destination = new MemoryStream();
        Assert.Throws<HttpRequestException>(() =>
            downloader.DownloadAsync("https://example.test/plugin.zip", destination).GetAwaiter().GetResult());
        Assert.Equal(0L, destination.Length);
    }

    [Fact]
    public async Task DownloadWithoutContentLengthCancelsAnInProgressRead()
    {
        using var source = new PendingPackageStream();
        using var downloader = new HttpClientDownloader(new HttpClient(new StreamingPackageHandler(source)));
        using var destination = new MemoryStream();
        using var cancellation = new CancellationTokenSource();
        var download = downloader.DownloadAsync("https://example.test/plugin.zip", destination, cancellationToken: cancellation.Token);
        Assert.Same(source.Started.Task, await Task.WhenAny(source.Started.Task, Task.Delay(2000)));
        cancellation.Cancel();
        var completed = await Task.WhenAny(download, Task.Delay(2000));
        source.Pending.TrySetResult(0);
        Assert.Same(download, completed);
        Assert.True(download.IsCanceled);
    }

    private sealed class MissingPackageHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("Missing") });
    }

    private sealed class StreamingPackageHandler : HttpMessageHandler
    {
        private readonly Stream _source;

        public StreamingPackageHandler(Stream source) => _source = source;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(_source) });
    }

    private sealed class PendingPackageStream : Stream
    {
        public TaskCompletionSource<bool> Started { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<int> Pending { get; } = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            using var registration = cancellationToken.Register(() => Pending.TrySetCanceled());
            Started.TrySetResult(true);
            return await Pending.Task.ConfigureAwait(false);
        }
    }
}
