using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Nikse.SubtitleEdit.Core.Common
{
    /// <summary>
    /// Player times retain positive file timestamps, except for transport streams.
    /// FFmpeg input seeks and decoded timestamps are relative to the demuxer start.
    /// Track delay is independent of this file-level conversion.
    /// </summary>
    public readonly struct MediaTimeline
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, (long Length, DateTime Modified, string FFmpeg, MediaTimeline Value)> Cache =
            new Dictionary<string, (long, DateTime, string, MediaTimeline)>(StringComparer.OrdinalIgnoreCase);

        public double SourceStartSeconds { get; }
        public int OffsetMilliseconds { get; }
        public double OffsetSeconds => OffsetMilliseconds / 1000.0;
        public double? PlayerEndSeconds { get; }
        public string PadFilter => OffsetMilliseconds > 0 ? ",adelay=delays=" + OffsetMilliseconds.ToString(CultureInfo.InvariantCulture) + ":all=1" : string.Empty;

        public MediaTimeline(double sourceStartSeconds, bool transportStream) : this(sourceStartSeconds, transportStream, null)
        {
        }

        private MediaTimeline(double sourceStartSeconds, bool transportStream, double? playerEndSeconds)
        {
            if (double.IsNaN(sourceStartSeconds) || double.IsInfinity(sourceStartSeconds))
                throw new ArgumentOutOfRangeException(nameof(sourceStartSeconds));
            SourceStartSeconds = sourceStartSeconds;
            OffsetMilliseconds = transportStream || sourceStartSeconds <= 0 ? 0 :
                (int)Math.Round(Math.Min(sourceStartSeconds * 1000, int.MaxValue));
            PlayerEndSeconds = playerEndSeconds;
        }

        public double ToPlayer(double relativeSeconds) => relativeSeconds + OffsetSeconds;
        /// <summary>End on the player timeline. The fallback is a relative duration, used when no file metadata was available.</summary>
        public double GetPlayerEnd(double fallbackDurationSeconds) => PlayerEndSeconds ?? ToPlayer(fallbackDurationSeconds);
        public double GetRelativeDuration(double fallbackDurationSeconds) => Math.Max(0, GetPlayerEnd(fallbackDurationSeconds) - OffsetSeconds);
        public double ToFfmpeg(double playerSeconds) => Math.Max(0, playerSeconds - OffsetSeconds);
        public double RawFrameToPlayer(double rawSeconds) => rawSeconds - SourceStartSeconds + OffsetSeconds;
        public (double StartSeconds, double DurationSeconds) ToFfmpegRange(double startSeconds, double durationSeconds)
        {
            var relativeStart = startSeconds - OffsetSeconds;
            return (Math.Max(0, relativeStart), Math.Max(0, durationSeconds + Math.Min(0, relativeStart)));
        }

        public static MediaTimeline ForFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || fileName.Contains("://") || !File.Exists(fileName)) return default;
            var ffmpeg = Configuration.Settings.General.FFmpegLocation;
            if (Configuration.IsRunningOnWindows && !File.Exists(ffmpeg)) return default;
            try
            {
                var file = new FileInfo(fileName);
                lock (Gate)
                {
                    if (Cache.TryGetValue(file.FullName, out var cached) && cached.Length == file.Length &&
                        cached.Modified == file.LastWriteTimeUtc && cached.FFmpeg == ffmpeg) return cached.Value;
                    var info = FfmpegMediaInfo.Parse(file.FullName);
                    var transportStream = FileUtil.IsTransportStream(fileName) || FileUtil.IsM2TransportStream(fileName);
                    var value = new MediaTimeline(info.StartSeconds, transportStream);
                    var formatDuration = info.Duration?.TotalSeconds;
                    var formatName = Path.GetExtension(fileName).ToLowerInvariant();
                    double? videoStart = null, videoDuration = null;
                    var probe = Path.Combine(Path.GetDirectoryName(ffmpeg) ?? string.Empty, "ffprobe.exe");
                    if (File.Exists(probe))
                    {
                        using (var process = new Process
                        {
                            StartInfo = new ProcessStartInfo(probe, "-v error -select_streams v:0 -show_entries format=format_name,start_time,duration:stream=start_time,duration -of default \"" + file.FullName + "\"")
                            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }
                        })
                        {
                            process.Start();
                            var output = process.StandardOutput.ReadToEndAsync();
                            var errors = process.StandardError.ReadToEndAsync();
                            if (!process.WaitForExit(8000)) process.Kill();
                            process.WaitForExit();
                            if (process.ExitCode == 0)
                            {
                                var section = string.Empty;
                                foreach (var line in output.GetAwaiter().GetResult().SplitToLines())
                                {
                                    if (line.StartsWith("[", StringComparison.Ordinal)) { section = line; continue; }
                                    var separator = line.IndexOf('=');
                                    if (separator < 0) continue;
                                    var key = line.Substring(0, separator);
                                    var text = line.Substring(separator + 1);
                                    if (section == "[FORMAT]" && key == "format_name") formatName = text;
                                    else if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && !double.IsNaN(seconds) && !double.IsInfinity(seconds))
                                    {
                                        if (section == "[STREAM]" && key == "start_time") videoStart = seconds;
                                        else if (section == "[STREAM]" && key == "duration") videoDuration = seconds;
                                        else if (section == "[FORMAT]" && key == "duration") formatDuration = seconds;
                                        else if (section == "[FORMAT]" && key == "start_time") value = new MediaTimeline(seconds, transportStream);
                                    }
                                }
                            }
                            errors.GetAwaiter().GetResult();
                        }
                    }

                    // Matroska's segment Duration is the end timestamp, while MPEG/TS and most
                    // demuxers report the elapsed duration. MP4 stream duration also disambiguates
                    // edit lists and FFmpeg versions that report a different format duration.
                    var durationIsEndTimestamp = formatName.Contains("matroska") || formatName == ".mkv" || formatName == ".webm";
                    double? playerEnd = formatDuration > 0
                        ? (double?)(durationIsEndTimestamp ? value.RawFrameToPlayer(formatDuration.Value) : value.ToPlayer(formatDuration.Value))
                        : null;
                    if (videoStart.HasValue && videoDuration > 0)
                    {
                        var videoEnd = value.RawFrameToPlayer(videoStart.Value + videoDuration.Value);
                        // Prefer the stream's duration for MP4, whose format duration can include
                        // an edit-list gap; keep a later audio/container end for other formats.
                        playerEnd = formatName.Contains("mov,mp4") || formatName == ".mp4" || formatName == ".mov"
                            ? videoEnd : Math.Max(playerEnd ?? videoEnd, videoEnd);
                    }
                    if (playerEnd <= value.OffsetSeconds) playerEnd = null;
                    value = new MediaTimeline(value.SourceStartSeconds, transportStream, playerEnd);
                    if (Cache.Count >= 16) Cache.Clear();
                    Cache[file.FullName] = (file.Length, file.LastWriteTimeUtc, ffmpeg, value);
                    return value;
                }
            }
            catch (IOException) { return default; }
            catch (UnauthorizedAccessException) { return default; }
            catch (Win32Exception) { return default; }
        }
    }
}
