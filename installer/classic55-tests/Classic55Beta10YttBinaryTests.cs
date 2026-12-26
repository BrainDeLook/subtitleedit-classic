// Upstream beta10: YttHead/YttText, YttStylesWindowTests and BinaryMoveCaptionsViewModelTests.
// Native WinForms/GDI boundary is intentionally exercised instead of Avalonia view models.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.BinaryEdit;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55Beta10YttBinaryTests : IDisposable
    {
        private readonly bool _relative = Configuration.Settings.Tools.BinEditMoveCaptionsKeepRelativePositions;
        private readonly string _language = Configuration.Settings.General.Language;
        public void Dispose() { Configuration.Settings.Tools.BinEditMoveCaptionsKeepRelativePositions = _relative; Configuration.Settings.General.Language = _language; }

        [Fact]
        public void NamedPensRoundTripInHeaderAndSavedYttWithEscapedUnicodeNames()
        {
            var head = new YttHead();
            head.Pens.Add(new YttPen { Id = 1, Name = "Мистер_Smith & \"Alice\" <title>", Bold = true });
            var loaded = YttHead.Parse(head.ToHeader());
            Assert.Equal(head.Pens[0].Name, loaded.Pens[0].Name);
            Assert.Empty(loaded.Pens[0].OtherAttributes);
            var subtitle = new Subtitle { Header = head.ToHeader() };
            subtitle.Paragraphs.Add(new Paragraph("Hello", 0, 1000) { Extra = "1" });
            var format = new YouTubeTimedText();
            var text = format.ToText(subtitle, "test.ytt");
            var restored = new Subtitle();
            format.LoadSubtitle(restored, text.Replace("\r\n", "\n").Split('\n').ToList(), "test.ytt");
            Assert.Equal(head.Pens[0].Name, YttHead.Parse(restored.Header).GetPen(1).Name);
        }

        [Fact]
        public void DifferentNamesDoNotMergeButVisualComparisonIgnoresNames()
        {
            var first = new YttPen { Id = 1, Name = "Alice", Italic = true };
            var second = first.Clone(); second.Name = "Bob";
            Assert.False(first.HasSameFormatting(second)); Assert.True(first.HasSameFormatting(second, false));
            var head = new YttHead(); head.Pens.Add(first);
            Assert.Equal(2, head.FindOrAddPen(second));
            Assert.Equal(1, head.FindOrAddPen(first.Clone()));
            var noName = new YttPen(); Assert.True(noName.HasSameFormatting(new YttPen { Name = "" }));
        }

        [Theory]
        [InlineData("i")]
        [InlineData("b")]
        [InlineData("u")]
        [InlineData("font color=\"#FF0000\"")]
        public void InlineFormattingLeavesTheNameWithTheSourcePen(string tag)
        {
            var head = new YttHead(); var named = new YttPen { Id = 1, Name = "Alice" }; head.Pens.Add(named);
            var runs = YttText.Parse("<" + tag + ">Hello</" + tag.Split(' ')[0] + ">", out _);
            Assert.Null(YttText.GetEffectivePen(head, runs.Single(), 1).Name);
            Assert.Equal("Alice", named.Name);
            Assert.Equal("Alice", YttText.GetEffectivePen(head, new YttRun { Text = "plain" }, 1).Name);
        }

        [Fact]
        public void NoOpInlineFormattingKeepsExistingName()
        {
            var head = new YttHead(); head.Pens.Add(new YttPen { Id = 1, Name = "Already italic", Italic = true });
            Assert.Equal("Already italic", YttText.GetEffectivePen(head, new YttRun { Italic = true }, 1).Name);
        }

        [Fact]
        public void DuplicateOfCopyUsesFirstFreeLocalizedNumberAndClonesUnknownAttributes()
        {
            Configuration.Settings.General.Language = "en";
            var pen = new YttPen { Id = 1, Name = "Alice", OtherAttributes = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("future", "yes") } };
            var copy = ClassicYttPenDisplay.Duplicate(pen, 2, new[] { "Alice" });
            Assert.Equal("Alice (Copy)", copy.Name);
            var next = ClassicYttPenDisplay.Duplicate(copy, 3, new[] { "Alice", "Alice (Copy)", "Alice (Copy 3)" });
            Assert.Equal("Alice (Copy 2)", next.Name);
            copy.OtherAttributes.Clear(); Assert.Single(pen.OtherAttributes);
            Assert.Null(ClassicYttPenDisplay.Duplicate(new YttPen { Name = "  " }, 7, new string[0]).Name);
        }

        [Fact]
        public void MenuNamesKeepUnderscoresAndEscapeOnlyWinFormsAmpersands()
        {
            var menu = ClassicYttPenDisplay.MenuHeader(new YttPen { Id = 3, Name = "Mr_Smith & Alice" });
            Assert.Contains("Mr_Smith && Alice", menu);
            Assert.DoesNotContain("Mr__Smith", menu);
            Assert.False(string.IsNullOrWhiteSpace(ClassicYttPenDisplay.Description(new YttPen { Name = "  " })));
        }

        [Fact]
        public void NativeYttStylesDuplicateAndEditedNamesAreSavedWithoutChangingTheSource()
        {
            Configuration.Settings.General.Language = "en";
            var head = new YttHead(); head.Pens.Add(new YttPen { Id = 1, Name = "Alice" });
            using (var form = new ClassicYttStyles(head.ToHeader(), new Subtitle()))
            {
                form.Show(); Application.DoEvents();
                var duplicate = (Button)form.Controls.Find("DuplicatePen", true).Single();
                duplicate.PerformClick();
                var result = YttHead.Parse(form.Header);
                Assert.Equal(2, result.Pens.Count); Assert.Equal("Alice (Copy)", result.GetPen(2).Name);
                Assert.Single(head.Pens);
            }
        }

        [Theory]
        [InlineData(900, 60, 1080, 138, 10, MoveCaptionsMode.IntoBars, 1010)]
        [InlineData(200, 60, 1080, 138, 10, MoveCaptionsMode.IntoBars, 10)]
        [InlineData(1010, 60, 1080, 138, 10, MoveCaptionsMode.IntoPicture, 872)]
        [InlineData(0, 60, 1080, 138, 10, MoveCaptionsMode.IntoPicture, 148)]
        [InlineData(500, 60, 1080, 138, 5000, MoveCaptionsMode.IntoBars, 1020)]
        [InlineData(42, 0, 1080, 138, 10, MoveCaptionsMode.IntoBars, 42)]
        public void MovingOneCaptionMatchesUpstreamEdges(int y, int height, int screen, int bar, int offset, MoveCaptionsMode mode, int expected)
            => Assert.Equal(expected, BinaryCaptionMover.GetNewY(new BinaryCaptionPosition(y, height), screen, bar, offset, mode));

        [Fact]
        public void RelativePositionsKeepIdenticalYDespiteDifferentDescenderHeights()
        {
            var cues = new[] { new BinaryCaptionPosition(876, 149), new BinaryCaptionPosition(876, 137) };
            Assert.Equal(new[] { 783, 783 }, BinaryCaptionMover.GetNewYs(cues, 1080, 138, 10, MoveCaptionsMode.IntoPicture, MoveCaptionsAlignment.KeepRelativePositions, null));
        }

        [Fact]
        public void RelativeTopBottomGroupsMoveIndependentlyAndMissingImagesStayPut()
        {
            var cues = new[] { new BinaryCaptionPosition(20, 60), new BinaryCaptionPosition(30, 80), new BinaryCaptionPosition(800, 100), new BinaryCaptionPosition(820, 60), new BinaryCaptionPosition(42, 0) };
            Assert.Equal(new[] { 148, 158, 832, 852, 42 }, BinaryCaptionMover.GetNewYs(cues, 1080, 138, 10, MoveCaptionsMode.IntoPicture, MoveCaptionsAlignment.KeepRelativePositions, null));
            Assert.Equal(new[] { 10, 20, 970, 990, 42 }, BinaryCaptionMover.GetNewYs(cues, 1080, 138, 10, MoveCaptionsMode.IntoBars, MoveCaptionsAlignment.KeepRelativePositions, null));
        }

        [Fact]
        public void BaselinePlacesEachCaptionIndividuallyAndIgnoresTopDescents()
        {
            var cues = new[] { new BinaryCaptionPosition(876, 149), new BinaryCaptionPosition(876, 137), new BinaryCaptionPosition(0, 60), new BinaryCaptionPosition(1000, 60), new BinaryCaptionPosition(872, 60) };
            Assert.Equal(new[] { 795, 795, 148, 872, 872 }, BinaryCaptionMover.GetNewYs(cues, 1080, 138, 10, MoveCaptionsMode.IntoPicture, MoveCaptionsAlignment.Baseline, new[] { 12, 0, 12, 0, 0 }));
            Assert.Equal(new[] { 1020 }, BinaryCaptionMover.GetNewYs(new[] { new BinaryCaptionPosition(900, 60) }, 1080, 138, 5, MoveCaptionsMode.IntoBars, MoveCaptionsAlignment.Baseline, new[] { 12 }));
        }

        [Fact]
        public void EmptyOrUnknownScreenDoesNotMoveCaptions()
        {
            Assert.Empty(BinaryCaptionMover.GetNewYs(new BinaryCaptionPosition[0], 1080, 138, 10, MoveCaptionsMode.IntoPicture, MoveCaptionsAlignment.KeepRelativePositions, null));
            Assert.Equal(new[] { 42 }, BinaryCaptionMover.GetNewYs(new[] { new BinaryCaptionPosition(42, 60) }, 0, 138, 10, MoveCaptionsMode.IntoPicture, MoveCaptionsAlignment.Baseline, null));
        }

        [Fact]
        public void NativeMoveDialogComputesDefaultRatioAndCachesBaselineOnlyOnDemand()
        {
            Configuration.Settings.Tools.BinEditMoveCaptionsKeepRelativePositions = true;
            var calls = 0;
            using (var form = new ClassicBinaryMoveCaptions(new[] { new BinaryCaptionPosition(876, 149), new BinaryCaptionPosition(876, 137) }, 1920, 1080, () => { calls++; return new[] { 12, 0 }; }))
            {
                Assert.Equal(0, calls);
                var bar = (NumericUpDown)form.Controls.Find("BarHeight", true).Single();
                Assert.Equal((decimal)Math.Round((1080 - 1920 / 2.39) / 2), bar.Value); Assert.False(bar.Enabled);
                ((RadioButton)form.Controls.Find("AlignBaseline", true).Single()).Checked = true;
                Assert.Equal(1, calls);
                ((NumericUpDown)form.Controls.Find("EdgeOffset", true).Single()).Value = 20;
                Assert.Equal(1, calls);
                var ratio = (ComboBox)form.Controls.Find("LetterboxRatio", true).Single(); ratio.SelectedIndex = 7;
                Assert.True(bar.Enabled); bar.Value = 77; Assert.Equal(77m, bar.Value);
                Assert.True(Configuration.Settings.Tools.BinEditMoveCaptionsKeepRelativePositions); // Cancel has not committed it.
            }
        }

        [Fact]
        public void BinaryEditorSelectedCommandChangesOnlySelectedYAndSupportsExistingUndo()
        {
            var directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta10-binary-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var source = Path.Combine(directory, "source.xml");
            var xml = "<BDN Version=\"0.93\"><Description><Format VideoFormat=\"1080p\" FrameRate=\"25\" /></Description><Events>" +
                "<Event InTC=\"00:00:01:00\" OutTC=\"00:00:02:00\"><Graphic Width=\"100\" Height=\"60\" X=\"100\" Y=\"900\">caption.png</Graphic></Event>" +
                "<Event InTC=\"00:00:03:00\" OutTC=\"00:00:04:00\"><Graphic Width=\"100\" Height=\"60\" X=\"200\" Y=\"800\">caption.png</Graphic></Event></Events></BDN>";
            File.WriteAllText(source, xml);
            using (var bitmap = new Bitmap(100, 60)) bitmap.Save(Path.Combine(directory, "caption.png"), System.Drawing.Imaging.ImageFormat.Png);
            using (var form = new BinEdit(source, false))
            {
                form.Show(); Application.DoEvents();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var list = (ListView)typeof(BinEdit).GetField("subtitleListView1", flags).GetValue(form);
                var extra = (List<BinEdit.Extra>)typeof(BinEdit).GetField("_extra", flags).GetValue(form);
                list.Items[0].Selected = true; list.Items[1].Selected = false;
                var menu = (ContextMenuStrip)typeof(BinEdit).GetField("contextMenuStripListView", flags).GetValue(form);
                using (var timer = new Timer { Interval = 30 })
                {
                    timer.Tick += (s, e) =>
                    {
                        var dialog = Application.OpenForms.OfType<ClassicBinaryMoveCaptions>().SingleOrDefault();
                        if (dialog == null) return;
                        timer.Stop();
                        ((Button)dialog.Controls.Find("ApplyMovement", true).Single()).PerformClick();
                    };
                    timer.Start(); ((ToolStripMenuItem)menu.Items["MoveSelectedCaptions"]).PerformClick();
                }
                Assert.Equal(1010, extra[0].Y); Assert.Equal(800, extra[1].Y);
                Assert.Equal(100, extra[0].X); Assert.Equal(200, extra[1].X);
                Assert.Equal(xml, File.ReadAllText(source));
                typeof(BinEdit).GetMethod("undoChangesForThisElementToolStripMenuItem_Click", flags).Invoke(form, new object[] { null, EventArgs.Empty });
                Assert.Equal(900, extra[0].Y); Assert.Equal(800, extra[1].Y);
            }
            Directory.Delete(directory, true);
        }
    }
}
