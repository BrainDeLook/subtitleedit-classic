using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Common
{
    public sealed class BatchOutputNames
    {
        private readonly HashSet<string> _reserved;

        public BatchOutputNames(IEnumerable<string> inputs)
        {
            _reserved = new HashSet<string>(inputs.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
        }

        public string Reserve(string proposedFileName, bool overwrite, string languageSuffix = null)
        {
            var fullPath = Path.GetFullPath(proposedFileName);
            var extension = Path.GetExtension(fullPath);
            var hasIndex = extension.Equals(".sub", StringComparison.OrdinalIgnoreCase);
            var stem = Path.ChangeExtension(fullPath, null);
            var completeSuffix = extension;
            if (!string.IsNullOrEmpty(languageSuffix))
            {
                var suffixStart = stem.LastIndexOf(languageSuffix, StringComparison.OrdinalIgnoreCase);
                if (suffixStart >= stem.LastIndexOf(Path.DirectorySeparatorChar) + 1 &&
                    (suffixStart + languageSuffix.Length == stem.Length || stem[suffixStart + languageSuffix.Length] == '.'))
                {
                    completeSuffix = stem.Substring(suffixStart) + extension;
                    stem = stem.Substring(0, suffixStart);
                }
            }

            var candidate = fullPath;
            for (var number = 2; ; number++)
            {
                var index = hasIndex ? Path.ChangeExtension(candidate, ".idx") : null;
                if (Available(candidate, overwrite) && (index == null || Available(index, overwrite)))
                {
                    _reserved.Add(candidate);
                    if (index != null) _reserved.Add(index);
                    return candidate;
                }

                candidate = stem + (string.IsNullOrEmpty(languageSuffix) ? "." : "_") +
                    number.ToString(System.Globalization.CultureInfo.InvariantCulture) + completeSuffix;
            }
        }

        private bool Available(string path, bool overwrite) =>
            !_reserved.Contains(path) && !Directory.Exists(path) && (overwrite || !File.Exists(path));
    }
}
