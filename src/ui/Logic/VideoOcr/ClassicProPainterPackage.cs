using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Logic.VideoOcr
{
    internal static class ClassicProPainterPackage
    {
        private const string ArchiveUrl = "https://github.com/SubtitleEdit/support-files/releases/download/propainter-native-0.3.0/propainter-native-0.3.0-windows-x64.tar.gz";
        private const string Sha256 = "a0d98f69636a1a71791b6c51a77dbb9c2d539a0801ffd37d9946b519f3654748";
        private const string ExecutableName = "propainter-native.exe";
        private const uint Avx2InstructionsAvailable = 40;
        private static string InstallFolder => Path.Combine(Configuration.DataDirectory, "ProPainter", "0.3.0-native");
        private static string TarExecutable => Path.Combine(
            Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative")
                : Environment.SystemDirectory,
            "tar.exe");

        // Windows exposes AVX2 on supported builds. The packaged executable also requires FMA and BMI2.
        public static bool IsSupported => RuntimeInformation.OSArchitecture == Architecture.X64 &&
            IsProcessorFeaturePresent(Avx2InstructionsAvailable) && File.Exists(TarExecutable);
        public static string Executable => Path.Combine(InstallFolder, ExecutableName);
        public static bool IsInstalled => HasNativeFiles(InstallFolder);

        public static async Task InstallAsync(CancellationToken token, IProgress<SpeechProgress> progress)
        {
            if (!IsSupported)
                throw new PlatformNotSupportedException("ProPainter requires Windows x64 with AVX2, FMA and BMI2.");
            if (IsInstalled)
                return;

            var parent = Path.GetDirectoryName(InstallFolder);
            Directory.CreateDirectory(parent);
            var staging = Path.Combine(parent, ".install-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                var archive = Path.Combine(staging, "propainter.tar.gz");
                await ClassicSpeechDownload.DownloadFileAsync(ArchiveUrl, archive, false, token, progress).ConfigureAwait(false);
                using (var stream = File.OpenRead(archive))
                using (var hash = SHA256.Create())
                {
                    var actual = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
                    if (!actual.Equals(Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("ProPainter download checksum mismatch.");
                }

                token.ThrowIfCancellationRequested();
                var arguments = "-xf " + VideoOcrProcess.Quote(archive) + " -C " + VideoOcrProcess.Quote(staging);
                await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(TarExecutable, arguments), token, progress).ConfigureAwait(false);
                var extracted = Path.Combine(staging, "propainter-native-windows-x64");
                if (!HasNativeFiles(extracted))
                    throw new InvalidDataException("The ProPainter archive is missing its executable or model files.");

                token.ThrowIfCancellationRequested();
                try { Directory.Move(extracted, InstallFolder); }
                catch (IOException) when (IsInstalled) { } // Another installer completed first.
            }
            finally
            {
                try { Directory.Delete(staging, recursive: true); }
                catch (IOException ex) { SeLogger.WhisperInfo("Cannot clean ProPainter staging folder: " + ex.Message); }
                catch (UnauthorizedAccessException ex) { SeLogger.WhisperInfo("Cannot clean ProPainter staging folder: " + ex.Message); }
            }
        }

        private static bool HasNativeFiles(string folder)
        {
            var models = Path.Combine(folder, "models");
            return File.Exists(Path.Combine(folder, ExecutableName)) &&
                File.Exists(Path.Combine(models, "raft-things.gguf")) &&
                File.Exists(Path.Combine(models, "recurrent_flow_completion.gguf")) &&
                File.Exists(Path.Combine(models, "ProPainter.gguf"));
        }

        [DllImport("kernel32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsProcessorFeaturePresent(uint feature);
    }
}
