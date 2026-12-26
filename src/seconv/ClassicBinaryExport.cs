using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicImageExport;
using VobSubWriter = Nikse.SubtitleEdit.Logic.ClassicExport.VobSubWriter;

namespace Nikse.SubtitleEdit.ClassicConsole
{
    internal static class ClassicBinaryExport
    {
        public static void Export(Subtitle subtitle, ClassicImageOptions options, string input, string output,
            bool vobSub, bool overwrite, CancellationToken token)
        {
            options.Validate();
            if (subtitle.Paragraphs.Count == 0) throw new InvalidOperationException("No subtitles to export.");
            if (vobSub && (options.Width != 720 || (options.Height != 576 && options.Height != 480)))
                throw new ArgumentException("VobSub requires 720 x 576 (PAL) or 720 x 480 (NTSC).");
            if (vobSub && !Path.GetExtension(output).Equals(".sub", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("VobSub output requires a .sub filename.");

            var destinations = vobSub ? new[] { output, Path.ChangeExtension(output, ".idx") } : new[] { output };
            foreach (var path in destinations)
            {
                ClassicMediaJobs.CheckOutput(input, path);
                if (input.EndsWith(".sub", StringComparison.OrdinalIgnoreCase))
                    ClassicMediaJobs.CheckOutput(Path.ChangeExtension(input, ".idx"), path);
                if (Directory.Exists(path) || !overwrite && File.Exists(path)) throw new IOException("Output exists: " + path);
            }

            var folder = Path.GetDirectoryName(output);
            Directory.CreateDirectory(folder);
            var stage = Path.Combine(folder, ".seconv-" + Guid.NewGuid().ToString("N"));
            var files = destinations.Select(path => Path.Combine(stage, Path.GetFileName(path))).ToArray();
            var backups = destinations.Select((_, i) => Path.Combine(stage, i + ".previous")).ToArray();
            using var staging = new ClassicCliStaging(stage, files);
            Directory.CreateDirectory(stage);
            var committed = 0;
            var preserveBackups = false;
            try
            {
                using (var stream = vobSub ? null : new FileStream(files[0], FileMode.CreateNew, FileAccess.Write, FileShare.Delete))
                using (var sup = vobSub ? null : new ClassicSupCompositionWriter(stream, options.Width, options.Height, options.FrameRate, 0))
                using (var dvd = vobSub ? new VobSubWriter(files[0], options.Width, options.Height, options.Margin, options.Margin, 32,
                    Color.White, Color.Black, true, DvdSubtitleLanguage.GetLanguageOrNull(LanguageAutoDetect.AutoDetectGoogleLanguage(subtitle)) ??
                    new DvdSubtitleLanguage("  ", "Not specified", "Not specified"), allowSharedDelete: true) : null)
                {
                    foreach (var cue in subtitle.Paragraphs.OrderBy(p => p.StartTime.TotalMilliseconds).ThenBy(p => p.EndTime.TotalMilliseconds))
                    {
                        token.ThrowIfCancellationRequested();
                        if (cue.EndTime.TotalMilliseconds <= cue.StartTime.TotalMilliseconds)
                            throw new InvalidDataException("Invalid subtitle duration: " + cue.Number);
                        var image = ClassicImageJob.Render(subtitle, cue, options);
                        using (image.Bitmap)
                        {
                            var position = FullFrameImage.GetPosition(image, image.Bitmap.Width, image.Bitmap.Height);
                            if (dvd == null)
                            {
                                sup.Add((long)Math.Round(cue.StartTime.TotalMilliseconds), (long)Math.Round(cue.EndTime.TotalMilliseconds),
                                    image.Bitmap, position.X, position.Y, image.FontColor, cue.Forced);
                            }
                            else
                            {
                                using (var png = image.Bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                                using (var memory = new MemoryStream(png.ToArray()))
                                using (var bitmap = new Bitmap(memory))
                                    dvd.WriteParagraph(cue, bitmap, ContentAlignment.TopLeft, new Point(position.X, position.Y));
                            }
                        }
                    }

                    token.ThrowIfCancellationRequested();
                    sup?.Flush();
                    dvd?.WriteIdxFile();
                }

                if (files.Any(file => new FileInfo(file).Length == 0)) throw new IOException("No output was generated.");
                token.ThrowIfCancellationRequested();
                staging.BeginBinaryCommit();
                try
                {
                    for (; committed < files.Length; committed++)
                    {
                        if (overwrite && File.Exists(destinations[committed]))
                            File.Replace(files[committed], destinations[committed], backups[committed]);
                        else
                            File.Move(files[committed], destinations[committed]);
                    }
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    preserveBackups = true;
                    for (var i = committed - 1; i >= 0; i--)
                    {
                        if (File.Exists(backups[i])) File.Replace(backups[i], destinations[i], null);
                        else File.Delete(destinations[i]);
                    }
                    preserveBackups = false;
                    throw;
                }
            }
            finally
            {
                if (!preserveBackups && committed > 0) Directory.Delete(stage, true);
            }
        }
    }
}
