using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Assa;
using Nikse.SubtitleEdit.Forms.AudioToText;
using Nikse.SubtitleEdit.Forms.Options;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests
{
    public sealed class Classic55Beta9UiTests : IDisposable
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta9-ui-" + Guid.NewGuid().ToString("N"));
        private readonly string _speechSettings = Path.Combine(ClassicSpeechCatalog.Root, "settings.json");
        private readonly string _speechPrevious;
        private readonly string _language = Configuration.Settings.General.Language;
        private readonly Language _translation = LanguageSettings.Current;
        private readonly bool _prompt = Configuration.Settings.General.PromptDeleteLines;

        public Classic55Beta9UiTests()
        {
            Directory.CreateDirectory(_folder);
            if (File.Exists(_speechSettings)) _speechPrevious = File.ReadAllText(_speechSettings);
            Configuration.Settings.General.Language = "en-US";
            LanguageSettings.Current = new Language();
        }

        public void Dispose()
        {
            if (_speechPrevious != null) File.WriteAllText(_speechSettings, _speechPrevious);
            else if (File.Exists(_speechSettings)) File.Delete(_speechSettings);
            Configuration.Settings.General.Language = _language;
            LanguageSettings.Current = _translation;
            Configuration.Settings.General.PromptDeleteLines = _prompt;
            Directory.Delete(_folder, true);
        }

        [Theory]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData("file:///C:/movie.mkv", false)]
        [InlineData("ftp://example.com/movie.mkv", false)]
        [InlineData("https://example.com/watch?v=123", true)]
        [InlineData("  http://example.com/movie.mkv  ", true)]
        public void UrlActionsRequireAnHttpUrl(string value, bool valid)
        {
            using (var dialog = new ClassicOpenVideoUrl())
            {
                var url = dialog.Controls.Find("classicVideoUrl", true).OfType<TextBox>().Single();
                url.Text = value;
                Assert.Equal(valid, dialog.Controls.Find("classicUrlOpenOnline", true).Single().Enabled);
                Assert.Equal(valid, dialog.Controls.Find("classicUrlDownloadAndOpen", true).Single().Enabled);
                var video = (CheckBox)dialog.Controls.Find("classicUrlDownloadVideo", true).Single();
                var subtitles = (CheckBox)dialog.Controls.Find("classicUrlDownloadSubtitles", true).Single();
                video.Checked = subtitles.Checked = false;
                Assert.False(dialog.Controls.Find("classicUrlDownloadAndOpen", true).Single().Enabled);
                Assert.Equal(valid, dialog.Controls.Find("classicUrlOpenOnline", true).Single().Enabled);
            }
        }

        [Fact]
        public void UrlArgumentsMergeSeparateStreamsWithConfiguredFfmpegAndRespectSubtitleOnly()
        {
            var uri = new Uri("https://example.com/watch?v=123&lang=ja");
            var all = ClassicUrlDownload.Arguments(uri, @"C:\Output directory\media.%(ext)s", @"C:\FFmpeg directory\ffmpeg.exe", true, true, true, ClassicCookieBrowser.Firefox);
            Assert.Contains("--merge-output-format", all); Assert.Contains("--remux-video", all);
            Assert.Contains(ClassicMediaJobs.Q(@"C:\FFmpeg directory\ffmpeg.exe"), all);
            Assert.Contains("--write-subs", all); Assert.Contains("--write-auto-subs", all); Assert.Contains("--convert-subs", all);
            Assert.Contains("firefox", all); Assert.Contains(ClassicMediaJobs.Q(uri.AbsoluteUri), all);
            var subs = ClassicUrlDownload.Arguments(uri, "media.%(ext)s", "ffmpeg.exe", false, true, false, ClassicCookieBrowser.None);
            Assert.Contains("--skip-download", subs); Assert.DoesNotContain("--merge-output-format", subs);
            Assert.DoesNotContain("--write-auto-subs", subs); Assert.DoesNotContain("--cookies-from-browser", subs);
            Assert.Throws<ArgumentException>(() => ClassicUrlDownload.Arguments(uri, "media", "ffmpeg", false, false, false, ClassicCookieBrowser.None));
        }

        [Fact]
        public void DownloadCommitReplacesOnlyChosenVideoAndPrefersConvertedSrtPerLanguage()
        {
            var staging = Directory.CreateDirectory(Path.Combine(_folder, "stage")).FullName;
            var target = Path.Combine(_folder, "movie.mkv"); File.WriteAllText(target, "old video");
            File.WriteAllText(Path.Combine(staging, "media.mkv"), "merged video");
            File.WriteAllText(Path.Combine(staging, "media.en.vtt"), "old subtitle format");
            File.WriteAllText(Path.Combine(staging, "media.en.srt"), "English");
            File.WriteAllText(Path.Combine(staging, "media.ja.srt"), "Japanese");
            var unrelated = Path.Combine(_folder, "unrelated.srt"); File.WriteAllText(unrelated, "keep");
            var result = ClassicUrlDownload.Commit(staging, target, true, true, CancellationToken.None);
            Assert.Equal(target, result.VideoFileName); Assert.Equal("merged video", File.ReadAllText(target));
            Assert.Equal(new[] { Path.Combine(_folder, "movie.en.srt"), Path.Combine(_folder, "movie.ja.srt") }, result.SubtitleFileNames);
            Assert.Equal("English", File.ReadAllText(result.SubtitleFileNames[0]));
            Assert.Equal("Japanese", File.ReadAllText(result.SubtitleFileNames[1]));
            Assert.False(File.Exists(Path.Combine(_folder, "movie.en.vtt"))); Assert.Equal("keep", File.ReadAllText(unrelated));
        }

        [Theory]
        [InlineData("missing")]
        [InlineData("empty")]
        [InlineData("collision")]
        [InlineData("cancelled")]
        public void InvalidOrCancelledDownloadLeavesExistingOutputsUntouched(string scenario)
        {
            var staging = Directory.CreateDirectory(Path.Combine(_folder, "stage")).FullName;
            var target = Path.Combine(_folder, "movie.mkv"); File.WriteAllText(target, "keep video");
            var sidecar = Path.Combine(_folder, "movie.en.srt"); File.WriteAllText(sidecar, "keep subtitle");
            if (scenario != "missing") File.WriteAllText(Path.Combine(staging, "media.mkv"), scenario == "empty" ? "" : "new video");
            if (scenario == "collision") File.WriteAllText(Path.Combine(staging, "media.en.srt"), "new subtitle");
            if (scenario == "cancelled")
                Assert.Throws<OperationCanceledException>(() => ClassicUrlDownload.Commit(staging, target, true, false, new CancellationToken(true)));
            else Assert.Throws<IOException>(() => ClassicUrlDownload.Commit(staging, target, true, true, CancellationToken.None));
            Assert.Equal("keep video", File.ReadAllText(target)); Assert.Equal("keep subtitle", File.ReadAllText(sidecar));
        }

        [Fact]
        public void LaterOutputFailureRollsBackTheAlreadyReplacedVideo()
        {
            var staging = Directory.CreateDirectory(Path.Combine(_folder, "stage")).FullName;
            var target = Path.Combine(_folder, "movie.mkv"); File.WriteAllText(target, "keep video");
            File.WriteAllText(Path.Combine(staging, "media.mkv"), "new video");
            File.WriteAllText(Path.Combine(staging, "media.en.srt"), "new subtitle");
            Directory.CreateDirectory(Path.Combine(_folder, "movie.en.srt"));
            Assert.Throws<IOException>(() => ClassicUrlDownload.Commit(staging, target, true, true, CancellationToken.None));
            Assert.Equal("keep video", File.ReadAllText(target));
            Assert.Equal("new video", File.ReadAllText(Path.Combine(staging, "media.mkv")));
            Assert.Equal("new subtitle", File.ReadAllText(Path.Combine(staging, "media.en.srt")));
            Assert.Empty(Directory.GetFiles(staging, "backup-*"));
        }

        [Fact]
        public void SubtitleOnlyDownloadReturnsSidecarsAndDoesNotRequireAVideo()
        {
            var staging = Directory.CreateDirectory(Path.Combine(_folder, "stage")).FullName;
            File.WriteAllText(Path.Combine(staging, "media.en.srt"), "English");
            var result = ClassicUrlDownload.Commit(staging, Path.Combine(_folder, "movie.srt"), false, true, CancellationToken.None);
            Assert.Null(result.VideoFileName); Assert.Equal("English", File.ReadAllText(Assert.Single(result.SubtitleFileNames)));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("parakeet-tdt-0.6b-v3-q4_k.gguf")]
        [InlineData("parakeet-ultra-q4_k.gguf")]
        public void ParakeetDefaultsToUltraAndKeepsExplicitSavedSelection(string saved)
        {
            var engine = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, "parakeet");
            Assert.Equal("parakeet-ultra-f16.gguf", engine.Models.First().Name);
            var options = new ClassicSpeechOptions { Engine = ClassicSpeechCatalog.Crisp, Backend = "parakeet" };
            if (saved != null) options.LastModels[engine.Name] = saved;
            options.Save();
            using (var dialog = new WhisperAudioToText("", new Subtitle(), 0, null, null))
            {
                var models = (NikseComboBox)typeof(WhisperAudioToText).GetField("comboBoxModels", Private).GetValue(dialog);
                Assert.Equal(saved ?? "parakeet-ultra-f16.gguf", ((SpeechModel)models.SelectedItem).Name);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ActorAndStylePickersShowAnEmptyFilterMessageAndRecover(bool styles)
        {
            var choices = new List<ClassicCueChoice> { new ClassicCueChoice { Name = "Alice", Position = 0 } };
            using (var picker = new ClassicCuePicker(choices, styles, 0, null))
            {
                picker.Show(); Application.DoEvents();
                var filter = (TextBox)typeof(ClassicCuePicker).GetField("_filter", Private).GetValue(picker);
                var note = picker.Controls.Find("classicNoMatches", true).Single();
                filter.Text = "not found"; Application.DoEvents();
                var list = (ListView)typeof(ClassicCuePicker).GetField("_list", Private).GetValue(picker);
                Assert.True(((ClassicCueChoice)Assert.Single(list.Items.Cast<ListViewItem>()).Tag).IsNew);
                Assert.False(note.Visible); // Creating a new actor/style remains an actionable result.
                filter.Text = "no,matching,name"; Application.DoEvents();
                Assert.True(note.Visible);
                filter.Text = "Alice"; Application.DoEvents(); Assert.False(note.Visible);
                picker.Close();
            }
        }

        [Fact]
        public void FontPickerFocusesSearchKeepsFirstMatchAndAcceptsEnter()
        {
            using (var picker = new ClassicFontPicker("font missing on this computer"))
            {
                picker.Show(); Application.DoEvents();
                var filter = (TextBox)typeof(ClassicFontPicker).GetField("_search", Private).GetValue(picker);
                Assert.True(filter.Focused); Assert.NotNull(picker.SelectedFont);
                var current = picker.SelectedFont;
                filter.Text = "font with no matches 12345"; Application.DoEvents();
                Assert.Null(picker.SelectedFont); Assert.True(picker.Controls.Find("classicNoMatches", true).Any(c => c.Visible));
                filter.Text = current; Application.DoEvents(); Assert.Equal(current, picker.SelectedFont);
                Assert.True((bool)typeof(Form).GetMethod("ProcessDialogKey", Private).Invoke(picker, new object[] { Keys.Enter }));
                Assert.Equal(DialogResult.OK, picker.DialogResult); picker.Close();
            }
        }

        [Fact]
        public void FontButtonRetainsItsLayoutCellAndTracksDisabledState()
        {
            using (var form = new Form { ClientSize = new Size(400, 160) })
            {
                var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
                form.Controls.Add(table);
                var font = new NikseComboBox { Name = "font", Dock = DockStyle.Fill, Text = "Arial" };
                table.Controls.Add(font, 0, 1); table.SetColumnSpan(font, 2);
                ClassicPickerUi.FontButton(font); form.Show(); Application.DoEvents();
                var host = font.Parent; var button = host.Controls.OfType<Button>().Single();
                Assert.Equal(1, table.GetRow(host)); Assert.Equal(0, table.GetColumn(host)); Assert.Equal(2, table.GetColumnSpan(host));
                Assert.True(font.Width > 10); Assert.True(font.Right <= button.Left);
                font.Enabled = false; Assert.False(button.Enabled); font.Enabled = true; Assert.True(button.Enabled);
                form.Close();
            }
        }

        [Fact]
        public void ProfilesDeleteRemovesOnlySelectedProfileAndIgnoresModifiedDelete()
        {
            var profiles = new List<RulesProfile> { new RulesProfile { Name = "First" }, new RulesProfile { Name = "Second" } };
            using (var dialog = new SettingsProfile(profiles, "Second"))
            {
                var list = (ListView)typeof(SettingsProfile).GetField("listViewProfiles", Private).GetValue(dialog);
                var handle = list.Handle; list.Items[1].Selected = true;
                typeof(Control).GetMethod("OnKeyDown", Private).Invoke(list, new object[] { new KeyEventArgs(Keys.Shift | Keys.Delete) });
                Assert.Equal(2, dialog.RulesProfiles.Count);
                typeof(Control).GetMethod("OnKeyDown", Private).Invoke(list, new object[] { new KeyEventArgs(Keys.Delete) });
                Assert.Equal("First", Assert.Single(dialog.RulesProfiles).Name);
            }
        }

        [Fact]
        public void YttDeleteRemovesUnusedStyleAndBlocksReferencedSpanPen()
        {
            Configuration.Settings.General.PromptDeleteLines = false;
            var head = new YttHead(); head.Pens.Add(new YttPen { Id = 1 }); head.Pens.Add(new YttPen { Id = 2 });
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("<s p=\"1\">Used</s>", 0, 1000));
            using (var dialog = new ClassicYttStyles(head.ToHeader(), subtitle))
            {
                var list = ((ListBox[])typeof(ClassicYttStyles).GetField("_lists", Private).GetValue(dialog))[0];
                list.SelectedIndex = 1;
                typeof(Control).GetMethod("OnKeyDown", Private).Invoke(list, new object[] { new KeyEventArgs(Keys.Delete) });
                Assert.Equal(1, YttHead.Parse(dialog.Header).Pens.Count);
                using (var timer = new System.Windows.Forms.Timer { Interval = 20 })
                {
                    bool explained = false;
                    timer.Tick += (sender, e) =>
                    {
                        var warning = Application.OpenForms.OfType<Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBoxForm>().FirstOrDefault();
                        if (warning == null) return; explained = true; warning.DialogResult = DialogResult.OK; warning.Close(); timer.Stop();
                    };
                    timer.Start(); typeof(Control).GetMethod("OnKeyDown", Private).Invoke(list, new object[] { new KeyEventArgs(Keys.Delete) }); timer.Stop();
                    Assert.True(explained); Assert.Equal(1, Assert.Single(YttHead.Parse(dialog.Header).Pens).Id);
                }
            }
        }
    }
}
