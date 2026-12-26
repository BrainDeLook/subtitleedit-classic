using System;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Enums;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Classic54Tests
{
    public sealed class Classic55Beta16EditorPlacementTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [Fact]
        public void TextEditorCanMoveAboveTheGridAndReturnAcrossClassicLayouts()
        {
            using var main = CreateMain();
            var editor = Get<GroupBox>(main, "groupBoxEdit");
            var list = Get<SubtitleListView>(main, "SubtitleListview1");
            var prefs = Get<ClassicEditor55Settings>(main, "_classicEditor55");
            prefs.SubtitleEditBoxPosition = ClassicSubtitleEditBoxPosition.Above;
            foreach (var layout in new[] { 0, 2, 7, 9, LayoutManager.LayoutNoVideo })
            {
                Call(main, "SetLayout", layout, false);
                Assert.Same(list.Parent, editor.Parent);
                Assert.True(editor.Bottom <= list.Top);
                Assert.True(list.Height > 0, "The grid remains usable after moving the editor above it.");
            }

            prefs.SubtitleEditBoxPosition = ClassicSubtitleEditBoxPosition.Below;
            Call(main, "ApplyClassicTextEditorPlacement");
            Assert.True(list.Parent != editor.Parent);
            Assert.True(list.PointToScreen(Point.Empty).Y < editor.PointToScreen(Point.Empty).Y);
        }

        [Fact]
        public void InlineEditorUsesTheExistingTextBoxAndClosesWhenTheRowLeavesTheViewport()
        {
            using var main = CreateMain();
            var list = Get<SubtitleListView>(main, "SubtitleListview1");
            var editor = Get<SETextBox>(main, "textBoxListViewText");
            var group = editor.Parent;
            var prefs = Get<ClassicEditor55Settings>(main, "_classicEditor55");
            prefs.SubtitleEditBoxPosition = ClassicSubtitleEditBoxPosition.Inline;
            var subtitle = new Subtitle();
            for (int index = 0; index < 80; index++)
            {
                subtitle.Paragraphs.Add(new Paragraph("Cue " + index, index * 2000, index * 2000 + 1500));
            }
            subtitle.Renumber();
            typeof(Main).GetField("_subtitle", Private).SetValue(main, subtitle);
            typeof(SubtitleListView).GetMethod("Fill", Private, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null)
                .Invoke(list, new object[] { subtitle, null });
            list.SelectIndexAndEnsureVisible(0);
            Call(main, "EnableOrDisableEditControls");
            Call(main, "ApplyClassicTextEditorPlacement");
            main.PerformLayout();
            Assert.False(editor.Visible);

            Assert.Equal(true, Call(main, "PrepareClassicInlineEditor"));
            Assert.Same(list, editor.Parent);
            Assert.True(editor.Visible);
            Assert.InRange(editor.Bounds.Width, 10, list.Width);
            editor.Text = "Edited cue";
            Assert.Equal("Edited cue", subtitle.Paragraphs[0].Text);

            list.Items[list.Items.Count - 1].EnsureVisible();
            Assert.Same(group, editor.Parent);
            Assert.False(editor.Visible);
            prefs.SubtitleEditBoxPosition = ClassicSubtitleEditBoxPosition.Below;
            Call(main, "ApplyClassicTextEditorPlacement");
            Assert.True(editor.Visible);
            Assert.Equal("Edited cue", subtitle.Paragraphs[0].Text);
        }

        [Fact]
        public void RtlInlineEditorCoversTheMirroredTextCellAndCommitsOnlyThatCue()
        {
            using var main = CreateMain();
            var general = Configuration.Settings.General;
            var wasRtl = general.RightToLeftMode;
            try
            {
                var list = Get<SubtitleListView>(main, "SubtitleListview1");
                var editor = Get<SETextBox>(main, "textBoxListViewText");
                var prefs = Get<ClassicEditor55Settings>(main, "_classicEditor55");
                prefs.SubtitleEditBoxPosition = ClassicSubtitleEditBoxPosition.Inline;
                var subtitle = new Subtitle { Paragraphs = { new Paragraph("שלום 123 עולם", 0, 2000), new Paragraph("الشاهد 456", 2100, 4200) } };
                subtitle.Renumber();
                typeof(Main).GetField("_subtitle", Private).SetValue(main, subtitle);
                general.RightToLeftMode = true;
                list.RightToLeft = RightToLeft.Yes;
                list.RightToLeftLayout = true;
                editor.RightToLeft = RightToLeft.Yes;
                typeof(SubtitleListView).GetMethod("Fill", Private, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null)
                    .Invoke(list, new object[] { subtitle, null });
                list.SelectIndexAndEnsureVisible(0);
                Call(main, "EnableOrDisableEditControls");
                Call(main, "ApplyClassicTextEditorPlacement");
                main.PerformLayout();
                Assert.Equal(true, Call(main, "PrepareClassicInlineEditor"));
                Assert.Same(list.Parent, editor.Parent);

                var screen = editor.RectangleToScreen(editor.ClientRectangle);
                var point = list.PointToClient(new Point(screen.Left + screen.Width / 2, screen.Top + 8));
                var hit = list.HitTest(point);
                Assert.Same(list.Items[0], hit.Item);
                Assert.Same(list.Items[0].SubItems[list.ColumnIndexText], hit.SubItem);
                editor.Select(0, 4);
                Assert.Equal("שלום", editor.SelectedText);
                editor.Text = "שלום עדכון 123";
                Assert.Equal("שלום עדכון 123", subtitle.Paragraphs[0].Text);
                Assert.Equal("الشاهد 456", subtitle.Paragraphs[1].Text);
                Call(main, "CloseClassicInlineEditor");
                Assert.False(editor.Visible);
                Assert.Equal(0, list.SelectedIndices[0]);
            }
            finally
            {
                general.RightToLeftMode = wasRtl;
            }
        }

        [Theory]
        [InlineData(0, 1900, 2000)]
        [InlineData(1, 1950, 2050)]
        [InlineData(2, 2000, 2100)]
        public void BothEditorsPlaceTheFullGapOnTheConfiguredSideOfTheVideoPosition(int placement, int firstEnd, int secondStart)
        {
            var general = Configuration.Settings.General;
            var previousPlacement = general.SplitBehavior;
            var previousGap = general.MinimumMillisecondsBetweenLines;
            try
            {
                general.SplitBehavior = placement;
                general.MinimumMillisecondsBetweenLines = 100;
                using var main = CreateMain();
                var first = new Paragraph("First", 1000, 3000);
                var second = new Paragraph("Second", 0, 0);
                Call(main, "SetSplitTime", 2.0, first, second, "First Second");
                Assert.Equal((double)firstEnd, first.EndTime.TotalMilliseconds);
                Assert.Equal((double)secondStart, second.StartTime.TotalMilliseconds);

                var lines = new ObservableCollection<ClassicAssistedLine>
                {
                    new ClassicAssistedLine(new Paragraph("First Second", 1000, 3000)),
                };
                new ClassicAssistedSplitManager().Split(lines, lines[0], 2.0, 5, "en");
                Assert.Equal(2, lines.Count);
                Assert.Equal((double)firstEnd, lines[0].EndTime.TotalMilliseconds);
                Assert.Equal((double)secondStart, lines[1].StartTime.TotalMilliseconds);
            }
            finally
            {
                general.MinimumMillisecondsBetweenLines = previousGap;
                general.SplitBehavior = previousPlacement;
            }
        }

        [Fact]
        public void RepeatedFindMatchesAtSameOffsetRemainSelectedInTheEditor()
        {
            using var main = CreateMain();
            var list = Get<SubtitleListView>(main, "SubtitleListview1");
            var editor = Get<SETextBox>(main, "textBoxListViewText");
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("Middle", 1000, 2000));
            subtitle.Paragraphs.Add(new Paragraph("Match", 3000, 4000));
            subtitle.Renumber();
            typeof(Main).GetField("_subtitle", Private).SetValue(main, subtitle);
            typeof(SubtitleListView).GetMethod("Fill", Private, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null)
                .Invoke(list, new object[] { subtitle, null });
            list.SelectIndexAndEnsureVisible(0);
            Call(main, "EnableOrDisableEditControls");
            var helper = new FindReplaceDialogHelper(new ReplaceType { SearchTranslation = true }, "M", null, "", 0);
            typeof(Main).GetField("_findHelper", Private).SetValue(main, helper);
            editor.Select(0, 0);

            Call(main, "FindNext");
            Assert.Equal("M", editor.SelectedText);
            Call(main, "FindNext");
            Assert.Equal(1, list.SelectedIndices[0]);
            Assert.Equal("M", editor.SelectedText);
            Call(main, "FindPrevious");
            Assert.Equal(0, list.SelectedIndices[0]);
            Assert.Equal("M", editor.SelectedText);
        }

        private static Main CreateMain()
        {
            var general = Configuration.Settings.General;
            var previousLanguage = general.Language;
            var previousUiLanguage = LanguageSettings.Current;
            var previousLoadLast = general.StartLoadLastFile;
            var previousLayout = general.LayoutNumber;
            try
            {
                general.Language = "en-US";
                general.StartLoadLastFile = false;
                general.LayoutNumber = LayoutManager.LayoutNoVideo;
                var main = new Main
                {
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(-30000, -30000),
                    Size = new Size(1300, 875),
                };
                main.Show();
                Application.DoEvents();
                return main;
            }
            finally
            {
                general.Language = previousLanguage;
                LanguageSettings.Current = previousUiLanguage;
                general.StartLoadLastFile = previousLoadLast;
                general.LayoutNumber = previousLayout;
            }
        }

        private static T Get<T>(Main main, string field) =>
            (T)typeof(Main).GetField(field, Private).GetValue(main);

        private static object Call(Main main, string method, params object[] args) =>
            typeof(Main).GetMethods(Private).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(main, args);
    }
}
