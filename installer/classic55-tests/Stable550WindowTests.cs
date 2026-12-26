using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Http;
using Nikse.SubtitleEdit.Core.AudioToText;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Networking;
using Nikse.SubtitleEdit.Forms.AudioToText;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Forms.Tts;
using Nikse.SubtitleEdit.Forms.Options;

namespace Classic54Tests;

public class Stable550WindowTests
{
    private sealed class Reply : HttpMessageHandler
    {
        private readonly System.Net.HttpStatusCode _status;

        public Reply(System.Net.HttpStatusCode status) => _status = status;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            return Task.FromResult(new HttpResponseMessage(_status) { Content = new StringContent("SET UTF-8") });
        }
    }

    private sealed class PendingRequest : HttpMessageHandler
    {
        public int Started;
        public CancellationToken Token;
        public bool Cancelled => Token.IsCancellationRequested;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Started++;
            Token = token;
            await Task.Delay(TimeSpan.FromSeconds(15), token);
            throw new TimeoutException(request.RequestUri.Host);
        }
    }

    private static void Invoke(Form form, string name)
    {
        form.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(form, new object[] { form, EventArgs.Empty });
    }

    [Theory]
    [InlineData("DownloadVosk", "DownloadVosk_Shown")]
    [InlineData("DownloadFfmpeg", "DownloadFfmpeg_Shown")]
    [InlineData("DownloadYouTubeDl", "DownloadFfmpeg_Shown")]
    [InlineData("DownloadTesseract302", "DownloadTesseract302_Shown")]
    [InlineData("DownloadTesseract5", "DownloadTesseract5_Shown")]
    [InlineData("DownloadChromeLensCLI", "DownloadChromeLensCLI_Shown")]
    [InlineData("DownloadPaddleOcrCpu", "DownloadPaddleOcrCpu_Shown")]
    [InlineData("DownloadPaddleOcrGpu", "DownloadTesseract5_Shown")]
    [InlineData("DownloadPaddleOcrModels", "DownloadTesseract5_Shown")]
    [InlineData("WhisperDownload", "WhisperDownload_Shown")]
    [InlineData("WhisperDownloadCuda", "WhisperDownload_Shown")]
    [InlineData("WhisperDownloadXxl", "WhisperDownload_Shown")]
    [InlineData("VoskModelDownload", "buttonOK_Click")]
    [InlineData("WhisperModelDownload", "buttonOK_Click")]
    [InlineData("DictionarySecondFile", "buttonDownload_Click")]
    [InlineData("RetryFFmpeg", "DownloadFfmpeg_Shown")]
    [InlineData("GetDictionaries", "buttonDownload_Click")]
    [InlineData("GetTesseractDictionaries", "buttonDownload_Click")]
    [InlineData("GetTesseract302Dictionaries", "buttonDownload_Click")]
    [InlineData("SettingsMpv", "ButtonDownloadClick")]
    public void CancelPendingRequest(string name, string handler)
    {
        Console.WriteLine("Offline download " + name);
        var factory = (AsyncLocal<Func<HttpMessageHandler>>)typeof(DownloaderFactory)
            .GetProperty("HandlerOverride", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var previous = Configuration.Settings.General.UseLegacyDownloader;
        Configuration.Settings.General.UseLegacyDownloader = false;
        using var request = new PendingRequest();
        int calls = 0;
        factory.Value = () =>
        {
            calls++;
            if (calls == 1 && name == "DictionarySecondFile") return new Reply(System.Net.HttpStatusCode.OK);
            if (calls == 1 && name == "RetryFFmpeg") return new Reply(System.Net.HttpStatusCode.ServiceUnavailable);
            return request;
        };
        try
        {
            using Form form = name switch
            {
                "DictionarySecondFile" => new GetDictionaries(),
                "RetryFFmpeg" => new DownloadFfmpeg("FFmpeg"),
                "DownloadFfmpeg" => new DownloadFfmpeg("FFmpeg"),
                "DownloadTesseract5" => new DownloadTesseract5("5.5.5"),
                "WhisperDownload" => new WhisperDownload("cpp"),
                "WhisperDownloadCuda" => new WhisperDownload(WhisperChoice.CppCuBlas),
                "WhisperDownloadXxl" => new WhisperDownload(WhisperChoice.PurfviewFasterWhisperXxl),
                _ => (Form)Activator.CreateInstance(typeof(Main).Assembly.GetTypes().Single(t => t.Name == name && typeof(Form).IsAssignableFrom(t)))
            };
            _ = form.Handle;
            var basename = "fixture_" + Guid.NewGuid().ToString("N");
            if (name == "DictionarySecondFile")
            {
                var picker = form.Controls.Find("comboBoxDictionaries", true).Single();
                var item = picker.GetType().GetProperty("SelectedItem").GetValue(picker);
                var links = (System.Collections.Generic.List<string>)item.GetType().GetProperty("DownloadLinks").GetValue(item);
                links.Clear();
                links.Add("https://example.invalid/" + basename + ".aff");
                links.Add("https://example.invalid/" + basename + ".dic");
            }
            Invoke(form, handler);
            var wait = System.Diagnostics.Stopwatch.StartNew();
            while (request.Started == 0 && wait.ElapsedMilliseconds < 2000)
            {
                Application.DoEvents();
                if (name == "RetryFFmpeg" && calls == 1 && form.AcceptButton != null)
                {
                    Assert.True(form.Cursor != Cursors.WaitCursor);
                    Invoke(form, handler);
                }
                Thread.Sleep(2);
            }
            Assert.Equal(1, request.Started);
            form.Close();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while ((!request.Cancelled || (!form.IsDisposed && form.DialogResult != DialogResult.Cancel)) && timer.ElapsedMilliseconds < 3000)
            {
                Application.DoEvents();
                Thread.Sleep(2);
            }
            Application.DoEvents();
            if (name == "DictionarySecondFile")
            {
                Assert.True(!File.Exists(Path.Combine(Utilities.DictionaryFolder, basename + ".aff")));
                Assert.True(!File.Exists(Path.Combine(Utilities.DictionaryFolder, basename + ".dic")));
            }
            Assert.True(request.Cancelled, name);
            Assert.True(form.IsDisposed || form.DialogResult == DialogResult.Cancel, name);
            Assert.Equal(1, request.Started);
        }
        finally
        {
            factory.Value = null;
            Configuration.Settings.General.UseLegacyDownloader = previous;
        }
    }

    [Fact]
    public void ChatKeepsSender()
    {
        using var form = new NetworkChat();
        var method = typeof(NetworkChat).GetMethod("AddChatMessage");
        var type = method.GetParameters()[0].ParameterType;
        var sender = Activator.CreateInstance(type);
        type.GetProperty("UserName").SetValue(sender, "Alice");
        method.Invoke(form, new[] {sender, "Привет"});
        var row = ((ListView)form.Controls.Find("listViewChat", true).Single()).Items[0];
        Assert.Equal("Alice", row.Text);
        Assert.Equal("Привет", row.SubItems[1].Text);
        Assert.True(ReferenceEquals(sender, row.Tag));
    }

    [Fact]
    public void SessionKeyAndCancel()
    {
        using var form = new NetworkStart();
        var key = form.Controls.Find("textBoxSessionKey", true).Single();
        var previous = key.Text;
        Invoke(form, "buttonGenerateNewKey_Click");
        Assert.True(Guid.TryParse(key.Text, out _) && key.Text != previous);
        Invoke(form, "buttonCancel_Click");
        Assert.Equal(DialogResult.Cancel, form.DialogResult);
    }

    [Theory]
    [InlineData("NetworkJoin", "buttonCancel_Click")]
    [InlineData("NetworkLogAndInfo", "buttonOK_Click")]
    [InlineData("VoskDictate", "buttonCancel_Click")]
    [InlineData("PiperDownload", "buttonCancel_Click")]
    public void LocalDialogAction(string name, string action)
    {
        using Form form = name == "PiperDownload" ? new PiperDownload("Piper") :
            (Form)Activator.CreateInstance(typeof(Main).Assembly.GetTypes().Single(t => t.Name == name && typeof(Form).IsAssignableFrom(t)));
        _ = form.Handle;
        Invoke(form, action);
        Assert.Equal(action == "buttonOK_Click" ? DialogResult.OK : DialogResult.Cancel, form.DialogResult);
    }

    [Fact]
    public void PluginSearchClear()
    {
        using var form = new PluginsGet();
        var search = form.Controls.Find("textBoxSearch", true).Single();
        search.Text = "NoSuchPlugin";
        Invoke(form, "buttonSearchClear_Click");
        Assert.Equal("", search.Text);
        Assert.True(!form.Controls.Find("buttonSearchClear", true).Single().Enabled);
    }

    [Fact]
    public void ColorChooserCanPaintBeforeLoad()
    {
        using var form = new ColorChooser();
        using var bitmap = new System.Drawing.Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, form.ClientRectangle);
    }

    [Theory]
    [InlineData(200, 5000)]
    [InlineData(50, 20000)]
    [InlineData(1000, 1000)]
    [InlineData(1, 1000000)]
    public void SpeedAndScope(int percent, int expected)
    {
        var tools = Configuration.Settings.Tools;
        var old = tools.ChangeSpeedPercent;
        var scope = tools.ChangeSpeedScope;
        try
        {
            using var form = new ChangeSpeedInPercent(2);
            var input = form.Controls.Find("numericUpDownPercent", true).Single();
            input.GetType().GetProperty("Value").SetValue(input, (decimal)percent);
            ((RadioButton)form.Controls.Find("radioButtonSelectedAndForward", true).Single()).Checked = true;
            Invoke(form, "buttonOK_Click");
            Assert.True(form.SelectedIndices(new[] {1, 3}, 5).SequenceEqual(new[] {1, 2, 3, 4}));
            var cue = new Paragraph("A", 10000, 20000);
            form.AdjustParagraph(cue);
            Assert.Equal((double)expected, cue.StartTime.TotalMilliseconds);
            Assert.Equal(2.0 * expected, cue.EndTime.TotalMilliseconds);
            using var restored = new ChangeSpeedInPercent(1);
            Invoke(restored, "buttonOK_Click");
            Assert.Equal((decimal)percent, restored.Percentage);
            Assert.True(restored.SelectedIndices(new[] {2}, 4).SequenceEqual(new[] {2, 3}));
        }
        finally
        {
            tools.ChangeSpeedPercent = old;
            tools.ChangeSpeedScope = scope;
        }
    }

    [Fact]
    public void ReapplySpeedUsesOpeningTimes()
    {
        var tools = Configuration.Settings.Tools;
        var old = tools.ChangeSpeedPercent;
        try
        {
            using var form = new ChangeSpeedInPercent(0);
            var input = form.Controls.Find("numericUpDownPercent", true).Single();
            var value = input.GetType().GetProperty("Value");
            var apply = form.Controls.Find("buttonApplySpeed", true).Single();
            var click = typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
            var cue = new Paragraph("A", 10000, 12000);
            form.SpeedApplied += (_, _) => form.AdjustParagraph(cue);
            value.SetValue(input, 200m);
            click.Invoke(apply, new object[] { EventArgs.Empty });
            Assert.Equal(5000.0, cue.StartTime.TotalMilliseconds);
            Assert.Equal(DialogResult.None, form.DialogResult);
            value.SetValue(input, 50m);
            click.Invoke(apply, new object[] { EventArgs.Empty });
            Assert.Equal(20000.0, cue.StartTime.TotalMilliseconds);
            Invoke(form, "buttonOK_Click");
            Assert.Equal(20000.0, cue.StartTime.TotalMilliseconds);
            Assert.Equal(24000.0, cue.EndTime.TotalMilliseconds);
        }
        finally
        {
            tools.ChangeSpeedPercent = old;
        }
    }

    [Fact]
    public void DropFramePresetsRoundTrip()
    {
        using var form = new ChangeSpeedInPercent(0);
        var input = form.Controls.Find("numericUpDownPercent", true).Single();
        var value = input.GetType().GetProperty("Value");
        ((RadioButton)form.Controls.Find("radioButtonSpeedFromDropFrame", true).Single()).Checked = true;
        Assert.Equal(100.1001m, (decimal)value.GetValue(input));
        ((RadioButton)form.Controls.Find("radioButtonToDropFrame", true).Single()).Checked = true;
        Assert.Equal(99.9001m, (decimal)value.GetValue(input));
        ((RadioButton)form.Controls.Find("radioButtonSpeedCustom", true).Single()).Checked = true;
        Assert.True(input.Enabled);
    }

    [Fact]
    public void UpdateEscape()
    {
        using var main = new Main();
        using var form = new CheckForUpdates(main);
        _ = form.Handle;
        typeof(Form).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(form, new object[] { new KeyEventArgs(Keys.Escape) });
        Assert.Equal(DialogResult.Cancel, form.DialogResult);
    }
}
