using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests;

public sealed class Classic55Beta19OpenAiAudioTests
{
    private const string OpenAiSpeechUrl = "https://api.openai.com/v1/audio/speech";
    private const string RealtimeMini = "gpt-realtime-2.1-mini";
    private const string Transcribe = "gpt-transcribe";
    private const string Done = "{\"type\":\"response.done\",\"response\":{\"status\":\"completed\"}}";

    [Fact]
    public async Task RealtimeTtsAndFileTranscriptionUseCompatibleProtocols()
    {
        var folder = Path.Combine(Configuration.DataDirectory, "OpenAiAudio-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await TestRealtimeAsync(folder);
        await TestTranscriptionAsync(folder);
    }

    [Fact]
    public void OpenAiModelRetirementHonorsDatesAndCustomServers()
    {
        var ttsDeadline = new DateTime(2027, 1, 6, 0, 0, 0, DateTimeKind.Utc);
        var ash = ClassicCompatibleTts.Voices("OpenAI", RealtimeMini);
        Check(ash.Contains("marin") && !ash.Contains("onyx"), "Realtime voice catalog differs from REST");
        Check(ClassicCompatibleTts.OpenAiModels(ttsDeadline.AddTicks(-1)).Contains("gpt-4o-mini-tts"), "Retained REST model before the deadline");
        Check(ClassicCompatibleTts.OpenAiModels(ttsDeadline).SequenceEqual(new[] { RealtimeMini, "gpt-realtime-2.1" }), "Removed legacy models on their deadline");
        foreach (var legacy in new[] { "tts-1", "tts-1-hd", "gpt-4o-mini-tts", "gpt-4o-mini-tts-2025-03-20", "gpt-4o-mini-tts-2025-12-15" })
        {
            Check(ClassicCompatibleTts.MigrateOpenAiModel(legacy, ttsDeadline.AddTicks(-1)) == legacy, "Early TTS migration");
            Check(ClassicCompatibleTts.MigrateOpenAiModel(legacy, ttsDeadline) == RealtimeMini, "Missing TTS migration");
        }

        var oldSnapshot = "gpt-4o-mini-transcribe-2025-03-20";
        var snapshotDeadline = new DateTime(2027, 1, 20, 0, 0, 0, DateTimeKind.Utc);
        var whisperDeadline = new DateTime(2027, 2, 26, 0, 0, 0, DateTimeKind.Utc);
        Check(ClassicCompatibleAsrSettings.ResolveModel(oldSnapshot, true, snapshotDeadline.AddTicks(-1)) == oldSnapshot, "Early snapshot migration");
        Check(ClassicCompatibleAsrSettings.ResolveModel(oldSnapshot, true, snapshotDeadline) == Transcribe, "Snapshot deadline");
        foreach (var legacy in new[] { "Whisper-1", "gpt-4o-transcribe", "gpt-4o-mini-transcribe", "gpt-4o-transcribe-diarize", "gpt-4o-mini-transcribe-2025-12-15" })
        {
            Check(ClassicCompatibleAsrSettings.ResolveModel(legacy, true, whisperDeadline.AddTicks(-1)) == legacy, "Early ASR migration");
            Check(ClassicCompatibleAsrSettings.ResolveModel(legacy, true, whisperDeadline) == Transcribe, "Missing ASR migration");
            Check(ClassicCompatibleAsrSettings.ResolveModel(legacy, false, whisperDeadline) == legacy, "Changed local alias");
        }

        Check(ClassicCompatibleAsrSettings.IsOpenAiService("https://API.OPENAI.COM/v1/audio/transcriptions"), "Official host and endpoint");
        Check(!ClassicCompatibleAsrSettings.IsOpenAiService("https://api.openai.com.example.test/v1") &&
            !ClassicCompatibleAsrSettings.IsOpenAiService("http://api.openai.com/v1") &&
            !ClassicCompatibleAsrSettings.IsOpenAiService("http://127.0.0.1:8000/v1"), "Mistook compatible server for OpenAI");
    }

    private static async Task TestRealtimeAsync(string folder)
    {
        var settings = new ClassicCompatibleTtsSettings();
        settings.Providers.Add("OpenAI", new ClassicCompatibleProvider
        {
            Url = OpenAiSpeechUrl, Model = RealtimeMini, Voice = "onyx", ApiKey = "fixture-key", Instructions = "Configured delivery", Speed = 2,
        });
        var config = settings.Selected();
        Check(config.Voice == "marin", "Saved REST voice fell back to the realtime voice");

        const string text = "Произнеси «проверка».";
        var pcm = new byte[] { 255, 255, 0, 0, 24, 0 };
        var delta = new JObject { ["type"] = "response.output_audio.delta", ["delta"] = Convert.ToBase64String(pcm) }.ToString();
        var socket = new FixtureSocket(new[] { "{\"type\":\"session.updated\"}", delta, Done });
        var output = Path.Combine(folder, "realtime.wav");
        File.WriteAllBytes(output, new byte[] { 7 });
        using (var engine = new ClassicCompatibleTts(config, connectRealtime: (uri, key, token) =>
        {
            Check(uri.AbsoluteUri == "wss://api.openai.com/v1/realtime?model=" + RealtimeMini, "Wrong websocket URL");
            Check(key == "fixture-key", "Wrong websocket credential");
            return Task.FromResult<WebSocket>(socket);
        }))
        {
            await engine.SpeakAsync(text, "onyx", output, CancellationToken.None, "Test delivery");
        }

        var wave = File.ReadAllBytes(output);
        Check(Encoding.ASCII.GetString(wave, 0, 4) == "RIFF" && BitConverter.ToInt32(wave, 24) == 24000 &&
            wave.Skip(44).SequenceEqual(pcm), "Realtime PCM starting with FF FF was not preserved as WAV");
        Check(socket.Requests.Count == 2, "Realtime request count");
        var session = socket.Requests[0];
        Check((string)session["type"] == "session.update" && (string)session["session"]["audio"]["output"]["voice"] == "marin" &&
            (double)session["session"]["audio"]["output"]["speed"] == 1.5 && (int)session["session"]["audio"]["output"]["format"]["rate"] == 24000,
            "Realtime voice, format, and speed");
        var response = socket.Requests[1];
        Check((string)response["type"] == "response.create" && (string)response["response"]["conversation"] == "none" &&
            ((string)response["response"]["instructions"]).Contains("Test delivery") &&
            (string)response["response"]["input"][0]["content"][0]["text"] == text, "Verbatim cue and actor instructions");

        var failed = new FixtureSocket(new[] { delta, "{\"type\":\"response.done\",\"response\":{\"status\":\"failed\"}}" });
        using (var engine = new ClassicCompatibleTts(config, connectRealtime: (uri, key, token) => Task.FromResult<WebSocket>(failed)))
        {
            await ExpectAsync<InvalidOperationException>(() => engine.SpeakAsync(text, "marin", output, CancellationToken.None));
        }
        Check(wave.SequenceEqual(File.ReadAllBytes(output)), "Realtime failure replaced the existing WAV with partial speech");

        var empty = new FixtureSocket(new[] { Done });
        using (var engine = new ClassicCompatibleTts(config, connectRealtime: (uri, key, token) => Task.FromResult<WebSocket>(empty)))
        {
            await ExpectAsync<InvalidDataException>(() => engine.SpeakAsync(text, "marin", output, CancellationToken.None));
        }

        using (var cancel = new CancellationTokenSource(50))
        using (var engine = new ClassicCompatibleTts(config, connectRealtime: (uri, key, token) => Task.FromResult<WebSocket>(new FixtureSocket(new[] { delta }))))
        {
            await ExpectAsync<OperationCanceledException>(() => engine.SpeakAsync(text, "marin", output, cancel.Token));
        }
        Check(wave.SequenceEqual(File.ReadAllBytes(output)) && !Directory.EnumerateFiles(folder, "*.tmp").Any(), "Interrupted request wrote incomplete audio");

        settings.Provider = "Custom";
        settings.Providers.Add("Custom", new ClassicCompatibleProvider { Url = "http://127.0.0.1:9800/v1/audio/speech", Model = RealtimeMini, Voice = "custom-voice" });
        using (var handler = new FixtureHttp((request, body) =>
        {
            var message = JObject.Parse(body);
            Check(request.RequestUri.IsLoopback && (string)message["model"] == RealtimeMini && (string)message["voice"] == "custom-voice", "Custom speech model or voice changed");
            return new ByteArrayContent(wave);
        }))
        using (var engine = new ClassicCompatibleTts(settings.Selected(), handler, (uri, key, token) => throw new Exception("Custom provider used official WebSocket")))
        {
            await engine.SpeakAsync(text, "custom-voice", Path.Combine(folder, "custom.wav"), CancellationToken.None);
            Check(handler.Calls == 1, "Expected one request to the compatible speech server");
        }
    }

    private static async Task TestTranscriptionAsync(string folder)
    {
        var source = Path.Combine(folder, "asr.wav");
        var silence = new byte[32000];
        File.WriteAllBytes(source, ClassicCompatibleTts.ToAudioFile(silence, "pcm", "audio/pcm; rate=16000").Item1);
        foreach (var sample in new[]
        {
            new { Url = "https://api.openai.com/v1", Model = Transcribe, Format = "json", Text = "First. Second." },
            new { Url = "https://api.openai.com/v1", Model = "whisper-1", Format = "verbose_json", Text = "Native timestamps." },
            new { Url = "http://127.0.0.1:8000/v1", Model = Transcribe, Format = "verbose_json", Text = "Local timestamps." },
        })
        {
            var settings = new ClassicCompatibleAsrSettings { Url = sample.Url, Model = sample.Model, ChunkSeconds = 5, ApiKey = "fixture-key" };
            using (var handler = new FixtureHttp((request, body) =>
            {
                Check(request.RequestUri.AbsoluteUri == sample.Url + "/audio/transcriptions", "Wrong transcription endpoint");
                Check(request.Headers.Authorization?.Parameter == "fixture-key", "Wrong transcription key");
                Check(body.Contains("name=model\r\n\r\n" + sample.Model) && body.Contains("name=response_format\r\n\r\n" + sample.Format), "Unexpected model or response format");
                var response = sample.Format == "json" ? new JObject { ["text"] = sample.Text } :
                    new JObject { ["segments"] = new JArray(new JObject { ["start"] = 0.1, ["end"] = 0.8, ["text"] = sample.Text }) };
                return new StringContent(response.ToString(), Encoding.UTF8, "application/json");
            }))
            using (var engine = new ClassicCompatibleAsr(settings, handler))
            {
                var subtitle = await engine.TranscribeAsync(source, Path.Combine(folder, "asr-job"), "en", CancellationToken.None);
                Check(handler.Calls == 1, "Model retried the upload unexpectedly");
                Check(string.Join(" ", subtitle.Paragraphs.Select(cue => cue.Text)) == sample.Text, "Transcript text altered");
                Check(sample.Format == "json" ? subtitle.Paragraphs.Count == 2 && subtitle.Paragraphs[1].StartTime.TotalMilliseconds > 0 :
                    subtitle.Paragraphs[0].StartTime.TotalMilliseconds == 100, "Wrong text-only or native timings");
            }
        }
    }

    private static async Task ExpectAsync<TException>(Func<Task> run) where TException : Exception
    {
        try { await run(); }
        catch (TException) { return; }
        throw new Exception("Expected " + typeof(TException).Name);
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
    }

    private sealed class FixtureHttp : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string, HttpContent> _respond;
        internal int Calls { get; private set; }

        internal FixtureHttp(Func<HttpRequestMessage, string, HttpContent> respond) => _respond = respond;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = _respond(request, await request.Content.ReadAsStringAsync()) };
        }
    }

    private sealed class FixtureSocket : WebSocket
    {
        private readonly Queue<byte[]> _events;
        private int _offset;
        private WebSocketState _state = WebSocketState.Open;
        internal List<JObject> Requests { get; } = new List<JObject>();
        public override WebSocketState State => _state;
        public override WebSocketCloseStatus? CloseStatus => null;
        public override string CloseStatusDescription => null;
        public override string SubProtocol => null;

        internal FixtureSocket(IEnumerable<string> events) => _events = new Queue<byte[]>(events.Select(Encoding.UTF8.GetBytes));

        public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken token)
        {
            if (_events.Count == 0) await Task.Delay(Timeout.Infinite, token);
            var frame = _events.Peek();
            var count = Math.Min(7, frame.Length - _offset);
            Array.Copy(frame, _offset, buffer.Array, buffer.Offset, count);
            _offset += count;
            var complete = _offset == frame.Length;
            if (complete)
            {
                _events.Dequeue();
                _offset = 0;
            }
            return new WebSocketReceiveResult(count, WebSocketMessageType.Text, complete);
        }

        public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Check(messageType == WebSocketMessageType.Text && endOfMessage, "Wrong outgoing websocket framing");
            Requests.Add(JObject.Parse(Encoding.UTF8.GetString(buffer.Array, buffer.Offset, buffer.Count)));
            return Task.CompletedTask;
        }

        public override void Abort() => _state = WebSocketState.Aborted;
        public override void Dispose() => _state = WebSocketState.Closed;
        public override Task CloseAsync(WebSocketCloseStatus closeStatus, string statusDescription, CancellationToken token) { Dispose(); return Task.CompletedTask; }
        public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string statusDescription, CancellationToken token) { Dispose(); return Task.CompletedTask; }
    }
}
