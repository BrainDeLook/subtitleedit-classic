using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Http;

namespace Nikse.SubtitleEdit.Logic.Plugins
{
    internal static class ClassicPluginCatalog
    {
        internal const string TemporaryFolderPrefix = ".classic-plugin-";
        private const string CacheName = "se5-plugins.json";
        private static readonly SemaphoreSlim InstallGate = new SemaphoreSlim(1);

        private sealed class Index
        {
            public List<ClassicPluginCatalogEntry> Plugins { get; set; }
        }

        private static Dictionary<string, ClassicPluginCatalogEntry> Read(string json) =>
            (JsonConvert.DeserializeObject<Index>(json)?.Plugins ?? new List<ClassicPluginCatalogEntry>())
                .Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.Name))
                .GroupBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        public static Dictionary<string, ClassicPluginCatalogEntry> Load(string root)
        {
            var path = Path.Combine(root, CacheName);
            if (File.Exists(path))
            {
                try
                {
                    return Read(File.ReadAllText(path));
                }
                catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException)
                {
                    SeLogger.Error(ex, "Read external plugin catalog");
                }
            }

            return new Dictionary<string, ClassicPluginCatalogEntry>(StringComparer.OrdinalIgnoreCase);
        }

        public static async Task<Dictionary<string, ClassicPluginCatalogEntry>> Refresh(string root, CancellationToken token)
        {
            using var downloader = DownloaderFactory.MakeHttpClient();
            using var stream = new MemoryStream();
            await downloader.DownloadAsync(PluginConstants.OnlineIndexUrl, stream, cancellationToken: token).ConfigureAwait(false);
            var json = Encoding.UTF8.GetString(stream.ToArray()).TrimStart('\uFEFF');
            var catalog = Read(json);
            if (catalog.Count == 0)
            {
                return Load(root);
            }

            var path = Path.Combine(root, CacheName);
            var staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(root);
                File.WriteAllText(staged, json, new UTF8Encoding(false));
                token.ThrowIfCancellationRequested();
                if (File.Exists(path)) File.Replace(staged, path, null);
                else File.Move(staged, path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                SeLogger.Error(ex, "Cache external plugin catalog");
            }
            finally
            {
                if (File.Exists(staged)) File.Delete(staged);
            }

            return catalog;
        }

        public static void Install(string root, Stream zip, ClassicPluginCatalogEntry entry, CancellationToken token)
        {
            InstallGate.Wait(token);
            try
            {
                InstallArchive(root, zip, entry, token);
            }
            finally
            {
                InstallGate.Release();
            }
        }

        private static void InstallArchive(string root, Stream zip, ClassicPluginCatalogEntry entry, CancellationToken token)
        {
            root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            var staging = Path.Combine(root, TemporaryFolderPrefix + Guid.NewGuid().ToString("N"));
            var unpacked = Path.Combine(staging, "package");
            var backup = Path.Combine(staging, "previous");
            Directory.CreateDirectory(unpacked);
            var completed = false;
            try
            {
                using (var archive = new ZipArchive(zip, ZipArchiveMode.Read, true))
                {
                    foreach (var file in archive.Entries)
                    {
                        token.ThrowIfCancellationRequested();
                        var destination = ClassicPluginPaths.ResolveInside(unpacked, file.FullName);
                        if (destination == null)
                        {
                            throw new InvalidDataException("A plugin archive entry is outside the plugin folder.");
                        }

                        if (string.IsNullOrEmpty(file.Name))
                        {
                            Directory.CreateDirectory(destination);
                        }
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(destination));
                            file.ExtractToFile(destination);
                        }
                    }
                }

                var manifests = ClassicPluginPaths.EnumerateManifests(unpacked).ToArray();
                if (manifests.Length != 1)
                {
                    throw new InvalidDataException("The plugin archive must contain one plugin manifest.");
                }

                var plugin = ClassicBatchPlugin.Load(manifests[0], requireBatch: false);
                if (!plugin.Manifest.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("The plugin archive does not match the catalog entry.");
                }

                var existing = ClassicBatchPlugin.FindInstalled(false, root)
                    .FirstOrDefault(installed => installed.Manifest.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase));
                var name = "se5-" + ClassicPluginPaths.SafeFolderName(entry.Name, "Plugin");
                var target = existing?.Folder ?? Path.Combine(root, name);
                for (var suffix = 2; existing == null && (File.Exists(target) || Directory.Exists(target)); suffix++)
                {
                    target = Path.Combine(root, name + " (" + suffix + ")");
                }
                VerifyPluginFolder(root, target);
                token.ThrowIfCancellationRequested();
                if (existing != null)
                {
                    Directory.Move(target, backup);
                }

                try
                {
                    Directory.Move(plugin.Folder, target);
                    completed = true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (Directory.Exists(backup)) Directory.Move(backup, target);
                    throw;
                }
            }
            finally
            {
                if (completed || !Directory.Exists(backup)) Directory.Delete(staging, true);
            }
        }

        public static void Remove(string root, string manifest)
        {
            InstallGate.Wait();
            try
            {
                var folder = Path.GetDirectoryName(Path.GetFullPath(manifest));
                VerifyPluginFolder(root, folder);
                Directory.Delete(folder, true);
            }
            finally
            {
                InstallGate.Release();
            }
        }

        private static void VerifyPluginFolder(string root, string folder)
        {
            if (!ClassicPluginPaths.IsInside(root, folder))
            {
                throw new InvalidDataException("The plugin is outside the plugin directory.");
            }
        }
    }

    internal sealed class ClassicPluginCatalogEntry
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string Version { get; set; }
        public string Date { get; set; }
        public Dictionary<string, string> Downloads { get; set; }
        public Dictionary<string, PluginTranslation> Translations { get; set; }

        public string WindowsDownload => Downloads?.FirstOrDefault(item =>
            item.Key.Equals("win-" + RuntimeInformation.OSArchitecture, StringComparison.OrdinalIgnoreCase)).Value;

        public string DisplayName(string fallback) => Localize(FindTranslation()?.Name, fallback);
        public string DisplayDescription(string fallback) => Localize(FindTranslation()?.Description, fallback);

        private static string Localize(string translated, string fallback) =>
            string.IsNullOrWhiteSpace(translated) ? fallback ?? string.Empty : translated;

        private PluginTranslation FindTranslation()
        {
            if (Translations == null) return null;
            var code = Configuration.Settings.General.Language;
            var culture = CultureInfo.GetCultureInfo(code);
            var language = code switch
            {
                "zh-Hans" => "ChineseSimplified",
                "zh-TW" => "ChineseTraditional",
                "pt-BR" => "PortugueseBrazil",
                _ => culture.IsNeutralCulture ? culture.EnglishName : culture.Parent.EnglishName,
            };
            foreach (var key in new[] { code, language.Replace(" ", string.Empty), language, culture.TwoLetterISOLanguageName })
            {
                var match = Translations.FirstOrDefault(item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
                if (match.Key != null) return match.Value;
            }

            return null;
        }

        internal sealed class PluginTranslation
        {
            public string Name { get; set; }
            public string Description { get; set; }
        }
    }
}
