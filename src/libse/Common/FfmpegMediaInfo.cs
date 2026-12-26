using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Common
{
    public class FfmpegMediaInfo
    {
        public List<FfmpegTrackInfo> Tracks { get; set; }

        public Dimension Dimension { get; set; }
        public TimeCode Duration { get; set; }
        public decimal FramesRate { get; set; } 
        public double StartSeconds { get; private set; }

        private static readonly Regex ResolutionRegex = new Regex(@"\d\d+x\d\d+", RegexOptions.Compiled);
        private static readonly Regex DurationRegex = new Regex(@"Duration: \d+[:\.,]\d+[:\.,]\d+[:\.,]\d+", RegexOptions.Compiled);
        private static readonly Regex StartRegex = new Regex(@"Duration: [^,\r\n]*, start: (?<start>-?\d+(?:\.\d+)?)", RegexOptions.Compiled);
        private static readonly Regex TimeCodeTagRegex = new Regex(@"^\s*timecode\s*:\s*(?<tc>(?<h>\d{1,2}):(?<m>\d\d):(?<s>\d\d)[:;.,](?<f>\d{2,3}))\s*$", RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.IgnoreCase);
        private static readonly Regex Fps1Regex = new Regex(@" \d+\.\d+ fps", RegexOptions.Compiled);
        private static readonly Regex Fps2Regex = new Regex(@" \d+ fps", RegexOptions.Compiled);

        private FfmpegMediaInfo()
        {
            Tracks = new List<FfmpegTrackInfo>();
        }

        public static FfmpegMediaInfo Parse(string videoFileName)
        {
            if (Configuration.IsRunningOnWindows)
            {
                if (string.IsNullOrEmpty(Configuration.Settings.General.FFmpegLocation) ||
                    !File.Exists(Configuration.Settings.General.FFmpegLocation))
                {
                    return new FfmpegMediaInfo();
                }
            }

            var log = GetFfmpegLog(videoFileName);
            return ParseLog(log);
        }

        public long GetTotalFrames()
        {
            return (long)((double)FramesRate * Duration.TotalMilliseconds / TimeCode.BaseUnit);
        }

        public static VideoStartTimeCode TryGetStartTimeCode(string fileName, double fallbackFrameRate)
        {
            if (!File.Exists(fileName) || !File.Exists(Configuration.Settings.General.FFmpegLocation)) return null;
            return ParseStartTimeCode(GetFfmpegLog(fileName), fallbackFrameRate);
        }

        public static VideoStartTimeCode ParseStartTimeCode(string log, double fallbackFrameRate)
        {
            var match = TimeCodeTagRegex.Match(log);
            if (!match.Success) return null;
            var hours = int.Parse(match.Groups["h"].Value, CultureInfo.InvariantCulture);
            var minutes = int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture);
            var seconds = int.Parse(match.Groups["s"].Value, CultureInfo.InvariantCulture);
            var frames = int.Parse(match.Groups["f"].Value, CultureInfo.InvariantCulture);
            var rate = (double)ParseLog(log).FramesRate;
            if (rate <= 0) rate = fallbackFrameRate > 0 && !double.IsInfinity(fallbackFrameRate) ? fallbackFrameRate : 25;
            if (minutes >= 60 || seconds >= 60 || frames >= Math.Ceiling(rate)) return null;
            var milliseconds = hours * 3600000L + minutes * 60000L + seconds * 1000L +
                (long)Math.Round(frames * 1000.0 / rate, MidpointRounding.AwayFromZero);
            return new VideoStartTimeCode(match.Groups["tc"].Value, TimeSpan.FromMilliseconds(milliseconds));
        }

        public bool HasFrontCenterAudio(int trackNumber)
        {
            if (trackNumber < 0)
            {
                trackNumber = 0;
            }

            var audioTracks = Tracks.Where(track => track.TrackType == FfmpegTrackType.Audio).ToList();
            if (trackNumber >= audioTracks.Count)
            {
                return false;
            }

            var info = audioTracks[trackNumber].TrackInfo;
            return info.Contains("5.1", StringComparison.Ordinal) ||
                   info.Contains("7.1", StringComparison.Ordinal) ||
                   info.Contains("9.1", StringComparison.Ordinal);
        }

        internal static FfmpegMediaInfo ParseLog(string log)
        {
            var info = new FfmpegMediaInfo();
            var start = StartRegex.Match(log);
            if (start.Success && double.TryParse(start.Groups["start"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var startSeconds) &&
                !double.IsInfinity(startSeconds) && !double.IsNaN(startSeconds))
                info.StartSeconds = startSeconds;

            var fpsMatch = Fps1Regex.Match(log);
            if (!fpsMatch.Success)
            {
                fpsMatch = Fps2Regex.Match(log);
            }
            if (fpsMatch.Success)
            {
                var fps = fpsMatch.Value.Trim().Split(' ')[0];
                if (double.TryParse(fps, NumberStyles.Any, CultureInfo.InvariantCulture, out var f))
                {
                    info.FramesRate = (decimal)f;
                }
            }

            foreach (var line in log.SplitToLines())
            {
                var s = line.Trim();
                if (s.StartsWith("Stream #", StringComparison.Ordinal))
                {
                    var resolutionMatch = ResolutionRegex.Match(s);
                    if (resolutionMatch.Success)
                    {
                        var parts = resolutionMatch.Value.Split('x');
                        if (info.Dimension.Width == 0 &&
                            parts.Length == 2 &&
                            int.TryParse(parts[0], out var w) &&
                            int.TryParse(parts[1], out var h))
                        {
                            info.Dimension = new Dimension(w, h); 
                        }
                    }

                    var arr = s.Replace(": ", "¤").Split('¤');
                    if (arr.Length == 3)
                    {
                        var trackType = arr[1].Trim();
                        var trackInfo = arr[2].Trim();
                        if (trackType == FfmpegTrackType.Audio.ToString())
                        {
                            info.Tracks.Add(new FfmpegTrackInfo { TrackType = FfmpegTrackType.Audio, TrackInfo = trackInfo });
                        }
                        else if (trackType == FfmpegTrackType.Video.ToString())
                        {
                            info.Tracks.Add(new FfmpegTrackInfo { TrackType = FfmpegTrackType.Video, TrackInfo = trackInfo });
                        }
                        else if (trackType == FfmpegTrackType.Subtitle.ToString())
                        {
                            info.Tracks.Add(new FfmpegTrackInfo { TrackType = FfmpegTrackType.Subtitle, TrackInfo = trackInfo });
                        }
                        else
                        {
                            info.Tracks.Add(new FfmpegTrackInfo { TrackType = FfmpegTrackType.Other, TrackInfo = trackInfo });
                        }
                    }
                }

                var match = DurationRegex.Match(line);
                if (match.Success)
                {
                    var timeCodeString = match.Value.Split(' ')[1];
                    info.Duration = new TimeCode(TimeCode.ParseToMilliseconds(timeCodeString));
                }
            }

            return info;
        }

        private static string GetFfmpegLog(string videoFileName)
        {
            using (var process = GetFFmpegProcess(videoFileName))
            {
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;
                process.Start();
                var output = process.StandardOutput.ReadToEndAsync();
                var errors = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(8000))
                {
                    try { process.Kill(); }
                    catch (InvalidOperationException) when (process.HasExited) { }
                }

                return errors.GetAwaiter().GetResult() + Environment.NewLine + output.GetAwaiter().GetResult();
            }
        }

        private static Process GetFFmpegProcess(string inputFileName)
        {
            var ffmpegLocation = Configuration.Settings.General.FFmpegLocation;
            if (!Configuration.IsRunningOnWindows && (string.IsNullOrEmpty(ffmpegLocation) || !File.Exists(ffmpegLocation)))
            {
                ffmpegLocation = "ffmpeg";
            }

            return new Process
            {
                StartInfo =
                {
                    FileName = ffmpegLocation,
                    Arguments = $"-i \"{inputFileName}\" -hide_banner",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            };
        }
    }
}
