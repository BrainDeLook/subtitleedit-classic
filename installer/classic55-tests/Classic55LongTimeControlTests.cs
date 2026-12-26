using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests
{
    public class Classic55LongTimeControlTests : IDisposable
    {
        private readonly double _limit = NikseTimeUpDown.MaxInputTotalMilliseconds;
        private readonly bool _absolute = Configuration.Settings.General.UseAbsoluteFrameNumbers;
        private readonly bool _frames = Configuration.Settings.General.UseTimeFormatHHMMSSFF;
        private readonly bool _store = Configuration.Settings.General.StoreTimesOnVideoFrames;
        private readonly double _fps = Configuration.Settings.General.CurrentFrameRate;
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "long-times-" + Guid.NewGuid().ToString("N"));
        public Classic55LongTimeControlTests()
        {
            NikseTimeUpDown.MaxInputTotalMilliseconds = TimeCode.MaxSupportedTotalMilliseconds;
            Configuration.Settings.General.UseAbsoluteFrameNumbers = false;
            Configuration.Settings.General.UseTimeFormatHHMMSSFF = false;
            Configuration.Settings.General.StoreTimesOnVideoFrames = false;
            Configuration.Settings.General.CurrentFrameRate = 25;
            Directory.CreateDirectory(_folder);
        }
        [Theory]
        [InlineData(123)] [InlineData(9999)]
        public void AllFiveTextFormatsRoundTripLargeHourStartAndEnd(int hours)
        {
            var start = new TimeCode(hours, 1, 2, 400).TotalMilliseconds;
            foreach (var format in new SubtitleFormat[] { new SubRip(), new WebVTT(), new TimedText10(), new SubStationAlpha(), new AdvancedSubStationAlpha() })
            {
                var source = new Subtitle(); source.Paragraphs.Add(new Paragraph("Long cue", start, start + 1000));
                var loaded = new Subtitle(); format.LoadSubtitle(loaded, format.ToText(source, "fixture").SplitToLines(), null);
                Assert.Single(loaded.Paragraphs);
                Assert.Equal(start, loaded.Paragraphs[0].StartTime.TotalMilliseconds, 0.01);
                Assert.Equal(start + 1000, loaded.Paragraphs[0].EndTime.TotalMilliseconds, 0.01);
            }
        }
        [Theory]
        [InlineData("123:04:05,678", 443045678d)]
        [InlineData("9999:59:59,999", 35999999999d)]
        [InlineData("35999999999", 35999999999d)]
        [InlineData("-123:04:05.678", -443045678d)]
        [InlineData("01:02,3", 62300d)]
        [InlineData("00:00:05,123\r\n9999:00:00,000", 5123d)]
        public void LongTimePasteSurvivesCommit(string text, double expected)
        {
            using (var control = new NikseTimeUpDown())
            {
                control.TimeCode = new TimeCode(1000);
                Assert.True(control.TryPasteTime(text));
                Assert.Equal(expected, control.TimeCode.TotalMilliseconds);
                typeof(NikseTimeUpDown).GetMethod("AddValue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(control, new object[] { 0m });
                Assert.Equal(expected, control.TimeCode.TotalMilliseconds);
                Assert.Equal(Math.Max(2, Math.Abs(new TimeCode(expected).Hours).ToString(CultureInfo.InvariantCulture).Length), control.MaskedTextBox.Mask.TrimStart('-').IndexOf(':'));
            }
        }
        [Theory]
        [InlineData("36000000000")] [InlineData("10000:00:00,000")] [InlineData("999999999:0:0,0")]
        [InlineData("123:60:00,000")] [InlineData("123:00:60,000")] [InlineData("hello")] [InlineData("١٢٣:00:00,000")]
        public void InvalidClipboardDoesNotAlterTime(string text)
        {
            using (var control = new NikseTimeUpDown())
            {
                control.TimeCode = new TimeCode(1000); Assert.False(control.TryPasteTime(text)); Assert.Equal(1000d, control.TimeCode.TotalMilliseconds);
            }
        }
        [Fact]
        public void NormalClocksKeepClassicWidthAndExpandOnlyWhileEditing()
        {
            using (var control = new NikseTimeUpDown())
            {
                control.TimeCode = new TimeCode(1000);
                Assert.Equal("00:00:00.000", control.MaskedTextBox.Mask);
                typeof(Control).GetMethod("OnGotFocus", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(control.MaskedTextBox, new object[] { EventArgs.Empty });
                Assert.Equal("0000:00:00.000", control.MaskedTextBox.Mask);
                typeof(Control).GetMethod("OnLostFocus", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(control.MaskedTextBox, new object[] { EventArgs.Empty });
                Assert.Equal("00:00:00.000", control.MaskedTextBox.Mask);
                Assert.Equal(1000d, control.TimeCode.TotalMilliseconds);
            }
        }
        [Theory]
        [InlineData(false)] [InlineData(true)]
        public void NegativeClockCommitAppliesVideoOffsetAfterSign(bool frames)
        {
            var offset = Configuration.Settings.General.CurrentVideoOffsetInMs;
            Configuration.Settings.General.CurrentVideoOffsetInMs = 1500;
            Configuration.Settings.General.UseTimeFormatHHMMSSFF = frames;
            try
            {
                using (var control = new NikseTimeUpDown { UseVideoOffset = true })
                {
                    Assert.True(control.TryPasteTime(frames ? "-123:04:05:10" : "-123:04:05,400"));
                    var expected = -new TimeCode(123, 4, 5, 400).TotalMilliseconds - 1500;
                    Assert.Equal(expected, control.TimeCode.TotalMilliseconds);
                    typeof(NikseTimeUpDown).GetMethod("AddValue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(control, new object[] { 0m });
                    Assert.Equal(expected, control.TimeCode.TotalMilliseconds);
                }
            }
            finally { Configuration.Settings.General.CurrentVideoOffsetInMs = offset; }
        }
        [Fact]
        public void LimitedFormatRejectsLargeInputWithoutDiscardingLoadedLongValue()
        {
            using (var control = new NikseTimeUpDown())
            {
                control.TimeCode = new TimeCode(443045678);
                NikseTimeUpDown.MaxInputTotalMilliseconds = new Ebu().MaxTimeCodeTotalMilliseconds;
                Assert.False(control.TryPasteTime("123:04:05,678"));
                Assert.Equal(443045678d, control.TimeCode.TotalMilliseconds);
                control.TimeCode = new TimeCode(TimeCode.MaxTimeTotalMilliseconds);
                Assert.Equal("", control.MaskedTextBox.Text.Trim(' ', ':', '.', ','));
                Assert.True(control.TimeCode.IsMaxTime);
            }
        }
        [Fact]
        public void LongFrameNumbersAndExactFrameClockKeepTheirRange()
        {
            var time = new TimeCode(9999, 1, 2, 400).TotalMilliseconds;
            Configuration.Settings.General.CurrentFrameRate = 60;
            Configuration.Settings.General.UseAbsoluteFrameNumbers = true;
            using (var control = new NikseTimeUpDown())
            {
                var frame = FrameNumberTime.FromMillisecondsLong(time);
                Assert.True(frame > int.MaxValue);
                Assert.True(control.TryPasteTime(frame.ToString(CultureInfo.InvariantCulture)));
                Assert.Equal(time, control.TimeCode.TotalMilliseconds, 1);
                Assert.Equal(frame.ToString(CultureInfo.InvariantCulture), new TimeCode(time).ToDisplayString());
            }
            Configuration.Settings.General.UseAbsoluteFrameNumbers = false;
            Configuration.Settings.General.UseTimeFormatHHMMSSFF = true;
            Configuration.Settings.General.StoreTimesOnVideoFrames = true;
            using (var control = new NikseTimeUpDown())
            {
                Assert.True(control.TryPasteTime("9999:01:02:24"));
                Assert.Equal(time, control.TimeCode.TotalMilliseconds, 1);
                Assert.Equal("9999:01:02:24", control.MaskedTextBox.Text);
            }
        }
        [Theory]
        [InlineData(25d, false)] [InlineData(25d, true)]
        [InlineData(60d, false)] [InlineData(60d, true)]
        public void FinalFrameNeverCarriesPastTheSupportedClock(double frameRate, bool storeFrames)
        {
            Configuration.Settings.General.CurrentFrameRate = frameRate;
            Configuration.Settings.General.UseTimeFormatHHMMSSFF = true;
            Configuration.Settings.General.StoreTimesOnVideoFrames = storeFrames;
            var time = new TimeCode(TimeCode.MaxSupportedTotalMilliseconds);
            var expected = "9999:59:59:" + ((int)frameRate - 1).ToString("00", CultureInfo.InvariantCulture);
            Assert.Equal(expected, time.ToHHMMSSFF());
            Assert.Equal("9999:59:59;" + ((int)frameRate - 1).ToString("00", CultureInfo.InvariantCulture), time.ToHHMMSSFFDropFrame());
            Assert.Equal("9999:59:59", time.ToHHMMSS());
            using (var control = new NikseTimeUpDown())
            {
                control.TimeCode = time;
                Assert.Equal(expected, control.MaskedTextBox.Text);
                typeof(NikseTimeUpDown).GetMethod("AddValue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(control, new object[] { 0m });
                Assert.True(control.TimeCode.TotalMilliseconds > TimeCode.MaxSupportedTotalMilliseconds - 1000);
                Assert.True(control.TimeCode.TotalMilliseconds <= TimeCode.MaxSupportedTotalMilliseconds);
                Assert.Equal(expected, control.MaskedTextBox.Text);
            }
            Assert.Equal("00:01:00:00", new TimeCode(59999).ToHHMMSSFF());
        }
        [Fact]
        public void FinalCentisecondDoesNotTurnIntoZeroWhenSaved()
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("Final cue", TimeCode.MaxSupportedTotalMilliseconds - 1000, TimeCode.MaxSupportedTotalMilliseconds));
            var ass = new AdvancedSubStationAlpha();
            var text = ass.ToText(subtitle, "fixture");
            Assert.Contains("9999:59:59.99", text);
            var loaded = new Subtitle(); ass.LoadSubtitle(loaded, text.SplitToLines(), null);
            Assert.Single(loaded.Paragraphs);
            Assert.Equal(TimeCode.MaxSupportedTotalMilliseconds - 9, loaded.Paragraphs[0].EndTime.TotalMilliseconds);
            var method = typeof(TimedText10).GetMethod("ConvertToTimeString", BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(TimeCode), typeof(string) }, null);
            Assert.Equal("9999:59:59.99", (string)method.Invoke(null, new object[] { new TimeCode(TimeCode.MaxSupportedTotalMilliseconds), "hh:mm:ss.ms-two-digits" }));
            Assert.Equal("00:01:00.00", (string)method.Invoke(null, new object[] { new TimeCode(59999), "hh:mm:ss.ms-two-digits" }));
        }
        [Fact]
        public void LargeHourSetterReplacesHoursInsteadOfAddingExistingDays()
        {
            var time = new TimeCode(123, 4, 5, 678); time.Hours = 9999;
            Assert.Equal("9999:04:05,678", time.ToString());
        }
        [Fact]
        public void TimeLimitValidationNamesRowsAndAcceptsSentinel()
        {
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("Untimed", TimeCode.MaxTimeTotalMilliseconds, TimeCode.MaxTimeTotalMilliseconds));
            Assert.Equal("", ClassicFormatSaveValidation.TimeCodeError(subtitle, new Ebu()));
            subtitle.Paragraphs.Add(new Paragraph("Late", 443045678, 443046678));
            Assert.Contains("Cues: 2", ClassicFormatSaveValidation.TimeCodeError(subtitle, new Ebu()));
            Assert.Equal("", ClassicFormatSaveValidation.TimeCodeError(subtitle, new SubRip()));
        }
        [Theory]
        [InlineData("EBU STL")] [InlineData("pac")] [InlineData("MicroDVD")]
        public void LegacyBatchRejectsLargeTimesBeforeOpeningAnyOutput(string target)
        {
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("Late", 443045678, 443046678));
            var method = typeof(NikseTimeUpDown).Assembly.GetType("Nikse.SubtitleEdit.Logic.CommandLineConvert.CommandLineConverter").GetMethod("BatchConvertSave", BindingFlags.Static | BindingFlags.NonPublic);
            var parameters = method.GetParameters();
            var values = parameters.Select(p => p.ParameterType.IsByRef ? Activator.CreateInstance(p.ParameterType.GetElementType()) : p.HasDefaultValue ? Type.Missing : null).ToArray();
            var required = new Dictionary<string, object> {
                { "targetFormat", target }, { "offset", TimeSpan.Zero }, { "targetEncoding", new TextEncoding(Encoding.UTF8, TextEncoding.Utf8WithoutBom) },
                { "outputFolder", _folder }, { "targetFileName", "" }, { "count", 1 }, { "formats", SubtitleFormat.AllSubtitleFormats.ToList() },
                { "fileName", Path.Combine(_folder, "input.srt") }, { "sub", subtitle }, { "format", new SubRip() }, { "overwrite", false }, { "pacCodePage", -1 }
            };
            for (var i = 0; i < parameters.Length; i++) if (required.TryGetValue(parameters[i].Name, out var value)) values[i] = value;
            var exception = Assert.Throws<TargetInvocationException>(() => method.Invoke(null, values));
            Assert.IsAssignableFrom<InvalidDataException>(exception.InnerException);
            Assert.Contains("time codes exceed", exception.InnerException.Message);
            Assert.Empty(Directory.GetFiles(_folder));
        }
        [Fact]
        public void ConsoleDoesNotWriteLimitedFormatAndPreservesExtendedSubRip()
        {
            var input = Path.Combine(_folder, "source.srt");
            File.WriteAllText(input, "1\n9999:01:02,400 --> 9999:01:03,400\nLate cue\n");
            var output = Path.Combine(_folder, "output"); Directory.CreateDirectory(output);
            Func<string, int> run = format =>
            {
                var args = new[] { input, format, "--output-folder:" + output, "--json" };
                using (var process = Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "seconv.exe"), string.Join(" ", args.Select(ClassicSpeechRunner.Quote))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true }))
                {
                    var stdout = process.StandardOutput.ReadToEnd(); var stderr = process.StandardError.ReadToEnd();
                    Assert.True(process.WaitForExit(10000)); return process.ExitCode;
                }
            };
            Assert.NotEqual(0, run("MicroDVD")); Assert.Empty(Directory.GetFiles(output));
            Assert.Equal(0, run("SubRip"));
            Assert.Contains("9999:01:02,400", File.ReadAllText(Directory.GetFiles(output, "*.srt").Single()));
        }
        public void Dispose()
        {
            NikseTimeUpDown.MaxInputTotalMilliseconds = _limit;
            Configuration.Settings.General.UseAbsoluteFrameNumbers = _absolute;
            Configuration.Settings.General.UseTimeFormatHHMMSSFF = _frames;
            Configuration.Settings.General.StoreTimesOnVideoFrames = _store;
            Configuration.Settings.General.CurrentFrameRate = _fps;
            Directory.Delete(_folder, true);
        }
    }
}
