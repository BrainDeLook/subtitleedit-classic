using System;
using System.Collections.Generic;
using Nikse.SubtitleEdit.ClassicConsole;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicTiming;

internal static class ImproveTimeCodes
{
    internal const string Usage = "seconv improve-time-codes <subtitle> --media <path> --aligner-model <model.gguf> [--crispasr <path>] [--output <path>] [--max-shift <seconds>] [--min-gap <ms>] [--json]";

    internal static async Task<int> RunAsync(string[] args, CancellationToken token)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string input = null;
        var json = false;
        for (var index = 0; index < args.Length; index++)
        {
            var arg = args[index];
            if (arg == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }

            if (arg == "--json")
            {
                json = true;
                continue;
            }

            if (!arg.StartsWith("--", StringComparison.Ordinal) && input == null)
            {
                input = arg;
                continue;
            }

            var split = arg.Split(new[] { ':' }, 2);
            var option = split[0];
            if (!new[] { "--media", "--aligner-model", "--crispasr", "--output", "--max-shift", "--min-gap" }.Contains(option) ||
                split.Length == 1 && (index + 1 == args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal)))
            {
                throw new ArgumentException("Invalid retiming option: " + arg);
            }

            options.Add(option, split.Length == 2 ? split[1] : args[++index]);
        }

        string Get(string name, string fallback = null) => options.TryGetValue(name, out var value) ? value : fallback;
        input = RequireFile(input, "Subtitle");
        var media = RequireFile(Get("--media"), "--media");
        var model = RequireFile(Get("--aligner-model"), "--aligner-model");
        var executable = RequireFile(Get("--crispasr", FindCrispOnPath()), "--crispasr (or crispasr.exe on PATH)");
        if (!double.TryParse(Get("--max-shift", "0.5"), NumberStyles.Float, CultureInfo.InvariantCulture, out var maxShift) ||
            double.IsNaN(maxShift) || maxShift < .1 || maxShift > 10)
        {
            throw new ArgumentException("--max-shift must be between 0.1 and 10 seconds.");
        }

        if (!int.TryParse(Get("--min-gap", Configuration.Settings.General.MinimumMillisecondsBetweenLines.ToString(CultureInfo.InvariantCulture)),
                NumberStyles.None, CultureInfo.InvariantCulture, out var minGap) || minGap > 1000)
        {
            throw new ArgumentException("--min-gap must be between 0 and 1000 milliseconds.");
        }

        var extension = Path.GetExtension(input);
        SubtitleFormat format = extension.ToLowerInvariant() switch
        {
            ".srt" => new SubRip(),
            ".ass" => new AdvancedSubStationAlpha(),
            ".ssa" => new SubStationAlpha(),
            _ => throw new ArgumentException("Improve time codes supports SRT, ASS and SSA subtitles."),
        };
        var output = Path.GetFullPath(Get("--output", Path.ChangeExtension(input, "retimed" + extension)));
        if (!string.Equals(Path.GetExtension(output), extension, StringComparison.OrdinalIgnoreCase) || File.Exists(output))
        {
            throw new ArgumentException("Output must be a new file with the same extension as the input.");
        }

        var subtitle = new Subtitle { FileName = input };
        var contents = FileUtil.ReadAllTextShared(input, LanguageAutoDetect.GetEncodingFromFile(input));
        format.LoadSubtitle(subtitle, contents.SplitToLines().ToList(), input);
        if (subtitle.Paragraphs.Count == 0)
        {
            throw new ArgumentException("The subtitle contains no cues.");
        }

        Configuration.Settings.General.FFmpegLocation = ClassicBurnInRunner.FindFfmpeg()
            ?? throw new FileNotFoundException("FFmpeg is required for retiming.");
        var duration = (await ClassicMediaJobs.Probe(media, token).ConfigureAwait(false)).Seconds;
        var retimerOptions = new SubtitleRetimer.Options { MaxShiftSeconds = maxShift, MinGapSeconds = minGap / 1000d };
        var results = await new ClassicRetimingJob().RunAsync(subtitle, media, duration, "cpu", "qwen3-forced",
            false, "auto", retimerOptions, token, null, localExecutable: executable, localModel: model).ConfigureAwait(false);
        var original = subtitle.Paragraphs.Select(p => new SubtitleRetimer.Line(p.Text, p.StartTime.TotalSeconds, p.EndTime.TotalSeconds)).ToArray();
        var placements = results.Select((r, i) => SubtitleRetimer.IsMove(r.Status) && !SubtitleRetimer.IsUnconfirmed(r.Status)
            ? new SubtitleRetimer.Placement(r.StartSeconds, r.EndSeconds, true)
            : new SubtitleRetimer.Placement(r.Fallback?.StartSeconds ?? original[i].StartSeconds,
                r.Fallback?.EndSeconds ?? original[i].EndSeconds, false)).ToArray();
        SubtitleRetimer.Settle(original, placements, retimerOptions.MinGapSeconds);
        var changed = 0;
        for (var index = 0; index < placements.Length; index++)
        {
            var cue = subtitle.Paragraphs[index];
            var start = Math.Round(1000 * placements[index].StartSeconds);
            var end = Math.Round(1000 * placements[index].EndSeconds);
            if (cue.StartTime.TotalMilliseconds != start || cue.EndTime.TotalMilliseconds != end)
            {
                cue.StartTime.TotalMilliseconds = start;
                cue.EndTime.TotalMilliseconds = end;
                changed++;
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var temporary = Path.Combine(Path.GetDirectoryName(output), Path.GetRandomFileName());
        using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            try
            {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    await writer.WriteAsync(format.ToText(subtitle, Path.GetFileNameWithoutExtension(output))).ConfigureAwait(false);
                }

                token.ThrowIfCancellationRequested();
                File.Move(temporary, output);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        var reviewCues = Enumerable.Range(0, results.Length).Where(i => SubtitleRetimer.IsUnconfirmed(results[i].Status)).Select(i => i + 1).ToArray();
        var failedCues = Enumerable.Range(0, results.Length).Where(i => results[i].Status == SubtitleRetimer.LineStatus.Failed).Select(i => i + 1).ToArray();
        Console.WriteLine(json ? JsonConvert.SerializeObject(new { output, total = original.Length, changed, reviewCues, failedCues })
            : $"Retimed {changed} of {original.Length} cues. Review: {string.Join(", ", reviewCues)}. Failed: {string.Join(", ", failedCues)}.\n{output}");
        return 0;
    }

    private static string RequireFile(string path, string name) =>
        File.Exists(path) ? Path.GetFullPath(path) : throw new ArgumentException(name + " requires an existing file.");

    private static string FindCrispOnPath() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Select(folder => Path.Combine(folder.Trim().Trim('"'), "crispasr.exe")).FirstOrDefault(File.Exists);
}
