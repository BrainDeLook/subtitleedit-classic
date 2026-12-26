// Adapted from Subtitle Edit stable v5.2.0 (GPL-3.0).
// WinForms/net48 platform adapters preserve the upstream OCR decisions.

using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Logic.VideoOcr;

/// <summary>
/// Sharpens the subtitle boundaries after line building. The scan samples the video at a
/// few frames per second, so every start/end time snaps to that grid - 200ms bins at the
/// default 5 fps. For each boundary this re-extracts just the one coarse interval around
/// it at <see cref="FineFps"/>, computes the same brightness masks the grouper uses, and
/// finds the frame where the subtitle actually appears or disappears. No OCR is involved,
/// so the cost is two tiny ffmpeg calls per subtitle.
/// </summary>
public static class VideoOcrTimingRefiner
{
    // Used only when a frame's real timestamp could not be parsed from ffmpeg's showinfo.
    private const double FallbackStepMs = 20;

    public sealed class Context
    {
        public MediaTimeline Timeline { get; set; }
        public double SourceOffsetMs { get; set; }
        public string VideoFileName { get; set; } = string.Empty;

        /// <summary>Folder with the coarse scan frames ("img%06d.jpg"), used for reference masks.</summary>
        public string FramesFolder { get; set; } = string.Empty;

        public double CoarseFps { get; set; }
        public int BrightnessMinimum { get; set; }
        public int ImageSimilarityPercent { get; set; }

        /// <summary>The crop/scale part of the extraction filter, identical to the scan's.</summary>
        public string CropAndScaleFilter { get; set; } = string.Empty;
    }

    public static async Task RefineAsync(
        List<VideoOcrLineBuilder.OcrLine> lines,
        Context context,
        Action<int, int> progress,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0 || context.CoarseFps <= 0 || context.CoarseFps >= 25)
        {
            return; // the scan grid is already fine enough
        }

        var done = 0;
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2),
        };

        using (var limit = new SemaphoreSlim(Math.Min(4, options.MaxDegreeOfParallelism)))
        {
            await Task.WhenAll(lines.Select(async line =>
            {
                await limit.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await RefineLineAsync(line, context, cancellationToken).ConfigureAwait(false);
                    progress?.Invoke(Interlocked.Increment(ref done), lines.Count);
                }
                finally { limit.Release(); }
            })).ConfigureAwait(false);
        }

        // Refining both sides of a shared boundary independently can create a small
        // overlap; the earlier line's (usually better-anchored) end wins.
        for (var i = 1; i < lines.Count; i++)
        {
            if (lines[i].StartMs < lines[i - 1].EndMs)
            {
                lines[i].StartMs = lines[i - 1].EndMs;
            }
        }
    }

    private static async Task RefineLineAsync(VideoOcrLineBuilder.OcrLine line, Context context, CancellationToken cancellationToken)
    {
        var coarseStepMs = 1000.0 / context.CoarseFps;

        // Start: the subtitle was first seen on the coarse frame at StartMs, so the true
        // appearance lies within the coarse step before it.
        var startReference = LoadCoarseMask(context, (int)Math.Round((line.StartMs-context.SourceOffsetMs) * context.CoarseFps / 1000.0));
        if (startReference != null)
        {
            var windowStart = Math.Max(context.SourceOffsetMs, line.StartMs - coarseStepMs);
            var frames = await ExtractWindowAsync(context, windowStart, line.StartMs - windowStart + 60, cancellationToken);
            var refined = PickTransition(GetSimilarities(frames, startReference, context), findStart: true, FallbackStepMs);
            CleanUp(frames);
            if (refined.HasValue && refined.Value < line.StartMs)
            {
                line.StartMs = refined.Value;
            }
        }

        // End: the subtitle was last seen on the coarse frame before EndMs, so the true
        // disappearance lies within the final coarse step.
        var endReference = LoadCoarseMask(context, (int)Math.Round((line.EndMs-context.SourceOffsetMs) * context.CoarseFps / 1000.0) - 1);
        if (endReference != null)
        {
            var windowStart = Math.Max(context.SourceOffsetMs, line.EndMs - coarseStepMs);
            var frames = await ExtractWindowAsync(context, windowStart, line.EndMs - windowStart + 60, cancellationToken);
            var refined = PickTransition(GetSimilarities(frames, endReference, context), findStart: false, FallbackStepMs);
            CleanUp(frames);
            if (refined.HasValue && refined.Value < line.EndMs && refined.Value > line.StartMs)
            {
                line.EndMs = refined.Value;
            }
        }
    }

    /// <summary>
    /// The pure decision: given the boundary window's frames flagged similar/not-similar to
    /// the in-subtitle reference, the subtitle starts at the first similar frame - and ends
    /// where the frame after the last similar one begins (that is the moment the text is
    /// gone; the fallback step covers a last similar frame at the window's edge). Null when
    /// no frame matches (a fade or borderline mask - the coarse time is kept).
    /// </summary>
    internal static double? PickTransition(IReadOnlyList<(double TimeMs, bool IsSimilar)> frames, bool findStart, double fallbackStepMs)
    {
        if (findStart)
        {
            foreach (var frame in frames)
            {
                if (frame.IsSimilar)
                {
                    return frame.TimeMs;
                }
            }

            return null;
        }

        for (var i = frames.Count - 1; i >= 0; i--)
        {
            if (frames[i].IsSimilar)
            {
                return i + 1 < frames.Count ? frames[i + 1].TimeMs : frames[i].TimeMs + fallbackStepMs;
            }
        }

        return null;
    }

    private static List<(double TimeMs, bool IsSimilar)> GetSimilarities(
        List<(string FileName, double TimeMs)> frames, byte[] reference, Context context)
    {
        var result = new List<(double, bool)>(frames.Count);
        foreach (var frame in frames)
        {
            var mask = VideoOcrFrameGrouper.MakeThumbnail(frame.FileName, context.BrightnessMinimum);
            var similar = mask != null &&
                          mask.Length == reference.Length &&
                          (context.BrightnessMinimum > 0
                              ? !VideoOcrFrameGrouper.IsBlank(mask) &&
                                VideoOcrFrameGrouper.GetMaskSimilarityPercent(reference, mask) >= context.ImageSimilarityPercent
                              : VideoOcrFrameGrouper.GetSimilarityPercent(reference, mask) >= context.ImageSimilarityPercent);
            result.Add((frame.TimeMs, similar));
        }

        return result;
    }

    private static byte[] LoadCoarseMask(Context context, int frameIndex)
    {
        if (frameIndex < 0)
        {
            return null;
        }

        var fileName = Path.Combine(context.FramesFolder, $"img{frameIndex:000000}.jpg");
        if (!File.Exists(fileName))
        {
            return null;
        }

        var mask = VideoOcrFrameGrouper.MakeThumbnail(fileName, context.BrightnessMinimum);
        if (mask == null || (context.BrightnessMinimum > 0 && VideoOcrFrameGrouper.IsBlank(mask)))
        {
            return null;
        }

        return mask;
    }

    /// <summary>
    /// Extracts every source frame in the window (no resampling) and pairs each with its real
    /// timestamp, parsed from ffmpeg's showinfo filter. Assuming a uniform grid instead put
    /// each label off by up to one source frame - the dominant part of the remaining error.
    /// </summary>
    private static async Task<List<(string FileName, double TimeMs)>> ExtractWindowAsync(
        Context context, double windowStartMs, double lengthMs, CancellationToken cancellationToken)
    {
        var range = context.Timeline.ToFfmpegRange(windowStartMs / 1000.0, lengthMs / 1000.0);
        if (range.DurationSeconds <= 0) return new List<(string, double)>();
        var baseMs = context.Timeline.ToPlayer(range.StartSeconds) * 1000.0;
        var folder = Path.Combine(context.FramesFolder, "refine_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var arguments = "-nostdin -y " +
                        $"-ss {range.StartSeconds.ToString("0.###", CultureInfo.InvariantCulture)} " +
                        $"-i \"{context.VideoFileName}\" " +
                        $"-t {range.DurationSeconds.ToString("0.###", CultureInfo.InvariantCulture)} " +
                        $"-vf \"showinfo,{context.CropAndScaleFilter}\" " +
                        $"-q:v 2 \"{Path.Combine(folder, "f%03d.jpg")}\"";

        // showinfo logs one line per frame: "... n:  3 ... pts_time:0.125208 ..." - the
        // frame's timestamp relative to the seek point.
        var frameTimes = new Dictionary<int, double>();
        try
        {
            await VideoOcrProcess.RunFfmpegAsync(arguments, context.FramesFolder, cancellationToken, line =>
            {
                var match = ShowInfoRegex.Match(line);
                if (match.Success && int.TryParse(match.Groups[1].Value, out var number) &&
                    double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
                    lock (frameTimes) frameTimes[number] = baseMs + Math.Max(0, seconds) * 1000.0;
            }).ConfigureAwait(false);
        }
        catch
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            throw;
        }

        var files = Directory.GetFiles(folder, "*.jpg").OrderBy(p => p, StringComparer.Ordinal).ToList();
        if (files.Count == 0)
        {
            // CleanUp works off the first frame's path, so with no frames the folder was never
            // removed - one leaked "refine_<guid>" directory per boundary ffmpeg produced nothing for.
            try
            {
                Directory.Delete(folder, true);
            }
            catch
            {
                // ignore
            }

            return new List<(string, double)>();
        }

        var result = new List<(string, double)>(files.Count);
        for (var i = 0; i < files.Count; i++)
        {
            // Output file f001.jpg is showinfo frame n:0. Frames whose line got lost fall
            // back to a uniform grid - still within one coarse interval of the truth.
            double time;
            lock (frameTimes)
            {
                time = frameTimes.TryGetValue(i, out var t) ? t : baseMs + i * FallbackStepMs;
            }

            result.Add((files[i], time));
        }

        return result;
    }

    private static readonly System.Text.RegularExpressions.Regex ShowInfoRegex = new(
        @" n:\s*(\d+).*?\spts_time:([0-9.]+)",
        System.Text.RegularExpressions.RegexOptions.Compiled,
        TimeSpan.FromSeconds(1));

    private static void CleanUp(List<(string FileName, double TimeMs)> frames)
    {
        if (frames.Count == 0)
        {
            return;
        }

        try
        {
            Directory.Delete(Path.GetDirectoryName(frames[0].FileName)!, true);
        }
        catch
        {
            // ignore
        }
    }
}
