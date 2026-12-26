using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms.Translate
{
    public static partial class MergeAndSplitHelper
    {
        private static async Task<int> TranslateChatGptCues(Subtitle sourceSubtitle, Subtitle targetSubtitle,
            TranslationPair source, TranslationPair target, int index, ChatGptTranslate translator, CancellationToken cancellationToken)
        {
            var configuredLimit = Configuration.Settings.Tools.AutoTranslateMaxBytes;
            var byteLimit = Math.Min(translator.MaxCharacters, configuredLimit > 0 ? configuredLimit : new ToolsSettings().AutoTranslateMaxBytes);
            var cues = new JObject();
            var formatters = new List<Nikse.SubtitleEdit.Core.Translate.Formatting>();
            for (var offset = 0; offset < 20 && index + offset < sourceSubtitle.Paragraphs.Count; offset++)
            {
                var original = sourceSubtitle.Paragraphs[index + offset].Text;
                if (string.IsNullOrWhiteSpace(original) || TranslationMusic.IsKeptUntranslated(original))
                {
                    break;
                }

                var formatting = new Nikse.SubtitleEdit.Core.Translate.Formatting();
                var text = formatting.SetTagsAndReturnTrimmed(original, source.Code);
                if (string.IsNullOrWhiteSpace(text))
                {
                    break;
                }

                var key = (offset + 1).ToString(CultureInfo.InvariantCulture);
                cues.Add(key, text);
                if (Encoding.UTF8.GetByteCount(cues.ToString(Newtonsoft.Json.Formatting.None)) > byteLimit)
                {
                    cues.Remove(key);
                    break;
                }

                formatters.Add(formatting);
            }

            var cut = TranslationBatchBoundary.FindPreferredCut(sourceSubtitle.Paragraphs, index, cues.Count);
            if (cut > 0)
            {
                var shorter = (JObject)cues.DeepClone();
                for (var offset = shorter.Count; offset > cut; offset--)
                    shorter.Remove(offset.ToString(CultureInfo.InvariantCulture));

                if (TranslationBatchBoundary.KeepsContext(
                    Encoding.UTF8.GetByteCount(shorter.ToString(Newtonsoft.Json.Formatting.None)),
                    Encoding.UTF8.GetByteCount(cues.ToString(Newtonsoft.Json.Formatting.None))))
                    cues = shorter;
            }

            while (cues.Count > 1)
            {
                List<string> output;
                try
                {
                    var reply = await translator.TranslateCueJson(cues.ToString(Newtonsoft.Json.Formatting.None), source.Code, target.Code, cancellationToken);
                    output = ClassicTranslationProtocol.Parse(reply, cues.Count);
                }
                catch (Exception ex) when (ex is JsonException || ex is InvalidDataException || ex is SerializationException)
                {
                    // Retry a smaller prefix. A singleton uses the normal per-cue translation path.
                    var prefixCount = cues.Count / 2;
                    for (var offset = cues.Count; offset > prefixCount; offset--)
                    {
                        cues.Remove(offset.ToString(CultureInfo.InvariantCulture));
                    }
                    continue;
                }

                cancellationToken.ThrowIfCancellationRequested();
                for (var offset = 0; offset < output.Count; offset++)
                {
                    var text = output[offset].Replace("\r\n", "\n").Replace("\n", Environment.NewLine)
                        .Replace("<br />", Environment.NewLine).Replace("<br/>", Environment.NewLine).Replace("<br>", Environment.NewLine);
                    targetSubtitle.Paragraphs[index + offset].Text = TranslationLineBreaks.PreserveDialogue(
                        sourceSubtitle.Paragraphs[index + offset].Text, formatters[offset].ReAddFormatting(text));
                }
                return output.Count;
            }

            var originalText = sourceSubtitle.Paragraphs[index].Text;
            var single = new Nikse.SubtitleEdit.Core.Translate.Formatting();
            var singleInput = single.SetTagsAndReturnTrimmed(originalText, source.Code);
            var singleOutput = string.IsNullOrWhiteSpace(singleInput)
                ? originalText
                : single.ReAddFormatting((await translator.Translate(singleInput, source.Code, target.Code, cancellationToken))
                    .Replace("<br />", Environment.NewLine).Replace("<br/>", Environment.NewLine));
            cancellationToken.ThrowIfCancellationRequested();
            targetSubtitle.Paragraphs[index].Text = TranslationLineBreaks.PreserveDialogue(sourceSubtitle.Paragraphs[index].Text, singleOutput);
            return 1;
        }
    }
}
