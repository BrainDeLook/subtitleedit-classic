using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.ContainerFormats.Matroska;
using Nikse.SubtitleEdit.Forms;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Logic
{
    public class VideoPreviewGenerator
    {
        public static string GetVideoPreviewFileName()
        {
            var previewFileName = Path.Combine(Configuration.DataDirectory, "preview.mkv");
            if (File.Exists(previewFileName))
            {
                return previewFileName;
            }

            try
            {
                var process = GenerateVideoFile(previewFileName, 3, 720, 480, Color.Black, true, 25, null);
                process.Start();
                process.WaitForExit();

                return previewFileName;
            }
            catch
            {
                return null;
            }
        }

        public static Process GenerateVideoFile(string previewFileName, int seconds, int width, int height, Color color, bool checkered, decimal frameRate, Bitmap bitmap, DataReceivedEventHandler dataReceivedHandler = null, bool addTimeCode = false, string addTimeColor = "white")
        {
            Process processMakeVideo;

            if (width % 2 == 1)
            {
                width++;
            }

            if (height % 2 == 1)
            {
                height++;
            }

            if (bitmap != null)
            {
                var tempImageFileName = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".png");
                var backgroundImage = ExportPngXml.ResizeBitmap(bitmap, width, height);
                backgroundImage.Save(tempImageFileName, ImageFormat.Png);
                processMakeVideo = GetFFmpegProcess(tempImageFileName, previewFileName, backgroundImage.Width, backgroundImage.Height, seconds, frameRate, addTimeCode, addTimeColor);
            }
            else if (checkered)
            {
                const int rectangleSize = 9;
                var backgroundImage = TextDesigner.MakeBackgroundImage(width, height, rectangleSize, Configuration.Settings.General.UseDarkTheme);
                var tempImageFileName = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".png");
                backgroundImage.Save(tempImageFileName, ImageFormat.Png);
                processMakeVideo = GetFFmpegProcess(tempImageFileName, previewFileName, backgroundImage.Width, backgroundImage.Height, seconds, frameRate, addTimeCode, addTimeColor);
            }
            else
            {
                processMakeVideo = GetFFmpegProcess(color, previewFileName, width, height, seconds, frameRate, addTimeCode, addTimeColor);
            }

            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);

            return processMakeVideo;
        }

        public static Process GenerateEmptyAudio(string outputFileName, float seconds, DataReceivedEventHandler dataReceivedHandler = null)
        {
            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-f lavfi -i anullsrc -t {seconds.ToString(CultureInfo.InvariantCulture)} \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);

            return processMakeVideo;
        }

        public static Process DecodeToRawPcm(string inputFileName, string outputFileName, int sampleRate, int channels)
        {
            return new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-nostdin -y -v error -i \"{inputFileName}\" -vn -ar {sampleRate} -ac {channels} -f s16le \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
        }

        public static Process MergeAudioTracks(string inputFileName1, string inputFileName2, string outputFileName, float startSeconds, bool forceStereo, DataReceivedEventHandler dataReceivedHandler = null)
        {
            var filterSuffix = forceStereo ? ",aformat=channel_layouts=stereo" : string.Empty;
            var stereoParameter = forceStereo ? " -ac 2" : string.Empty;

            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-i \"{inputFileName1}\" -i \"{inputFileName2}\" -filter_complex \"aevalsrc=0:d={startSeconds.ToString(CultureInfo.InvariantCulture)}[s1];[s1][1:a]concat=n=2:v=0:a=1[ac1];[0:a][ac1]amix=2:normalize=false{filterSuffix}[aout]\" -map [aout]{stereoParameter} \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);

            return processMakeVideo;
        }

        private static void SetupDataReceiveHandler(DataReceivedEventHandler dataReceivedHandler, Process processMakeVideo)
        {
            if (dataReceivedHandler != null)
            {
                processMakeVideo.StartInfo.RedirectStandardOutput = true;
                processMakeVideo.StartInfo.RedirectStandardError = true;

                processMakeVideo.OutputDataReceived += dataReceivedHandler;
                processMakeVideo.ErrorDataReceived += dataReceivedHandler;
            }
        }

        /// <summary>
        /// Generate a video with a burned-in Advanced Sub Station Alpha subtitle.
        /// </summary>
        public static Process GenerateHardcodedVideoFile(string inputVideoFileName, string assaSubtitleFileName, string outputVideoFileName, int width, int height, string videoEncoding, string preset, string pixelFormat, string crf, string audioEncoding, bool forceStereo, string sampleRate, string tune, string audioBitRate, string pass, string twoPassBitRate, DataReceivedEventHandler dataReceivedHandler = null, string cutStart = null, string cutEnd = null, string audioCutTrack = "", ClassicBurnInOptions classicOptions = null)
        {
            if (string.IsNullOrWhiteSpace(tune)) tune = ClassicVideoPresetOptions.MigrateTune(videoEncoding, preset);
            preset = ClassicVideoPresetOptions.Migrate(videoEncoding, preset);
            var extension = Path.GetExtension(outputVideoFileName).ToLowerInvariant();
            var inputPath = Path.IsPathRooted(inputVideoFileName) ? inputVideoFileName : Path.Combine(Path.GetDirectoryName(assaSubtitleFileName) ?? Environment.CurrentDirectory, inputVideoFileName);
            var timeline = MediaTimeline.ForFile(inputPath);
            var outputStartSeconds = timeline.OffsetSeconds;
            if (audioEncoding == "copy" && File.Exists(inputPath) && audioCutTrack != "-an")
            {
                var tracks = FfmpegMediaInfo.Parse(inputPath).Tracks.Where(t=>t.TrackType==FfmpegTrackType.Audio).ToArray();
                var selected = System.Text.RegularExpressions.Regex.Matches(audioCutTrack ?? "", @"-map 0:a:(\d+)").Cast<System.Text.RegularExpressions.Match>().Select(m=>int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();
                var codecs = selected.Length == 0 ? tracks.Take(1) : selected.Where(i=>i<tracks.Length).Select(i=>tracks[i]);
                audioEncoding = ClassicBurnIn.EffectiveAudioEncoder(extension, audioEncoding, codecs.Select(t=>t.TrackInfo));
            }
            else audioEncoding = ClassicBurnIn.GetAudioEncoder(extension, audioEncoding);
            if (!string.IsNullOrWhiteSpace(cutStart))
            {
                var value = cutStart.Trim().Substring(4).Trim();
                var playerStart = value.Contains(":") ? TimeSpan.Parse(value, CultureInfo.InvariantCulture).TotalSeconds : double.Parse(value, CultureInfo.InvariantCulture);
                outputStartSeconds = Math.Max(playerStart, timeline.OffsetSeconds);
                var relativeStart = timeline.ToFfmpeg(playerStart);
                cutStart = "-ss " + relativeStart.ToString("0.######", CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(cutEnd))
                {
                    var length = cutEnd.Trim().Substring(3).Trim();
                    var duration = length.Contains(":") ? TimeSpan.Parse(length, CultureInfo.InvariantCulture).TotalSeconds : double.Parse(length, CultureInfo.InvariantCulture);
                    duration = timeline.ToFfmpegRange(playerStart, duration).DurationSeconds;
                    if (duration <= 0) throw new ArgumentException("The selected range precedes the first media frame.");
                    cutEnd = "-t " + duration.ToString("0.######", CultureInfo.InvariantCulture);
                }
            }
            if (width % 2 == 1)
            {
                width++;
            }

            if (height % 2 == 1)
            {
                height++;
            }

            var videoEncodingSettings = string.Empty;
            if (!string.IsNullOrEmpty(videoEncoding))
            {
                videoEncodingSettings = $"-c:v {videoEncoding}";
                if ((videoEncoding == "libx265" || videoEncoding.StartsWith("hevc_", StringComparison.Ordinal)) && (extension == ".mp4" || extension == ".mov"))
                {
                    videoEncodingSettings += " -tag:v hvc1";
                }
            }

            var audioSettings = $"-c:a {audioEncoding}";
            if (audioEncoding != "copy")
            {
                audioSettings += $" -ar {sampleRate}";
                if (!string.IsNullOrWhiteSpace(audioBitRate))
                {
                    audioSettings += $" -b:a {audioBitRate}";
                }
                if (forceStereo)
                {
                    audioSettings += " -ac 2";
                }
            }

            if (!string.IsNullOrWhiteSpace(pixelFormat))
            {
                pixelFormat = $"-pix_fmt {pixelFormat}";
            }

            audioSettings = audioCutTrack + " " + audioSettings;

            var presetSettings = string.Empty;
            if (!string.IsNullOrEmpty(preset))
            {
                if (videoEncoding == "prores_ks")
                {
                    if (preset == "proxy")
                    {
                        preset = "0";
                    }
                    else if (preset == "lt")
                    {
                        preset = "1";
                    }
                    else if (preset == "standard")
                    {
                        preset = "2";
                    }
                    else if (preset == "hq")
                    {
                        preset = "3";
                    }
                    else if (preset == "4444")
                    {
                        preset = "4";
                    }
                    else if (preset == "4444xq")
                    {
                        preset = "5";
                    }
                    else
                    {
                        preset = string.Empty;
                    }

                    if (!string.IsNullOrEmpty(preset))
                    {
                        presetSettings = $" -profile:v {preset}";
                    }
                }
                else
                {
                    presetSettings = $" -preset {preset}";
                }
            }

            var crfSettings = string.Empty;
            if (!string.IsNullOrEmpty(crf) && string.IsNullOrEmpty(pass))
            {
                if (videoEncoding == "h264_nvenc" || videoEncoding == "hevc_nvenc")
                {
                    if (tune != "lossless") crfSettings = $" -cq {crf}";
                }
                else if (videoEncoding == "h264_amf" || videoEncoding == "hevc_amf")
                {
                    crfSettings = $" -quality {crf}";
                }
                else
                {
                    crfSettings = $" -crf {crf}";
                }
            }

            var tuneParameter = string.Empty;
            if (!string.IsNullOrEmpty(tune))
            {
                tuneParameter = $" -tune {tune}";
            }

            outputVideoFileName = $"\"{outputVideoFileName}\"";

            var passSettings = string.Empty;
            if (!string.IsNullOrEmpty(pass) && !string.IsNullOrEmpty(twoPassBitRate))
            {
                passSettings = $" -b:v {twoPassBitRate} -pass {pass}";

                if (!string.IsNullOrEmpty(audioBitRate))
                {
                    passSettings += $" -b:a {audioBitRate}";
                }

                if (pass == "1")
                {
                    var outputType = ClassicBurnIn.GetMuxer(extension);
                    outputVideoFileName = Configuration.IsRunningOnWindows ? $"-f {outputType} NUL" : $"-f {outputType} /dev/null";
                }
            }

            if (!string.IsNullOrEmpty(cutStart))
            {
                cutStart = " " + cutStart.Trim() + " ";
            }
            else
            {
                cutStart = " ";
            }

            if (!string.IsNullOrEmpty(cutEnd))
            {
                cutEnd = " " + cutEnd.Trim() + " ";
            }
            else
            {
                cutEnd = " ";
            }

            // FFmpeg rebases each standalone SUP input to its first packet. Restore its player
            // timestamp before shifting to the output's start, independently of the video seek.
            var imageSubtitleOffset = classicOptions != null && !string.IsNullOrWhiteSpace(classicOptions.ImageSubtitleFileName)
                ? MediaTimeline.ForFile(classicOptions.ImageSubtitleFileName).SourceStartSeconds - outputStartSeconds : 0;
            var filter = ClassicBurnIn.BuildFilter(assaSubtitleFileName, width, height, classicOptions, imageSubtitleOffset, out var extraInputs, out var mappings, out var endArguments);
            if (!string.IsNullOrEmpty(mappings) && string.IsNullOrWhiteSpace(audioCutTrack)) mappings += " -map 0:a:0?";
            if (string.IsNullOrEmpty(mappings) && !string.IsNullOrWhiteSpace(audioCutTrack)) mappings = " -map 0:v:0";
            var containerArguments = ClassicBurnIn.GetContainerArguments(extension);
            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    // Edit lists preserve AAC encoder delay without stretching the first video
                    // sample, which otherwise causes black video playback in Adobe Audition.
                    Arguments = $"-y{cutStart}-i \"{inputVideoFileName}\"{extraInputs}{cutEnd} {filter}{mappings} -g 30 -bf 2 -s {width}x{height} {videoEncodingSettings} {passSettings} {presetSettings} {crfSettings} {pixelFormat} {audioSettings}{tuneParameter}{containerArguments}{endArguments} {outputVideoFileName}".TrimStart(),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(assaSubtitleFileName) ?? string.Empty,
                }
            };

            processMakeVideo.StartInfo.Arguments = processMakeVideo.StartInfo.Arguments.Trim();
            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);
            return processMakeVideo;
        }

        private static Process GetFFmpegProcess(string imageFileName, string outputFileName, int videoWidth, int videoHeight, int seconds, decimal frameRate, bool addTimeCode = false, string addTimeColor = "white")
        {
            var drawText = MakeDrawText(addTimeCode, frameRate, addTimeColor);

            return new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-t {seconds} -loop 1 -r {frameRate.ToString(CultureInfo.InvariantCulture)} -i \"{imageFileName}\" -c:v libx264 -tune stillimage -shortest -s {videoWidth}x{videoHeight}{drawText} \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
        }

        private static Process GetFFmpegProcess(Color color, string outputFileName, int videoWidth, int videoHeight, int seconds, decimal frameRate, bool addTimeCode = false, string addTimeColor = "white")
        {
            if (videoWidth % 2 == 1)
            {
                videoWidth++;
            }

            if (videoHeight % 2 == 1)
            {
                videoHeight++;
            }

            var htmlColor = $"#{(color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2")).ToUpperInvariant()}";

            var drawText = MakeDrawText(addTimeCode, frameRate, addTimeColor);

            return new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-t {seconds} -f lavfi -i color=c={htmlColor}:r={frameRate.ToString(CultureInfo.InvariantCulture)}:s={videoWidth}x{videoHeight} -c:v libx264 -tune stillimage -shortest -s {videoWidth}x{videoHeight}{drawText} \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
        }

        private static string MakeDrawText(bool addTimeCode, decimal frameRate, string addTimeColor)
        {
            var drawText = string.Empty;
            if (addTimeCode)
            {
                drawText = $" -vf \"drawtext=timecode='00\\:00\\:00\\:00':r={frameRate.ToString(CultureInfo.InvariantCulture)}:x=10:y=10:fontsize=34:fontcolor={addTimeColor}\"";
            }

            return drawText;
        }

        public static string GetScreenShot(string inputFileName, string timeCode, string colorMatrix = "")
        {
            var outputFileName = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.png");
            var vfMatrix = string.Empty;
            if (!string.IsNullOrEmpty(colorMatrix))
            {
                vfMatrix = $"-vf colormatrix={colorMatrix}";
            }

            var process = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-ss {MediaTimeline.ForFile(inputFileName).ToFfmpeg(TimeSpan.Parse(timeCode, CultureInfo.InvariantCulture).TotalSeconds).ToString(CultureInfo.InvariantCulture)} -i \"{inputFileName}\" {vfMatrix} -frames:v 1 -q:v 2 \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            process.WaitForExit();
            return outputFileName;
        }

        public static string[] GetScreenShotsForEachFrame(string videoFileName, string outputFolder)
        {
            Directory.CreateDirectory(outputFolder);
            var outputFileName = Path.Combine(outputFolder, "image%05d.png");
            var process = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-i \"{videoFileName}\" -vf \"select=1\" -fps_mode vfr \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            process.WaitForExit();

            System.Threading.Thread.Sleep(100);

            return Directory.GetFiles(outputFolder, "*.png").OrderBy(p => p).ToArray();
        }

        private static string GetFfmpegLocation()
        {
            var ffmpegLocation = Configuration.Settings.General.FFmpegLocation;
            if (!Configuration.IsRunningOnWindows && (string.IsNullOrEmpty(ffmpegLocation) || !File.Exists(ffmpegLocation)))
            {
                ffmpegLocation = "ffmpeg";
            }

            return ffmpegLocation;
        }

        public static Process GenerateSoftCodedVideoFile(string inputVideoFileName, List<VideoPreviewGeneratorSub> softSubs, List<VideoPreviewGeneratorSub> softSubsToDelete, string outputVideoFileName, DataReceivedEventHandler outputHandler)
        {
            var mp4 = outputVideoFileName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);
            var webm = outputVideoFileName.EndsWith(".webm", StringComparison.OrdinalIgnoreCase);
            var tracks = softSubs.Where(s => !softSubsToDelete.Contains(s)).ToList();
            var args = new List<string> { $"-fflags +genpts -i \"{inputVideoFileName}\"" };
            foreach (var track in tracks.Where(s => s.IsNew))
            {
                args.Add($"-i \"{track.FileName}\"");
            }

            args.Add("-map 0:V -map 0:a?");
            if (!mp4 && !webm)
            {
                args.Add("-map 0:t?");
            }

            var input = 1;
            foreach (var track in tracks)
            {
                args.Add(track.IsNew ? $"-map {input++}:s:0" : $"-map 0:s:{track.SourceSubtitleIndex}");
            }

            args.Add("-c copy");
            if (mp4 || webm)
            {
                args.Add(mp4 ? "-c:s mov_text" : "-c:s webvtt");
            }

            for (var i = 0; i < tracks.Count; i++)
            {
                var track = tracks[i];
                if (!mp4 && !webm && !track.IsNew && inputVideoFileName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add($"-c:s:{i} srt");
                }

                var language = (track.Language ?? "").Split('-', '_')[0].ToLowerInvariant();
                if (language.Length == 2)
                {
                    language = Iso639Dash2LanguageCode.GetThreeLetterCodeFromTwoLetterCode(language);
                }

                if (string.IsNullOrEmpty(language) || language.Length != 3 || !language.All(char.IsLetter))
                {
                    language = "und";
                }

                args.Add($"-metadata:s:s:{i} language={language}");
                var title = (track.Title ?? "").Replace("\\", "_").Replace("\"", "'").Replace('\r', ' ').Replace('\n', ' ');
                args.Add($"-metadata:s:s:{i} title=\"{title}\"");
                if (mp4)
                {
                    args.Add($"-metadata:s:s:{i} handler_name=\"{title}\"");
                }

                var flags = track.IsDefault ? (track.IsForced ? "default+forced" : "default") : (track.IsForced ? "forced" : "0");
                args.Add($"-disposition:s:{i} {flags}");
            }

            args.Add($"\"{outputVideoFileName}\"");
            var process = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = string.Join(" ", args),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            };
            SetupDataReceiveHandler(outputHandler, process);
            return process;
        }

        private static readonly object RubberbandLock = new();
        private static (string Path, long LastWrite) _rubberbandKey;
        private static Task<bool> _rubberbandAvailable;

        public static Task<bool> IsRubberbandAvailableAsync()
        {
            var path = GetFfmpegLocation();
            if (!File.Exists(path))
            {
                return Task.FromResult(false);
            }

            var key = (Path: Path.GetFullPath(path), LastWrite: File.GetLastWriteTimeUtc(path).Ticks);
            lock (RubberbandLock)
            {
                if (_rubberbandAvailable == null || _rubberbandKey != key)
                {
                    _rubberbandKey = key;
                    _rubberbandAvailable = Task.Run(() => ProbeRubberband(key.Path));
                }

                return _rubberbandAvailable;
            }
        }

        private static bool ProbeRubberband(string path)
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo(path, "-hide_banner -filters")
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                });
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(5000))
                {
                    process.Kill();
                    return false;
                }

                error.GetAwaiter().GetResult();
                return process.ExitCode == 0 && output.GetAwaiter().GetResult().SplitToLines().Any(line =>
                {
                    var columns = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    return columns.Length > 2 && columns[1] == "rubberband";
                });
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidOperationException ||
                exception is System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }

        public static Process ChangeSpeed(string inputFileName, string outputFileName, float inputSpeed, DataReceivedEventHandler dataReceivedHandler = null, bool rubberband = false)
        {
            var speed = Math.Max(0.5f, inputSpeed);
            speed = Math.Min(100, speed);
            speed = (float)Math.Round(speed, 3, MidpointRounding.AwayFromZero);
            var filter = (rubberband ? "rubberband=tempo=" : "atempo=") + speed.ToString(CultureInfo.InvariantCulture);

            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-nostdin -i \"{inputFileName}\" -filter:a \"{filter}\" \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);

            return processMakeVideo;
        }

        public static Process TrimSilenceStartAndEnd(string inputFileName, string outputFileName, DataReceivedEventHandler dataReceivedHandler = null)
            => TrimSilenceStartAndEnd(inputFileName, outputFileName, 0.01, dataReceivedHandler);

        public static Process TrimSilenceStartAndEnd(string inputFileName, string outputFileName, double silenceThreshold, DataReceivedEventHandler dataReceivedHandler = null)
        {
            // Stable v5.2.0: preserve speech at the edges; trim only detected silence.
            var threshold = Math.Max(0.000001, Math.Min(1, silenceThreshold)).ToString("0.########", CultureInfo.InvariantCulture);
            var silenceRemove = "silenceremove=start_periods=1:start_silence=0.1:start_threshold=" + threshold;
            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-nostdin -y -i \"{inputFileName}\" -af \"areverse,{silenceRemove},areverse,{silenceRemove}\" \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);

            return processMakeVideo;
        }

        public static Process AddAudioTrack(string inputFileName, string audioFileName, string outputFileName, string audioEncoding, bool? stereo, DataReceivedEventHandler dataReceivedHandler = null)
        {
            var containerArguments=ClassicBurnIn.GetContainerArguments(Path.GetExtension(outputFileName).ToLowerInvariant());
            var audioEncodingString = !string.IsNullOrEmpty(audioEncoding) ? "-c:a " + audioEncoding + " " : "-c:a copy ";
            var stereoString = stereo == true ? "-ac 2 " : string.Empty;

            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-nostdin -y -i \"{inputFileName}\" -i \"{audioFileName}\" -c:v copy -map 0:v:0 -map 1:a:0 {audioEncodingString}{stereoString}{containerArguments} \"{outputFileName}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);

            return processMakeVideo;
        }

        public static Process AddVoiceOver(string inputFileName, string audioFileName, string outputFileName, string audioEncoding, bool? stereo, DataReceivedEventHandler dataReceivedHandler = null)
        {
            var containerArguments=ClassicBurnIn.GetContainerArguments(Path.GetExtension(outputFileName).ToLowerInvariant());
            var audioEncodingString = !string.IsNullOrEmpty(audioEncoding) ? "-c:a " + audioEncoding + " " : "-c:a copy ";
            var stereoString = stereo == true ? "-ac 2 " : string.Empty;
            int attack = 50;
            int release = 500;
            float threshold = 0.01f;
            string strthreshold = threshold.ToString("F2").Replace(",", ".");
            int ratio = 5;

            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-nostdin -y -i \"{inputFileName}\" -i \"{audioFileName}\" -filter_complex \"[1:a]asplit=2[sc][mix];[0:a]apad[bg_padded];[bg_padded][sc]sidechaincompress=threshold={strthreshold}:ratio={ratio}:attack={attack}:release={release}[bg];[bg][mix]amerge=inputs=2,pan=stereo|c0<c0+c2|c1<c1+c3[final]\" -map 0:v -map [final] -c:v copy -c:a aac -b:a 192k {containerArguments} \"{outputFileName}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            return processMakeVideo;
        }

        public static Process ConvertFormat(string inputFileName, string outputFileName, DataReceivedEventHandler dataReceivedHandler = null)
        {
            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-i \"{inputFileName}\" \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);

            return processMakeVideo;
        }

        public static Process ConvertToAc2(string inputFileName, string outputFileName, DataReceivedEventHandler dataReceivedHandler = null)
        {
            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $"-i \"{inputFileName}\" -ac 2 \"{outputFileName}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);

            return processMakeVideo;
        }

        public static Process GenerateTransparentVideoFile(string assaSubtitleFileName, string outputVideoFileName, int width, int height, string frameRate, string timeCode, DataReceivedEventHandler dataReceivedHandler)
        {
            if (width % 2 == 1)
            {
                width++;
            }

            if (height % 2 == 1)
            {
                height++;
            }

            outputVideoFileName = $"\"{outputVideoFileName}\"";

            var processMakeVideo = new Process
            {
                StartInfo =
                {
                    FileName = GetFfmpegLocation(),
                    Arguments = $" -y -f lavfi -i \"color=c=black@0.0:s={width}x{height}:r={frameRate}:d={timeCode},format=rgba,subtitles=f={Path.GetFileName(assaSubtitleFileName)}:alpha=1\" -c:v prores_ks -profile:v 4444 -pix_fmt yuva444p10le {outputVideoFileName}".TrimStart(),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(assaSubtitleFileName) ?? string.Empty,
                }
            };

            processMakeVideo.StartInfo.Arguments = processMakeVideo.StartInfo.Arguments.Trim();
            SetupDataReceiveHandler(dataReceivedHandler, processMakeVideo);
            return processMakeVideo;
        }
    }
}
