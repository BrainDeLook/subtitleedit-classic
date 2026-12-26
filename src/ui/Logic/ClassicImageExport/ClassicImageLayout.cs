using System;
using System.IO;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using SkiaSharp;

namespace Nikse.SubtitleEdit.Logic.ClassicImageExport
{
    // Additional layout options shared by the normal export window and Batch/legacy CLI.
    // Font, resolution, borders and existing Classic controls keep their original settings.
    public sealed class ClassicImageLayout
    {
        public bool IsRightToLeft { get; set; }
        public bool UseAssStyles { get; set; } = true;
        public bool OverrideAlignment { get; set; }
        public ExportAlignment Alignment { get; set; } = ExportAlignment.BottomCenter;
        public bool OverrideBox { get; set; }
        public ExportBoxType BoxType { get; set; }
        public string BoxColor { get; set; } = "#80000000";
        public int BoxPaddingLeft { get; set; }
        public int BoxPaddingRight { get; set; }
        public int BoxPaddingTop { get; set; }
        public int BoxPaddingBottom { get; set; }

        private static string FileName => Path.Combine(Configuration.DataDirectory, "ClassicImageLayout.json");

        public void Validate()
        {
            if (!Enum.IsDefined(typeof(ExportAlignment), Alignment) || !Enum.IsDefined(typeof(ExportBoxType), BoxType) ||
                BoxPaddingLeft < 0 || BoxPaddingRight < 0 || BoxPaddingTop < 0 || BoxPaddingBottom < 0 ||
                BoxPaddingLeft > 1000 || BoxPaddingRight > 1000 || BoxPaddingTop > 1000 || BoxPaddingBottom > 1000 ||
                !SKColor.TryParse(BoxColor, out _))
                throw new ArgumentException("Invalid image layout settings.");
        }

        public static ClassicImageLayout Load()
        {
            if (!File.Exists(FileName)) return new ClassicImageLayout();
            try
            {
                return FromJson(File.ReadAllText(FileName));
            }
            catch (IOException) { return new ClassicImageLayout(); }
            catch (JsonException) { return new ClassicImageLayout(); }
            catch (ArgumentException) { return new ClassicImageLayout(); }
        }

        public static ClassicImageLayout FromJson(string json)
        {
            var result = JsonConvert.DeserializeObject<ClassicImageLayout>(json) ?? new ClassicImageLayout();
            result.Validate();
            return result;
        }

        public void Save()
        {
            Validate();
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
