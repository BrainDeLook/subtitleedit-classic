using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Translate;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests
{
    public sealed class Classic55Beta9TranslationTests
    {
        private sealed class Handler : HttpMessageHandler
        {
            public readonly List<JObject> Requests = new List<JObject>();
            public readonly List<string> Keys = new List<string>();
            public readonly List<string> Urls = new List<string>();
            public Func<JObject, int, HttpResponseMessage> Reply;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                var body = request.Content == null ? new JObject() : JObject.Parse(await request.Content.ReadAsStringAsync());
                Requests.Add(body); Keys.Add(request.Headers.Authorization?.ToString()); Urls.Add(request.RequestUri.AbsoluteUri);
                return Reply(body, Requests.Count);
            }
        }

        private static HttpResponseMessage Reply(string content, string finish = "stop", string reasoning = null, bool reasoningUsage = false)
        {
            var message = new JObject { ["content"] = content };
            if (reasoning != null) message["reasoning_content"] = reasoning;
            var result = new JObject { ["choices"] = new JArray(new JObject { ["message"] = message, ["finish_reason"] = finish }) };
            if (reasoningUsage) result["usage"] = new JObject { ["completion_tokens_details"] = new JObject { ["reasoning_tokens"] = 55 } };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(result.ToString(), Encoding.UTF8, "application/json") };
        }

        private static ClassicTranslationSettings Settings(string extra = "", string model = "", string key = "")
        {
            var settings = new ClassicTranslationSettings { UseLocalLlama = false, RequestJson = extra };
            settings.Api.Url = "http://127.0.0.1:1234/v1"; settings.Api.Model = model; settings.Api.ApiKey = key;
            return settings;
        }

        private static ClassicNewTranslator Engine(Handler handler, string extra = "", string id = "compatible-advanced")
        {
            var engine = new ClassicNewTranslator(id, handler); engine.Initialize(Settings(extra)); return engine;
        }

        [Fact]
        public void AdvancedCompatibleCatalogCliAliasAndOwnPersistedSettings()
        {
            Assert.Equal("compatible-advanced", ClassicTranslationCli.NormalizeEngine("OPENAI-COMPATIBLE-ADVANCED", false));
            Assert.Contains("compatible-advanced", ClassicNewTranslator.Ids);
            var file = ClassicTranslationSettings.FileName("compatible-advanced");
            var previous = File.Exists(file) ? File.ReadAllBytes(file) : null;
            try
            {
                var settings = Settings(key: "fixture-secret"); settings.Context = "Names and context"; settings.Save("compatible-advanced");
                Assert.DoesNotContain("fixture-secret", File.ReadAllText(file));
                var saved = ClassicTranslationSettings.Load("compatible-advanced");
                Assert.Equal("fixture-secret", saved.Api.ApiKey); Assert.Equal("", saved.Api.Model); Assert.Equal(settings.Context, saved.Context);
                saved.Api.ApiKey = ""; saved.Save("compatible-advanced"); Assert.Equal("", ClassicTranslationSettings.Load("compatible-advanced").Api.ApiKey);
                Assert.NotEqual(ClassicTranslationSettings.FileName("compatible"), file);
            }
            finally { if (previous == null) File.Delete(file); else File.WriteAllBytes(file, previous); }
        }

        [Theory]
        [InlineData("")]
        [InlineData("fixture-secret")]
        public async Task PlainProviderOmitsLocalFieldsAndOptionalModel(string key)
        {
            using (var handler = new Handler { Reply = (body, number) => Reply("{\"1\":\"こんにちは\"}") })
            using (var engine = new ClassicNewTranslator("compatible-advanced", handler))
            {
                engine.Initialize(Settings(key: key));
                Assert.Equal("こんにちは", (await engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None))[0]);
                var sent = handler.Requests.Single();
                foreach (var field in new[] { "model", "cache_prompt", "chat_template_kwargs", "top_k", "repeat_penalty" }) Assert.Null(sent[field]);
                Assert.Equal("json_schema", (string)sent["response_format"]["type"]);
                Assert.Equal(key.Length == 0 ? null : "Bearer " + key, handler.Keys[0]);
                Assert.Equal("http://127.0.0.1:1234/v1/chat/completions", handler.Urls[0]);
            }
        }

        [Fact]
        public async Task PlainProviderIgnoresCuratedLocalSamplingButHonorsExplicitJson()
        {
            using (var handler = new Handler { Reply = (body, number) => Reply("translated") })
            using (var client = new ClassicAiClient(Settings().Api, handler) { LlamaCppExtensions = false })
            {
                var local = new LlamaCppModel("fixture", "fixture.gguf", "0", "", TopP: .5, TopK: 40, RepeatPenalty: 1.1);
                await client.ChatAsync(new JArray(), false, CancellationToken.None, definition: local);
                Assert.Null(handler.Requests[0]["top_p"]); Assert.Null(handler.Requests[0]["top_k"]); Assert.Null(handler.Requests[0]["repeat_penalty"]);
                client.RequestBody = JObject.Parse("{\"top_k\":30,\"reasoning\":{\"enabled\":false}}");
                await client.ChatAsync(new JArray(), false, CancellationToken.None, definition: local);
                Assert.Equal(30, (int)handler.Requests[1]["top_k"]); Assert.False((bool)handler.Requests[1]["reasoning"]["enabled"]);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ReasoningLimitRetriesOnceAndRetainsTheLargerBudget(bool usage)
        {
            using (var handler = new Handler { Reply = (body, n) => n == 1 ? Reply("", "length", usage ? null : "thinking", usage) : Reply("{\"1\":\"こんにちは\"}") })
            using (var engine = Engine(handler))
            {
                await engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None);
                await engine.TranslateBatchAsync(new[] { "Goodbye" }, "en", "ja", CancellationToken.None);
                Assert.Equal(3, handler.Requests.Count);
                Assert.Equal((long)handler.Requests[0]["max_tokens"] * 4, (long)handler.Requests[1]["max_tokens"]);
                Assert.Equal((long)handler.Requests[1]["max_tokens"], (long)handler.Requests[2]["max_tokens"]);
                Assert.All(handler.Requests, body => Assert.Null(body["chat_template_kwargs"]));
            }
        }

        [Theory]
        [InlineData("{\"max_tokens\":777}")]
        [InlineData("{\"max_tokens\":null}")]
        [InlineData("{\"max_completion_tokens\":777}")]
        public void ExplicitProviderCapIsNeverRaised(string extra)
        {
            using (var handler = new Handler { Reply = (body, n) => Reply("", "length", "thinking") })
            using (var engine = Engine(handler, extra))
            {
                var error = Assert.Throws<InvalidDataException>(() => engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None).GetAwaiter().GetResult());
                Assert.Contains("reasoning", error.Message); Assert.Equal(1, handler.Requests.Count);
                foreach (var property in JObject.Parse(extra).Properties()) Assert.Equal(property.Value.ToString(), handler.Requests[0][property.Name]?.ToString() ?? "");
            }
        }

        [Fact]
        public void RejectedLargerBudgetHasUsefulErrorAndNoFurtherRetry()
        {
            using (var handler = new Handler { Reply = (body, n) => n == 1 ? Reply("", "length", "thinking") : new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("token limit") } })
            using (var engine = Engine(handler))
            {
                var error = Assert.Throws<InvalidDataException>(() => engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None).GetAwaiter().GetResult());
                Assert.Contains("rejected the larger reply budget", error.Message); Assert.Contains("extra request JSON", error.Message); Assert.Equal(2, handler.Requests.Count);
            }
        }

        [Fact]
        public void ExhaustedLargerBudgetIsBounded()
        {
            using (var handler = new Handler { Reply = (body, n) => Reply("", "length", "thinking") })
            using (var engine = Engine(handler))
            {
                Assert.Throws<InvalidDataException>(() => engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None).GetAwaiter().GetResult());
                Assert.Equal(2, handler.Requests.Count);
            }
        }

        [Fact]
        public void CancelledReasoningRecoveryDoesNotRetryOrCommitHistory()
        {
            using (var cancel = new CancellationTokenSource())
            using (var handler = new Handler { Reply = (body, n) => { cancel.Cancel(); return Reply("", "length", "thinking"); } })
            using (var engine = Engine(handler))
            {
                Assert.Throws<OperationCanceledException>(() => engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", cancel.Token).GetAwaiter().GetResult());
                Assert.Single(handler.Requests);
                var history = (System.Collections.ICollection)typeof(ClassicNewTranslator).GetField("_advancedHistory", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(engine);
                Assert.Equal(0, history.Count);
            }
        }

        [Theory]
        [InlineData("compatible-advanced", false)]
        [InlineData("llama-advanced", true)]
        public async Task ReasoningOnlyReplyNeverAddsLocalSwitchToHostedRequests(string id, bool localSwitch)
        {
            using (var handler = new Handler { Reply = (body, n) => n == 1 ? Reply("", reasoning: "{\"1\":\"こんにちは\"}") : Reply("{\"1\":\"さようなら\"}") })
            using (var engine = Engine(handler, id: id))
            {
                await engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None);
                await engine.TranslateBatchAsync(new[] { "Goodbye" }, "en", "ja", CancellationToken.None);
                Assert.Equal(localSwitch, handler.Requests[1]["chat_template_kwargs"] != null);
            }
        }

        [Fact]
        public async Task LengthWithoutReasoningDoesNotGrowTheBudget()
        {
            using (var handler = new Handler { Reply = (body, n) => n == 1 ? Reply("{\"1\":\"partial", "length") : Reply("{\"1\":\"こんにちは\"}") })
            using (var engine = Engine(handler))
            {
                Assert.Equal("こんにちは", (await engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None))[0]);
                Assert.Equal(2, handler.Requests.Count); Assert.Equal((long)handler.Requests[0]["max_tokens"], (long)handler.Requests[1]["max_tokens"]);
            }
        }

        [Theory]
        [InlineData("reasoning_content", "\"thinking\"")]
        [InlineData("reasoning", "\"thinking\"")]
        [InlineData("reasoning_details", "[{\"text\":\"thinking\"}]")]
        public async Task StreamedProviderReasoningFieldsAreNormalized(string field, string value)
        {
            using (var handler = new Handler { Reply = (body, n) =>
            {
                if (n > 1) return Reply("{\"1\":\"こんにちは\"}");
                var delta = new JObject { [field] = JToken.Parse(value) };
                var first = new JObject { ["choices"] = new JArray(new JObject { ["delta"] = delta }) };
                var last = new JObject { ["choices"] = new JArray(new JObject { ["delta"] = new JObject(), ["finish_reason"] = "length" }) };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("data: " + first.ToString(Newtonsoft.Json.Formatting.None) + "\n\ndata: " + last.ToString(Newtonsoft.Json.Formatting.None) + "\n\ndata: [DONE]\n", Encoding.UTF8, "text/event-stream") };
            } })
            using (var engine = Engine(handler))
            {
                Assert.Equal("こんにちは", (await engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None))[0]); Assert.Equal(2, handler.Requests.Count);
            }
        }

        [Theory]
        [InlineData("{\"choices\":7}", "choices array")]
        [InlineData("{\"choices\":[7]}", "invalid choice")]
        [InlineData("{\"choices\":[{\"message\":7}]}", "invalid message")]
        public void InvalidProviderShapesFailAtTheResponseBoundary(string json, string message)
        {
            using (var handler = new Handler { Reply = (body, n) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") } })
            using (var client = new ClassicAiClient(Settings().Api, handler) { LlamaCppExtensions = false })
            {
                var error = Assert.Throws<InvalidDataException>(() => client.ChatAsync(new JArray(), true, CancellationToken.None).GetAwaiter().GetResult());
                Assert.Contains(message, error.Message); Assert.Single(handler.Requests);
            }
        }

        [Theory]
        [InlineData("ollama-advanced")]
        [InlineData("lmstudio-advanced")]
        [InlineData("compatible-advanced")]
        public async Task GenerateContextUsesTheSelectedEndpointWithoutStartingLocalLlama(string id)
        {
            using (var handler = new Handler { Reply = (body, n) => Reply("{\"names\":[\"Anna\"],\"terms\":[],\"summary\":\"Anna waits for the train.\"}") })
            using (var engine = Engine(handler, id: id))
            {
                var context = await engine.GenerateContextAsync(new[] { "Anna waits for the train." }, "English", CancellationToken.None);
                Assert.Contains("Anna", context); Assert.Single(handler.Requests);
                Assert.Equal("http://127.0.0.1:1234/v1/chat/completions", handler.Urls[0]);
                Assert.Contains("Anna waits", (string)handler.Requests[0]["messages"][1]["content"]);
            }
        }

        [Theory]
        [InlineData("LibreTranslate", "AutoTranslateLibreUrl", "AutoTranslateLibreApiKey")]
        [InlineData("NoLanguageLeftBehindServe", "AutoTranslateNllbServeUrl", "")]
        [InlineData("NoLanguageLeftBehindApi", "AutoTranslateNllbApiUrl", "")]
        [InlineData("DeepLTranslate", "AutoTranslateDeepLUrl", "AutoTranslateDeepLApiKey")]
        [InlineData("LmStudioTranslate", "LmStudioApiUrl", "LmStudioApiKey")]
        [InlineData("OllamaTranslate", "OllamaApiUrl", "OllamaApiKey")]
        public void BatchSettingsUseTypedUrlAndClearOptionalKey(string typeName, string urlProperty, string keyProperty)
        {
            var tools = Configuration.Settings.Tools; var type = typeof(LmStudioTranslate).Assembly.GetType("Nikse.SubtitleEdit.Core.AutoTranslate." + typeName);
            var url = tools.GetType().GetProperty(urlProperty); var oldUrl = url.GetValue(tools);
            var key = keyProperty.Length == 0 ? null : tools.GetType().GetProperty(keyProperty); var oldKey = key?.GetValue(tools);
            var oldModel = tools.LmStudioModel;
            var oldOllamaModel = tools.OllamaModel;
            try
            {
                url.SetValue(tools, "http://127.0.0.1:1111/"); key?.SetValue(tools, "old-key");
                using (var form = new AutoTranslateSettings(type, typeName))
                {
                    form.Controls.Find("classicLocalTranslateUrl", true).Single().Text = "http://127.0.0.1:2345/typed";
                    form.Controls.Find("classicLocalTranslateKey", true).Single().Text = "";
                    form.Controls.Find("classicLocalTranslateModel", true).Single().Text = "";
                    typeof(AutoTranslateSettings).GetMethod("buttonOk_Click", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, new object[] { null, EventArgs.Empty });
                    Assert.Equal(DialogResult.OK, form.DialogResult);
                }
                Assert.Equal("http://127.0.0.1:2345/typed", (string)url.GetValue(tools)); if (key != null) Assert.Equal("", (string)key.GetValue(tools));
                if (typeName == "LmStudioTranslate") Assert.Equal("", tools.LmStudioModel);
                Configuration.Settings.Save();
                var saved = Nikse.SubtitleEdit.Core.Settings.Settings.GetSettings().Tools;
                Assert.Equal("http://127.0.0.1:2345/typed", (string)url.GetValue(saved)); if (key != null) Assert.Equal("", (string)key.GetValue(saved));
            }
            finally { url.SetValue(tools, oldUrl); key?.SetValue(tools, oldKey); tools.LmStudioModel = oldModel; tools.OllamaModel = oldOllamaModel; }
        }

        [Theory]
        [InlineData("ollama-advanced")]
        [InlineData("lmstudio-advanced")]
        [InlineData("compatible-advanced")]
        public void EveryAdvancedFormHasRemoteModelsAndContextGeneration(string id)
        {
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("Anna waits.", 0, 1000));
            using (var form = new ClassicTranslationForm(id, subtitle))
            {
                Assert.Single(form.Controls.Find("classicRefreshRemoteModels", true));
                Assert.Single(form.Controls.Find("contextLog", true));
                Assert.Single(form.Controls.Find("requestJson", true));
            }
        }

        [Fact]
        public async Task CompatibleJointSelectionPreservesUnselectedRowsTagsAndHistory()
        {
            var source = new Subtitle(); foreach (var text in new[] { "Hello", "Do not translate", "Goodbye" }) source.Paragraphs.Add(new Paragraph(text, 0, 1000));
            source.Paragraphs[0].Text = "<i>Hello</i>";
            var original = new Subtitle(source);
            using (var handler = new Handler { Reply = (body, n) => Reply("{\"2\":\"さようなら\",\"1\":\"こんにちは\"}") })
            using (var engine = Engine(handler))
            {
                var result = await ClassicSelectedTranslation.Translate(source, original, new[] { 0, 2 }, engine, "en", "ja", CancellationToken.None);
                Assert.Equal("<i>こんにちは</i>", result.Paragraphs[0].Text); Assert.Equal("Do not translate", result.Paragraphs[1].Text); Assert.Equal("さようなら", result.Paragraphs[2].Text);
                Assert.Equal("<i>Hello</i>", original.Paragraphs[0].Text);
                var data = JObject.Parse((string)handler.Requests[0]["messages"][1]["content"]); Assert.Equal("Do not translate", (string)data["surrounding_source"][0]);
            }
        }

        [Fact]
        public void BatchUsesTheAdvancedCompatibleEngineAndResetsHistoryPerFile()
        {
            var file = ClassicTranslationSettings.FileName("compatible-advanced"); var previous = File.Exists(file) ? File.ReadAllBytes(file) : null;
            try
            {
                var settings = Settings(); settings.BatchSize = 1; settings.Save("compatible-advanced");
                using (var handler = new Handler { Reply = (body, n) => Reply("{\"1\":\"こんにちは\"}") })
                using (var engine = Engine(handler))
                using (var batch = new BatchConvert(SystemIcons.Application))
                {
                    var engines = (IEnumerable<IAutoTranslator>)typeof(BatchConvert).GetField("_autoTranslatorEngines", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(batch);
                    Assert.Contains(engines.OfType<ClassicNewTranslator>(), item => item.Id == "compatible-advanced");
                    var source = new Subtitle(); source.Paragraphs.Add(new Paragraph("Hello", 0, 1000));
                    var run = typeof(BatchConvert).GetMethod("RunClassicBatchTranslation", BindingFlags.Instance | BindingFlags.NonPublic);
                    for (var i = 0; i < 2; i++)
                    {
                        var result = (Subtitle)run.Invoke(batch, new object[] { source, engine, "en", "ja" }); Assert.Equal("こんにちは", result.Paragraphs[0].Text);
                        var data = JObject.Parse((string)handler.Requests[i]["messages"][1]["content"]); Assert.Empty((JArray)data["history"]);
                    }
                }
            }
            finally { if (previous == null) File.Delete(file); else File.WriteAllBytes(file, previous); }
        }

        [Fact]
        public async Task AdvancedCliRunsAgainstStrictLocalHttpWithoutModelOrKey()
        {
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta9-cli-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
            try
            {
                var request = Task.Run(async () =>
                {
                    using (var client = await listener.AcceptTcpClientAsync())
                    using (var stream = client.GetStream())
                    {
                        var headers = new StringBuilder();
                        while (!headers.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)) { var b = stream.ReadByte(); if (b < 0) throw new EndOfStreamException(); headers.Append((char)b); }
                        var length = int.Parse(headers.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None).First(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)).Substring(15).Trim());
                        var body = new byte[length]; var at = 0; while (at < length) { var count = await stream.ReadAsync(body, at, length - at); if (count == 0) throw new EndOfStreamException(); at += count; }
                        var payload = JObject.Parse(Encoding.UTF8.GetString(body));
                        foreach (var field in new[] { "model", "cache_prompt", "chat_template_kwargs", "top_k", "repeat_penalty" }) Assert.Null(payload[field]);
                        Assert.False(headers.ToString().Contains("Authorization:"));
                        var bytes = Encoding.UTF8.GetBytes("{\"choices\":[{\"message\":{\"content\":\"{\\\"1\\\":\\\"こんにちは\\\"}\"}}]}");
                        var header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " + bytes.Length + "\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(header, 0, header.Length); await stream.WriteAsync(bytes, 0, bytes.Length);
                        return payload;
                    }
                });
                var input = Path.Combine(folder, "source.srt"); File.WriteAllText(input, "1\r\n00:00:00,000 --> 00:00:01,000\r\nHello\r\n", new UTF8Encoding(false));
                var url = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/v1";
                var args = new[] { input, "srt", "--translate-engine:openai-compatible-advanced", "--translate-to:ja", "--translate-model:", "--translate-api-key:", "--translate-url:" + url, "--output-folder:" + folder };
                using (var process = new Process { StartInfo = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "seconv.exe"), string.Join(" ", args.Select(ClassicSpeechRunner.Quote))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder } })
                {
                    process.Start(); var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
                    var finished = await Task.Run(() => process.WaitForExit(15000)); if (!finished) { process.Kill(); throw new Exception("CLI timed out"); }
                    await Task.WhenAll(stdout, stderr); Assert.True(process.ExitCode == 0, stderr.Result + stdout.Result);
                    Assert.True(await Task.WhenAny(request, Task.Delay(10000)) == request, "No localhost request"); await request;
                    Assert.Contains("こんにちは", File.ReadAllText(Path.Combine(folder, "source.ja.srt")));
                }
            }
            finally { listener.Stop(); Directory.Delete(folder, true); }
        }
    }
}
