using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic
{
    public sealed class ClassicTimelineProject
    {
        public string Subtitle { get; set; }
        public string Video { get; set; }
        public bool EmptyWaveform { get; set; }
        public bool? AllowOriginalEdit { get; set; }
        public bool ShowAllOriginal { get; set; } = true;
    }

    public sealed class ClassicTimelineOptions
    {
        public bool ShowTracks { get; set; }
        public bool ShowQualityControl { get; set; }
        public bool ShowThumbnails { get; set; }
        public bool ShowTimeCodeMode { get; set; }
        public bool AlwaysShowVideoOffset { get; set; }
        public string EmptyPanelArtwork { get; set; }
        public bool AnimateEmptyVideoArtwork { get; set; } = true;
        public List<ClassicTimelineProject> Projects { get; set; } = new List<ClassicTimelineProject>();
        public ClassicTimelineProject ForProject(string subtitle, string video)
        {
            subtitle = subtitle ?? ""; video = video ?? "";
            var project = Projects.FirstOrDefault(p => string.Equals(p.Subtitle, subtitle, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(p.Video, video, StringComparison.OrdinalIgnoreCase));
            if (project != null) return project;
            project = new ClassicTimelineProject { Subtitle = subtitle, Video = video };
            Projects.Insert(0, project);
            if (Projects.Count > 100) Projects.RemoveRange(100, Projects.Count - 100);
            return project;
        }
        public static ClassicTimelineOptions Load(string path)
        {
            if (!File.Exists(path)) return new ClassicTimelineOptions();
            try
            {
                var result = JsonConvert.DeserializeObject<ClassicTimelineOptions>(File.ReadAllText(path)) ?? new ClassicTimelineOptions();
                result.Projects = (result.Projects ?? new List<ClassicTimelineProject>()).Where(p => p != null && p.Subtitle != null && p.Video != null).Take(100).ToList();
                return result;
            }
            catch (JsonException) { return new ClassicTimelineOptions(); }
            catch (IOException) { return new ClassicTimelineOptions(); }
        }
        public void Save(string path)
        {
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                File.WriteAllText(temp, JsonConvert.SerializeObject(this, Formatting.Indented));
                if (File.Exists(path)) File.Replace(temp, path, null, true);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
