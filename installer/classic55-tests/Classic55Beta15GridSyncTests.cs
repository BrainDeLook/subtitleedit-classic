using System;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55Beta15GridSyncTests
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

        [Fact]
        public void OnlyTheTintedCellReportsItsOwnReasonAndThreshold()
        {
            var settings = Configuration.Settings;
            var beforeMin = settings.General.SubtitleMinimumDisplayMilliseconds;
            var beforeColor = settings.Tools.ListViewSyntaxColorDurationSmall;
            try
            {
                settings.General.SubtitleMinimumDisplayMilliseconds = 750;
                settings.Tools.ListViewSyntaxColorDurationSmall = true;
                using var view = new SubtitleListView { Width = 750, Height = 200 };
                view.InitializeLanguage(LanguageSettings.Current.General, settings);
                view.ShowDurationColumn("Duration");
                var subtitle = new Subtitle();
                subtitle.Paragraphs.Add(new Paragraph("Hi", 2000, 2500));
                subtitle.Paragraphs.Add(new Paragraph("OK", 4000, 5500));
                typeof(SubtitleListView).GetMethod("Fill", Instance, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null)
                    .Invoke(view, new object[] { subtitle, null });
                var details = typeof(SubtitleListView).GetMethod("GetSyntaxCellDetails", Instance);
                Assert.Contains("500 < 750", (string)details.Invoke(view, new object[] { view.Items[0], view.ColumnIndexDuration }));
                Assert.Equal(string.Empty, details.Invoke(view, new object[] { view.Items[0], view.ColumnIndexText }));
                Assert.Equal(string.Empty, details.Invoke(view, new object[] { view.Items[1], view.ColumnIndexDuration }));
            }
            finally
            {
                settings.General.SubtitleMinimumDisplayMilliseconds = beforeMin;
                settings.Tools.ListViewSyntaxColorDurationSmall = beforeColor;
            }
        }

        [Fact]
        public void ManuallyResizedOptionalColumnRetainsWidthAfterHideAndShow()
        {
            using var view = new SubtitleListView { Width = 800 };
            view.ShowGapColumn("Gap");
            typeof(SubtitleListView).GetMethod("OnColumnWidthChanging", Instance)
                .Invoke(view, new object[] { new ColumnWidthChangingEventArgs(view.ColumnIndexGap, 161) });
            view.Columns[view.ColumnIndexGap].Width = 161;
            view.HideColumn(SubtitleListView.SubtitleColumn.Gap);
            view.ShowGapColumn("Gap");
            Assert.Equal(161, view.Columns[view.ColumnIndexGap].Width);
            Assert.Equal("Gap", view.Columns[view.ColumnIndexGap].Text);
        }

        [Fact]
        public void PointSyncMarksTheWorkingCueWithoutAddingReferenceRows()
        {
            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph("One", 1000, 2000) { Number = 1 });
            source.Paragraphs.Add(new Paragraph("Two", 3000, 4000) { Number = 2 });
            source.Paragraphs.Add(new Paragraph("Three", 7000, 8000) { Number = 3 });
            var pointSync = typeof(SyncPointsSync).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicPointSync");
            var index = (int)pointSync.GetMethod("FindPrecedingWorkingCue").Invoke(null, new object[] { source, 5000d });
            Assert.Equal(1, index);

            using var dialog = new SyncPointsSync();
            dialog.Initialize(source, "working.srt", string.Empty, 0);
            var type = typeof(SyncPointsSync);
            var view = (SubtitleListView)type.GetField("subtitleListView1", Instance).GetValue(dialog);
            type.GetMethod("SetSynchronizationPoint", Instance).Invoke(dialog, new object[] { index, TimeSpan.FromMilliseconds(3500), -1 });
            type.GetMethod("RefreshSynchronizationPointsUi", Instance).Invoke(dialog, null);
            Assert.Equal(3, view.Items.Count);
            Assert.Equal("2 ✓", view.Items[index].Text);
            Assert.Equal("Two", view.Items[index].SubItems[view.ColumnIndexText].Text);
            Assert.Equal(3000d, source.Paragraphs[index].StartTime.TotalMilliseconds);
        }
    }
}
