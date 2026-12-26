using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55TeletextAlignmentTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [Fact]
        public void MovingAnyRowKeepsItsHorizontalAnchorAndUsesTheReaderBand()
        {
            for (var anchor = 1; anchor <= 9; anchor++)
            for (var row = 1; row <= 23; row++)
            {
                var cue = new Paragraph("{\\an" + anchor + "\\i1}Caption", 1000, 2000) { MarginV = "23" };
                var change = new ClassicTeletextAlignment(true, row, false, 0, false, 23, 23, false, ClassicTeletextHorizontalAlignment.Center);
                change.Apply(cue);
                var expected = Ebu.GetVerticalAlignmentBand(row, 23) * 3 + (anchor - 1) % 3 + 1;
                Assert.Equal(row.ToString(), cue.MarginV);
                Assert.Equal("{\\an" + expected + "\\i1}Caption", cue.Text);
            }
        }

        [Theory]
        [InlineData("{\\an8}Top", "1", 1, "{\\an7}Top")]
        [InlineData("{\\an4\\b1}Middle", "8", 3, "{\\an6\\b1}Middle")]
        [InlineData("Bottom", "23", 3, "{\\an3}Bottom")]
        public void HorizontalEditPreservesTheIndividualVerticalBand(string text, string row, int column, string expected)
        {
            var cue = new Paragraph(text, 1000, 2000) { MarginV = row };
            var change = new ClassicTeletextAlignment(false, 23, false, 0, false, 23, 23, true, (ClassicTeletextHorizontalAlignment)column);
            change.Apply(cue);
            Assert.Equal(expected, cue.Text); Assert.Equal(row, cue.MarginV);
        }

        [Fact]
        public void ShiftClampsAtPageEdgesAndReplaceFollowsTheShift()
        {
            var shift = new ClassicTeletextAlignment(false, 23, true, -22, false, 23, 23, false, ClassicTeletextHorizontalAlignment.Center);
            var top = new Paragraph("{\\an3}Right", 0, 1000) { MarginV = "23" };
            shift.Apply(top); Assert.Equal("1", top.MarginV); Assert.Equal("{\\an9}Right", top.Text);
            var bottom = new Paragraph("{\\an7}Left", 0, 1000) { MarginV = "2" };
            new ClassicTeletextAlignment(false, 23, true, 22, false, 23, 23, false, ClassicTeletextHorizontalAlignment.Center).Apply(bottom);
            Assert.Equal("23", bottom.MarginV); Assert.Equal("{\\an1}Left", bottom.Text);
            var sequential = new Paragraph("{\\an2}Center", 0, 1000) { MarginV = "23" };
            new ClassicTeletextAlignment(true, 4, true, 1, true, 5, 1, false, ClassicTeletextHorizontalAlignment.Center).Apply(sequential);
            Assert.Equal("1", sequential.MarginV); Assert.Equal("{\\an8}Center", sequential.Text);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("0")]
        [InlineData("24")]
        [InlineData("invalid")]
        public void RelativeEditsLeaveMissingOrInvalidRowsAlone(string margin)
        {
            var cue = new Paragraph("{\\an7}Caption", 1000, 2000) { MarginV = margin };
            var change = new ClassicTeletextAlignment(false, 23, true, 1, true, 23, 1, false, ClassicTeletextHorizontalAlignment.Center);
            Assert.False(change.Apply(cue)); Assert.Equal(margin, cue.MarginV); Assert.Equal("{\\an7}Caption", cue.Text);
        }

        [Fact]
        public void InputBoundaryRejectsInvalidValuesAndDisabledEditsDoNothing()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeletextAlignment(true, 0, false, 0, false, 1, 23, false, ClassicTeletextHorizontalAlignment.Center));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeletextAlignment(false, 23, true, 23, false, 1, 23, false, ClassicTeletextHorizontalAlignment.Center));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeletextAlignment(false, 23, false, 0, true, 24, 23, false, ClassicTeletextHorizontalAlignment.Center));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeletextAlignment(false, 23, false, 0, true, 1, 0, false, ClassicTeletextHorizontalAlignment.Center));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeletextAlignment(false, 23, false, 0, false, 1, 23, true, (ClassicTeletextHorizontalAlignment)0));
            var cue = new Paragraph(null, 1000, 2000) { MarginV = "8" };
            Assert.False(new ClassicTeletextAlignment(false, 1, false, 0, false, 1, 23, false, ClassicTeletextHorizontalAlignment.Left).Apply(cue));
            Assert.Null(cue.Text); Assert.Equal("8", cue.MarginV);
        }

        [Fact]
        public void NativePickerRequiresOptInAndCancelLeavesTheSourceUntouched()
        {
            var cue = new Paragraph("{\\an9}Caption", 1000, 2000) { MarginV = "2" };
            using (var picker = new ClassicTeletextAlignmentPicker(cue, 2, true))
            {
                Assert.Equal(2m, ((NumericUpDown)picker.Controls.Find("TeletextRow", true).Single()).Value);
                Assert.Equal(2, ((ComboBox)picker.Controls.Find("TeletextHorizontalAlignment", true).Single()).SelectedIndex);
                Assert.True(picker.ShowTeletextColumn);
                Assert.False(((CheckBox)picker.Controls.Find("ApplyTeletextRow", true).Single()).Checked);
                Assert.False(((NumericUpDown)picker.Controls.Find("TeletextRow", true).Single()).Enabled);
                ((CheckBox)picker.Controls.Find("ApplyTeletextRow", true).Single()).Checked = true;
                ((NumericUpDown)picker.Controls.Find("TeletextRow", true).Single()).Value = 23;
                ((Button)picker.CancelButton).PerformClick();
                Assert.Null(picker.Result); Assert.Equal("2", cue.MarginV); Assert.Equal("{\\an9}Caption", cue.Text);
            }
        }

        [Fact]
        public void NativePickerAcceptsOneTypedEditWithoutApplyingItBeforeOK()
        {
            var cue = new Paragraph("{\\an1}Caption", 1000, 2000) { MarginV = "23" };
            using (var picker = new ClassicTeletextAlignmentPicker(cue, 1, false))
            {
                ((CheckBox)picker.Controls.Find("ApplyTeletextRow", true).Single()).Checked = true;
                ((NumericUpDown)picker.Controls.Find("TeletextRow", true).Single()).Value = 1;
                typeof(Button).GetMethod("OnClick", Private).Invoke(picker.AcceptButton, new object[] { EventArgs.Empty });
                Assert.Equal(DialogResult.OK, picker.DialogResult); Assert.Equal("23", cue.MarginV);
                picker.Result.Apply(cue); Assert.Equal("1", cue.MarginV); Assert.Equal("{\\an7}Caption", cue.Text);
            }
        }

        [Fact]
        public void MainEditsOnlySelectedCuesAndRecordsUndo()
        {
            var oldLanguage = LanguageSettings.Current; var oldLanguageCode = Configuration.Settings.General.Language;
            var oldAutoSave = Configuration.Settings.General.AutoSave; var oldStart = Configuration.Settings.General.StartLoadLastFile; var oldOnlineNames = Configuration.Settings.WordLists.UseOnlineNames;
            Configuration.Settings.General.Language = "en-US"; Configuration.Settings.WordLists.UseOnlineNames = false;
            Configuration.Settings.General.AutoSave = false; Configuration.Settings.General.StartLoadLastFile = false; LanguageSettings.Current = new Language();
            try
            {
                using (var main = new Main())
                {
                    var subtitle = new Subtitle { OriginalFormat = new Ebu() };
                    subtitle.Paragraphs.Add(new Paragraph("{\\an1}First", 1000, 2000) { MarginV = "23", Actor = "Keep actor", Forced = true });
                    subtitle.Paragraphs.Add(new Paragraph("{\\an3}Second", 3000, 4000) { MarginV = "23" });
                    subtitle.Paragraphs.Add(new Paragraph("{\\an2}Unselected", 5000, 6000) { MarginV = "23" }); subtitle.Renumber();
                    typeof(Main).GetField("_subtitle", Private).SetValue(main, subtitle);
                    typeof(Main).GetField("_currentSubtitleFormat", Private).SetValue(main, new Ebu());
                    var grid = (SubtitleListView)typeof(Main).GetField("SubtitleListview1", Private).GetValue(main);
                    typeof(SubtitleListView).GetMethod("Fill", Private, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null).Invoke(grid, new object[] { subtitle, new Subtitle() });
                    var edit = new ClassicTeletextAlignment(true, 1, false, 0, false, 23, 23, false, ClassicTeletextHorizontalAlignment.Center);
                    Assert.True((bool)typeof(Main).GetMethod("ApplyClassicTeletextAlignment", Private).Invoke(main, new object[] { new[] { 0, 1 }, edit }));
                    Assert.Equal("{\\an7}First", subtitle.Paragraphs[0].Text); Assert.Equal("{\\an9}Second", subtitle.Paragraphs[1].Text);
                    Assert.Equal("23", subtitle.Paragraphs[2].MarginV); Assert.Equal("{\\an2}Unselected", subtitle.Paragraphs[2].Text);
                    Assert.True(subtitle.CanUndo); Assert.Equal("Keep actor", subtitle.Paragraphs[0].Actor); Assert.True(subtitle.Paragraphs[0].Forced);
                    Assert.Equal(1000d, subtitle.Paragraphs[0].StartTime.TotalMilliseconds);
                }
            }
            finally { LanguageSettings.Current = oldLanguage; Configuration.Settings.General.Language = oldLanguageCode; Configuration.Settings.WordLists.UseOnlineNames = oldOnlineNames; Configuration.Settings.General.AutoSave = oldAutoSave; Configuration.Settings.General.StartLoadLastFile = oldStart; }
        }
    }
}
