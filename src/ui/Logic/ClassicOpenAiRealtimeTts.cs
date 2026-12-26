using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Http;

namespace Nikse.SubtitleEdit.Logic
{
    internal static class ClassicOpenAiRealtimeTts
    {
        internal const int SampleRate = 24000;
        internal const string DefaultVoice = "marin";
        internal static readonly string[] Voices = { "alloy", "ash", "ballad", "coral", "echo", "sage", "shimmer", "verse", "marin", "cedar" };

        private const string RealtimeUrl = "wss://api.openai.com/v1/realtime";
        private const string VerbatimInstructions = "You are a text-to-speech voice. Read the user's text aloud exactly as written, word for word, " +
            "in the language it is written in. Do not answer it, comment on it, translate it, or add or leave out anything.";
        private const int MaxEventBytes = 2 * 1024 * 1024;
        private const int MaxAudioBytes = SampleRate * 2 * 300;

        internal static bool IsRealtimeModel(string model) => model?.Trim().StartsWith("gpt-realtime", StringComparison.OrdinalIgnoreCase) == true;

        internal static async Task<WebSocket> ConnectAsync(Uri endpoint, string key, CancellationToken token)
        {
            var socket = new ClientWebSocket();
            try
            {
                socket.Options.SetRequestHeader("Authorization", "Bearer " + key);
                var proxy = LegacyDownloader.GetProxy();
                if (proxy != null)
                {
                    socket.Options.Proxy = proxy;
                }

                await socket.ConnectAsync(endpoint, token).ConfigureAwait(false);
                return socket;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        internal static async Task<byte[]> SpeakAsync(Func<Uri, string, CancellationToken, Task<WebSocket>> connect,
            string key, string model, string voice, string text, string style, double speed, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidOperationException("Enter an OpenAI API key to use Realtime text to speech.");
            }

            var instructions = string.IsNullOrWhiteSpace(style) ? VerbatimInstructions : VerbatimInstructions + " Voice and delivery: " + style.Trim();
            var output = new JObject
            {
                ["format"] = new JObject { ["type"] = "audio/pcm", ["rate"] = SampleRate },
                ["voice"] = voice,
            };
            if (speed > 0 && Math.Abs(speed - 1) > 0.001)
            {
                output["speed"] = Math.Round(Math.Max(0.25, Math.Min(1.5, speed)), 2);
            }

            var session = new JObject
            {
                ["type"] = "realtime",
                ["output_modalities"] = new JArray("audio"),
                ["audio"] = new JObject { ["output"] = output },
                ["instructions"] = instructions,
            };
            var input = new JObject
            {
                ["type"] = "message",
                ["role"] = "user",
                ["content"] = new JArray(new JObject { ["type"] = "input_text", ["text"] = text }),
            };
            var response = new JObject
            {
                ["conversation"] = "none",
                ["output_modalities"] = new JArray("audio"),
                ["instructions"] = instructions,
                ["input"] = new JArray(input),
            };

            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                deadline.CancelAfter(TimeSpan.FromMinutes(2));
                var token = deadline.Token;
                try
                {
                    var endpoint = new Uri(RealtimeUrl + "?model=" + Uri.EscapeDataString(model));
                    using (var socket = await connect(endpoint, key.Trim(), token).ConfigureAwait(false))
                    using (var audio = new MemoryStream())
                    {
                        await SendAsync(socket, new JObject { ["type"] = "session.update", ["session"] = session }, token).ConfigureAwait(false);
                        await SendAsync(socket, new JObject { ["type"] = "response.create", ["response"] = response }, token).ConfigureAwait(false);

                        var buffer = new ArraySegment<byte>(new byte[16 * 1024]);
                        while (true)
                        {
                            var message = await ReceiveAsync(socket, buffer, token).ConfigureAwait(false);
                            switch (message.Value<string>("type"))
                            {
                                case "response.output_audio.delta":
                                case "response.audio.delta":
                                    var chunk = Convert.FromBase64String(message.Value<string>("delta") ?? "");
                                    if (audio.Length + chunk.Length > MaxAudioBytes)
                                    {
                                        throw new InvalidDataException("OpenAI Realtime returned too much audio for one subtitle.");
                                    }

                                    audio.Write(chunk, 0, chunk.Length);
                                    break;

                                case "response.done":
                                    var status = (message["response"] as JObject)?.Value<string>("status");
                                    if (status != "completed")
                                    {
                                        throw new InvalidOperationException("OpenAI Realtime did not complete the speech response (" + (status ?? "missing status") + ").");
                                    }

                                    if (audio.Length == 0 || audio.Length % 2 != 0)
                                    {
                                        throw new InvalidDataException("OpenAI Realtime returned invalid PCM audio.");
                                    }

                                    return audio.ToArray();

                                case "error":
                                    var error = message["error"] as JObject;
                                    throw new InvalidOperationException("OpenAI Realtime: " + (error?.Value<string>("message") ?? "Unknown speech error."));
                            }
                        }
                    }
                }
                catch (Exception exception) when (exception is JsonException || exception is FormatException || exception is InvalidCastException)
                {
                    throw new InvalidDataException("OpenAI Realtime returned an invalid speech event.", exception);
                }
                catch (Exception exception) when (exception is OperationCanceledException || exception is WebSocketException)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (deadline.IsCancellationRequested)
                    {
                        throw new TimeoutException("OpenAI Realtime speech request timed out.", exception);
                    }

                    throw;
                }
            }
        }

        private static Task SendAsync(WebSocket socket, JObject message, CancellationToken token) =>
            socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message.ToString(Formatting.None))), WebSocketMessageType.Text, true, token);

        private static async Task<JObject> ReceiveAsync(WebSocket socket, ArraySegment<byte> buffer, CancellationToken token)
        {
            using (var message = new MemoryStream())
            {
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer, token).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        throw new WebSocketException("OpenAI Realtime disconnected before speech was complete.");
                    }

                    if (result.MessageType != WebSocketMessageType.Text || message.Length + result.Count > MaxEventBytes)
                    {
                        throw new InvalidDataException("OpenAI Realtime returned an invalid message.");
                    }

                    message.Write(buffer.Array, buffer.Offset, result.Count);
                }
                while (!result.EndOfMessage);

                return JObject.Parse(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
            }
        }
    }
}
