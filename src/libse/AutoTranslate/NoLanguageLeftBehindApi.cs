using Nikse.SubtitleEdit.Core.Http;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Translate;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Core.AutoTranslate
{
    public class NoLanguageLeftBehindApi : IAutoTranslator, IDisposable
    {
        private HttpClient _httpClient;

        public static string StaticName { get; set; } = "winstxnhdw-nllb-api";
        public override string ToString() => StaticName;
        public string Name => StaticName;
        public string Url => "https://github.com/winstxnhdw/nllb-api";
        public string Error { get; set; }
        public int MaxCharacters => 250;

        public void Initialize()
        {
            var address = new UriBuilder(Configuration.Settings.Tools.AutoTranslateNllbApiUrl);
            address.Path = address.Path.TrimEnd('/') + "/";
            _httpClient?.Dispose();
            _httpClient = new HttpClient { BaseAddress = address.Uri };
            _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            Error = string.Empty;
        }

        public List<TranslationPair> GetSupportedSourceLanguages()
        {
            return new NoLanguageLeftBehindServe().GetSupportedSourceLanguages();
        }

        public List<TranslationPair> GetSupportedTargetLanguages()
        {
            return new NoLanguageLeftBehindServe().GetSupportedTargetLanguages();
        }

        public async Task<string> Translate(string text, string sourceLanguageCode, string targetLanguageCode, CancellationToken cancellationToken)
        {
            var query = "translator?text=" + Uri.EscapeDataString(text) +
                        "&source=" + Uri.EscapeDataString(sourceLanguageCode) +
                        "&target=" + Uri.EscapeDataString(targetLanguageCode);
            using var result = await ClassicHttpRetry.SendAsync(token => _httpClient.GetAsync(query, token), cancellationToken).ConfigureAwait(false);
            result.EnsureSuccessStatusCode();

            using var response = await result.Content.ReadAsStreamAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var reply = (TranslationResponse)new DataContractJsonSerializer(typeof(TranslationResponse)).ReadObject(response);
            return reply?.Text ?? throw new InvalidDataException($"{StaticName} returned no translation result.");
        }

        [DataContract]
        private sealed class TranslationResponse
        {
            [DataMember(Name = "result")]
            public string Text { get; set; }
        }

        public void Dispose() => _httpClient?.Dispose();
    }
}
