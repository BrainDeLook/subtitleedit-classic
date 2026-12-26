using System;
using System.Drawing;
using System.IO;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic
{
    public enum ClassicSubtitleEditBoxPosition
    {
        Below,
        Inline,
        Above,
    }

    public sealed class ClassicEditor55Settings
    {
        public bool ActorEditBox { get; set; }
        // Classic historically copied an empty line between cues.
        public bool CopyTextBlankLine { get; set; } = true;
        public bool ThemeForegroundIcons { get; set; }
        public ClassicSubtitleEditBoxPosition SubtitleEditBoxPosition { get; set; }
        public bool FocusTextOnSingleClick { get; set; }
        public bool CenterSelectedRow { get; set; }
        public int CenterSelectedRowPositionPercent { get; set; } = 50;
        public int TimelineBarColor { get; set; } = Color.FromArgb(50, 73, 91).ToArgb();
        public int TimelineFontSize { get; set; } = 10;
        public bool IgnoreGridFormattingFontSize { get; set; }
        public bool FlagAsterisk { get; set; }
        public bool WarnAboutEncodingLoss { get; set; } = true;
        private static int[] DefaultBookmarkColors => new[]
        {
            Color.Gold.ToArgb(), Color.LightGreen.ToArgb(), Color.LightCoral.ToArgb(),
            Color.FromArgb(208, 59, 59).ToArgb(), Color.FromArgb(212, 172, 13).ToArgb(), Color.FromArgb(142, 78, 198).ToArgb(),
        };
        public int[] BookmarkColors { get; set; } = DefaultBookmarkColors;
        public static string FileName => Path.Combine(Configuration.DataDirectory, "ClassicEditor55.json");
        public static string L(string ru, string en) => ClassicLocalization.Text(ru, en);

        public static ClassicEditor55Settings Load()
        {
            if (!File.Exists(FileName)) return new ClassicEditor55Settings();
            try
            {
                var settings = JsonConvert.DeserializeObject<ClassicEditor55Settings>(File.ReadAllText(FileName)) ?? new ClassicEditor55Settings();
                if (settings.BookmarkColors?.Length != Paragraph.BookmarkColorCount)
                {
                    var colors = DefaultBookmarkColors;
                    if (settings.BookmarkColors?.Length == 3)
                    {
                        Array.Copy(settings.BookmarkColors, colors, settings.BookmarkColors.Length);
                    }

                    settings.BookmarkColors = colors;
                }
                settings.TimelineFontSize = Math.Max(7, Math.Min(22, settings.TimelineFontSize));
                settings.CenterSelectedRowPositionPercent = Math.Max(0, Math.Min(100, settings.CenterSelectedRowPositionPercent));
                if (!Enum.IsDefined(typeof(ClassicSubtitleEditBoxPosition), settings.SubtitleEditBoxPosition))
                    settings.SubtitleEditBoxPosition = ClassicSubtitleEditBoxPosition.Below;
                return settings;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
                return new ClassicEditor55Settings();
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(Configuration.DataDirectory);
            var temporary = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonConvert.SerializeObject(this, Formatting.Indented));
                if (File.Exists(FileName)) File.Replace(temporary, FileName, null, true);
                else File.Move(temporary, FileName);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
