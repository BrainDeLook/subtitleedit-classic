using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Nikse.SubtitleEdit.Logic
{
    public sealed class ClassicBatchBilingualOptions
    {
        public bool Enabled { get; set; }
        public SsaStyle Original { get; set; } = new SsaStyle { Name = "Original", Alignment = "8" };
        public SsaStyle Translation { get; set; } = new SsaStyle { Name = "Translation", Alignment = "2" };
        private static string FileName => Path.Combine(Configuration.DataDirectory, "ClassicAI", "batch-bilingual.json");
        public ClassicBatchBilingualOptions Copy() => new ClassicBatchBilingualOptions { Enabled = Enabled, Original = new SsaStyle(Original), Translation = new SsaStyle(Translation) };
        public void Validate()
        {
            if (Original == null || Translation == null) throw new ArgumentException("Both bilingual styles are required.");
            foreach (var style in new[] { Original, Translation })
                if (string.IsNullOrWhiteSpace(style.FontName) || style.FontSize < 6 || style.FontSize > 300 || style.OutlineWidth < 0 || style.OutlineWidth > 20 || style.ShadowWidth < 0 || style.ShadowWidth > 20 || style.Alignment != "2" && style.Alignment != "8")
                    throw new ArgumentException("Invalid bilingual font, outline, shadow or alignment.");
        }
        public static ClassicBatchBilingualOptions Load()
        {
            try
            {
                var value = JsonConvert.DeserializeObject<ClassicBatchBilingualOptions>(File.ReadAllText(FileName));
                if (value == null) return new ClassicBatchBilingualOptions();
                value.Validate(); return value;
            }
            catch (IOException) { return new ClassicBatchBilingualOptions(); }
            catch (JsonException) { return new ClassicBatchBilingualOptions(); }
            catch (ArgumentException) { return new ClassicBatchBilingualOptions(); }
        }
        public void Save()
        {
            Validate(); Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            var part = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllText(part, JsonConvert.SerializeObject(this, Formatting.Indented)); if (File.Exists(FileName)) File.Replace(part, FileName, null, true); else File.Move(part, FileName); }
            finally { if (File.Exists(part)) File.Delete(part); }
        }
    }

    /// <summary>Final batch step: two independent ASS streams, or source above translation in a text cue.</summary>
    public static class ClassicBatchBilingual
    {
        public static Subtitle Merge(Subtitle original, Subtitle translation, SubtitleFormat target, ClassicBatchBilingualOptions options)
        {
            if (target is AdvancedSubStationAlpha)
            {
                var source = new Subtitle(original, false); var translated = new Subtitle(translation, false);
                foreach (var part in new[] { source, translated })
                    if (part.OriginalFormat != null && !(part.OriginalFormat is AdvancedSubStationAlpha)) part.OriginalFormat.RemoveNativeFormatting(part, target);
                // Retain script metadata, source styles and attachments; the bilingual styles get unique names.
                var header = source.OriginalFormat is AdvancedSubStationAlpha && !string.IsNullOrWhiteSpace(source.Header) ? source.Header : AdvancedSubStationAlpha.DefaultHeader;
                var names = new HashSet<string>(AdvancedSubStationAlpha.GetSsaStylesFromHeader(header).Select(style => style.Name), StringComparer.OrdinalIgnoreCase);
                var styles = new[] { new SsaStyle(options.Original), new SsaStyle(options.Translation) };
                for (var i = 0; i < styles.Length; i++)
                {
                    var prefix = i == 0 ? "Original" : "Translation"; var name = prefix; var suffix = 2;
                    while (!names.Add(name)) name = prefix + "_" + suffix++;
                    styles[i].Name = name; header = AdvancedSubStationAlpha.UpdateOrAddStyle(header, styles[i]);
                }
                var result = new Subtitle(original, false) { Header = header, OriginalFormat = target };
                result.Paragraphs.Clear();
                for (var i = 0; i < 2; i++)
                    foreach (var cue in (i == 0 ? source : translated).Paragraphs)
                        result.Paragraphs.Add(new Paragraph(cue) { Extra = styles[i].Name, Layer = i });
                var sorted = result.Paragraphs.OrderBy(cue => cue.StartTime.TotalMilliseconds).ThenBy(cue => cue.Layer).ToList(); result.Paragraphs.Clear(); result.Paragraphs.AddRange(sorted);
                result.Renumber(); return result;
            }
            var combined = new Subtitle(original, false); combined.Paragraphs.Clear();
            var used = new bool[translation.Paragraphs.Count]; var firstUnused = 0;
            foreach (var source in original.Paragraphs)
            {
                while (firstUnused < used.Length && used[firstUnused]) firstUnused++;
                var cue = new Paragraph(source);
                for (var i = firstUnused; i < translation.Paragraphs.Count; i++)
                {
                    var candidate = translation.Paragraphs[i];
                    if (!used[i] && source.StartTime.TotalMilliseconds < candidate.EndTime.TotalMilliseconds && candidate.StartTime.TotalMilliseconds < source.EndTime.TotalMilliseconds)
                    { cue.Text += Environment.NewLine + candidate.Text; used[i] = true; break; }
                }
                combined.Paragraphs.Add(cue);
            }
            for (var i = 0; i < used.Length; i++) if (!used[i]) combined.Paragraphs.Add(new Paragraph(translation.Paragraphs[i]));
            var ordered = combined.Paragraphs.OrderBy(cue => cue.StartTime.TotalMilliseconds).ToList(); combined.Paragraphs.Clear(); combined.Paragraphs.AddRange(ordered); combined.Renumber(); return combined;
        }
    }
}
