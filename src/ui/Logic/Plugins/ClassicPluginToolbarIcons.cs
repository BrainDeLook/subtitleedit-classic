using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Xml;
using Nikse.SubtitleEdit.Logic.ClassicDraw;
using SkiaSharp;

namespace Nikse.SubtitleEdit.Logic.Plugins
{
    internal static class ClassicPluginToolbarIcons
    {
        public const string Custom = "Custom";
        public const string Default = "PluginPuzzle";

        // Subtitle Edit's toolbar icon geometry, rendered in the same colors as the Classic toolbar.
        private static readonly (string Key, string Russian, string English, string Path)[] BuiltIn =
        {
            (Default, "Пазл", "Puzzle", "M5 10H11.5A3 3 0 1 1 16.5 10H23V16.5A3 3 0 1 1 23 21.5V28H5Z"),
            ("PluginBolt", "Молния", "Bolt", "M18 3L7 18H15L13 29L25 13H17Z"),
            ("PluginWand", "Палочка", "Wand", "M5 27L22 10M25 3V9M22 6H28M12 5V9M10 7H14M26 16V20M24 18H28"),
            ("PluginCube", "Куб", "Cube", "M16 3L28 9.5V22.5L16 29L4 22.5V9.5ZM4 9.5L16 16L28 9.5M16 16V29"),
            ("PluginFlask", "Колба", "Flask", "M13.5 4V12L6 25.5A2 2 0 0 0 7.8 28.5H24.2A2 2 0 0 0 26 25.5L18.5 12V4ZM11.5 4H20.5M9.5 20H22.5M17 24.5A1 1 0 1 1 17 24.4"),
            ("PluginMusic", "Музыка", "Music", "M12 24V7L26 4V21M12 11L26 8M6 24A3 3 0 1 1 12 24A3 3 0 1 1 6 24ZM20 21A3 3 0 1 1 26 21A3 3 0 1 1 20 21Z"),
            ("PluginImport", "Импорт", "Import", "M5 19V27H27V19M16 4V19M10 13L16 19L22 13"),
            ("PluginExport", "Экспорт", "Export", "M5 19V27H27V19M16 19V4M10 10L16 4L22 10"),
            ("PluginText", "Текст", "Text", "M6 5H26A2 2 0 0 1 28 7V20A2 2 0 0 1 26 22H14L8 28V22H6A2 2 0 0 1 4 20V7A2 2 0 0 1 6 5ZM9 11H23M9 16H19"),
            ("PluginGlobe", "Глобус", "Globe", "M4 16A12 12 0 1 1 28 16A12 12 0 1 1 4 16ZM16 4C10.5 8 10.5 24 16 28C21.5 24 21.5 8 16 4M4 16H28M5.6 10H26.4M5.6 22H26.4"),
            ("PluginScissors", "Ножницы", "Scissors", "M11.5 21.5L24 4M20.5 21.5L8 4M5.5 24A3.5 3.5 0 1 1 12.5 24A3.5 3.5 0 1 1 5.5 24ZM19.5 24A3.5 3.5 0 1 1 26.5 24A3.5 3.5 0 1 1 19.5 24Z"),
            ("PluginClock", "Часы", "Clock", "M4 16A12 12 0 1 1 28 16A12 12 0 1 1 4 16ZM16 9V16L21 19"),
        };

        public static IEnumerable<(string Key, string Label)> GetChoices(ClassicBatchPlugin plugin)
        {
            if (GetCustomIconPath(plugin) != null)
            {
                yield return (Custom, ClassicLocalization.Text("Значок плагина", "Plugin icon"));
            }

            foreach (var item in BuiltIn)
            {
                yield return (item.Key, ClassicLocalization.Text(item.Russian, item.English));
            }
        }

        public static string GetDefault(ClassicBatchPlugin plugin) => GetCustomIconPath(plugin) != null ? Custom : Default;

        public static Bitmap Draw(ClassicBatchPlugin plugin, string key, int size, Color foreground)
        {
            if (key == Custom && GetCustomIconPath(plugin) is string custom)
            {
                try
                {
                    if (custom.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                    {
                        using var bitmap = SvgImporter.RenderIcon(File.ReadAllText(custom), size);
                        if (bitmap != null) return ToBitmap(bitmap);
                    }
                    else
                    {
                        using var image = Image.FromFile(custom);
                        var result = new Bitmap(size, size);
                        using var graphics = Graphics.FromImage(result);
                        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        var scale = Math.Min(size / (double)image.Width, size / (double)image.Height);
                        var width = (float)(image.Width * scale);
                        var height = (float)(image.Height * scale);
                        graphics.DrawImage(image, (size - width) / 2, (size - height) / 2, width, height);
                        return result;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is XmlException || ex is OutOfMemoryException || ex is UnauthorizedAccessException)
                {
                    Nikse.SubtitleEdit.Core.Common.SeLogger.Error(ex, "Read external plugin icon");
                }
            }

            var geometry = BuiltIn.FirstOrDefault(item => item.Key == key).Path ?? BuiltIn[0].Path;
            using var bitmapIcon = new SKBitmap(size, size);
            using var canvas = new SKCanvas(bitmapIcon);
            using var path = SKPath.ParseSvgPathData(geometry);
            using var paint = new SKPaint
            {
                Color = new SKColor(foreground.R, foreground.G, foreground.B),
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2,
                StrokeCap = SKStrokeCap.Round,
                StrokeJoin = SKStrokeJoin.Round,
            };
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(size / 32f);
            canvas.DrawPath(path, paint);
            return ToBitmap(bitmapIcon);
        }

        private static Bitmap ToBitmap(SKBitmap source)
        {
            using var encoded = source.Encode(SKEncodedImageFormat.Png, 100);
            using var stream = encoded.AsStream();
            using var decoded = Image.FromStream(stream);
            return new Bitmap(decoded);
        }

        private static string GetCustomIconPath(ClassicBatchPlugin plugin)
        {
            if (string.IsNullOrWhiteSpace(plugin.Manifest.Icon)) return null;
            try
            {
                var path = ClassicPluginPaths.ResolveInside(plugin.Folder, plugin.Manifest.Icon);
                if (path == null) return null;
                var extension = Path.GetExtension(path);
                if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".svg", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                var info = new FileInfo(path);
                return info.Exists && info.Length <= 4 * 1024 * 1024 ? path : null;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is NotSupportedException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
