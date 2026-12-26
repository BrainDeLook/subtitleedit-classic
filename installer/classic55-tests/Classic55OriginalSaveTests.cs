using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.SeMsgBox;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55OriginalSaveTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "original-save55-" + Guid.NewGuid().ToString("N"));
        private readonly string _defaultFormat = Configuration.Settings.General.DefaultSubtitleFormat;
        private readonly bool _autoSave = Configuration.Settings.General.AutoSave;
        private readonly bool _startLoadLastFile = Configuration.Settings.General.StartLoadLastFile;
        private readonly long _videoOffset = Configuration.Settings.General.CurrentVideoOffsetInMs;
        private readonly double _timeInputLimit = NikseTimeUpDown.MaxInputTotalMilliseconds;
        private readonly bool _onlineNames = Configuration.Settings.WordLists.UseOnlineNames;
        private readonly string _languageCode = Configuration.Settings.General.Language;
        private readonly Language _language = LanguageSettings.Current;
        private readonly Timer _dialogWatchdog = new Timer { Interval = 100 };
        private readonly StringBuilder _unexpectedDialogs = new StringBuilder();
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        public Classic55OriginalSaveTests()
        {
            Directory.CreateDirectory(_folder);
            Configuration.Settings.General.DefaultSubtitleFormat = new SubRip().Name;
            Configuration.Settings.General.AutoSave = false;
            Configuration.Settings.General.StartLoadLastFile = false;
            Configuration.Settings.General.CurrentVideoOffsetInMs = 0;
            Configuration.Settings.WordLists.UseOnlineNames = false;
            Configuration.Settings.General.Language = "en-US";
            LanguageSettings.Current = new Language();
            _dialogWatchdog.Tick += (sender, args) =>
            {
                foreach (var dialog in Application.OpenForms.OfType<MessageBoxForm>().ToArray())
                {
                    // A real save with valid UTF-8 and positive times must not need confirmation.
                    var text = (string)typeof(MessageBoxForm).GetField("_text", Private).GetValue(dialog);
                    var diagnostic = "Unexpected dialog: " + dialog.Text + Environment.NewLine + text + Environment.NewLine + Environment.StackTrace;
                    _unexpectedDialogs.AppendLine(diagnostic);
                    Console.Error.WriteLine(diagnostic);
                    dialog.DialogResult = DialogResult.Cancel;
                    dialog.Close();
                }
            };
            _dialogWatchdog.Start();
        }

        public void Dispose()
        {
            _dialogWatchdog.Stop();
            _dialogWatchdog.Dispose();
            Configuration.Settings.General.DefaultSubtitleFormat = _defaultFormat;
            Configuration.Settings.General.AutoSave = _autoSave;
            Configuration.Settings.General.StartLoadLastFile = _startLoadLastFile;
            Configuration.Settings.General.CurrentVideoOffsetInMs = _videoOffset;
            NikseTimeUpDown.MaxInputTotalMilliseconds = _timeInputLimit;
            Configuration.Settings.WordLists.UseOnlineNames = _onlineNames;
            Configuration.Settings.General.Language = _languageCode;
            LanguageSettings.Current = _language;
            Directory.Delete(_folder, true);
        }

        [Theory]
        [InlineData("ass")]
        [InlineData("ttml")]
        public void OriginalSaveAfterSaveAs_RetainsOriginalWriterAndLeavesMainSrtUnchanged(string extension)
        {
            SubtitleFormat selected = extension == "ass" ? (SubtitleFormat)new AdvancedSubStationAlpha() : new TimedText10();
            var mainSubtitle = new Subtitle { OriginalFormat = new SubRip() };
            mainSubtitle.Paragraphs.Add(new Paragraph("Main translation stays SRT.", 1000, 2000));
            var mainFile = Path.Combine(_folder, "translation.srt");
            var mainText = new SubRip().ToText(mainSubtitle, "translation");
            File.WriteAllText(mainFile, mainText, Encoding.UTF8);
            var original = new Subtitle { OriginalFormat = new SubRip() };
            original.Paragraphs.Add(new Paragraph("Original first text.", 1000, 2000));
            var sourceFile = Path.Combine(_folder, "original.srt");
            var sourceText = new SubRip().ToText(original, "original");
            File.WriteAllText(sourceFile, sourceText, Encoding.UTF8);
            var destination = Path.Combine(_folder, "original." + extension);

            using (var main = new Main())
            {
                Assert.True(_unexpectedDialogs.Length == 0, _unexpectedDialogs.ToString());
                typeof(Main).GetField("_subtitle", Private).SetValue(main, mainSubtitle);
                typeof(Main).GetField("_subtitleOriginal", Private).SetValue(main, original);
                typeof(Main).GetField("_fileName", Private).SetValue(main, mainFile);
                typeof(Main).GetField("_subtitleOriginalFileName", Private).SetValue(main, destination);
                typeof(Main).GetField("_disableShowStatus", Private).SetValue(main, true);
                typeof(Main).GetMethod("SetEncoding", Private, null, new[] { typeof(Encoding) }, null).Invoke(main, new object[] { Encoding.UTF8 });
                var save = typeof(Main).GetMethod("SaveOriginalSubtitle", Private);
                var getCurrentFormat = typeof(Main).GetMethod("GetCurrentSubtitleFormat", Private);
                Assert.True(getCurrentFormat.Invoke(main, null) is SubRip);
                Assert.True(original.OriginalFormat is SubRip);

                // The save-as dialog hands its selected writer to this real Main save path.
                var firstSave = (DialogResult)save.Invoke(main, new object[] { selected, null });
                Assert.True(_unexpectedDialogs.Length == 0, _unexpectedDialogs.ToString());
                Assert.Equal(DialogResult.OK, firstSave);
                Assert.Same(selected, original.OriginalFormat);
                var firstLines = File.ReadAllLines(destination).ToList();
                Assert.True(selected.IsMine(firstLines, destination));
                var firstRead = new Subtitle(); selected.LoadSubtitle(firstRead, firstLines, destination);
                Assert.Equal("Original first text.", Assert.Single(firstRead.Paragraphs).Text);

                // A later ordinary save supplies no writer and must use the saved original's format.
                original.Paragraphs[0].Text = "Updated original text after save as.";
                var nextSave = (DialogResult)save.Invoke(main, new object[] { null, null });
                Assert.True(_unexpectedDialogs.Length == 0, _unexpectedDialogs.ToString());
                Assert.Equal(DialogResult.OK, nextSave);
                var updatedLines = File.ReadAllLines(destination).ToList();
                Assert.True(selected.IsMine(updatedLines, destination));
                var updated = new Subtitle(); selected.LoadSubtitle(updated, updatedLines, destination);
                var paragraph = Assert.Single(updated.Paragraphs);
                Assert.Equal(original.Paragraphs[0].Text, paragraph.Text);
                Assert.Equal(1000.0, paragraph.StartTime.TotalMilliseconds, 0.01);
                Assert.Equal(2000.0, paragraph.EndTime.TotalMilliseconds, 0.01);
                Assert.Same(selected, original.OriginalFormat);
                Assert.True(getCurrentFormat.Invoke(main, null) is SubRip);
                Assert.Equal(mainText, File.ReadAllText(mainFile));
                Assert.Equal(sourceText, File.ReadAllText(sourceFile));
                Assert.Equal(destination, (string)typeof(Main).GetField("_subtitleOriginalFileName", Private).GetValue(main));
            }
        }
    }
}
