using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class BatchConvert
    {
        private IEnumerable<(string FileName, Subtitle Subtitle)> PrefetchBatchSubtitles(IEnumerable<string> files, bool scanOnly = false)
        {
            var filenameFilter = comboBoxFilter.SelectedIndex == 4 ? textBoxFilter.Text : string.Empty;
            using (var enumerator = files.GetEnumerator())
            {
                var names = new List<string>(16);
                while (true)
                {
                    names.Clear();
                    while (names.Count < names.Capacity && enumerator.MoveNext())
                    {
                        names.Add(enumerator.Current);
                    }

                    if (names.Count == 0)
                    {
                        yield break;
                    }

                    var subtitles = new Subtitle[names.Count];
                    if (names.Count > 1)
                    {
                        Parallel.For(0, names.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 4) }, index =>
                        {
                            var fileName = names[index];
                            if (filenameFilter.Length == 0 || fileName.IndexOf(filenameFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                subtitles[index] = ReadCommonBatchSubtitle(fileName, scanOnly);
                            }
                        });
                    }

                    for (var i = 0; i < names.Count; i++)
                    {
                        yield return (names[i], subtitles[i]);
                    }
                }
            }
        }

        private static Subtitle ReadCommonBatchSubtitle(string fileName, bool scanOnly)
        {
            // These readers use neither the shared format instances nor the global frame-rate setting.
            // Leave ambiguous extensions and other formats to the existing detection path.
            SubtitleFormat format;
            switch (Path.GetExtension(fileName).ToLowerInvariant())
            {
                case ".srt": format = new SubRip(); break;
                case ".ass": format = new AdvancedSubStationAlpha(); break;
                case ".ssa": format = new SubStationAlpha(); break;
                default: return null;
            }

            try
            {
                var file = new FileInfo(fileName);
                if (!file.Exists || file.Length >= ConvertMaxFileSize)
                {
                    return null;
                }

                var encoding = LanguageAutoDetect.GetEncodingFromFile(fileName, scanOnly);
                List<string> lines;
                using (var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true))
                {
                    lines = reader.ReadToEnd().SplitToLines();
                }
                if (!format.IsMine(lines, fileName))
                {
                    return null;
                }

                var subtitle = new Subtitle { FileName = fileName, Header = null, OriginalFormat = format };
                if (!scanOnly)
                {
                    format.LoadSubtitle(subtitle, lines, fileName);
                }

                return subtitle;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
