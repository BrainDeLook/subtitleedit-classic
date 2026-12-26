using Nikse.SubtitleEdit.Logic.SpeechToText;
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Logic.VideoOcr
{
    public static class BurnedInRuntime
    {
        public const string ModelName = "migan-512-places2-f16.gguf";
        public const string ModelSha256 = "932cfbd35db478dba4372f7ad9889ee68c84eac1c0b46025cf7336c8d55c0033";
        public static string ModelPath => Path.Combine(ClassicCrispVideoOcr.ModelFolder, ModelName);
        public static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
        public static string GetInpaintArguments(string modelFileName) =>
            "--inpaint-engine migan512 --inpaint-model " + VideoOcrProcess.Quote(modelFileName) +
            " --inpaint-model-sha256 " + ModelSha256 +
            " --inpaint-checkpoint-sha256 1d6087eee0aac8923ad2606be5d8caeb4824d3e4de331995e420c74e124a466a --gpu-backend auto";

        public static void SetInpaintEnvironment(ProcessStartInfo startInfo)
        {
            foreach (var name in new[] { "CRISPEMBED_MIGAN", "CRISPEMBED_MIGAN512", "CRISPEMBED_INPAINT_QUANT", "CRISPEMBED_INPAINT_GRAPH", "CRISPEMBED_INPAINT_FAST", "CRISPEMBED_INPAINT_STREAM" })
                startInfo.EnvironmentVariables[name] = "1";
        }

        public static bool HasVerifiedModel(string fileName)
        {
            if (!File.Exists(fileName)) return false;
            using (var input = File.OpenRead(fileName))
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "").Equals(ModelSha256, StringComparison.OrdinalIgnoreCase);
        }

        public static async Task DownloadAsync(string variant, CancellationToken cancellationToken, IProgress<SpeechProgress> progress)
        {
            await ClassicCrispVideoOcr.EnsureRuntimeAsync(variant, cancellationToken, progress).ConfigureAwait(false);
            if (HasVerifiedModel(ModelPath)) return;
            var temporary = ModelPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await ClassicSpeechDownload.DownloadFileAsync(
                    "https://huggingface.co/cstr/MI-GAN-512-GGUF/resolve/e1481f21784f99ec9d53ee935b978264be36abbb/" + ModelName,
                    temporary, false, cancellationToken, progress).ConfigureAwait(false);
                if (!HasVerifiedModel(temporary)) throw new InvalidDataException("MI-GAN model checksum mismatch.");
                if (File.Exists(ModelPath)) File.Replace(temporary, ModelPath, null, true);
                else File.Move(temporary, ModelPath);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
