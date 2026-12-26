using System;
using System.Collections.Generic;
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
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Translate;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55Beta10TranslationTests
    {
        private sealed class Handler : HttpMessageHandler
        {
            public readonly List<JObject> Requests = new List<JObject>();
            public readonly List<string> Urls = new List<string>();
            public string LastRequestText;
            public Func<JObject, int, HttpResponseMessage> Reply;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
            {
                LastRequestText = await request.Content.ReadAsStringAsync();
                Requests.Add(JObject.Parse(LastRequestText));
                Urls.Add(request.RequestUri.AbsoluteUri);
                return Reply(Requests.Last(), Requests.Count);
            }
        }

        private static HttpResponseMessage Reply(string text) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(new JObject { ["choices"] = new JArray(new JObject { ["message"] = new JObject { ["content"] = text } }) }.ToString(), Encoding.UTF8, "application/json")
        };
        private static HttpResponseMessage Rejected(string parameter) => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("Unsupported parameter: '" + parameter + "' is not supported with this model.")
        };
        private static ClassicTranslationSettings Settings(string extra = "") => new ClassicTranslationSettings
        {
            UseLocalLlama = false, RequestJson = extra,
            Api = new Nikse.SubtitleEdit.Logic.SpeechToText.ClassicCompatibleAsrSettings { Url = "http://127.0.0.1:1234/v1", Model = "external-model", ApiKey = "", TimeoutSeconds = 15 }
        };

        [Fact]
        public async Task ChatGptCueIdsSurviveOutOfOrderReplyAndMultilineText()
        {
            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph { Text = "<i>First cue</i>" });
            var originalSecond = "Café & «東京»" + Environment.NewLine + "Next line";
            source.Paragraphs.Add(new Paragraph { Text = originalSecond });
            var target = new Subtitle(source);
            var second = "Вторая реплика.\n\u0022Ещё строка\u0022";
            using (var handler = new Handler
            {
                Reply = (body, _) =>
                {
                    var prompt = (string)body["messages"][0]["content"];
                    Assert.Contains("same numeric keys", prompt);
                    Assert.Contains("Café & «東京»", prompt);
                    Assert.Equal("First cue", (string)JObject.Parse(prompt.Substring(prompt.LastIndexOf('{')))["1"]);
                    return Reply("```json\n" + new JObject { ["2"] = second, ["1"] = "Первая реплика" }.ToString(Newtonsoft.Json.Formatting.None) + "\n```");
                },
            })
            using (var translator = new ChatGptTranslate())
            {
                var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:1234/") };
                typeof(ChatGptTranslate).GetField("_httpClient", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(translator, http);
                var count = await MergeAndSplitHelper.MergeAndTranslateIfPossible(source, target, new TranslationPair("English", "en"),
                    new TranslationPair("Russian", "ru"), 0, translator, false, CancellationToken.None);

                Assert.Equal(2, count);
                Assert.Single(handler.Requests);
                Assert.False(handler.LastRequestText.Contains("\n"));
                Assert.Equal("<i>Первая реплика</i>", target.Paragraphs[0].Text);
                Assert.Equal(second.Replace("\n", Environment.NewLine), target.Paragraphs[1].Text);
            }
        }

        [Fact]
        public async Task AdvancedLlamaRestoresMergedCueAndDiscardsPadding()
        {
            var source = new[]
            {
                "Wait right here.",
                "I'll be right back.",
                "Before you leave, take the sealed envelope and leave it under the bench near the station.",
                "No.",
                "As soon as you get there, put the keys and the wallet into the locked drawer.",
                "Who?",
            };
            var response = new[]
            {
                "Várj itt rám. Mindjárt visszajövök.",
                "Mielőtt elmész, fogd a lezárt borítékot, és hagyd az állomás melletti pad alatt.",
                "Nem.",
                "Amint odaérsz, tedd a kulcsokat és a pénztárcát a bezárt fiókba.",
                "Ki?",
                "Hm.",
            };
            var json = new JObject();
            for (var i = 0; i < response.Length; i++)
            {
                json.Add((i + 1).ToString(), response[i]);
            }

            using (var handler = new Handler { Reply = (body, _) => Reply(json.ToString(Newtonsoft.Json.Formatting.None)) })
            using (var engine = new ClassicNewTranslator("llama-advanced", handler))
            {
                engine.Initialize(Settings());
                var output = await engine.TranslateBatchAsync(source, "en", "hu", CancellationToken.None);

                Assert.Single(handler.Requests);
                Assert.Equal(new[] { "Várj itt rám.", "Mindjárt visszajövök.", response[1], response[2], response[3], response[4] }, output.ToArray());
            }
        }

        [Fact]
        public async Task AdvancedTranslationDoesNotSendDiarizationLabelsInCuesOrContext()
        {
            var source = new[] { @"{\an8}[SPEAKER_00] : <b>Come in, please.</b>", "<i>(Speaker 2) That's very kind.</i>", "Speaker 3:" };
            using (var handler = new Handler
            {
                Reply = (body, _) =>
                {
                    var data = JObject.Parse((string)body["messages"][1]["content"]);
                    Assert.Equal(new[] { "Come in, please.", "That's very kind." }, data["lines"].Select(row => (string)row["text"]).ToArray());
                    Assert.Equal("Are you ready?", (string)data["surrounding_source"][0]);
                    Assert.DoesNotContain("SPEAKER", data.ToString().ToUpperInvariant());
                    return Reply(new JObject { ["2"] = "Это очень любезно.", ["1"] = "Проходите, пожалуйста." }.ToString());
                },
            })
            using (var engine = new ClassicNewTranslator("llama-advanced", handler))
            {
                engine.Initialize(Settings());
                var output = await engine.TranslateBatchAsync(source, "en", "ru", CancellationToken.None, new[] { "[SPEAKER_00] Are you ready?" });
                Assert.Equal(new[] { @"{\an8}[SPEAKER_00] : <b>Проходите, пожалуйста.</b>", "<i>(Speaker 2) Это очень любезно.</i>", "Speaker 3:" }, output.ToArray());
                Assert.Single(handler.Requests);
            }
        }

        [Theory]
        [InlineData("plamo-3-translate-8b-Q4_K_M.gguf", "5.3 GB")]
        [InlineData("plamo-3-translate-2b-Q4_K_M.gguf", "1.8 GB")]
        public void PlamoCatalogUsesPfml3CompletionAndLicenseNote(string name, string size)
        {
            var model = ClassicLlamaCatalog.TranslateModels.Single(m => m.FileName == name);
            Assert.Equal(size, model.Size); Assert.Contains("PLaMo license", model.DisplayName);
            Assert.True(model.CompletionOnly); Assert.Equal(0d, model.Temperature);
            Assert.Null(model.ChatTemplate); Assert.False(model.NoJinja);
            Assert.StartsWith("https://huggingface.co/pfnet/", model.Url);
            Assert.StartsWith("<|plamo:tag|>dataset<|plamo:msg|>translation", model.PromptTemplate);
            Assert.Contains("<|plamo:val|>{4}<|plamo:msg|>", model.PromptTemplate);
        }

        [Theory]
        [InlineData("plamo-3-translate-0.8b-Q4_K_M.gguf", true)]
        [InlineData("C:\\models\\PLAMO3-TRANSLATE-31B-Q2_K.gguf", true)]
        [InlineData("plamo-2-translate-Q4_K_M.gguf", false)]
        [InlineData("plamo-3-instruct-Q4_K_M.gguf", false)]
        public void ImportedQuantsRecognizeOnlyPlamo3TranslationFamily(string file, bool completion)
        {
            var model = ClassicLlamaServer.TranslationDefinition(file);
            Assert.Equal(completion, model.CompletionOnly);
            Assert.Equal(completion ? 0d : -1d, model.Temperature);
            if (completion) Assert.Contains("<|plamo:tag|>", model.PromptTemplate); else Assert.Null(model.PromptTemplate);
        }

        [Theory]
        [InlineData("Japanese", "ja")]
        [InlineData("English", "en")]
        [InlineData("Russian", "ru")]
        [InlineData("Chinese (simplified)", "zh-hans")]
        [InlineData("Chinese (traditional)", "zh-hant")]
        [InlineData("ZH-CN", "zh-hans")]
        [InlineData("zh-TW", "zh-hant")]
        [InlineData("ja", "ja")]
        public void CompletionLanguageCodesAndSubtitlePlaceholdersArePreserved(string language, string code)
        {
            var filled = ClassicLlamaCatalog.FillCompletionTemplate("{0}|{1}|{3}|{4}|{2}", "English", language, "  {\\i1}Literal {4} {0}  ");
            Assert.Equal("English|" + language + "|en|" + code + "|{\\i1}Literal {4} {0}", filled);
        }

        [Fact]
        public void AdvancedManagedPlamoIsRejectedBeforeStartingOrDownloadingAModel()
        {
            var file = ClassicLlamaSettings.FileName;
            var previous = File.Exists(file) ? File.ReadAllBytes(file) : null;
            try
            {
                new ClassicLlamaSettings { Model = "plamo-3-translate-2b-Q4_K_M.gguf" }.Save();
                using (var engine = new ClassicNewTranslator("llama-advanced"))
                {
                    var settings = Settings(); settings.UseLocalLlama = true; engine.Initialize(settings);
                    var error = Assert.Throws<InvalidOperationException>(() => engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None).GetAwaiter().GetResult());
                    Assert.Contains("ordinary llama.cpp", error.Message);
                    var generationError = Assert.Throws<InvalidOperationException>(() => engine.GenerateContextAsync(new[] { "Hello" }, "English", CancellationToken.None).GetAwaiter().GetResult());
                    Assert.Contains("instruction/chat model", generationError.Message);
                    Assert.False(ClassicLlamaServer.IsRunning);
                }
            }
            finally { if (previous == null) File.Delete(file); else File.WriteAllBytes(file, previous); }
        }

        [Theory]
        [InlineData(0.4, 0.7)]
        [InlineData(0.9, 1.0)]
        [InlineData(1.4, 1.4)]
        public async Task ExplicitTemperatureGetsWarmerOnInvalidTranslationRetry(double first, double second)
        {
            using (var handler = new Handler { Reply = (body, number) => Reply(number == 1 ? "bad protocol" : "{\"1\":\"こんにちは\"}") })
            using (var engine = new ClassicNewTranslator("compatible-advanced", handler))
            {
                engine.Initialize(Settings(new JObject { ["temperature"] = first }.ToString()));
                await engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None);
                Assert.Equal(2, handler.Requests.Count);
                Assert.Equal(first, (double)handler.Requests[0]["temperature"]);
                Assert.Equal(second, (double)handler.Requests[1]["temperature"], .00000001);
            }
        }

        [Fact]
        public async Task NullTemperatureStaysOmittedOnTranslationRetry()
        {
            using (var handler = new Handler { Reply = (body, number) => Reply(number == 1 ? "bad protocol" : "{\"1\":\"こんにちは\"}") })
            using (var engine = new ClassicNewTranslator("compatible-advanced", handler))
            {
                engine.Initialize(Settings("{\"temperature\":null}"));
                await engine.TranslateBatchAsync(new[] { "Hello" }, "en", "ja", CancellationToken.None);
                Assert.Equal(2, handler.Requests.Count); Assert.All(handler.Requests, body => Assert.Null(body["temperature"]));
            }
        }

        [Theory]
        [InlineData("temperature", "{\"temperature\":0.5}")]
        [InlineData("max_tokens", "{\"max_tokens\":2000}")]
        [InlineData("temperature", "{\"temperature\":null}")]
        [InlineData("max_tokens", "{\"max_tokens\":null}")]
        public void ARejectedUserFieldDoesNotSendAnIdenticalRequestAgain(string field, string extra)
        {
            using (var handler = new Handler { Reply = (body, number) => Rejected(field) })
            using (var engine = new ClassicNewTranslator("compatible-advanced", handler))
            {
                engine.Initialize(Settings(extra));
                Assert.Throws<HttpRequestException>(() => engine.GenerateContextAsync(new[] { "Erik waits." }, "English", CancellationToken.None).GetAwaiter().GetResult());
                Assert.Single(handler.Requests);
            }
        }

        [Fact]
        public async Task ContextGenerationLearnsTokenAndTemperatureRejectionsForLaterParts()
        {
            using (var handler = new Handler { Reply = (body, number) => body["max_tokens"] != null ? Rejected("max_tokens") : body["temperature"] != null ? Rejected("temperature") : Reply("{\"names\":[\"Erik\"],\"terms\":[],\"summary\":\"Erik waits.\"}") })
            using (var engine = new ClassicNewTranslator("compatible-advanced", handler))
            {
                var settings = Settings(); settings.ContextSize = 2048; engine.Initialize(settings);
                var context = await engine.GenerateContextAsync(new[] { "Erik " + new string('x', 1800), "Erik " + new string('y', 1800) }, "English", CancellationToken.None);
                Assert.Contains("Erik waits.", context);
                Assert.Equal(5, handler.Requests.Count);
                Assert.Null(handler.Requests[1]["max_tokens"]); Assert.NotNull(handler.Requests[1]["temperature"]);
                Assert.Null(handler.Requests[2]["max_tokens"]); Assert.Null(handler.Requests[2]["temperature"]);
                Assert.Null(handler.Requests[2]["max_completion_tokens"]);
                Assert.All(handler.Requests.Skip(2), body => { Assert.Null(body["max_tokens"]); Assert.Null(body["temperature"]); });
            }
        }

        [Theory]
        [InlineData("llama-advanced")]
        [InlineData("ollama-advanced")]
        [InlineData("lmstudio-advanced")]
        [InlineData("compatible-advanced")]
        public async Task ExternalSynopsisUsesDraftExtraJsonAndIgnoresTheManagedModel(string id)
        {
            using (var handler = new Handler { Reply = (body, number) => Reply("{\"names\":[\"Erik\"],\"terms\":[],\"summary\":\"Erik waits.\"}") })
            using (var engine = new ClassicNewTranslator(id, handler))
            {
                var settings = Settings("{\"reasoning\":{\"enabled\":false},\"temperature\":null,\"max_tokens\":2000}");
                engine.Initialize(settings);
                Assert.Contains("Erik waits.", await engine.GenerateContextAsync(new[] { "Erik waits." }, "English", CancellationToken.None));
                var sent = handler.Requests.Single(); Assert.Null(sent["temperature"]); Assert.False((bool)sent["reasoning"]["enabled"]);
                Assert.Equal(2000, (int)sent["max_tokens"]); Assert.Equal("external-model", (string)sent["model"]);
                Assert.Equal("http://127.0.0.1:1234/v1/chat/completions", handler.Urls.Single());
                Assert.Null(sent["top_k"]); Assert.Null(sent["repeat_penalty"]);
            }
        }

        [Theory]
        [InlineData("{\"reasoning\":")]
        [InlineData("{\"messages\":[]}")]
        public void InvalidDraftJsonCannotReachAContextServer(string extra)
        {
            using (var handler = new Handler { Reply = (body, number) => throw new Exception("Unexpected request") })
            using (var engine = new ClassicNewTranslator("llama-advanced", handler))
            {
                var failed = false;
                try { engine.Initialize(Settings(extra)); }
                catch (Newtonsoft.Json.JsonException) { failed = true; }
                catch (ArgumentException) { failed = true; }
                Assert.True(failed); Assert.Empty(handler.Requests);
            }
        }

        [Fact]
        public async Task RepeatedPositionedSignsKeepDistinctDialogueHistoryAndTheNearestTranslation()
        {
            using (var handler = new Handler { Reply = (body, number) =>
            {
                var lines = (JArray)JObject.Parse((string)body["messages"][1]["content"])["lines"];
                var output = new JObject();
                for (var i = 0; i < lines.Count; i++) output[(i + 1).ToString()] = "Перевод " + number + " " + i;
                return Reply(output.ToString());
            } })
            using (var engine = new ClassicNewTranslator("compatible-advanced", handler))
            {
                var settings = Settings(); settings.HistoryLines = 4; engine.Initialize(settings);
                await engine.TranslateBatchAsync(new[] { "Where are you going?", "I'm visiting my family." }, "en", "ru", CancellationToken.None);
                for (var i = 0; i < 16; i++) await engine.TranslateBatchAsync(new[] { "{\\pos(976," + i + ")}Usagiyama Market" }, "en", "ru", CancellationToken.None);
                await engine.TranslateBatchAsync(new[] { "Ow!" }, "en", "ru", CancellationToken.None);
                await engine.TranslateBatchAsync(new[] { "The sky was blue.", "Let's go." }, "en", "ru", CancellationToken.None);
                var history = (JArray)JObject.Parse((string)handler.Requests.Last()["messages"][1]["content"])["history"];
                Assert.Equal(new[] { "Where are you going?", "I'm visiting my family.", "Usagiyama Market", "Ow!" }, history.Select(h => (string)h["source"]).ToArray());
                Assert.Equal("Перевод 17 0", (string)history[2]["translation"]);
                // All singleton sign requests are context-free, even though history is retained.
                foreach (var request in handler.Requests.Skip(1).Take(17)) Assert.Empty((JArray)JObject.Parse((string)request["messages"][1]["content"])["history"]);
            }
        }

        [Fact]
        public async Task DuplicateHistoryScanStopsAtTenRowsPerRequestedPair()
        {
            using (var handler = new Handler { Reply = (body, number) =>
            {
                var count = ((JArray)JObject.Parse((string)body["messages"][1]["content"])["lines"]).Count;
                return Reply(count == 1 ? "{\"1\":\"Хорошо.\"}" : "{\"1\":\"Пойдём.\",\"2\":\"Уже пора.\"}");
            } })
            using (var engine = new ClassicNewTranslator("compatible-advanced", handler))
            {
                var settings = Settings(); settings.HistoryLines = 2; engine.Initialize(settings);
                await engine.TranslateBatchAsync(new[] { "Far back" }, "en", "ru", CancellationToken.None);
                for (var i = 0; i < 20; i++) await engine.TranslateBatchAsync(new[] { "Okay." }, "en", "ru", CancellationToken.None);
                await engine.TranslateBatchAsync(new[] { "Come with me.", "It is time." }, "en", "ru", CancellationToken.None);
                var history = (JArray)JObject.Parse((string)handler.Requests.Last()["messages"][1]["content"])["history"];
                Assert.Single(history); Assert.Equal("Okay.", (string)history[0]["source"]);
            }
        }

        [Fact]
        public async Task LocalSamplingIsRequestScopedAndDoesNotReachLaterRemoteRequests()
        {
            using (var handler = new Handler { Reply = (body, number) => Reply("translated") })
            using (var client = new ClassicAiClient(Settings().Api, handler))
            {
                var model = new LlamaCppModel("local", "local.gguf", "", "", TopP: .6, TopK: 20, RepeatPenalty: 1.05);
                await client.ChatAsync(new JArray(), false, CancellationToken.None, definition: model);
                await client.ChatAsync(new JArray(), false, CancellationToken.None);
                Assert.Equal(20, (int)handler.Requests[0]["top_k"]);
                foreach (var field in new[] { "top_p", "top_k", "repeat_penalty" }) Assert.Null(handler.Requests[1][field]);
            }
        }

        [Theory]
        [InlineData("llama", false)]
        [InlineData("llama-advanced", true)]
        [InlineData("ollama-advanced", true)]
        [InlineData("lmstudio-advanced", true)]
        [InlineData("compatible-advanced", true)]
        public async Task NormalAndJointTranslationKeepTheirOwnPromptAndNoLocalSampling(string id, bool advanced)
        {
            using (var handler = new Handler { Reply = (body, number) => Reply(advanced ? "{\"1\":\"こんにちは\",\"2\":\"さようなら\"}" : "こんにちは") })
            using (var engine = new ClassicNewTranslator(id, handler))
            {
                var settings = Settings(); settings.Prompt = "Remote engine prompt from {0} to {1}."; engine.Initialize(settings);
                if (advanced)
                {
                    var source = new Subtitle(); foreach (var text in new[] { "Hello", "Unselected", "Goodbye" }) source.Paragraphs.Add(new Paragraph(text, 0, 1000));
                    var result = await ClassicSelectedTranslation.Translate(source, source, new[] { 0, 2 }, engine, "en", "ja", CancellationToken.None);
                    Assert.Equal("Unselected", result.Paragraphs[1].Text);
                }
                else await engine.Translate("Hello", "en", "ja", CancellationToken.None);
                var sent = handler.Requests.Single(); Assert.Contains("Remote engine prompt", (string)sent["messages"][0]["content"]);
                foreach (var field in new[] { "top_p", "top_k", "repeat_penalty" }) Assert.Null(sent[field]);
            }
        }

        [Fact]
        public async Task RemoteCompletionTemplateAlsoSupportsLanguageCodesWithoutChangingSubtitleData()
        {
            using (var handler = new Handler { Reply = (body, number) => Reply("こんにちは") })
            using (var engine = new ClassicNewTranslator("llama", handler))
            {
                var settings = Settings(); settings.Prompt = "Translate {3} → {4}: {2}"; engine.Initialize(settings);
                await engine.Translate("Literal {4}", "English", "Japanese", CancellationToken.None);
                var messages = (JArray)handler.Requests.Single()["messages"];
                Assert.Single(messages); Assert.Equal("user", (string)messages[0]["role"]);
                Assert.Equal("Translate en → ja: Literal {4}", (string)messages[0]["content"]);
            }
        }

        [Theory]
        [InlineData("llama", false)]
        [InlineData("llama-advanced", true)]
        [InlineData("compatible-advanced", true)]
        public void BatchTranslationKeepsItsRemotePromptAndResetsModelSamplingPerFile(string id, bool advanced)
        {
            var file = ClassicTranslationSettings.FileName(id); var previous = File.Exists(file) ? File.ReadAllBytes(file) : null;
            try
            {
                var settings = Settings(); settings.Prompt = "Batch remote prompt from {0} to {1}."; settings.Save(id);
                using (var handler = new Handler { Reply = (body, number) => Reply(advanced ? "{\"1\":\"こんにちは\",\"2\":\"さようなら\"}" : "こんにちは") })
                using (var engine = new ClassicNewTranslator(id, handler))
                using (var batch = new BatchConvert(SystemIcons.Application))
                {
                    var source = new Subtitle(); foreach (var text in new[] { "Hello", "Goodbye" }) source.Paragraphs.Add(new Paragraph(text, 0, 1000));
                    var run = typeof(BatchConvert).GetMethod("RunClassicBatchTranslation", BindingFlags.Instance | BindingFlags.NonPublic);
                    for (var pass = 0; pass < 2; pass++)
                    {
                        var output = (Subtitle)run.Invoke(batch, new object[] { source, engine, "en", "ja" });
                        Assert.Equal("こんにちは", output.Paragraphs[0].Text);
                    }
                    foreach (var sent in handler.Requests)
                    {
                        Assert.Contains("Batch remote prompt", (string)sent["messages"][0]["content"]);
                        foreach (var field in new[] { "top_p", "top_k", "repeat_penalty" }) Assert.Null(sent[field]);
                    }
                }
            }
            finally { if (previous == null) File.Delete(file); else File.WriteAllBytes(file, previous); }
        }

        [Fact]
        public async Task ExternalLlamaContextReallyCallsItsServerWithDraftJsonAndRecoversARefusedCap()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
            var requests = new List<JObject>();
            try
            {
                var server = Task.Run(async () =>
                {
                    for (var number = 0; number < 2; number++)
                    using (var peer = await listener.AcceptTcpClientAsync())
                    using (var stream = peer.GetStream())
                    {
                        var headers = new StringBuilder();
                        while (!headers.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                        {
                            var value = stream.ReadByte(); if (value < 0) throw new EndOfStreamException(); headers.Append((char)value);
                        }
                        Assert.StartsWith("POST /v1/chat/completions ", headers.ToString());
                        Assert.Contains("Authorization: Bearer external-key", headers.ToString());
                        var length = int.Parse(headers.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None).First(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)).Substring(15).Trim());
                        var raw = new byte[length]; var at = 0;
                        while (at < length) { var count = await stream.ReadAsync(raw, at, length - at); if (count == 0) throw new EndOfStreamException(); at += count; }
                        var payload = JObject.Parse(Encoding.UTF8.GetString(raw)); requests.Add(payload);
                        var response = number == 0 ? "Unsupported parameter: 'max_tokens' is not supported." : new JObject { ["choices"] = new JArray(new JObject { ["message"] = new JObject { ["content"] = "{\"names\":[\"Erik\"],\"terms\":[],\"summary\":\"Erik waits.\"}" } }) }.ToString();
                        var bytes = Encoding.UTF8.GetBytes(response);
                        var header = Encoding.ASCII.GetBytes("HTTP/1.1 " + (number == 0 ? "400 Bad Request" : "200 OK") + "\r\nContent-Type: application/json\r\nContent-Length: " + bytes.Length + "\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(header, 0, header.Length); await stream.WriteAsync(bytes, 0, bytes.Length);
                    }
                });
                var settings = Settings("{\"reasoning\":{\"enabled\":false},\"temperature\":null}");
                settings.Api.Url = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/v1";
                settings.Api.ApiKey = "external-key";
                using (var engine = new ClassicNewTranslator("llama-advanced"))
                {
                    engine.Initialize(settings);
                    Assert.Contains("Erik waits.", await engine.GenerateContextAsync(new[] { "Erik waits." }, "English", CancellationToken.None));
                }
                Assert.True(await Task.WhenAny(server, Task.Delay(5000)) == server, "External server received no request"); await server;
                Assert.Equal(2, requests.Count); Assert.NotNull(requests[0]["max_tokens"]); Assert.Null(requests[1]["max_tokens"]);
                Assert.All(requests, body => { Assert.False((bool)body["reasoning"]["enabled"]); Assert.Null(body["temperature"]); Assert.Equal("external-model", (string)body["model"]); });
                Assert.False(ClassicLlamaServer.IsRunning);
            }
            finally { listener.Stop(); }
        }
    }
}
