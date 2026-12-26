using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests;

public sealed class Classic55Beta17TranslationTests : IDisposable
{
    private readonly string _folder = Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "terms-" + Guid.NewGuid().ToString("N"))).FullName;
    private static readonly Type Glossary = typeof(ClassicNewTranslator).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicGlossaryFile", true);
    private static readonly Type DictionaryFile = typeof(ClassicNewTranslator).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicTranslationDictionaryFile", true);
    private static readonly Type Dictionary = typeof(ClassicNewTranslator).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicTranslationDictionary", true);

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void GlossaryReadsRegionalColumnsAndSemicolonCsvWithQuotedCommas()
    {
        var path = Path.Combine(_folder, "terms.csv");
        File.WriteAllText(path, "fr;ru-RU;en-US\r\n\"logo, titre, titre\";\"логотип, название\";\"logo, title\"\r\n");
        var result = (List<KeyValuePair<string, string>>)Glossary.GetMethod("Read").Invoke(null, new object[] { path, "en", "ru" });
        var pair = Assert.Single(result);
        Assert.Equal("logo, title", pair.Key);
        Assert.Equal("логотип, название", pair.Value);
    }

    [Theory]
    [InlineData("Tsv")]
    [InlineData("Csv")]
    [InlineData("Text")]
    [InlineData("Tbx")]
    public void GlossaryRoundTripsAllFourFormats(string format)
    {
        var pairs = new[] { new KeyValuePair<string, string>("A=B, title", "Название \"А\"") };
        var codec = Enum.Parse(Glossary.GetNestedType("Format"), format);
        var text = (string)Glossary.GetMethod("ToText").Invoke(null, new object[] { pairs, codec, null, null });
        var parsed = (List<KeyValuePair<string, string>>)Glossary.GetMethod("Parse").Invoke(null, new[] { text, codec, null, null });
        Assert.Equal(pairs, parsed);
    }

    [Fact]
    public void GlossaryImportsTbxThreeForSelectedLanguages()
    {
        var path = Path.Combine(_folder, "terms.tbx");
        File.WriteAllText(path, "<tbx xmlns=\"urn:iso:std:iso:30042:ed-2\"><text><body><conceptEntry>" +
            "<langSec xml:lang=\"de\"><termSec><term>Beispiel</term></termSec></langSec>" +
            "<langSec xml:lang=\"ja-JP\"><termSec><term>例</term></termSec></langSec>" +
            "<langSec xml:lang=\"fr\"><termSec><term>exemple</term></termSec></langSec>" +
            "</conceptEntry></body></text></tbx>");
        var result = (List<KeyValuePair<string, string>>)Glossary.GetMethod("Read").Invoke(null, new object[] { path, "fr", "ja" });
        var pair = Assert.Single(result);
        Assert.Equal("exemple", pair.Key);
        Assert.Equal("例", pair.Value);
    }

    [Theory]
    [InlineData("json")]
    [InlineData("tsv")]
    [InlineData("csv")]
    public void DictionaryRoundTripsRulesSuggestionsAndNotes(string extension)
    {
        var input = Path.Combine(_folder, "terms.json");
        var output = Path.Combine(_folder, "export." + extension);
        var note = "Заметка, с кавычками \"текст\"" + Environment.NewLine + "Вторая строка";
        File.WriteAllText(input, new JObject
        {
            ["target_language"] = "ru",
            ["rules"] = new JObject
            {
                ["en"] = new JArray(new JObject { ["source"] = "Hello, world.", ["draft"] = "Привет, мир.", ["suggestions"] = new JArray("Здравствуй, мир.", "Добрый день."), ["note"] = note }),
            },
        }.ToString());
        var imported = DictionaryFile.GetMethod("Read").Invoke(null, new object[] { input, "en" });
        var ruleEntries = imported.GetType().GetField("Item2").GetValue(imported);
        var empty = Activator.CreateInstance(Dictionary.GetMethod("Read").ReturnType);
        var merged = DictionaryFile.GetMethod("Merge").Invoke(null, new[] { empty, ruleEntries });
        DictionaryFile.GetMethod("Write").Invoke(null, new[] { output, "ru", merged });

        var read = DictionaryFile.GetMethod("Read").Invoke(null, new object[] { output, "de" });
        var entry = Assert.Single(((IEnumerable)read.GetType().GetField("Item2").GetValue(read)).Cast<object>());
        var rule = entry.GetType().GetProperty("Rule").GetValue(entry);
        Assert.Equal("en", (string)entry.GetType().GetProperty("SourceLanguage").GetValue(entry));
        Assert.Equal("Hello, world.", (string)rule.GetType().GetProperty("Source").GetValue(rule));
        Assert.Equal(new[] { "Здравствуй, мир.", "Добрый день." }, (string[])rule.GetType().GetProperty("Suggestions").GetValue(rule));
        Assert.Equal(note, (string)rule.GetType().GetProperty("Note").GetValue(rule));
        Assert.Equal(extension == "json" ? "ru" : null, (string)read.GetType().GetField("Item1").GetValue(read));
    }

    [Fact]
    public void OpenAiCompatibleStopsSendingTheThinkingSwitchAfterARejection()
    {
        const string german = "{\"choices\":[{\"message\":{\"content\":\"Hallo\"}}]}";
        using var handler = new WireFixture((BadRequest, "{}"), (OK, german), (OK, german));
        using var translator = new ClassicNewTranslator("compatible", handler);
        var settings = Settings();
        settings.Glossary = "# Notes\r\nexact term\tgenauer Begriff";
        translator.Initialize(settings);
        Assert.Equal("Hallo", translator.Translate("Hello", "en", "de", CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal("Hallo", translator.Translate("Hello again", "en", "de", CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal(3, handler.Requests.Count);
        Assert.False((bool)handler.Requests[0].Body["chat_template_kwargs"]["enable_thinking"]);
        Assert.Contains("exact term = genauer Begriff", (string)handler.Requests[0].Body["messages"][0]["content"]);
        Assert.Null(handler.Requests[1].Body["chat_template_kwargs"]);
        Assert.Null(handler.Requests[2].Body["chat_template_kwargs"]);
    }

    [Theory]
    [InlineData("reasoning")]
    [InlineData("reasoning_content")]
    public void OpenAiCompatibleRejectsThoughtsAsSubtitleText(string field)
    {
        var response = new JObject { ["choices"] = new JArray(new JObject { ["finish_reason"] = "length", ["message"] = new JObject { [field] = "Thinking about the next words." } }) };
        using var handler = new WireFixture((OK, response.ToString()));
        using var translator = new ClassicNewTranslator("compatible", handler);
        translator.Initialize(Settings());
        var error = Assert.Throws<InvalidDataException>(() => translator.Translate("Hello.", "en", "de", CancellationToken.None).GetAwaiter().GetResult());
        Assert.Contains("reasoning without a translation", error.Message);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public void OpenCodeGoAuthenticatesAndReusesOneSessionForTheRun()
    {
        const string german = "{\"choices\":[{\"message\":{\"content\":\"Hallo\"}}]}";
        using var handler = new WireFixture((OK, german), (OK, german));
        using var translator = new ClassicNewTranslator("opencode-go", handler);
        var settings = Settings();
        settings.Api.ApiKey = "offline-fixture";
        settings.Api.Model = string.Empty;
        translator.Initialize(settings);
        Assert.Equal("Hallo", translator.Translate("Hello", "en", "de", CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal("Hallo", translator.Translate("Hello again", "en", "de", CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal("OpenCode Go", translator.Name);
        Assert.Equal("https://opencode.ai/inference/go/openai/v1/chat/completions", handler.Requests[0].Url);
        Assert.Equal("Bearer offline-fixture", handler.Requests[0].Authorization);
        Assert.Equal("glm-5.3-flash", (string)handler.Requests[0].Body["model"]);
        Assert.Null(handler.Requests[0].Body["chat_template_kwargs"]);
        Assert.Null(handler.Requests[0].Body["max_tokens"]);
        Assert.True(handler.Requests[0].Session.StartsWith("ses_", StringComparison.Ordinal));
        Assert.Equal(handler.Requests[0].Session, handler.Requests[1].Session);
        Assert.Contains("SubtitleEdit/", handler.Requests[0].UserAgent);
    }

    [Fact]
    public void OpenCodePublicModelCatalogDoesNotSendCredentialsAndFiltersToChat()
    {
        const string url = "https://opencode.ai/inference/go/v1/models";
        using var handler = new WireFixture((OK, "{\"data\":[{\"id\":\"example-embed\",\"type\":\"embedding\"}, {\"id\":\"glm-5.3-flash\",\"type\":\"chat\"},{\"id\":\"unknown\"}]}"));
        using var client = new ClassicAiClient(Settings().Api, handler);
        var models = client.GetModelsAsync(CancellationToken.None, url, "chat").GetAwaiter().GetResult();
        Assert.Equal("glm-5.3-flash", Assert.Single(models));
        var request = Assert.Single(handler.Requests);
        Assert.Equal(url, request.Url);
        Assert.Null(request.Authorization);
        Assert.Null(request.Body);
    }

    [Fact]
    public void NativeFormsExposeFileActionsAndOpenCodeModelRefresh()
    {
        using var translation = new ClassicTranslationForm("opencode-go");
        Assert.True(((TextBox)Assert.Single(translation.Controls.Find("url", true))).ReadOnly);
        Assert.Single(translation.Controls.Find("classicRefreshRemoteModels", true));
        Assert.Single(translation.Controls.Find("classicImportGlossary", true));
        Assert.Single(translation.Controls.Find("classicExportGlossary", true));

        using var editor = (Form)Activator.CreateInstance(typeof(ClassicNewTranslator).Assembly.GetType("Nikse.SubtitleEdit.Forms.Translate.ClassicTranslationDictionaryEditor", true),
            new object[] { "ru", "en" });
        Assert.Equal("en", (string)((ComboBox)Assert.Single(editor.Controls.Find("classicDictionaryImportLanguage", true))).SelectedItem);
        Assert.Single(editor.Controls.Find("classicDictionaryImport", true));
        Assert.Single(editor.Controls.Find("classicDictionaryExport", true));
    }

    private static ClassicTranslationSettings Settings() => new()
    {
        Api = new ClassicCompatibleAsrSettings { Url = "http://127.0.0.1:17777/v1/chat/completions", Model = "fixture", TimeoutSeconds = 10 },
    };

    private const HttpStatusCode OK = HttpStatusCode.OK;
    private const HttpStatusCode BadRequest = HttpStatusCode.BadRequest;

    private sealed class WireFixture : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode Status, string Text)> _replies;
        public List<(string Url, string Authorization, string Session, string UserAgent, JObject Body)> Requests { get; } = new();

        public WireFixture(params (HttpStatusCode Status, string Text)[] replies) =>
            _replies = new Queue<(HttpStatusCode Status, string Text)>(replies);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? null : JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
            request.Headers.TryGetValues("x-opencode-session", out var sessions);
            Requests.Add((request.RequestUri.AbsoluteUri, request.Headers.Authorization?.ToString(), sessions?.Single(), request.Headers.UserAgent.ToString(), body));
            var reply = _replies.Dequeue();
            return new HttpResponseMessage(reply.Status) { Content = new StringContent(reply.Text) };
        }
    }
}
