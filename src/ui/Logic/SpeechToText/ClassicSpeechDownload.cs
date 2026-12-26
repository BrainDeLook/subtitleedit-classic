using SevenZipExtractor;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;

namespace Nikse.SubtitleEdit.Logic.SpeechToText
{
    public static class ClassicSpeechDownload
    {
        private static readonly Dictionary<string, string> RuntimeHashes = new Dictionary<string, string>
        {
            ["crispasr-windows-x86_64-cpu.zip"] = "35dcb2920a5b0f8f2f9c4f70245baa3ba02b3ad67658e6415273898bb9ae7dee",
            ["crispasr-windows-x86_64-cpu-legacy.zip"] = "19bcba787ba12519819cf988fc642871e598322b5ac7399d1f65599c6c6e123e",
            ["crispasr-windows-x86_64-vulkan.zip"] = "528de6bcf1c98691a7c6900ab2599c194725b62613b77429ea534b43b70a8071",
            ["crispasr-windows-x86_64-cuda13.zip"] = "3de98a08ba70cc2f4ff89faba7c421eda56b12bd042307db2f2483b4cd316009",
            ["crispasr-windows-x86_64-cuda.zip"] = "4c12cfab5e9cd416c0a122fcee177cd4d955c30ab48f86af5b49923a8ae2d363",
            ["qwen3-asr-cpp-win64.zip"] = "a1f1bac36aac521a27f7f4ed71e252f0fa3577415c3e846984fe5264ac85610f",
            ["qwen3-asr-cpp-win64-vulkan.zip"] = "67e6fb19d27630a7a8857e97c937385eee3c5dad8821be6ce45d4e27e64eedb5",
            ["whisper-vulkan-x64.zip"] = "5cb0a2545a51bc2a48804164fbef4d7f1709c5de4764712c68d9940d1e9823ea",
            ["whisperx-standalone-windows-x64.7z"] = "ec1d0e9eff0c2abfbb7331ee321618823b247190323d38aa577f228262c9254d"
        };
        public static async Task DownloadFileAsync(string url, string destination, bool isGguf,
            CancellationToken cancel, IProgress<SpeechProgress> progress, bool allowNotFound = false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                using (var client = new HttpClient(new HttpClientHandler { SslProtocols = System.Security.Authentication.SslProtocols.Tls12 }) { Timeout = TimeSpan.FromMinutes(60) })
                using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
                {
                    if (allowNotFound && response.StatusCode == System.Net.HttpStatusCode.NotFound) return;
                    response.EnsureSuccessStatusCode();
                    var total = response.Content.Headers.ContentLength;
                    using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                    {
                        var buffer = new byte[81920];
                        var reportWatch = Stopwatch.StartNew();
                        long read = 0;
                        int length;
                        while ((length = await input.ReadAsync(buffer, 0, buffer.Length, cancel).ConfigureAwait(false)) > 0)
                        {
                            await output.WriteAsync(buffer, 0, length, cancel).ConfigureAwait(false);
                            read += length;
                            if (reportWatch.ElapsedMilliseconds >= 100 || total.HasValue && read == total.Value)
                            {
                                progress?.Report(new SpeechProgress { Message = Path.GetFileName(destination) + "  " + (read / 1048576) + " MB",
                                    Percent = total > 0 ? (int)(read * 100 / total.Value) : -1 });
                                reportWatch.Restart();
                            }
                        }
                        if (read == 0 || total.HasValue && read != total.Value) throw new InvalidDataException("Incomplete download: " + Path.GetFileName(destination));
                    }
                }
                if (isGguf)
                {
                    using (var file = File.OpenRead(temporary))
                    {
                        var magic = new byte[4];
                        if (file.Read(magic, 0, 4) != 4 || System.Text.Encoding.ASCII.GetString(magic) != "GGUF")
                            throw new InvalidDataException("Downloaded file is not a GGUF model.");
                    }
                }
                cancel.ThrowIfCancellationRequested();
                if (File.Exists(destination)) File.Replace(temporary, destination, null); else File.Move(temporary, destination);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public static string SafeArchivePath(string directory, string name)
        {
            if (Path.IsPathRooted(name) || name.Contains(":")) throw new InvalidDataException("Expected a relative archive entry.");
            var root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var path = Path.GetFullPath(Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar)));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Archive entry is outside its installation folder.");
            return path;
        }

        public static void Extract(string archive, string directory, CancellationToken cancel)
        {
            Directory.CreateDirectory(directory);
            if (archive.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) ||
                archive.EndsWith(".7z.001", StringComparison.OrdinalIgnoreCase))
            {
                using (var file = new ArchiveFile(archive))
                    file.Extract(entry =>
                    {
                        cancel.ThrowIfCancellationRequested();
                        var path = SafeArchivePath(directory, entry.FileName);
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        return path;
                    });
            }
            else
            {
                using (var file = ZipFile.OpenRead(archive))
                    foreach (var entry in file.Entries)
                    {
                        cancel.ThrowIfCancellationRequested();
                        var path = SafeArchivePath(directory, entry.FullName);
                        if (entry.FullName.EndsWith("/")) { Directory.CreateDirectory(path); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        entry.ExtractToFile(path, true);
                    }
            }
        }

        public static async Task EnsureRuntimeAsync(SpeechEngine engine, string variant, CancellationToken cancel, IProgress<SpeechProgress> progress)
        {
            if (File.Exists(ClassicSpeechCatalog.Executable(engine, variant))) return;
            var target = ClassicSpeechCatalog.EngineDirectory(engine, variant);
            var operation = Guid.NewGuid().ToString("N");
            var staging = target + "." + operation + ".staging";
            var url = ClassicSpeechCatalog.RuntimeUrl(engine, variant);
            var downloadFolder = Path.Combine(ClassicSpeechCatalog.Root, "Downloads", operation);
            var archive = Path.Combine(downloadFolder, Path.GetFileName(new Uri(url).AbsolutePath));
            try
            {
                await DownloadFileAsync(url, archive, false, cancel, progress).ConfigureAwait(false);
                VerifyRuntimeArchive(url, archive);
                progress?.Report(new SpeechProgress { Message = "Extracting " + engine.Name + "…" });
                await Task.Run(() => Extract(archive, staging, cancel), cancel).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if (!File.Exists(ClassicSpeechCatalog.Executable(engine, variant)) && Directory.Exists(target))
                {
                    foreach (var file in Directory.GetFiles(staging, "*", SearchOption.AllDirectories))
                    {
                        var destination = SafeArchivePath(target, file.Substring(staging.Length + 1));
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        File.Copy(file, destination, true);
                    }
                }
                else if (!Directory.Exists(target))
                {
                    try
                    {
                        Directory.Move(staging, target);
                    }
                    catch (IOException) when (File.Exists(ClassicSpeechCatalog.Executable(engine, variant)))
                    {
                        // Another Subtitle Edit process installed the same build first.
                    }
                }
                if (!File.Exists(ClassicSpeechCatalog.Executable(engine, variant))) throw new InvalidDataException("Downloaded engine executable was not found.");
            }
            finally
            {
                // These paths are generated under our private engine/download root.
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                if (File.Exists(archive)) File.Delete(archive);
                if (Directory.Exists(downloadFolder)) Directory.Delete(downloadFolder);
            }
        }

        public static void VerifyRuntimeArchive(string url, string archive)
        {
            if (!RuntimeHashes.TryGetValue(Path.GetFileName(new Uri(url).AbsolutePath), out var expected))
                throw new InvalidDataException("No checksum for the pinned engine archive.");
            using (var input = File.OpenRead(archive))
            using (var sha = SHA256.Create())
            {
                var actual = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                if (actual != expected) throw new InvalidDataException("Engine archive checksum mismatch.");
            }
        }

        public static async Task EnsureModelAsync(SpeechEngine engine, SpeechModel model, CancellationToken cancel, IProgress<SpeechProgress> progress)
        {
            if(engine.Family=="whisperx" && model.Name==ClassicLegacyAsr.AnimeName){await ClassicLegacyAsr.EnsureAnimeAsync(cancel,progress).ConfigureAwait(false);return;}
            if (engine.Family == "whisperx")
            {
                if (ClassicSpeechCatalog.InstalledWhisperXModel(model) != null) return;
                var folder = ClassicSpeechCatalog.WhisperXModelFolder(model);
                var source = "https://huggingface.co/" + ClassicSpeechCatalog.WhisperXRepository(model) + "/resolve/main/";
                // Weights are written last: cancellation cannot make an incomplete folder look installed.
                foreach (var name in ClassicSpeechModelStorage.WhisperXFiles)
                {
                    var destination = Path.Combine(folder, name);
                    var required = name == "model.bin" || name == "config.json";
                    if (!File.Exists(destination) || new FileInfo(destination).Length < (name == "model.bin" ? 10000001 : 1))
                        await DownloadFileAsync(source + name, destination, false, cancel, progress, !required).ConfigureAwait(false);
                }
                if (ClassicSpeechCatalog.InstalledWhisperXModel(model) == null) throw new InvalidDataException("WhisperX model download is incomplete.");
                return;
            }
            if (model.Assets != null && model.Assets.Length > 0)
            {
                foreach (var asset in model.Assets)
                {
                    var assetPath = Path.Combine(Path.GetDirectoryName(ClassicSpeechCatalog.ModelPath(engine, model)), asset.File);
                    await Nikse.SubtitleEdit.Logic.ClassicCast.ClassicVoiceAssets.EnsureFileAsync("https://huggingface.co/" + asset.Repository + "/resolve/main/" + asset.File, assetPath, asset.Bytes, asset.Hash, asset.File.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase), cancel, progress).ConfigureAwait(false);
                }
                return;
            }
            var path = ClassicSpeechCatalog.ModelPath(engine, model);
            if (File.Exists(path) && new FileInfo(path).Length > 1000000) return;
            if (model.Urls == null || model.Urls.Length == 0) throw new InvalidDataException("No model download URL.");
            await DownloadFileAsync(model.Urls[0], path, engine.Family != "cpp", cancel, progress).ConfigureAwait(false);
        }

        public static async Task EnsureWhisperXRussianAlignerAsync(CancellationToken cancel, IProgress<SpeechProgress> progress)
        {
            // Download the complete processor explicitly: the bundled HF client can
            // fail to resolve vocab.json and leave an unusable partial cache.
            const string source = "https://huggingface.co/jonatasgrosman/wav2vec2-large-xlsr-53-russian/resolve/2329100508896c6d9b157019803ab5601e6f3406/";
            foreach (var name in new[] { "config.json", "preprocessor_config.json", "special_tokens_map.json", "vocab.json", "pytorch_model.bin" })
            {
                var destination = Path.Combine(ClassicSpeechCatalog.WhisperXRussianAligner, name);
                if (!File.Exists(destination) || new FileInfo(destination).Length == 0)
                    await DownloadFileAsync(source + name, destination, false, cancel, progress).ConfigureAwait(false);
            }
        }
    }
}
