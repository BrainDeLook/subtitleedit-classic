using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Ocr;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Classic54Tests;

public sealed class Classic55Beta18OcrBatchTests
{
    [Theory]
    [InlineData("fra", "piña", "pina")]
    [InlineData("fra", "PIÑA", "PINA")]
    [InlineData("eng", "piña", "pina")]
    public void OcrAccentFixerKeepsTildeEvenWhenPlainWordIsKnown(string language, string input, string dictionaryWord)
    {
        var fixer = new OcrAccentMisreadFixer(language, word => word.Equals(dictionaryWord, StringComparison.OrdinalIgnoreCase));
        Assert.False(fixer.TryFix(input, out _));
    }

    [Fact]
    public void OcrAccentFixerStillPermitsOtherRealAccentCorrections()
    {
        var fixer = new OcrAccentMisreadFixer("pol", word => word.Equals("koń", StringComparison.OrdinalIgnoreCase));
        Assert.True(fixer.TryFix("Koñ", out var corrected));
        Assert.Equal("Koń", corrected);
    }

    [Fact]
    public void OcrFormFallsBackFromRemovedFontAndRetainsPreference()
    {
        var settings = Configuration.Settings.General;
        var previousFont = settings.SubtitleFontName;
        var previousBold = settings.SubtitleTextBoxFontBold;
        const string missingFont = "Classic beta18 missing font fixture";
        try
        {
            settings.SubtitleFontName = missingFont;
            settings.SubtitleTextBoxFontBold = true;
            using var form = new VobSubOcr();
            var list = (ListView)Assert.Single(form.Controls.Find("subtitleListView1", true));
            var edit = (SETextBox)Assert.Single(form.Controls.Find("textBoxCurrentText", true));
            Assert.NotEqual(missingFont, list.Font.Name);
            Assert.NotEqual(missingFont, edit.TextBoxFont.Name);
            Assert.True(edit.TextBoxFont.Bold);
            Assert.Equal(settings.SubtitleListViewFontSize, list.Font.Size);
            Assert.Equal(settings.SubtitleTextBoxFontSize, edit.TextBoxFont.Size);
            Assert.Equal(missingFont, settings.SubtitleFontName);
        }
        finally
        {
            settings.SubtitleFontName = previousFont;
            settings.SubtitleTextBoxFontBold = previousBold;
        }
    }

    [Fact]
    public void BatchSettingsInAutoModeExposeRulesAndKeepUnsavedChecksOnLanguageChange()
    {
        var savedLanguages = Configuration.Settings.General.DefaultLanguages;
        try
        {
            Configuration.Settings.General.DefaultLanguages = "en;es";
            using var form = new FixCommonErrors { BatchMode = true };
            form.RunBatchSettings(new Subtitle(), new SubRip(), new TextEncoding(Encoding.UTF8, TextEncoding.Utf8WithoutBom), string.Empty);
            var list = (ListView)Assert.Single(form.Controls.Find("listView1", true));
            var englishRule = Assert.Single(list.Items.Cast<ListViewItem>()
                .Where(item => item.SubItems[1].Text == LanguageSettings.Current.FixCommonErrors.FixLowercaseIToUppercaseI));
            Assert.Contains(list.Items.Cast<ListViewItem>(),
                item => item.SubItems[1].Text == LanguageSettings.Current.FixCommonErrors.FixSpanishInvertedQuestionAndExclamationMarks);
            bool expected = !englishRule.Checked;
            englishRule.Checked = expected;
            var language = (NikseComboBox)Assert.Single(form.Controls.Find("comboBoxLanguage", true));
            language.SelectedIndex = language.Items.Cast<object>().ToList().FindIndex(item => item.ToString() == "English");
            Assert.Equal("en", form.Language);
            Assert.Equal(expected, englishRule.Checked);
            Assert.True(list.Items.Contains(englishRule));
            language.SelectedIndex = 0;
            Assert.Equal(string.Empty, form.Language);
            Assert.True(list.Items.Contains(englishRule));
        }
        finally
        {
            Configuration.Settings.General.DefaultLanguages = savedLanguages;
        }
    }

    [Theory]
    [InlineData("en", "I think i know the answer.", "I think I know the answer.")]
    [InlineData("es", "Hablas bien castellano?", "¿Hablas bien castellano?")]
    [InlineData("fr", "Hablas bien castellano?", "Hablas bien castellano?")]
    public void BatchConverterAppliesSelectedRulesToTheFileLanguage(string language, string input, string expected)
    {
        var settings = Configuration.Settings;
        var originalLanguage = settings.Tools.BatchConvertLanguage;
        var originalLanguages = settings.General.DefaultLanguages;
        var originalRules = settings.CommonErrors;
        try
        {
            settings.Tools.BatchConvertLanguage = language;
            settings.General.DefaultLanguages = "de";
            settings.CommonErrors = new FixCommonErrorsSettings();
            settings.CommonErrors.LoadUserDefaultFixes("AloneLowercaseIToUppercaseIEnglishTicked;SpanishInvertedQuestionAndExclamationMarksTicked");
            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph(input, 1000, 4000) { Number = 1 });
            var format = new SubRip();
            var job = new BatchConvert.ThreadDoWorkParameter(true, false, false, false, false, false, default, null, source,
                format, new TextEncoding(Encoding.UTF8, TextEncoding.Utf8WithoutBom), language, null, "srt", format, null);
            typeof(BatchConvert).GetMethod("ApplyFixesStep2", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { job, string.Empty });
            Assert.True(string.IsNullOrEmpty(job.Error), job.Error);
            Assert.Equal(expected, Assert.Single(job.Subtitle.Paragraphs).Text);
            Assert.Equal(input, Assert.Single(source.Paragraphs).Text);
        }
        finally
        {
            settings.Tools.BatchConvertLanguage = originalLanguage;
            settings.General.DefaultLanguages = originalLanguages;
            settings.CommonErrors = originalRules;
        }
    }

    [Theory]
    [InlineData("ru", "rus_Cyrl", "rus-Cyrl")]
    [InlineData("rus_Cyrl", "rus_Cyrl", "rus-Cyrl")]
    [InlineData("rus-Cyrl", "rus_Cyrl", "rus-Cyrl")]
    [InlineData("zho_Hant", "zho_Hant", "zh-TW")]
    public void NllbCliKeepsProviderCodesAndUsesSafeOutputSuffix(string input, string engineCode, string suffix)
    {
        using var translator = new NoLanguageLeftBehindApi();
        var target = ClassicTranslationCli.ResolveTargetLanguage(translator.GetSupportedTargetLanguages(), input);
        Assert.Equal(engineCode, target.EngineCode);
        Assert.Equal(suffix, target.OutputCode);
    }

    [Theory]
    [InlineData("/api/v4")]
    [InlineData("/api/v4/")]
    public async Task NllbUsesGetAndRoundTripsEscapes(string basePath)
    {
        const string input = "¿Piña + thé? & “да”\nA/B";
        const string output = "\"Пинья\"\nПуть \\";
        var tools = Configuration.Settings.Tools;
        var savedUrl = tools.AutoTranslateNllbApiUrl;
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            tools.AutoTranslateNllbApiUrl = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + basePath;
            using var translator = new NoLanguageLeftBehindApi();
            translator.Initialize();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var translation = translator.Translate(input, "fra_Latn", "rus_Cyrl", timeout.Token);
            var pendingClient = listener.AcceptTcpClientAsync();
            Assert.True(await Task.WhenAny(pendingClient, Task.Delay(Timeout.Infinite, timeout.Token)) == pendingClient);
            using var client = await pendingClient;
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
            var request = await reader.ReadLineAsync();
            for (var header = await reader.ReadLineAsync(); !string.IsNullOrEmpty(header); header = await reader.ReadLineAsync())
            {
                Assert.False(header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
            }

            var json = Encoding.UTF8.GetBytes(Newtonsoft.Json.JsonConvert.SerializeObject(new { result = output }));
            var response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " + json.Length + "\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(response, 0, response.Length, timeout.Token);
            await stream.WriteAsync(json, 0, json.Length, timeout.Token);
            Assert.StartsWith("GET /api/v4/translator?", request);
            Assert.Contains("text=" + Uri.EscapeDataString(input), request);
            Assert.Contains("source=fra_Latn&target=rus_Cyrl", request);
            Assert.Equal(output, await translation);
        }
        finally
        {
            listener.Stop();
            tools.AutoTranslateNllbApiUrl = savedUrl;
        }
    }
}
