using Nikse.SubtitleEdit.Core.AudioToText;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nikse.SubtitleEdit.Logic.SpeechToText
{
    internal static class ClassicSpeechModelStorage
    {
        internal static readonly string[] WhisperXFiles =
        {
            "config.json", "tokenizer.json", "vocabulary.json", "vocabulary.txt", "preprocessor_config.json", "model.bin",
        };

        internal static IReadOnlyList<string> DownloadedFiles(SpeechEngine engine, SpeechModel model)
        {
            if (engine.Family == "whisperx")
            {
                var root = new WhisperPurfviewFasterWhisperModel().ModelFolder;
                var folder = ClassicSpeechCatalog.WhisperXModelFolder(model);
                return ExistingFiles(root, WhisperXFiles.Concat(new[] { "config.json.classic-original" })
                    .Select(name => Path.Combine(folder, name)), Enumerable.Empty<string>());
            }

            IEnumerable<string> ModelFiles(SpeechModel entry)
            {
                var path = ClassicSpeechCatalog.ModelPath(engine, entry);
                return entry.Assets?.Length > 0
                    ? entry.Assets.Select(asset => Path.Combine(Path.GetDirectoryName(path), asset.File))
                    : new[] { path };
            }

            var available = engine.Family == "crisp"
                ? ClassicSpeechCatalog.Engines.Where(item => item.Family == "crisp").SelectMany(item => item.Models)
                : engine.Models;
            var shared = available.Where(item => !item.Name.Equals(model.Name, StringComparison.OrdinalIgnoreCase)).SelectMany(ModelFiles);
            return ExistingFiles(Path.GetDirectoryName(ClassicSpeechCatalog.ModelPath(engine, model)), ModelFiles(model), shared);
        }

        internal static IReadOnlyList<string> ExistingFiles(string root, IEnumerable<string> candidates, IEnumerable<string> shared)
        {
            root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var prefix = root + Path.DirectorySeparatorChar;
            var protectedPaths = new HashSet<string>(shared.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            foreach (var path in candidates.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || protectedPaths.Contains(path) || !File.Exists(path))
                {
                    continue;
                }

                // A linked cache can point outside the model folder. Never delete through it.
                var cursor = path;
                while (cursor != null && (File.GetAttributes(cursor) & FileAttributes.ReparsePoint) == 0)
                {
                    cursor = Path.GetDirectoryName(cursor);
                }

                if (cursor == null)
                {
                    result.Add(path);
                }
            }

            return result;
        }
    }
}
