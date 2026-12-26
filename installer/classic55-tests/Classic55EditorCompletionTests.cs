using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Xml;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Core.Forms;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Assa;
using Nikse.SubtitleEdit.Forms.Options;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55EditorCompletionTests : IDisposable
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "editor55-" + Guid.NewGuid().ToString("N"));
        private readonly string _languageCode = Configuration.Settings.General.Language;
        private readonly Language _language = LanguageSettings.Current;
        private readonly bool _online = Configuration.Settings.WordLists.UseOnlineNames;
        private readonly bool _autoSave = Configuration.Settings.General.AutoSave;
        private readonly bool _startLast = Configuration.Settings.General.StartLoadLastFile;
        private readonly string _editorSettings = File.Exists(ClassicEditor55Settings.FileName) ? File.ReadAllText(ClassicEditor55Settings.FileName) : null;
        private readonly string _lengthStrategy = Configuration.Settings.General.CpsLineLengthStrategy;

        public Classic55EditorCompletionTests()
        {
            Directory.CreateDirectory(_folder);
            Configuration.Settings.General.Language = "en-US"; LanguageSettings.Current = new Language();
            Configuration.Settings.WordLists.UseOnlineNames = false;
            Configuration.Settings.General.AutoSave = false; Configuration.Settings.General.StartLoadLastFile = false;
        }

        public void Dispose()
        {
            Configuration.Settings.General.Language = _languageCode; LanguageSettings.Current = _language;
            Configuration.Settings.WordLists.UseOnlineNames = _online;
            Configuration.Settings.General.AutoSave = _autoSave; Configuration.Settings.General.StartLoadLastFile = _startLast;
            Configuration.Settings.General.CpsLineLengthStrategy = _lengthStrategy;
            if (_editorSettings == null) File.Delete(ClassicEditor55Settings.FileName); else File.WriteAllText(ClassicEditor55Settings.FileName, _editorSettings);
            Directory.Delete(_folder, true);
        }

        [Theory]
        [InlineData("<font color=red>He said \"hello\".</font>", "<font color=\"#123456\">He said \"hello\".</font>")]
        [InlineData("<font face=Arial color='red'>Quote \" stays</font>", "<font face=Arial color=\"#123456\">Quote \" stays</font>")]
        [InlineData("<font face=\"Arial\">Quote \" stays</font>", "<font face=\"Arial\" color=\"#123456\">Quote \" stays</font>")]
        [InlineData("No attributes \"here\"", "<font color=\"#123456\">No attributes \"here\"</font>")]
        [InlineData("<font color=\"#123456\">Same color</font>", "Same color")]
        [InlineData("<font face=\"Arial\" color=\"#123456\">Keep face</font>", "<font face=\"Arial\" color=\"#123456\">Keep face</font>")]
        public void ColorChangeBoundsItsAttributeSearchToTheFontTag(string source, string expected)
        {
            Assert.Equal(expected, ClassicEditorText55.SetFontColor(source, "#123456"));
        }

        [Fact]
        public void BookmarkColorAndMultilineNoteSurviveUndoCopySidecarAndTsv()
        {
            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph("First cue", 1000, 2000) { Number = 1, Bookmark = "One\r\nTwo\t\"quoted\"", BookmarkColor = 2, Forced = true });
            var copy = new Paragraph(source.Paragraphs[0]); Assert.Equal(2, copy.BookmarkColor);
            var file = Path.Combine(_folder, "marks.srt");
            Assert.True(new ClassicSubtitleMarksPersistence(source, file).Save());
            var destination = new Subtitle(); destination.Paragraphs.Add(new Paragraph("Inserted", 100, 900)); destination.Paragraphs.Add(new Paragraph("First cue", 1000, 2000));
            Assert.True(new ClassicSubtitleMarksPersistence(destination, file).Load());
            Assert.Null(destination.Paragraphs[0].Bookmark); Assert.Equal(source.Paragraphs[0].Bookmark, destination.Paragraphs[1].Bookmark);
            Assert.Equal(2, destination.Paragraphs[1].BookmarkColor); Assert.True(destination.Paragraphs[1].Forced);
            var imported = new Subtitle(); imported.Paragraphs.Add(new Paragraph("First cue", 1000, 2000) { Number = 1 });
            Assert.Equal(1, ClassicBookmarksFile.Apply(ClassicBookmarksFile.ToText(source.Paragraphs), imported.Paragraphs));
            Assert.Equal(source.Paragraphs[0].Bookmark.Replace("\t", " "), imported.Paragraphs[0].Bookmark);
            Assert.Equal(2, imported.Paragraphs[0].BookmarkColor);
        }

        [Fact]
        public void OldBookmarkFileDefaultsToFirstColorAndInvalidColorIsNormalizedAtBoundary()
        {
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("Cue", 1000, 2000) { BookmarkColor = 99 });
            var file = Path.Combine(_folder, "old.srt"); File.WriteAllText(file + ".SE.bookmarks", "{\"bookmarks\":[{\"idx\":0,\"txt\":\"Old note\"}]}");
            Assert.True(new ClassicSubtitleMarksPersistence(subtitle, file).Load());
            Assert.Equal("Old note", subtitle.Paragraphs[0].Bookmark); Assert.Equal(0, subtitle.Paragraphs[0].BookmarkColor);
        }

        [Fact]
        public void BookmarkDialogShiftEnterDoesNotSubmitAndFilterFindsWholeNoteOrCue()
        {
            var p = new Paragraph("Japanese 日本語", 1000, 2000) { Number = 1, Bookmark = "First" + Environment.NewLine + "Second", BookmarkColor = 1 };
            using (var editor = new BookmarkAdd(p))
            {
                var text = (TextBox)typeof(BookmarkAdd).GetField("textBoxBookmarkComment", Private).GetValue(editor);
                Assert.True(text.Multiline && text.AcceptsReturn); Assert.Equal(1, editor.BookmarkColor);
                var shift = new KeyEventArgs(Keys.Shift | Keys.Enter);
                typeof(BookmarkAdd).GetMethod("BookmarkAdd_KeyDown", Private).Invoke(editor, new object[] { text, shift });
                Assert.Equal(DialogResult.None, editor.DialogResult); Assert.False(shift.SuppressKeyPress);
                var enter = new KeyEventArgs(Keys.Enter);
                typeof(BookmarkAdd).GetMethod("BookmarkAdd_KeyDown", Private).Invoke(editor, new object[] { text, enter });
                Assert.Equal(DialogResult.OK, editor.DialogResult); Assert.Equal(p.Bookmark, editor.Comment); Assert.True(enter.SuppressKeyPress);
            }
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(p); subtitle.Paragraphs.Add(new Paragraph("Other", 2500, 3000) { Bookmark = "Other note" });
            using (var dialog = new BookmarksGoTo(subtitle))
            {
                var filter = (TextBox)typeof(BookmarksGoTo).GetField("_filter", Private).GetValue(dialog);
                var list = (ListView)typeof(BookmarksGoTo).GetField("listViewBookmarks", Private).GetValue(dialog);
                filter.Text = "Second"; Assert.Equal(1, list.Items.Count); Assert.Same(p, list.Items[0].Tag);
                filter.Text = "日本語"; Assert.Equal(1, list.Items.Count); Assert.Contains("Second", list.Items[0].ToolTipText);
                filter.Text = "missing"; Assert.Equal(0, list.Items.Count);
                filter.Clear(); Assert.Equal(2, list.Items.Count);
            }
        }

        [Fact]
        public void NoBreakOverlayKeepsUserAddsAndRemovalsAfterStockUpgrade()
        {
            var file = Path.Combine(_folder, "pt_NoBreakAfterList.xml");
            var doctor = new NoBreakAfterListFile.Entry("Dr.", false); var keep = new NoBreakAfterListFile.Entry("Sr.", false); var user = new NoBreakAfterListFile.Entry(@"\bCustom\.", true);
            NoBreakAfterListFile.SaveItems(file, new[] { doctor, keep });
            NoBreakAfterListFile.SaveUserChanges(file, new[] { keep, user });
            Assert.Equal(2, NoBreakAfterListFile.LoadItems(file).Count);
            var addedUpstream = new NoBreakAfterListFile.Entry("Dra.", false);
            NoBreakAfterListFile.SaveItems(file, new[] { doctor, keep, addedUpstream });
            var merged = NoBreakAfterListFile.LoadMerged(file);
            Assert.Equal(new[] { keep, addedUpstream, user }, merged);
            NoBreakAfterListFile.PreserveAddedItems(file, new[] { user, new NoBreakAfterListFile.Entry("Old custom", false) });
            Assert.Contains(NoBreakAfterListFile.LoadMerged(file), entry => entry.Text == "Old custom");
            Assert.DoesNotContain(doctor, NoBreakAfterListFile.LoadMerged(file));
        }

        [Theory]
        [InlineData("– [door opens] Hello!\n– Welcome!", "– Hello!\n– Welcome!")]
        [InlineData("— [door opens] Hello!\n— Welcome!", "— Hello!\n— Welcome!")]
        [InlineData("- [door opens] Hello!\n- Welcome!", "- Hello!\n- Welcome!")]
        public void HearingImpairedRemovalPreservesDialogueDashStyle(string input, string expected)
        {
            var settings = new RemoveTextForHISettings(new Subtitle()) { RemoveTextBetweenSquares = true, OnlyIfInSeparateLine = false, RemoveIfAllUppercase = false, RemoveTextBeforeColon = false, RemoveWhereContains = false, RemoveInterjections = false };
            Assert.Equal(expected.Replace("\n", Environment.NewLine), new RemoveTextForHI(settings).RemoveTextFromHearImpaired(input.Replace("\n", Environment.NewLine), "en"));
        }

        [Fact]
        public void GermanUppercaseKeepsTagsAndUsesCapitalSharpS()
        {
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("<i>groß, Straße</i> {\\fnStraße}weiß", 0, 2000));
            new FixCasing("de") { FixMakeUppercase = true, Format = new SubRip() }.Fix(subtitle);
            Assert.Equal("<i>GROẞ, STRAẞE</i> {\\fnStraße}WEIẞ", subtitle.Paragraphs[0].Text);
        }

        [Fact]
        public void CjkStatisticsRetainHalfCharacters()
        {
            Configuration.Settings.General.CpsLineLengthStrategy = "CalcCjk";
            var length = typeof(Statistics).GetMethod("GetSingleLineLength", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.Equal(2.5, (double)length.Invoke(null, new object[] { "日本A" }), 0.001);
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("日本A", 0, 2000));
            using (var stats = new Statistics(subtitle, "fixture.srt", new SubRip()))
                Assert.Contains((2.5).ToString(System.Globalization.CultureInfo.CurrentCulture), (string)typeof(Statistics).GetField("_general", Private).GetValue(stats));
        }

        [Theory]
        [InlineData("x e\u0301cole y", 3, "e\u0301cole")]
        [InlineData("x كِتاب y", 3, "كِتاب")]
        public void RichEditorDoubleClickIncludesCombiningMarks(string source, int caret, string expected)
        {
            using (var text = new AdvancedTextBox())
            {
                text.Text = source; text.SelectionStart = caret;
                var message = Message.Create(text.Handle, 0x0203, IntPtr.Zero, IntPtr.Zero);
                var parameters = new object[] { message };
                typeof(AdvancedTextBox).GetMethod("WndProc", Private).Invoke(text, parameters);
                Assert.Equal(expected, text.SelectedText);
            }
        }

        [Fact]
        public void PreferencesRoundTripAndCorruptColorArrayFallsBack()
        {
            var settings = new ClassicEditor55Settings { ActorEditBox = true, CopyTextBlankLine = false, ThemeForegroundIcons = true };
            settings.BookmarkColors[2] = Color.Purple.ToArgb(); settings.Save();
            var restored = ClassicEditor55Settings.Load();
            Assert.True(restored.ActorEditBox && restored.ThemeForegroundIcons); Assert.False(restored.CopyTextBlankLine); Assert.Equal(Color.Purple.ToArgb(), restored.BookmarkColors[2]);
            File.WriteAllText(ClassicEditor55Settings.FileName, "{\"BookmarkColors\":[0]}");
            Assert.Equal(new ClassicEditor55Settings().BookmarkColors, ClassicEditor55Settings.Load().BookmarkColors);
        }

        [Fact]
        public void UpdatedCatalogContainsNewAndRevisedDictionariesAndKeepsRussian()
        {
            using (var resource = typeof(Main).Assembly.GetManifestResourceStream("Nikse.SubtitleEdit.Resources.HunspellDictionaries.xml.gz"))
            using (var zip = new GZipStream(resource, CompressionMode.Decompress))
            {
                var document = new XmlDocument(); document.Load(zip);
                foreach (var language in new[] { "Kazakh", "Uzbek", "Khmer", "Croatian", "Welsh", "Polish", "Russian" })
                {
                    var dictionary = document.DocumentElement.SelectSingleNode("Dictionary[EnglishName='" + language + "']");
                    Assert.NotNull(dictionary); Assert.NotEmpty(dictionary.SelectNodes("DownloadLink").Cast<XmlNode>().Where(node => node.InnerText.StartsWith("https://", StringComparison.Ordinal)));
                }
            }
        }

        [Fact]
        public void FontPickerUsesActualMultilineCueAndNativeGlyphFallback()
        {
            using (var picker = new ClassicFontPicker("Arial", "日本語" + Environment.NewLine + "Русский"))
            {
                var sample = (Label)typeof(ClassicFontPicker).GetField("_sample", Private).GetValue(picker);
                Assert.False(sample.UseCompatibleTextRendering); Assert.Equal("日本語" + Environment.NewLine + "Русский", sample.Text);
                Assert.NotNull(picker.Controls.Cast<Control>().SelectMany(Flatten).OfType<NumericUpDown>().FirstOrDefault());
            }
        }

        [Fact]
        public void SettingsSearchFindsNestedLabelsAndSavingOnlyNewPreferencesIsNotCanceled()
        {
            new ClassicEditor55Settings().Save();
            using (var main = new Main())
            using (var settings = new Nikse.SubtitleEdit.Forms.Options.Settings(main))
            {
                Assert.Single(settings.Controls.Find("classicQuick_colorToolStripMenuItemSettings", true).OfType<CheckBox>());
                var search = settings.Controls.Find("classicSettingsSearch", true).OfType<TextBox>().Single();
                var results = settings.Controls.Find("classicSettingsSearchResults", true).OfType<ListBox>().Single();
                search.Text = "alignment"; Assert.True(results.Items.Count > 0, "grouped alignment search did not match any setting");
                search.Text = "bookmark color"; Assert.Equal(Paragraph.BookmarkColorCount, results.Items.Count);
                search.Text = "actor"; Assert.Contains(results.Items.Cast<object>(), item => item.ToString().Contains("Actor"));
                var actor = settings.Controls.Find("showActorEditBox", true).OfType<CheckBox>().Single();
                actor.Checked = true;
                var ok = (Button)typeof(Nikse.SubtitleEdit.Forms.Options.Settings).GetField("buttonOK", Private).GetValue(settings);
                typeof(Button).GetMethod("OnClick", Private).Invoke(ok, new object[] { EventArgs.Empty });
                Assert.Equal(DialogResult.OK, settings.DialogResult);
                typeof(Form).GetMethod("OnFormClosing", Private).Invoke(settings, new object[] { new FormClosingEventArgs(CloseReason.UserClosing, false) });
                Assert.True(ClassicEditor55Settings.Load().ActorEditBox, "OK did not persist new Actor preference");
            }
        }

        [Fact]
        public void ActorBoxEditsAllSelectedCuesAndCopyTextRespectsBlankLinePreference()
        {
            new ClassicEditor55Settings { ActorEditBox = true }.Save();
            using (var main = new Main())
            {
                main.StartPosition = FormStartPosition.Manual; main.Location = new Point(-30000, -30000); main.ShowInTaskbar = false;
                var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.HeaderNoStyles, OriginalFormat = new AdvancedSubStationAlpha() };
                subtitle.Paragraphs.Add(new Paragraph("One", 1000, 2000) { Actor = "Alice" });
                subtitle.Paragraphs.Add(new Paragraph("Two", 2500, 3500) { Actor = "Bob" }); subtitle.Renumber();
                typeof(Main).GetField("_subtitle", Private).SetValue(main, subtitle);
                typeof(Main).GetField("_currentSubtitleFormat", Private).SetValue(main, new AdvancedSubStationAlpha());
                var grid = (SubtitleListView)typeof(Main).GetField("SubtitleListview1", Private).GetValue(main);
                typeof(SubtitleListView).GetMethod("Fill", Private, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null).Invoke(grid, new object[] { subtitle, new Subtitle() });
                main.Show(); main.Size = new Size(1600, 1000); Application.DoEvents();
                grid.Items[0].Selected = true; grid.Items[1].Selected = true;
                typeof(Main).GetMethod("RefreshClassicActorEdit", Private).Invoke(main, new object[] { true });
                var actor = (ComboBox)typeof(Main).GetField("_classicActorEdit", Private).GetValue(main);
                Assert.True(actor.Visible, "actor combo hidden: " + main.Size + "; format " + typeof(Main).GetField("_currentSubtitleFormat", Private).GetValue(main)); Assert.Equal("", actor.Text);
                actor.Text = "New actor";
                typeof(Main).GetMethod("CommitClassicActorEdit", Private).Invoke(main, null);
                Assert.All(subtitle.Paragraphs, paragraph => Assert.Equal("New actor", paragraph.Actor));
                Assert.True(subtitle.CanUndo, "actor change did not record Undo");
                var preferences = (ClassicEditor55Settings)typeof(Main).GetField("_classicEditor55", Private).GetValue(main);
                var oldClipboard = Clipboard.GetDataObject();
                try
                {
                    preferences.CopyTextBlankLine = false;
                    typeof(Main).GetMethod("CopyTextFromSelectedLinesToClipboard", Private).Invoke(main, new object[] { false, false });
                    Assert.Equal("One" + Environment.NewLine + "Two", Clipboard.GetText());
                    preferences.CopyTextBlankLine = true;
                    typeof(Main).GetMethod("CopyTextFromSelectedLinesToClipboard", Private).Invoke(main, new object[] { false, false });
                    Assert.Equal("One" + Environment.NewLine + Environment.NewLine + "Two", Clipboard.GetText());
                }
                finally { if (oldClipboard != null) Clipboard.SetDataObject(oldClipboard, true); }
                main.Hide();
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ActorConversionSelectionWorksForActorColumnAndInlineNames(bool inline)
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph(inline ? "[Alice] Hello" : "Hello", 0, 2000) { Actor = inline ? "" : "Alice" });
            subtitle.Paragraphs.Add(new Paragraph(inline ? "[Bob] Hello" : "Hello", 2500, 4500) { Actor = inline ? "" : "Bob" }); subtitle.Renumber();
            using (var dialog = new ConvertActor())
            {
                dialog.Initialize(subtitle, inline ? (SubtitleFormat)new SubRip() : new AdvancedSubStationAlpha());
                var onlyNames = (CheckBox)typeof(ConvertActor).GetField("checkBoxOnlyNames", Private).GetValue(dialog); onlyNames.Checked = false;
                typeof(ConvertActor).GetMethod("ConvertActor_Shown", Private).Invoke(dialog, new object[] { dialog, EventArgs.Empty });
                var list = (ListView)typeof(ConvertActor).GetField("listViewFixes", Private).GetValue(dialog);
                Assert.Equal(2, list.Items.Count);
                Click(dialog.Controls.Find("classicActorSelectNone", true).Single()); Assert.True(list.Items.Cast<ListViewItem>().All(item => !item.Checked));
                var names = (ComboBox)dialog.Controls.Find("classicActorSelection", true).Single(); names.SelectedItem = "Bob";
                Click(dialog.Controls.Find("classicActorSelectName", true).Single());
                Assert.False(list.Items[0].Checked); Assert.True(list.Items[1].Checked);
                Click(dialog.Controls.Find("classicActorSelectInvert", true).Single()); Assert.True(list.Items[0].Checked); Assert.False(list.Items[1].Checked);
                Click(dialog.Controls.Find("classicActorSelectAll", true).Single()); Assert.True(list.Items.Cast<ListViewItem>().All(item => item.Checked));
            }
        }

        private static void Click(Control control) => typeof(Control).GetMethod("OnClick", Private).Invoke(control, new object[] { EventArgs.Empty });

        [Theory]
        [InlineData(false, ClassicEditorHelpTopic55.SyncToAudio)]
        [InlineData(true, ClassicEditorHelpTopic55.SyncToAudio)]
        [InlineData(false, ClassicEditorHelpTopic55.SyncAudioTrack)]
        [InlineData(true, ClassicEditorHelpTopic55.SyncAudioTrack)]
        [InlineData(false, ClassicEditorHelpTopic55.DialogueList)]
        [InlineData(true, ClassicEditorHelpTopic55.DialogueList)]
        public void F1OpensTheSpecificOfflineClassicHelpPage(bool russian, ClassicEditorHelpTopic55 topic)
        {
            Configuration.Settings.General.Language = russian ? "ru-RU" : "en-US";
            using (Form tool = topic == ClassicEditorHelpTopic55.SyncToAudio ? (Form)new ClassicSyncToAudio(new Subtitle(), null, 24) : topic == ClassicEditorHelpTopic55.SyncAudioTrack ? new ClassicSyncAudioTrack("unused.mkv", 0, 0) : new ClassicTableExportForm(new Subtitle()))
            using (var closer = new Timer { Interval = 25 })
            {
                string pageText = null, pageTitle = null;
                closer.Tick += (sender, args) =>
                {
                    var help = Application.OpenForms.OfType<ClassicEditorHelp55>().SingleOrDefault();
                    if (help == null) return;
                    var page = help.Controls.Find("classicFeatureHelpText", true).OfType<RichTextBox>().Single();
                    pageText = page.Text; pageTitle = help.Text;
                    Assert.True(page.ReadOnly); help.Close(); closer.Stop();
                };
                closer.Start();
                var key = new KeyEventArgs(Keys.F1);
                typeof(Form).GetMethod("OnKeyDown", Private).Invoke(tool, new object[] { key });
                closer.Stop(); Assert.True(key.SuppressKeyPress); Assert.NotNull(pageText); Assert.Contains("1.", pageText);
                Assert.Contains(topic == ClassicEditorHelpTopic55.SyncToAudio ? (russian ? "осциллограмму" : "waveform") : topic == ClassicEditorHelpTopic55.SyncAudioTrack ? (russian ? "миллисекундах" : "milliseconds") : (russian ? "столбца" : "column"), pageText);
                Assert.Contains(russian ? (topic == ClassicEditorHelpTopic55.DialogueList ? "реплик" : "Синхронизация") : (topic == ClassicEditorHelpTopic55.DialogueList ? "dialogue" : "Sync"), pageTitle);
            }
        }

        [Fact]
        public void ToolbarThemeColorRestoresBorrowedImagesAndHandlesIconSetReload()
        {
            using (var main = new Main())
            using (var strip = new ToolStrip())
            using (var first = new Bitmap(3, 1))
            using (var replacement = new Bitmap(3, 1))
            {
                first.SetPixel(0, 0, Color.Transparent); first.SetPixel(1, 0, Color.FromArgb(128, 255, 0, 0)); first.SetPixel(2, 0, Color.Red);
                replacement.SetPixel(0, 0, Color.Transparent); replacement.SetPixel(1, 0, Color.FromArgb(128, 0, 0, 255)); replacement.SetPixel(2, 0, Color.Blue);
                var native = new ToolStripButton { Name = "editor55NativeIcon", Image = first };
                var waveform = (ToolStripItem)typeof(Main).GetField("toolStripButtonWaveformPlay", Private).GetValue(main);
                var waveformOriginal = waveform.Image;
                strip.Items.Add(native); main.Controls.Add(strip);
                var preferences = (ClassicEditor55Settings)typeof(Main).GetField("_classicEditor55", Private).GetValue(main);
                var refresh = typeof(Main).GetMethod("RefreshClassicToolbarIconColors55", Private);
                preferences.ThemeForegroundIcons = true; refresh.Invoke(main, null);
                Assert.NotEqual(first, native.Image); Assert.NotEqual(waveformOriginal, waveform.Image);
                var themeColor = (Color)typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Logic.UiUtil").GetProperty("ForeColor", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(null);
                var pixel = ((Bitmap)native.Image).GetPixel(2, 0); Assert.Equal(themeColor.ToArgb(), pixel.ToArgb());
                Assert.InRange(((Bitmap)native.Image).GetPixel(1, 0).A, 127, 129); Assert.Equal(0, ((Bitmap)native.Image).GetPixel(0, 0).A);
                Assert.Equal(Color.Red.ToArgb(), first.GetPixel(2, 0).ToArgb()); // Shared original remains usable.
                native.Image = replacement; refresh.Invoke(main, null);
                Assert.Equal(Color.Blue.ToArgb(), replacement.GetPixel(2, 0).ToArgb());
                preferences.ThemeForegroundIcons = false; refresh.Invoke(main, null);
                Assert.Same(replacement, native.Image); Assert.Same(waveformOriginal, waveform.Image);
                using (var paint = new Bitmap(main.Width, main.Height)) main.DrawToBitmap(paint, main.ClientRectangle);
                Assert.Equal(Color.Red.ToArgb(), first.GetPixel(2, 0).ToArgb());
            }
        }

        [Fact]
        public void ShowColumnMenuUsesTheCurrentNativeHeaderCaption()
        {
            using (var main = new Main())
            {
                var grid = (SubtitleListView)typeof(Main).GetField("SubtitleListview1", Private).GetValue(main);
                grid.ShowActorColumn("Voice (WebVTT)");
                grid.ShowExtraColumn("ASS style");
                using (var menu = new ContextMenuStrip())
                {
                    typeof(Main).GetMethod("PopulateClassicQuickColumns", Private).Invoke(main, new object[] { menu.Items, false });
                    Assert.Equal("Voice (WebVTT)", menu.Items["classicColumn_Actor"].Text);
                    Assert.Equal("ASS style", menu.Items["classicColumn_Extra"].Text);
                }
            }
        }

        private sealed class PlacementDialogA : PositionAndSizeForm
        {
            public void LoadPlacement() => OnLoad(EventArgs.Empty);
            public void SavePlacement() => OnFormClosed(new FormClosedEventArgs(CloseReason.UserClosing));
        }
        private sealed class PlacementDialogB : PositionAndSizeForm
        {
            public void LoadPlacement() => OnLoad(EventArgs.Empty);
        }

        [Fact]
        public void WindowPlacementPersistsAndKeepsUnnamedDialogsIndependent()
        {
            var file = Path.Combine(Configuration.DataDirectory, "ClassicWindowPlacement.json");
            var previous = File.Exists(file) ? File.ReadAllText(file) : null;
            try
            {
                File.Delete(file);
                using (var first = new PlacementDialogA()) { first.Bounds = new Rectangle(47, 83, 640, 440); first.SavePlacement(); }
                using (var second = new PlacementDialogA()) { second.LoadPlacement(); Assert.Equal(new Rectangle(47, 83, 640, 440), second.Bounds); }
                using (var other = new PlacementDialogB()) { other.Bounds = new Rectangle(91, 103, 370, 260); other.LoadPlacement(); Assert.Equal(new Rectangle(91, 103, 370, 260), other.Bounds); }
                using (var disconnected = new PlacementDialogA())
                {
                    disconnected.Bounds = new Rectangle(-50000, -50000, 640, 440); disconnected.SavePlacement();
                }
                using (var restored = new PlacementDialogA()) { restored.LoadPlacement(); Assert.Contains(Screen.AllScreens, screen => screen.WorkingArea.IntersectsWith(restored.Bounds)); }
            }
            finally { if (previous == null) File.Delete(file); else File.WriteAllText(file, previous); }
        }

        [Fact]
        public void SpellCheckEnterChangesTheCurrentWordAndRetainsUndo()
        {
            var showCompleted = Configuration.Settings.Tools.SpellCheckShowCompletedMessage;
            Configuration.Settings.Tools.SpellCheckShowCompletedMessage = false;
            try
            {
                using (var main = new Main())
                using (var spell = new Nikse.SubtitleEdit.Forms.SpellCheck(new SubRip(), null, main))
                {
                    var subtitle = new Subtitle(); var paragraph = new Paragraph("wrng", 0, 2000) { Number = 1 }; subtitle.Paragraphs.Add(paragraph);
                    typeof(Main).GetField("_subtitle", Private).SetValue(main, subtitle);
                    var grid = (SubtitleListView)typeof(Main).GetField("SubtitleListview1", Private).GetValue(main);
                    typeof(SubtitleListView).GetMethod("Fill", Private, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null).Invoke(grid, new object[] { subtitle, new Subtitle() });
                    typeof(Nikse.SubtitleEdit.Forms.SpellCheck).GetField("_mainWindow", Private).SetValue(spell, main);
                    typeof(Nikse.SubtitleEdit.Forms.SpellCheck).GetField("_subtitle", Private).SetValue(spell, subtitle);
                    typeof(Nikse.SubtitleEdit.Forms.SpellCheck).GetField("_currentParagraph", Private).SetValue(spell, paragraph);
                    typeof(Nikse.SubtitleEdit.Forms.SpellCheck).GetField("_currentWord", Private).SetValue(spell, "wrng");
                    var words = typeof(Nikse.SubtitleEdit.Forms.SpellCheck).GetField("_words", Private); words.SetValue(spell, Activator.CreateInstance(words.FieldType));
                    spell.ChangeWord = "wrong";
                    var enter = new KeyEventArgs(Keys.Enter);
                    typeof(Nikse.SubtitleEdit.Forms.SpellCheck).GetMethod("FormSpellCheck_KeyDown", Private).Invoke(spell, new object[] { spell, enter });
                    Assert.Equal("wrong", paragraph.Text); Assert.True(subtitle.CanUndo); Assert.True(enter.SuppressKeyPress);
                    Assert.Equal(FormBorderStyle.Sizable, spell.FormBorderStyle);
                }
            }
            finally { Configuration.Settings.Tools.SpellCheckShowCompletedMessage = showCompleted; }
        }

        private static System.Collections.Generic.IEnumerable<Control> Flatten(Control root)
        {
            yield return root;
            foreach (Control child in root.Controls) foreach (var nested in Flatten(child)) yield return nested;
        }
    }
}
