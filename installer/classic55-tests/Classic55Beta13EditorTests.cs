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
    public sealed class Classic55Beta13EditorTests : IDisposable
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly string _languageCode = Configuration.Settings.General.Language;
        private readonly Language _language = LanguageSettings.Current;

        public Classic55Beta13EditorTests()
        {
            Configuration.Settings.General.Language = "en-US";
            LanguageSettings.Current = new Language();
        }

        public void Dispose()
        {
            Configuration.Settings.General.Language = _languageCode;
            LanguageSettings.Current = _language;
        }

        [Fact]
        public void GapColorMovesBetweenTheGapAndTheTwoAdjacentTimeCells()
        {
            var settings = Configuration.Settings;
            var oldShortGap = settings.Tools.ListViewSyntaxColorGap;
            var oldOverlap = settings.Tools.ListViewSyntaxColorOverlap;
            var oldMinimum = settings.General.MinimumMillisecondsBetweenLines;
            try
            {
                settings.Tools.ListViewSyntaxColorGap = true;
                settings.Tools.ListViewSyntaxColorOverlap = true;
                settings.General.MinimumMillisecondsBetweenLines = 100;
                ClassicSyntaxGap.Configure(new ClassicEditorPreferences { ColorGapRange = true, GapRangeFrom = 200, GapRangeTo = 300 });

                using (var grid = new SubtitleListView())
                {
                    var subtitle = new Subtitle();
                    subtitle.Paragraphs.Add(new Paragraph("First", 1000, 2000));
                    subtitle.Paragraphs.Add(new Paragraph("Second", 2060, 2500));
                    subtitle.Paragraphs.Add(new Paragraph("Third", 2750, 3400));
                    subtitle.Renumber();
                    grid.InitializeLanguage(LanguageSettings.Current.General, settings);
                    grid.ShowStartColumn("Show");
                    grid.ShowEndColumn("Hide");
                    grid.HideColumn(SubtitleListView.SubtitleColumn.Gap);
                    var fill = typeof(SubtitleListView).GetMethod("Fill", Private, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null);
                    fill.Invoke(grid, new object[] { subtitle, null });

                    var error = settings.Tools.ListViewSyntaxErrorColor;
                    Assert.Equal(error, grid.Items[0].SubItems[grid.ColumnIndexEnd].BackColor);
                    Assert.Equal(error, grid.Items[1].SubItems[grid.ColumnIndexStart].BackColor);
                    Assert.Equal(Color.Khaki, grid.Items[1].SubItems[grid.ColumnIndexEnd].BackColor);
                    Assert.Equal(Color.Khaki, grid.Items[2].SubItems[grid.ColumnIndexStart].BackColor);

                    subtitle.Paragraphs[1].StartTime.TotalMilliseconds = 2200;
                    grid.SetStartTimeAndDuration(1, subtitle.Paragraphs[1], subtitle.Paragraphs[2], subtitle.Paragraphs[0]);
                    Assert.Equal(Color.Khaki, grid.Items[0].SubItems[grid.ColumnIndexEnd].BackColor);
                    Assert.Equal(Color.Khaki, grid.Items[1].SubItems[grid.ColumnIndexStart].BackColor);

                    grid.ShowGapColumn("Gap");
                    fill.Invoke(grid, new object[] { subtitle, null });
                    Assert.Equal(grid.BackColor, grid.Items[0].SubItems[grid.ColumnIndexEnd].BackColor);
                    Assert.Equal(grid.BackColor, grid.Items[1].SubItems[grid.ColumnIndexStart].BackColor);
                    Assert.Equal(Color.Khaki, grid.Items[0].SubItems[grid.ColumnIndexGap].BackColor);
                }
            }
            finally
            {
                ClassicSyntaxGap.Configure(ClassicEditorPreferences.Load());
                settings.Tools.ListViewSyntaxColorGap = oldShortGap;
                settings.Tools.ListViewSyntaxColorOverlap = oldOverlap;
                settings.General.MinimumMillisecondsBetweenLines = oldMinimum;
            }
        }

        [Fact]
        public void CustomResolutionStartsAtTheCurrentDimensionsAndRetainsPresets()
        {
            using (var form = new ExportPngXml())
            using (var timer = new Timer { Interval = 25 })
            {
                var subtitle = new Subtitle();
                subtitle.Paragraphs.Add(new Paragraph("Preview", 1000, 2000) { Number = 1 });
                typeof(ExportPngXml).GetMethod("Initialize", Private).Invoke(form, new object[] { subtitle, new SubRip(), "BDNXML", "preview.srt", null, null });
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-30000, -30000);
                form.ShowInTaskbar = false;
                form.Show();
                var combo = (NikseComboBox)form.Controls.Find("comboBoxResolution", true).Single();
                var setResolution = typeof(ExportPngXml).GetMethod("SetResolution", Private, null, new[] { typeof(string) }, null);
                setResolution.Invoke(form, new object[] { "1234x678" });
                Assert.Equal("1234x678", combo.Text);
                var command = combo.Items[combo.Items.Count - 1];
                var handled = 0;
                decimal initialWidth = 0;
                decimal initialHeight = 0;
                timer.Tick += (sender, args) =>
                {
                    var chooser = Application.OpenForms.OfType<ChooseResolution>().SingleOrDefault();
                    if (chooser == null)
                    {
                        return;
                    }

                    timer.Stop();
                    var width = (NikseUpDown)chooser.Controls.Find("numericUpDownVideoWidth", true).Single();
                    var height = (NikseUpDown)chooser.Controls.Find("numericUpDownVideoHeight", true).Single();
                    initialWidth = width.Value;
                    initialHeight = height.Value;
                    if (++handled == 1)
                    {
                        chooser.DialogResult = DialogResult.Cancel;
                    }
                    else
                    {
                        width.Value = 1751;
                        height.Value = 913;
                        typeof(ChooseResolution).GetMethod("buttonOK_Click", Private).Invoke(chooser, new object[] { sender, args });
                    }
                };

                timer.Start();
                combo.SelectedItem = command;
                Application.DoEvents();
                Assert.Equal(1, handled);
                Assert.Equal(1234m, initialWidth);
                Assert.Equal(678m, initialHeight);
                Assert.Equal("1234x678", combo.Text);

                timer.Start();
                combo.SelectedItem = command;
                Application.DoEvents();
                Assert.Equal(2, handled);
                Assert.Equal("1751x913", combo.Text);
                Assert.Contains("640x272", combo.Items.Cast<string>());
                Assert.Contains("PAL 16:9 (720x576)", combo.Items.Cast<string>());
            }
        }

        [Fact]
        public void CueColorIsScopedToTheSelectedText()
        {
            using (var main = new Main())
            {
                var editor = (SETextBox)main.Controls.Find("textBoxListViewText", true).Single();
                typeof(Main).GetField("_currentSubtitleFormat", Private).SetValue(main, new SubRip());
                editor.Text = "left target right";
                editor.SelectionStart = 5;
                editor.SelectionLength = 6;
                typeof(Main).GetMethod("SetSelectedTextColor", Private).Invoke(main, new object[] { "#123456", editor });
                Assert.Equal("left <font color=\"#123456\">target</font> right", editor.Text);
            }
        }

        [Theory]
        [InlineData(Keys.Delete)]
        [InlineData(Keys.Back)]
        public void EditorLetsDeletionReachTheNativeTextBoxDespiteAnOldCustomBinding(Keys key)
        {
            using (var main = new Main())
            {
                var shortcuts = (MainShortcuts)typeof(Main).GetField("_shortcuts", Private).GetValue(main);
                shortcuts.MainTextBoxBreakAtCursorPosition = key;
                var editor = (SETextBox)main.Controls.Find("textBoxListViewText", true).Single();
                var keyDown = new KeyEventArgs(key);
                typeof(Main).GetMethod("TextBoxListViewTextKeyDown", Private).Invoke(main, new object[] { editor, keyDown });
                Assert.False(keyDown.SuppressKeyPress);
            }
        }
    }
}
