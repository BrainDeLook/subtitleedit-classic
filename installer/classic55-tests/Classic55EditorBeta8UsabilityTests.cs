using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Assa;
using Nikse.SubtitleEdit.Forms.VTT;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Classic54Tests
{
    public sealed class Classic55EditorBeta8UsabilityTests : IDisposable
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly bool _prompt = Configuration.Settings.General.PromptDeleteLines;
        private readonly string _language = Configuration.Settings.General.Language;
        private readonly Language _translation = LanguageSettings.Current;

        public Classic55EditorBeta8UsabilityTests()
        {
            Configuration.Settings.General.Language = "en-US";
            LanguageSettings.Current = new Language();
        }

        public void Dispose()
        {
            Configuration.Settings.General.PromptDeleteLines = _prompt;
            Configuration.Settings.General.Language = _language;
            LanguageSettings.Current = _translation;
        }

        private static void Click(Button button) => typeof(Button).GetMethod("OnClick", Private).Invoke(button, new object[] { EventArgs.Empty });
        private static void Call(Form form, string method) => form.GetType().GetMethod(method, Private).Invoke(form, new object[] { form, EventArgs.Empty });

        private static string AnswerQuestion(Action action, DialogResult answer)
        {
            string caption = null;
            using (var timer = new Timer { Interval = 20 })
            {
                timer.Tick += (sender, e) =>
                {
                    var question = Application.OpenForms.OfType<Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBoxForm>().FirstOrDefault();
                    if (question == null) return;
                    caption = question.Text;
                    question.DialogResult = answer;
                    question.Close();
                    timer.Stop();
                };
                timer.Start(); action(); timer.Stop();
            }
            Assert.NotNull(caption);
            return caption;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ActorAndStyleFilterClearRestoresTheWholeList(bool styles)
        {
            var choices = new System.Collections.Generic.List<ClassicCueChoice>
            {
                new ClassicCueChoice { Name = "Alice", Position = 0 },
                new ClassicCueChoice { Name = "Bob", Position = 1 }
            };
            using (var picker = new ClassicCuePicker(choices, styles, 1, null))
            {
                var filter = (TextBox)typeof(ClassicCuePicker).GetField("_filter", Private).GetValue(picker);
                var list = (ListView)typeof(ClassicCuePicker).GetField("_list", Private).GetValue(picker);
                var clear = picker.Controls.Find("classicFilterClear", true).OfType<Button>().Single();
                Assert.False(clear.Enabled);
                filter.Text = "Alice"; Assert.True(clear.Enabled);
                Click(clear);
                Assert.Equal("", filter.Text); Assert.False(clear.Enabled); Assert.Equal(2, list.Items.Count);
            }
        }

        [Fact]
        public void BookmarkFilterClearRestoresNotesAndCueTextMatches()
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("One", 0, 1000) { Bookmark = "Alice" });
            subtitle.Paragraphs.Add(new Paragraph("Two", 1200, 2200) { Bookmark = "Bob" });
            using (var dialog = new BookmarksGoTo(subtitle))
            {
                var filter = (TextBox)typeof(BookmarksGoTo).GetField("_filter", Private).GetValue(dialog);
                var list = (ListView)typeof(BookmarksGoTo).GetField("listViewBookmarks", Private).GetValue(dialog);
                filter.Text = "Two"; Assert.Equal(1, list.Items.Count);
                Click(dialog.Controls.Find("classicFilterClear", true).OfType<Button>().Single());
                Assert.Equal("", filter.Text); Assert.Equal(2, list.Items.Count);
            }
        }

        [Fact]
        public void EffectGalleryFilterHasAnOperableClearButton()
        {
            var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.HeaderNoStyles };
            subtitle.Paragraphs.Add(new Paragraph("Hello", 0, 1000));
            using (var effects = new ClassicAdvancedEffects(subtitle, "", null))
            using (var timer = new Timer { Interval = 20 })
            {
                var visited = false;
                timer.Tick += (sender, e) =>
                {
                    var gallery = Application.OpenForms.Cast<Form>().FirstOrDefault(form => form != effects && form.Text == "Effect gallery");
                    if (gallery == null) return;
                    timer.Stop();
                    var clear = gallery.Controls.Find("classicFilterClear", true).OfType<Button>().Single();
                    var filter = clear.Parent.Controls.OfType<TextBox>().Single();
                    filter.Text = "no matching effect 12345"; Assert.True(clear.Enabled);
                    Click(clear); Assert.Equal("", filter.Text); Assert.False(clear.Enabled);
                    visited = true; gallery.Close();
                };
                timer.Start(); typeof(ClassicAdvancedEffects).GetMethod("ShowGallery", Private).Invoke(effects, null);
                timer.Stop(); Assert.True(visited);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BookmarkDeleteHonorsThePromptPreferenceAndNoKeepsTheBookmark(bool prompt)
        {
            Configuration.Settings.General.PromptDeleteLines = prompt;
            var subtitle = new Subtitle(); var cue = new Paragraph("One", 0, 1000) { Bookmark = "Note" }; subtitle.Paragraphs.Add(cue);
            var changes = 0;
            using (var dialog = new BookmarksGoTo(subtitle, () => changes++))
            {
                var list = (ListView)typeof(BookmarksGoTo).GetField("listViewBookmarks", Private).GetValue(dialog);
                var handle = list.Handle; list.Items[0].Selected = true;
                if (prompt)
                {
                    Assert.Equal("Delete", AnswerQuestion(() => Call(dialog, "deleteToolStripMenuItem_Click"), DialogResult.No));
                    Assert.Equal("Note", cue.Bookmark); Assert.Equal(0, changes);
                    Assert.Equal("Delete", AnswerQuestion(() => Call(dialog, "deleteToolStripMenuItem_Click"), DialogResult.Yes));
                }
                else Call(dialog, "deleteToolStripMenuItem_Click");
                Assert.Null(cue.Bookmark); Assert.Equal(1, changes);
            }
        }

        [Fact]
        public void ClearBookmarksAsksBeforeRemovingHiddenNotesAndEmptyClearIsANoOp()
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("One", 0, 1000) { Bookmark = "Alice" });
            subtitle.Paragraphs.Add(new Paragraph("Two", 1200, 2200) { Bookmark = "Bob" });
            var changes = 0;
            using (var dialog = new BookmarksGoTo(subtitle, () => changes++))
            {
                ((TextBox)typeof(BookmarksGoTo).GetField("_filter", Private).GetValue(dialog)).Text = "Alice";
                Assert.Equal("Clear", AnswerQuestion(() => Call(dialog, "deleteAllToolStripMenuItem_Click"), DialogResult.No));
                Assert.All(subtitle.Paragraphs, cue => Assert.NotNull(cue.Bookmark)); Assert.Equal(0, changes);
                Assert.Equal("Clear", AnswerQuestion(() => Call(dialog, "deleteAllToolStripMenuItem_Click"), DialogResult.Yes));
                Assert.All(subtitle.Paragraphs, cue => Assert.Null(cue.Bookmark)); Assert.Equal(1, changes);
                Call(dialog, "deleteAllToolStripMenuItem_Click"); Assert.Equal(1, changes);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WebVttClearHonorsThePromptPreferenceAndEmptyClearIsANoOp(bool prompt)
        {
            Configuration.Settings.General.PromptDeleteLines = prompt;
            var subtitle = new Subtitle { Header = "WEBVTT" + Environment.NewLine + Environment.NewLine + "STYLE" + Environment.NewLine + "::cue(.alice) { color: red; }" + Environment.NewLine };
            using (var dialog = new WebVttStyleManager(subtitle, 0))
            {
                var list = (ListView)typeof(WebVttStyleManager).GetField("listViewStyles", Private).GetValue(dialog);
                Assert.Equal(1, list.Items.Count);
                if (prompt)
                {
                    Assert.Equal("Clear", AnswerQuestion(() => Call(dialog, "buttonRemoveAll_Click"), DialogResult.No));
                    Assert.Equal(1, list.Items.Count);
                    Assert.Equal("Clear", AnswerQuestion(() => Call(dialog, "buttonRemoveAll_Click"), DialogResult.Yes));
                }
                else Call(dialog, "buttonRemoveAll_Click");
                Assert.Equal(0, list.Items.Count);
                Call(dialog, "buttonRemoveAll_Click");
            }
        }
    }
}
