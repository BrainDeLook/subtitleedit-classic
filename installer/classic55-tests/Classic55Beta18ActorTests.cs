using System;
using System.Drawing;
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
    public sealed class Classic55Beta18ActorTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public void RenameActorsChangesEveryExactMatchAndUndoRestoresIt(bool webVtt, bool ssa)
        {
            var settings = Configuration.Settings.General;
            var oldStartLoadLast = settings.StartLoadLastFile;
            var oldLayout = settings.LayoutNumber;
            var oldLanguage = settings.Language;
            var oldUiLanguage = LanguageSettings.Current;
            settings.StartLoadLastFile = false;
            settings.LayoutNumber = LayoutManager.LayoutNoVideo;
            settings.Language = "en-US";
            try
            {
                using var main = new Main { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-30000, -30000) };
                main.Show();
                Application.DoEvents();

                SubtitleFormat format = webVtt ? (SubtitleFormat)new WebVTT() : ssa ? (SubtitleFormat)new SubStationAlpha() : new AdvancedSubStationAlpha();
                var subtitle = new Subtitle { Header = ssa ? SubStationAlpha.DefaultHeader : AdvancedSubStationAlpha.DefaultHeader };
                subtitle.Paragraphs.Add(new Paragraph(webVtt ? "<v Alice>First</v> <v Bob>Second</v>" : "First", 1000, 2000) { Actor = webVtt ? null : "Alice" });
                subtitle.Paragraphs.Add(new Paragraph(webVtt ? "<v  Alice >Third</v> <v Alice>Fourth</v>" : "Third", 3500, 4200) { Actor = webVtt ? null : "Alice" });
                subtitle.Paragraphs.Add(new Paragraph(webVtt ? "<v Alice Junior>Alice says this</v>" : "Alice says this", 5500, 6700) { Actor = webVtt ? null : "Alice Junior" });
                subtitle.Renumber();

                var formats = Field<ToolStripNikseComboBox>(main, "comboBoxSubtitleFormats");
                formats.SelectedIndex = formats.Items.IndexOf(format.FriendlyName);
                typeof(Main).GetField("_subtitle", Private).SetValue(main, subtitle);
                typeof(Main).GetField("_undoIndex", Private).SetValue(main, -1);
                var grid = Field<SubtitleListView>(main, "SubtitleListview1");
                typeof(SubtitleListView).GetMethod("Fill", Private, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null)
                    .Invoke(grid, new object[] { subtitle, null });
                grid.SelectIndexAndEnsureVisible(1);
                typeof(Main).GetMethod("RefreshClassicCuePickerAvailability", Private).Invoke(main, null);
                Assert.True(Field<ToolStripMenuItem>(main, "_renameActorsMenu").Enabled);

                var rename = typeof(Main).GetMethod("RenameClassicActor", Private);
                rename.Invoke(main, new object[] { "Alice", "Bob", webVtt });

                Assert.Single(subtitle.HistoryItems);
                Assert.Equal(0, Field<int>(main, "_undoIndex"));
                if (webVtt)
                {
                    Assert.Equal("<v Bob>First</v> <v Bob>Second</v>", subtitle.Paragraphs[0].Text);
                    Assert.Equal("<v Bob>Third</v> <v Bob>Fourth</v>", subtitle.Paragraphs[1].Text);
                    Assert.Equal("<v Alice Junior>Alice says this</v>", subtitle.Paragraphs[2].Text);
                }
                else
                {
                    Assert.Equal(new[] { "Bob", "Bob", "Alice Junior" }, subtitle.Paragraphs.Select(cue => cue.Actor));
                    Assert.Equal("Alice says this", subtitle.Paragraphs[2].Text);
                }
                Assert.Equal(3500d, subtitle.Paragraphs[1].StartTime.TotalMilliseconds);

                typeof(Main).GetMethod("ToolStripMenuItemUndoClick", Private).Invoke(main, new object[] { null, EventArgs.Empty });
                var restored = Field<Subtitle>(main, "_subtitle");
                Assert.Equal(webVtt ? "<v Alice>First</v> <v Bob>Second</v>" : "Alice",
                    webVtt ? restored.Paragraphs[0].Text : restored.Paragraphs[0].Actor);
            }
            finally
            {
                settings.StartLoadLastFile = oldStartLoadLast;
                settings.LayoutNumber = oldLayout;
                settings.Language = oldLanguage;
                LanguageSettings.Current = oldUiLanguage;
            }
        }

        private static T Field<T>(Main main, string name) => (T)typeof(Main).GetField(name, Private).GetValue(main);
    }
}
