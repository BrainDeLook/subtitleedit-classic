using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests
{
    public sealed class Classic55TranslationLanguageTests
    {
        [Theory]
        [InlineData("German", "German", "de")]
        [InlineData("de", "German", "de")]
        [InlineData(" DE ", "German", "de")]
        [InlineData("ChineseTraditional", "Chinese (Traditional)", "zh-TW")]
        [InlineData("Chinese (Traditional)", "Chinese (Traditional)", "zh-TW")]
        [InlineData("zh-TW", "Chinese (Traditional)", "zh-TW")]
        [InlineData("zh_Hant", "Chinese (Traditional)", "zh-TW")]
        [InlineData("zh-Hans", "Chinese (Simplified)", "zh-CN")]
        [InlineData("zh_CN", "Chinese (Simplified)", "zh-CN")]
        public void TargetNamesAndCodesResolveToGuiValueAndIsoSuffix(string input, string engine, string suffix)
        {
            var target = ClassicTranslationCli.ResolveTargetLanguage(ChatGptTranslate.ListLanguages(), input);
            Assert.Equal(engine, target.EngineCode);
            Assert.Equal(suffix, target.OutputCode);
        }

        [Theory]
        [InlineData("de-AT")]
        [InlineData("pt-BR")]
        [InlineData("zh-TW")]
        public void ExactProviderVariantsRetainTheirEngineAndFilenameCodes(string code)
        {
            var target = ClassicTranslationCli.ResolveTargetLanguage(new[] { new TranslationPair("Provider variant", code) }, code.ToLowerInvariant());
            Assert.Equal(code, target.EngineCode);
            Assert.Equal(code, target.OutputCode);
        }

        [Theory]
        [InlineData("Not a supported language")]
        [InlineData("../../outside")]
        [InlineData("")]
        public void UnknownLanguageFailsAtTheTargetBoundary(string input)
        {
            bool rejected = false;
            try { ClassicTranslationCli.ResolveTargetLanguage(ChatGptTranslate.ListLanguages(), input); }
            catch (ArgumentException ex) { rejected = ex.Message.Contains("Unknown target language"); }
            Assert.True(rejected);
        }

        [Theory]
        [InlineData("German", "de", "German")]
        [InlineData("de", "de", "German")]
        [InlineData("Chinese (Traditional)", "zh-TW", "Chinese (Traditional)")]
        [InlineData("zh-TW", "zh-TW", "Chinese (Traditional)")]
        public async Task CliUsesIsoFilenameAndGuiLanguageInLocalHttpRequest(string input, string suffix, string expectedPrompt)
        {
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cli-language-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                var request = Task.Run(async () =>
                {
                    using (var client = await listener.AcceptTcpClientAsync())
                    using (var stream = client.GetStream())
                    {
                        var headers = new StringBuilder();
                        while (!headers.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)) { int b = stream.ReadByte(); if (b < 0) throw new EndOfStreamException(); headers.Append((char)b); }
                        var length = int.Parse(headers.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None).First(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)).Substring(15).Trim());
                        var body = new byte[length]; int offset = 0;
                        while (offset < body.Length) { var read = await stream.ReadAsync(body, offset, body.Length - offset); if (read == 0) throw new EndOfStreamException(); offset += read; }
                        var payload = JObject.Parse(Encoding.UTF8.GetString(body));
                        var response = Encoding.UTF8.GetBytes(new JObject { ["choices"] = new JArray(new JObject { ["message"] = new JObject { ["content"] = suffix == "de" ? "Eine neue Übersetzung." : "這是一個新的翻譯。" } }) }.ToString());
                        var header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " + response.Length + "\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(header, 0, header.Length); await stream.WriteAsync(response, 0, response.Length);
                        return payload.ToString();
                    }
                });
                var source = Path.Combine(folder, "source.srt");
                File.WriteAllText(source, "1\r\n00:00:00,000 --> 00:00:01,000\r\nWe are waiting for the next train.\r\n", new UTF8Encoding(false));
                var result = await RunCli(source, folder, input, "http://127.0.0.1:" + port + "/v1/chat/completions");
                Assert.Equal(0, result.Item1);
                Assert.True(File.Exists(Path.Combine(folder, "source." + suffix + ".srt")), result.Item2);
                Assert.Equal(2, Directory.GetFiles(folder).Length);
                Assert.True(await Task.WhenAny(request, Task.Delay(10000)) == request, "No local translation request received.");
                Assert.Contains(expectedPrompt, await request);
            }
            finally { listener.Stop(); Directory.Delete(folder, true); }
        }

        [Fact]
        public async Task CliUnknownTargetDoesNotSendRequestOrCreateOutput()
        {
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cli-language-invalid-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var source = Path.Combine(folder, "source.srt");
                File.WriteAllText(source, "1\r\n00:00:00,000 --> 00:00:01,000\r\nHello world.\r\n");
                var result = await RunCli(source, folder, "Not a supported language", "http://127.0.0.1:9/v1/chat/completions");
                Assert.Equal(1, result.Item1); Assert.Contains("Unknown target language", result.Item2);
                Assert.Equal(1, Directory.GetFiles(folder).Length);
            }
            finally { Directory.Delete(folder, true); }
        }

        private static async Task<Tuple<int, string>> RunCli(string source, string folder, string language, string url)
        {
            var args = new[] { source, "srt", "--translate-engine:compatible", "--translate-from:en", "--translate-to:" + language, "--translate-url:" + url, "--translate-model:offline", "--translate-prompt:Translate {0} to {1}: {2}", "--translate-api-key:", "--output-folder:" + folder, "--json" };
            using (var process = new Process { StartInfo = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "seconv.exe"), string.Join(" ", args.Select(ClassicSpeechRunner.Quote))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory } })
            {
                process.Start(); var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
                if (!await Task.Run(() => process.WaitForExit(20000))) { process.Kill(); throw new Exception("Language CLI fixture timed out."); }
                await Task.WhenAll(stdout, stderr);
                return Tuple.Create(process.ExitCode, stdout.Result + stderr.Result);
            }
        }
    }
}
