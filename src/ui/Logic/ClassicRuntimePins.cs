using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Nikse.SubtitleEdit.Logic
{
    // SHA-256 hashes for the bundled download links.
    public static class ClassicRuntimePins
    {
        public const string FfmpegUrl = "https://github.com/SubtitleEdit/support-files/releases/download/ffmpeg-v9-1-0/ffmpeg91.zip";
        public const string WhisperCpuUrl = "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-blas-bin-x64.zip";
        public const string WhisperCudaUrl = "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-win-cuda-12.4.0-x64.zip";
        public static bool Approved(byte[] bytes, params string[] expected)
        { using (var sha = SHA256.Create()) { var hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); return expected.Contains(hash); } }
        public static bool ApprovedFfmpeg(byte[] bytes) => Approved(bytes, "4860a37d04d603e35130a566375b64f6a2dc247f26cd162a3a73fb427bda6575");
        public static bool ApprovedWhisperCpu(Stream stream) => Approved(stream, "98a4691eb23a3a2afe91b0773bea5b2b4bcd5e7432a49e588724e84268711f11");
        public static bool ApprovedWhisperCuda(Stream stream) => Approved(stream, "34f872ce724ca1ff0a4afca481853e5ee74250f8cb22153e499f953562846039");

        private static bool Approved(Stream stream, string expected)
        {
            using var sha = SHA256.Create();
            var hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty);
            return hash.Equals(expected, StringComparison.OrdinalIgnoreCase);
        }
    }
}
