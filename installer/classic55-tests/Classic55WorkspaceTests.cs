using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public class Classic55WorkspaceTests
    {
        [Fact] public void ProjectPreferences_RoundTripAndReplaceWithoutTouchingOtherProjects()
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "timeline-" + Guid.NewGuid().ToString("N"), "options.json");
            try
            {
                var options = new ClassicTimelineOptions { ShowTracks = true };
                options.ForProject("film.srt", "video.mkv").EmptyWaveform = true;
                options.ForProject("film.srt", "original.srt").AllowOriginalEdit = false;
                options.Save(path);
                options.ForProject("other.srt", "other.mkv").EmptyWaveform = false;
                options.Save(path);
                var loaded = ClassicTimelineOptions.Load(path);
                Assert.True(loaded.ShowTracks);
                Assert.True(loaded.ForProject("FILM.SRT", "VIDEO.MKV").EmptyWaveform);
                Assert.Equal(false, loaded.ForProject("film.srt", "original.srt").AllowOriginalEdit);
                Assert.False(loaded.ForProject("other.srt", "other.mkv").EmptyWaveform);
                Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path), "*.tmp"));
                Assert.Same(loaded.ForProject(null, null), loaded.ForProject("", ""));
            }
            finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path), true); }
        }

        [Fact] public void QualityFix_NeverInvertsOrShortensCueToFitNeighbour()
        {
            var source = new Subtitle();
            var cue = new Paragraph("A long sentence which cannot fit this interval", 1000, 1400);
            source.Paragraphs.Add(cue); source.Paragraphs.Add(new Paragraph("Next", 1450, 2000));
            var issue = new ClassicLineError { Cue = new Paragraph(cue, false), Type = ClassicLineErrorType.ReadingSpeed };
            var proposal = ClassicQualityFix.Propose(source, issue);
            if (proposal != null)
            {
                Assert.True(proposal.DurationTotalMilliseconds > cue.DurationTotalMilliseconds);
                Assert.True(proposal.EndTime.TotalMilliseconds <= 1450 - Configuration.Settings.General.MinimumMillisecondsBetweenLines);
            }
            Assert.Equal(1400.0, cue.EndTime.TotalMilliseconds);
            source.Paragraphs[1].StartTime.TotalMilliseconds = 900;
            issue.Type = ClassicLineErrorType.Overlap;
            Assert.Null(ClassicQualityFix.Propose(source, issue));
            Assert.Equal(1000.0, cue.StartTime.TotalMilliseconds);
        }

        [Fact] public void TrackTimeline_OriginalDragUsesOnlyOriginalCallbackAndReadOnlyIsRespected()
        {
            using (var host = new Form { ClientSize = new Size(1200, 220), ShowInTaskbar = false, Location = new Point(-30000, -30000), StartPosition = FormStartPosition.Manual })
            using (var track = new ClassicTrackTimeline { Dock = DockStyle.Fill })
            {
                var current = new Subtitle(); current.Paragraphs.Add(new Paragraph("Translation", 0, 1600));
                var original = new Subtitle(); original.Paragraphs.Add(new Paragraph("Original", 0, 1600));
                track.Subtitle = current; track.OriginalSubtitle = original;
                host.Controls.Add(track); host.Show(); Application.DoEvents();
                var commits = 0; var originals = 0;
                track.CommitTime = (i, start, end) => commits++;
                track.CommitOriginalTime = (i, start, end) => { originals++; Assert.Equal(0, i); Assert.True(start > 0); Assert.Equal(1.6, end - start, .001); };
                Mouse(track, "OnMouseDown", 170, 64);
                Mouse(track, "OnMouseMove", 195, 64); Mouse(track, "OnMouseUp", 195, 64);
                Assert.Equal(1, originals); Assert.Equal(0, commits);
                track.OriginalReadOnly = true;
                Mouse(track, "OnMouseDown", 170, 64); Mouse(track, "OnMouseMove", 195, 64); Mouse(track, "OnMouseUp", 195, 64);
                Assert.Equal(1, originals);
                track.Position = 5; var origin = track.ViewStart; var full = 0;
                track.Invalidated += (s, e) => { if (e.InvalidRect.Width >= track.Width) full++; };
                for (var i = 1; i < 30; i++) track.Position = 5 + i / 30.0;
                Assert.Equal(origin, track.ViewStart); Assert.Equal(0, full);
                using (var bitmap = new Bitmap(track.Width, track.Height)) track.DrawToBitmap(bitmap, track.ClientRectangle);
                host.Close();
            }
        }

        private static void Mouse(Control control, string method, int x, int y) => typeof(ClassicTrackTimeline).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(control, new object[] { new MouseEventArgs(MouseButtons.Left, 1, x, y, 0) });

        [Fact] public void OriginalTrackSelectionUsesTheRetainedPairAndRepaintsBothCues()
        {
            using (var host = new Form { ClientSize = new Size(1200, 220), ShowInTaskbar = false, Location = new Point(-30000, -30000), StartPosition = FormStartPosition.Manual })
            using (var track = new ClassicTrackTimeline { Dock = DockStyle.Fill })
            {
                var current = new Subtitle(); current.Paragraphs.Add(new Paragraph("First translation", 1000, 2000)); current.Paragraphs.Add(new Paragraph("Second translation", 3000, 4000));
                var original = new Subtitle(); original.Paragraphs.Add(new Paragraph("Unmatched", 0, 500)); original.Paragraphs.Add(new Paragraph("Moved original", 6000, 7000)); original.Paragraphs.Add(new Paragraph("Other original", 8000, 9000));
                track.OriginalSelectionMap = () => new System.Collections.Generic.Dictionary<int, int> { [1] = 0, [2] = 1 };
                track.ShowAllOriginal = false; track.Subtitle = current; track.OriginalSubtitle = original; track.EditOriginal = true;
                host.Controls.Add(track); host.Show(); Application.DoEvents();
                var entries = (System.Collections.IList)typeof(ClassicTrackTimeline).GetField("_entries", Private).GetValue(track);
                Assert.Equal(4, entries.Count); // Two translations and their two retained original pairs.
                track.SelectedIndex = 0;
                var invalidated = new System.Collections.Generic.List<Rectangle>();
                track.Invalidated += (sender, e) => invalidated.Add(e.InvalidRect);
                track.SelectedIndex = 1;
                Assert.Equal(2, invalidated.Count);
                Assert.All(invalidated, rect => Assert.True(rect.Y >= 54, "repaint the original row"));
                Assert.True(invalidated[0].X < invalidated[1].X, "invalidate old and new original cues");
                host.Close();
            }
        }

        [Fact] public void OriginalTimeEdits_DoNotMirrorIntoTranslationAndRetainUndoHistory()
        {
            var settings = Configuration.Settings.General;
            var previousLanguage = settings.Language; var previousLoad = settings.StartLoadLastFile; var previousSave = settings.AutoSave;
            var previousEdit = settings.AllowEditOfOriginalSubtitle; var previousNames = Configuration.Settings.WordLists.UseOnlineNames;
            var previousUiLanguage = LanguageSettings.Current;
            try
            {
                settings.Language = "en-US"; settings.StartLoadLastFile = false; settings.AutoSave = false; settings.AllowEditOfOriginalSubtitle = true;
                Configuration.Settings.WordLists.UseOnlineNames = false;
                LanguageSettings.Current = new Language();
                using (var main = new Main())
                {
                    var current = new Subtitle(); current.Paragraphs.Add(new Paragraph("Translated", 1000, 2500)); current.Renumber();
                    var original = new Subtitle(); original.Paragraphs.Add(new Paragraph("Source", 1000, 2500)); original.Renumber();
                    Field(main, "_subtitle", current); Field(main, "_subtitleOriginal", original);
                    var grid = (SubtitleListView)Get(main, "SubtitleListview1");
                    typeof(SubtitleListView).GetMethod("Fill", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null).Invoke(grid, new object[] { current, original });
                    grid.SelectIndexAndEnsureVisible(0);
                    Field(main, "_subtitleListViewIndex", 0);
                    Field(main, "_classicEditOriginalTiming", true);
                    Call(main, "CommitClassicTimeline", true, 0, 5.0, 7.0);
                    Assert.Equal(1000.0, current.Paragraphs[0].StartTime.TotalMilliseconds);
                    Assert.Equal(2500.0, current.Paragraphs[0].EndTime.TotalMilliseconds);
                    Assert.Equal(5000.0, original.Paragraphs[0].StartTime.TotalMilliseconds);
                    Assert.NotEmpty(current.HistoryItems);
                    // Link survives moving the original beyond the translation's former range.
                    Assert.Same(original.Paragraphs[0], Call(main, "ClassicOriginalForCurrent", 0, current.Paragraphs[0]));
                    Assert.Single(original.Paragraphs); Assert.Single(current.Paragraphs);
                    original.Paragraphs.Add(new Paragraph("Second source cue", 8000, 9000));
                    Call(main, "OffsetClassicOriginal", 0, 6.0, false);
                    Assert.Equal(6000.0, original.Paragraphs[0].StartTime.TotalMilliseconds);
                    Assert.Equal(9000.0, original.Paragraphs[1].StartTime.TotalMilliseconds);
                    Assert.Equal(1000.0, current.Paragraphs[0].StartTime.TotalMilliseconds);
                    Call(main, "OffsetClassicOriginal", 1, 0.0, true);
                    Assert.Equal(6000.0, original.Paragraphs[0].StartTime.TotalMilliseconds); // Reject a whole-file shift producing negative times.
                    Field(main, "_classicOriginalReadOnly", true);
                    Call(main, "CommitClassicTimeline", true, 0, 10.0, 11.0);
                    Call(main, "OffsetClassicOriginal", 0, 10.0, false);
                    Assert.Equal(6000.0, original.Paragraphs[0].StartTime.TotalMilliseconds);

                    // All native layouts retain stable waveform bounds over repeated resizes.
                    Field(main, "_loading", false);
                    main.StartPosition = FormStartPosition.Manual; main.Location = new Point(-30000, -30000);
                    main.ShowInTaskbar = false; main.Size = new Size(1350, 900); main.Show(); Application.DoEvents();
                    var tracksMenu = (ToolStripMenuItem)Get(main, "_classicTracksMenu"); tracksMenu.Checked = true;
                    Assert.Equal("classicVideoPlayback", tracksMenu.OwnerItem.Name);
                    Assert.Equal("classicVideoPlayback", ((ToolStripMenuItem)Get(main, "_classicOriginalTimingMenu")).OwnerItem.Name);
                    var tracks = (ClassicTrackTimeline)Get(main, "_classicTracks");
                    var wave = (AudioVisualizer)Get(main, "audioVisualizer");
                    for (int layout = 0; layout <= 11; layout++)
                    {
                        Call(main, "SetLayout", layout, false); Application.DoEvents();
                        Call(main, "MainResize"); var bounds = wave.Bounds;
                        for (int pass = 0; pass < 4; pass++) Call(main, "MainResize");
                        Assert.Equal(bounds, wave.Bounds);
                        Console.WriteLine("LAYOUT " + layout + " waveform visible=" + wave.Visible + " bounds=" + wave.Bounds + " parent=" + wave.Parent.Bounds + " track=" + tracks.Bounds);
                        if (wave.Visible) Assert.True(tracks.Bottom <= wave.Top, "tracks above waveform, layout " + layout);
                    }
                    Call(main, "SetLayout", 0, false);
                    // Moving an original onto another translation must not replace its retained pair.
                    current.Paragraphs.Add(new Paragraph("Unrelated translation", 6000, 8000));
                    original.Paragraphs.Insert(0, new Paragraph("Unmatched original", 100, 500));
                    typeof(SubtitleListView).GetMethod("Fill", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null).Invoke(grid, new object[] { current, original });
                    grid.SelectIndexAndEnsureVisible(1);
                    Call(main, "SelectClassicOriginalCue", 1);
                    Assert.Equal(0, grid.SelectedIndices[0]);
                    Assert.Equal(0, ((System.Collections.Generic.IReadOnlyDictionary<int, int>)Call(main, "ClassicOriginalSelectionMap"))[1]);
                    var quality = (ClassicQualityPanel)Get(main, "_classicQualityPanel"); quality.Visible = true;
                    current.Paragraphs[0].Text = "{\\i1}This is a long translated subtitle used to check the quality review panel and its navigation.";
                    current.Paragraphs[0].Bookmark = "Review this cue\nCheck the ending";
                    current.Paragraphs[0].BookmarkColor = 2;
                    Call(main, "RefreshClassicQuality"); quality.ShowTags(current.Paragraphs[0]);
                    main.PerformLayout(); Call(main, "MainResize"); Application.DoEvents();
                    Console.WriteLine("GRID visible=" + grid.Visible + " bounds=" + grid.Bounds + " parent=" + grid.Parent.Visible + " root=" + main.Visible);
                    Assert.Same(LayoutManager.MainSplitContainer, main.GetChildAtPoint(new Point(10, 110)));
                    using (var bitmap = new Bitmap(main.Width, main.Height)) { main.DrawToBitmap(bitmap, main.ClientRectangle); bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "workspace55.png")); }
                    using (var bitmap = new Bitmap(LayoutManager.MainSplitContainer.Width, LayoutManager.MainSplitContainer.Height)) { LayoutManager.MainSplitContainer.DrawToBitmap(bitmap, LayoutManager.MainSplitContainer.ClientRectangle); bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "workspace-body55.png")); }
                    using (var bitmap = new Bitmap(quality.Width, quality.Height)) { quality.DrawToBitmap(bitmap, quality.ClientRectangle); bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "workspace-quality55.png")); }
                    main.Hide();
                }
            }
            finally
            {
                settings.Language = previousLanguage; settings.StartLoadLastFile = previousLoad; settings.AutoSave = previousSave;
                settings.AllowEditOfOriginalSubtitle = previousEdit; Configuration.Settings.WordLists.UseOnlineNames = previousNames;
                LanguageSettings.Current = previousUiLanguage;
            }
        }

        [Fact] public void QualityTags_EditOnlySelectedBlockAndPreserveText()
        {
            using (var panel = new ClassicQualityPanel())
            {
                var cue = new Paragraph(@"{\i1}Hello{\i0} world", 1000, 2000);
                string result = null;
                panel.ReplaceTag = (target, before, after) => { Assert.Same(cue, target); Assert.Equal(cue.Text, before); result = after; };
                panel.ShowTags(cue);
                var chips = (FlowLayoutPanel)typeof(ClassicQualityPanel).GetField("_chips", Private).GetValue(panel);
                Assert.Equal(2, chips.Controls.Count);
                typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(chips.Controls[1], new object[] { EventArgs.Empty });
                typeof(ClassicQualityPanel).GetMethod("ChangeTag", Private).Invoke(panel, new object[] { @"{\i0\b1}" });
                Assert.Equal(@"{\i1}Hello{\i0\b1} world", result);
                Assert.Equal(@"{\i1}Hello{\i0} world", cue.Text);
            }
        }
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static object Get(object target, string name) => target.GetType().GetField(name, Private | BindingFlags.Public).GetValue(target);
        private static void Field(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    }
}
