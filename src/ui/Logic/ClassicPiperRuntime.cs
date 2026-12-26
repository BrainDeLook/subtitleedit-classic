using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Logic.ClassicCast;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Nikse.SubtitleEdit.Logic
{
    public static class ClassicPiperRuntime
    {
        public const string Version = "1.8.0";
        public const string DownloadUrl = "https://github.com/SubtitleEdit/support-files/releases/download/piper-1.8.0-r3/piper-1.8.0-win-x64.zip";
        public const string ArchiveHash = "bf524aad0601aaaa68e63d14fcc8c07646996649f11df37450e859610cc19e61";
        private const string EngineDirectory = "engine-" + Version;
        private const string ExecutableName = "piper.exe";
        private static readonly object InstallLock = new object();

        public static bool CurrentVersionInstalled(string folder) => File.Exists(Path.Combine(folder, EngineDirectory, ExecutableName)) &&
            File.Exists(Path.Combine(folder, EngineDirectory, ArchiveHash.Substring(0, 16) + ".installed"));

        public static string Executable(string folder) => File.Exists(Path.Combine(folder, EngineDirectory, ExecutableName))
            ? Path.Combine(folder, EngineDirectory, ExecutableName)
            : Path.Combine(folder, ExecutableName);

        public static async Task DownloadAsync(string folder, CancellationToken cancellationToken, IProgress<SpeechProgress> progress)
        {
            var archive = Path.Combine(folder, "piper-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                await ClassicSpeechDownload.DownloadFileAsync(DownloadUrl, archive, false, cancellationToken, progress).ConfigureAwait(false);
                await ClassicVoiceAssets.CheckHashAsync(archive, ArchiveHash, cancellationToken).ConfigureAwait(false);
                await Task.Run(() => Install(archive, folder, cancellationToken), cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                File.Delete(archive);
            }
        }

        public static void Install(string archive, string folder, CancellationToken cancellationToken)
        {
            var staging = Path.Combine(folder, Guid.NewGuid().ToString("N"));
            var backup = staging + ".previous";
            try
            {
                ClassicVoiceAssets.ExtractZip(archive, staging, cancellationToken);
                var stagedEngine = Directory.GetDirectories(staging, EngineDirectory, SearchOption.AllDirectories)
                    .SingleOrDefault(directory => File.Exists(Path.Combine(directory, ExecutableName)));
                if (stagedEngine == null)
                {
                    throw new InvalidDataException("The Piper archive is missing its executable.");
                }

                File.WriteAllText(Path.Combine(stagedEngine, ArchiveHash.Substring(0, 16) + ".installed"), Version);
                var engine = Path.Combine(folder, EngineDirectory);
                lock (InstallLock)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (Directory.Exists(engine))
                    {
                        Directory.Move(engine, backup);
                    }

                    try
                    {
                        Directory.Move(stagedEngine, engine);
                    }
                    catch
                    {
                        if (Directory.Exists(backup))
                        {
                            Directory.Move(backup, engine);
                        }

                        throw;
                    }

                    if (Directory.Exists(backup))
                    {
                        Directory.Delete(backup, true);
                    }
                }
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }
            }
        }
    }
}
