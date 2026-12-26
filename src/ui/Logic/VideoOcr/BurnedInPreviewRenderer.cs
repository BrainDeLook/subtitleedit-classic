// Adapted from Subtitle Edit v5.5.0-beta8 (GPL-3.0); GDI preview.
using Nikse.SubtitleEdit.Core.Common;




using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Logic.VideoOcr;

/// <summary>
/// Frame decoding, single-frame inpainting and the preview bitmap for the review step. Frames
/// are decoded with the same RGB conversion as the removal run, so the preview shows exactly
/// what the run will see.
/// </summary>
public static class BurnedInPreviewRenderer
{
    public static byte[] DecodeFrame(BurnedInRemovalOptions o, double seconds, CancellationToken cancellationToken)
    {
        var matrix = BurnedInSubtitleRemover.ColorMatrix(o.VideoHeight);
        var args = $"-nostdin -v error -ss {o.Timeline.ToFfmpeg(seconds).ToString("0.###", CultureInfo.InvariantCulture)} -i \"{o.VideoFileName}\" -map 0:v:0 -frames:v 1 " +
                   $"-vf \"scale=in_color_matrix={matrix}:in_range=tv,format=rgb24\" -f rawvideo -pix_fmt rgb24 -";
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        process.Start();
        using var registration = cancellationToken.Register(() => { if (!process.HasExited) process.Kill(); });
        var errors = process.StandardError.ReadToEndAsync();
        using var memory = new MemoryStream();
        process.StandardOutput.BaseStream.CopyTo(memory);
        process.WaitForExit();
        cancellationToken.ThrowIfCancellationRequested();
        if (process.ExitCode != 0) throw new InvalidDataException("FFmpeg preview failed: " + errors.GetAwaiter().GetResult());
        var bytes = memory.ToArray();
        return bytes.Length >= o.VideoWidth * o.VideoHeight * 3 ? bytes : null;
    }

    /// <summary>
    /// Inpaints one frame by streaming it through crispembed --inpaint-stream (the same engine
    /// path as the full run, no temp files); returns the RGB result or null.
    /// </summary>
    public static async Task<byte[]> InpaintAsync(BurnedInRemovalOptions o, byte[] rgb, byte[] mask, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(o.CrispEmbedExecutable,
            BurnedInRuntime.GetInpaintArguments(o.ModelFileName) + $" --inpaint-stream {o.VideoWidth}x{o.VideoHeight}")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(o.CrispEmbedExecutable) ?? string.Empty,
        };
        BurnedInRuntime.SetInpaintEnvironment(startInfo);
        using var process = Process.Start(startInfo);
        if (process == null)
        {
            return null;
        }

        using var registration = cancellationToken.Register(() =>
        {
            try
            {
                process.Kill();
            }
            catch
            {
                // ignore
            }
        });
        var stderr = process.StandardError.ReadToEndAsync();
        var result = new byte[rgb.Length];
        try
        {
            await process.StandardInput.BaseStream.WriteAsync(rgb, 0, rgb.Length, cancellationToken);
            await process.StandardInput.BaseStream.WriteAsync(mask, 0, mask.Length, cancellationToken);
            process.StandardInput.Close();
            var received = 0;
            while (received < result.Length)
            {
                var n = await process.StandardOutput.BaseStream.ReadAsync(result, received, result.Length - received, cancellationToken);
                if (n == 0) throw new EndOfStreamException("MI-GAN returned an incomplete frame.");
                received += n;
            }
        }
        catch (Exception exception) when (exception is IOException or EndOfStreamException)
        {
            result = null;
        }

        await Task.Run(() => process.WaitForExit());
        if (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        if (result == null || process.ExitCode != 0)
        {
            throw new InvalidDataException("MI-GAN preview failed: " + await stderr);
        }

        return result;
    }

    /// <summary>Paints a black rectangle into an RGB24 frame (the black-box method's result).</summary>
    public static void FillBlack(byte[] rgb, int width, int x, int y, int w, int h)
    {
        var height = rgb.Length / 3 / width;
        for (var yy = Math.Max(0, y); yy < Math.Min(height, y + h); yy++)
        {
            var from = (yy * width + Math.Max(0, x)) * 3;
            var to = (yy * width + Math.Min(width, x + w)) * 3;
            if (to > from)
            {
                Array.Clear(rgb, from, to - from);
            }
        }
    }

    /// <summary>Box blurs a rectangle of an RGB24 frame (two passes, like ffmpeg's boxblur=r:2).</summary>
    public static void BlurRect(byte[] rgb, int width, int x, int y, int w, int h, int radius)
    {
        var height = rgb.Length / 3 / width;
        var x0 = Math.Max(0, x);
        var y0 = Math.Max(0, y);
        var x1 = Math.Min(width, x + w);
        var y1 = Math.Min(height, y + h);
        if (x1 <= x0 || y1 <= y0 || radius < 1)
        {
            return;
        }

        var rw = x1 - x0;
        var rh = y1 - y0;
        var line = new int[Math.Max(rw, rh) * 3];
        for (var pass = 0; pass < 2; pass++)
        {
            for (var yy = y0; yy < y1; yy++)
            {
                BoxLine(rgb, (yy * width + x0) * 3, 3, rw, radius, line);
            }

            for (var xx = x0; xx < x1; xx++)
            {
                BoxLine(rgb, (y0 * width + xx) * 3, width * 3, rh, radius, line);
            }
        }
    }

    // One clamped running-mean pass over n pixels starting at offset, step bytes apart.
    private static void BoxLine(byte[] rgb, int offset, int step, int n, int radius, int[] line)
    {
        for (var i = 0; i < n; i++)
        {
            for (var c = 0; c < 3; c++)
            {
                line[i * 3 + c] = rgb[offset + i * step + c];
            }
        }

        for (var c = 0; c < 3; c++)
        {
            var sum = 0;
            for (var i = -radius; i <= radius; i++)
            {
                sum += line[BurnedInRuntime.Clamp(i, 0, n - 1) * 3 + c];
            }

            for (var i = 0; i < n; i++)
            {
                rgb[offset + i * step + c] = (byte)(sum / (2 * radius + 1));
                sum += line[Math.Min(n - 1, i + radius + 1) * 3 + c] - line[Math.Max(0, i - radius) * 3 + c];
            }
        }
    }

    /// <summary>
    /// Fills a rectangle of an RGB24 frame from the pixels around it, like ffmpeg's delogo: a
    /// blend of the horizontal and vertical interpolations between the edges, the shorter
    /// (more reliable) span weighted higher.
    /// </summary>
    public static void DelogoRect(byte[] rgb, int width, int x, int y, int w, int h)
    {
        var height = rgb.Length / 3 / width;
        var x0 = BurnedInRuntime.Clamp(x, 1, width - 2);
        var y0 = BurnedInRuntime.Clamp(y, 1, height - 2);
        var x1 = BurnedInRuntime.Clamp(x + w, x0 + 1, width - 1);
        var y1 = BurnedInRuntime.Clamp(y + h, y0 + 1, height - 1);
        var rw = x1 - x0 + 1;
        var rh = y1 - y0 + 1;
        var source = (byte[])rgb.Clone();
        for (var yy = y0; yy < y1; yy++)
        {
            var fy = (double)(yy - y0 + 1) / rh;
            for (var xx = x0; xx < x1; xx++)
            {
                var fx = (double)(xx - x0 + 1) / rw;
                for (var c = 0; c < 3; c++)
                {
                    var left = source[(yy * width + x0 - 1) * 3 + c];
                    var right = source[(yy * width + x1) * 3 + c];
                    var top = source[((y0 - 1) * width + xx) * 3 + c];
                    var bottom = source[(y1 * width + xx) * 3 + c];
                    var horizontal = left * (1 - fx) + right * fx;
                    var vertical = top * (1 - fy) + bottom * fy;
                    rgb[(yy * width + xx) * 3 + c] = (byte)Math.Round((horizontal * rh + vertical * rw) / (rw + rh));
                }
            }
        }
    }

    public static System.Drawing.Bitmap Compose(byte[] rgb, byte[] mask, BurnedInRemovalOptions o, bool drawScanArea)
    {
        var bitmap = new System.Drawing.Bitmap(o.VideoWidth, o.VideoHeight, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try
        {
            var row = new byte[data.Stride];
            for (var y = 0; y < o.VideoHeight; y++)
            {
                for (var x = 0; x < o.VideoWidth; x++)
                {
                    var i = y * o.VideoWidth + x;
                    var red = rgb[i * 3]; var green = rgb[i * 3 + 1]; var blue = rgb[i * 3 + 2];
                    if (mask != null && mask[i] != 0) { red = (byte)((red * 45 + 255 * 55) / 100); green = (byte)(green * 45 / 100); blue = (byte)(blue * 45 / 100); }
                    row[x * 3] = blue; row[x * 3 + 1] = green; row[x * 3 + 2] = red;
                }
                System.Runtime.InteropServices.Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
            }
        }
        finally { bitmap.UnlockBits(data); }
        if (drawScanArea)
        {
            using var graphics = System.Drawing.Graphics.FromImage(bitmap);
            using var pen = new System.Drawing.Pen(System.Drawing.Color.Gold, Math.Max(1, o.VideoHeight / 360f));
            graphics.DrawRectangle(pen, o.RegionX, o.RegionY, o.RegionWidth - 1, o.RegionHeight - 1);
        }
        return bitmap;
    }
}
