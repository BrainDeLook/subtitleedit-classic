using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Nikse.SubtitleEdit.Logic
{
    public sealed class ClassicUrlDownloadResult
    {
        public string VideoFileName { get; internal set; }
        public string[] SubtitleFileNames { get; internal set; } = Array.Empty<string>();
    }

    public static class ClassicUrlDownload
    {
        public static bool CanOpen(string value) => Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

        public static string Arguments(Uri url, string outputTemplate, string ffmpeg, bool video, bool subtitles,
            bool automatic, ClassicCookieBrowser browser)
        {
            if (!video && !subtitles) throw new ArgumentException("Select video or subtitles to download.");
            var args = new List<string> { "--no-playlist", "--no-mtime", "--newline", "--no-simulate", "--ffmpeg-location", ffmpeg };
            if (video) args.AddRange(new[] { "--merge-output-format", "mkv", "--remux-video", "mkv" });
            else args.Add("--skip-download");
            if (subtitles)
            {
                args.AddRange(new[] { "--write-subs", "--sub-langs", "all", "--sub-format", "vtt/best", "--convert-subs", "srt" });
                if (automatic) args.Add("--write-auto-subs");
            }
            if (browser != ClassicCookieBrowser.None) args.AddRange(new[] { "--cookies-from-browser", browser.ToString().ToLowerInvariant() });
            args.AddRange(new[] { "-o", outputTemplate, "--", url.AbsoluteUri });
            return string.Join(" ", args.Select(ClassicMediaJobs.Q));
        }

        public static async Task<ClassicUrlDownloadResult> DownloadAsync(string url, string destination, bool video,
            bool subtitles, bool automatic, ClassicCookieBrowser browser, CancellationToken cancel, IProgress<SpeechProgress> progress)
        {
            if (!CanOpen(url)) throw new ArgumentException("Enter an HTTP or HTTPS video URL.");
            var executable = Path.Combine(Configuration.DataDirectory, "yt-dlp.exe");
            var ffmpeg = Configuration.Settings.General.FFmpegLocation;
            if (!File.Exists(executable)) throw new FileNotFoundException("Download yt-dlp before downloading video.", executable);
            if (!File.Exists(ffmpeg)) throw new FileNotFoundException("Download or select FFmpeg before downloading video.", ffmpeg);
            var fullDestination = Path.GetFullPath(destination);
            if (video && !Path.GetExtension(fullDestination).Equals(".mkv", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Downloaded video uses the Matroska (.mkv) container.");
            var directory = Path.GetDirectoryName(fullDestination);
            var job = Path.Combine(directory, ".se-url-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(job);
            var completed = false;
            try
            {
                await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(executable,
                    Arguments(new Uri(url.Trim()), Path.Combine(job, "media.%(ext)s"), ffmpeg, video, subtitles, automatic, browser))
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }, cancel, progress);
                cancel.ThrowIfCancellationRequested();
                var result = Commit(job, fullDestination, video, subtitles, cancel);
                completed = true;
                return result;
            }
            finally
            {
                // Keep the original output if a filesystem failure also prevented rollback.
                // Successful commits can discard their backups; cancelled/failed jobs cannot.
                if (Directory.Exists(job) && (completed || !Directory.EnumerateFiles(job, "backup-*").Any())) Directory.Delete(job, true);
            }
        }

        public static ClassicUrlDownloadResult Commit(string staging, string destination, bool video, bool subtitles, CancellationToken cancel)
        {
            var root = Path.GetFullPath(staging).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var stem = Path.Combine(Path.GetDirectoryName(destination), Path.GetFileNameWithoutExtension(destination));
            var moves = new List<Tuple<string, string>>();
            var videoFile = Path.Combine(root, "media.mkv");
            if (video)
            {
                if (!File.Exists(videoFile) || new FileInfo(videoFile).Length == 0) throw new IOException("yt-dlp did not produce the merged Matroska video.");
                moves.Add(Tuple.Create(videoFile, destination));
            }
            var subtitleFiles = subtitles ? Directory.GetFiles(root, "media.*")
                .Where(p => new[] { ".srt", ".vtt", ".ass" }.Contains(Path.GetExtension(p).ToLowerInvariant()))
                .GroupBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.FirstOrDefault(p => Path.GetExtension(p).Equals(".srt", StringComparison.OrdinalIgnoreCase)) ?? group.First())
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray() : Array.Empty<string>();
            if (subtitles && subtitleFiles.Length == 0 && !video) throw new IOException("No subtitles were available for this video.");
            foreach (var file in subtitleFiles)
            {
                if (new FileInfo(file).Length == 0) throw new IOException("The downloaded subtitle is empty.");
                var target = stem + Path.GetFileName(file).Substring("media".Length);
                // Save As authorized replacement of the chosen video, not unrelated subtitle sidecars.
                if (File.Exists(target)) throw new IOException("A subtitle already exists: " + target + ". Choose another output name.");
                moves.Add(Tuple.Create(file, target));
            }
            if (moves.Any(p => Path.GetFullPath(p.Item2).StartsWith(root, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("The output cannot be inside the temporary download directory.");
            var committed = new List<Tuple<string, string>>();
            var backups = new List<Tuple<string, string>>();
            try
            {
                foreach (var move in moves)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (File.Exists(move.Item2))
                    {
                        var backup = Path.Combine(root, "backup-" + Guid.NewGuid().ToString("N"));
                        File.Move(move.Item2, backup); backups.Add(Tuple.Create(backup, move.Item2));
                    }
                    File.Move(move.Item1, move.Item2); committed.Add(move);
                }
                cancel.ThrowIfCancellationRequested();
            }
            catch
            {
                foreach (var move in committed.AsEnumerable().Reverse()) File.Move(move.Item2, move.Item1);
                foreach (var backup in backups.AsEnumerable().Reverse()) File.Move(backup.Item1, backup.Item2);
                throw;
            }
            return new ClassicUrlDownloadResult { VideoFileName = video ? destination : null,
                SubtitleFileNames = moves.Skip(video ? 1 : 0).Select(p => p.Item2).ToArray() };
        }
    }
}
