using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Forms.Tts;

namespace Classic54Tests
{
    public sealed class Classic55InterfaceLayoutTests : IDisposable
    {
        private readonly string _language = Configuration.Settings.General.Language;
        private readonly string _engine = Configuration.Settings.Tools.TextToSpeechEngine;
        private readonly Language _translation = LanguageSettings.Current;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        public void Dispose()
        {
            Configuration.Settings.General.Language = _language;
            Configuration.Settings.Tools.TextToSpeechEngine = _engine;
            LanguageSettings.Current = _translation;
        }

        [Theory]
        [InlineData("ru-RU")]
        [InlineData("en-US")]
        public void MusicFeedbackAndActionsRemainVisibleWhileSettingsScroll(string language)
        {
            Configuration.Settings.General.Language = language;
            using (var form = new ClassicBackgroundMusic())
            {
                form.Size = form.MinimumSize;
                form.Show(); Application.DoEvents();
                var progress = (Control)typeof(ClassicBackgroundMusic).GetField("_progress", Private).GetValue(form);
                var cancel = (Control)typeof(ClassicBackgroundMusic).GetField("_cancel", Private).GetValue(form);
                var result = (Control)typeof(ClassicBackgroundMusic).GetField("_showResult", Private).GetValue(form);
                var scroll = form.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<Panel>().Single(p => p.AutoScroll);
                scroll.AutoScrollPosition = new Point(0, 2000); Application.DoEvents();
                foreach (var control in new[] { progress, cancel, result })
                {
                    var bounds = form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
                    Assert.True(form.ClientRectangle.Contains(bounds), control.Text + " must remain inside the visible form");
                    Assert.False(scroll.Contains(control));
                }
                form.Close();
            }
        }

        [Fact]
        public void BatchOutputFormatAndEncodingStayVisibleAtMinimumHeight()
        {
            using (var form = new BatchConvert(SystemIcons.Application))
            {
                form.Show(); Application.DoEvents();
                form.Size = form.MinimumSize; Application.DoEvents();
                foreach (var name in new[] { "comboBoxSubtitleFormats", "comboBoxEncoding" })
                {
                    var control = form.Controls.Find(name, true).Single();
                    var output = control.Parent;
                    Assert.True(output.ClientRectangle.Contains(control.Bounds), name + " must stay inside the output group");
                    Assert.True(form.ClientRectangle.Contains(form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle))));
                }
                form.Close();
            }
        }

        [Fact]
        public void ImageExportKeepsShadowControlsWithinSettingsAtMinimumWidth()
        {
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("Preview", 1000, 2000));
            using (var form = new ExportPngXml())
            {
                typeof(ExportPngXml).GetMethod("Initialize", Private).Invoke(form, new object[] { subtitle, new SubRip(), "BLURAYSUP", "review.srt", null, null });
                form.Show(); Application.DoEvents(); form.Size = form.MinimumSize; Application.DoEvents();
                var group = form.Controls.Find("groupBoxImageSettings", true).Single();
                foreach (Control control in group.Controls)
                    if (control.Visible) Assert.True(group.ClientRectangle.Contains(control.Bounds), control.Name + " must fit image settings");
                form.Close();
            }
        }

        [Fact]
        public void VideoToolsKeepFileAndOutputActionsInsideCompactWindowWithLongPath()
        {
            using (var form = new ClassicVideoToolsForm(""))
            {
                var path = (TextBox)typeof(ClassicVideoToolsForm).GetField("_path", Private).GetValue(form);
                path.Text = @"C:\Video\" + new string('a', 180) + ".mkv";
                form.Show(); Application.DoEvents(); form.Size = form.MinimumSize; Application.DoEvents();
                foreach (var field in new[] { "_path", "_open", "_run" })
                {
                    var control = (Control)typeof(ClassicVideoToolsForm).GetField(field, Private).GetValue(form);
                    Assert.True(form.ClientRectangle.Contains(form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle))), field + " must stay visible");
                }
                var tabs = (TabControl)typeof(ClassicVideoToolsForm).GetField("_tabs", Private).GetValue(form);
                tabs.SelectedIndex = 2; Application.DoEvents();
                var offset = (Control)typeof(ClassicVideoToolsForm).GetField("_captionOffset", Private).GetValue(form);
                Assert.True(offset.Parent.ClientRectangle.Contains(offset.Bounds));
                form.Close();
            }
        }

        [Fact]
        public void OcrKeepExistingLabelFitsTheWholeSettingsColumn()
        {
            Configuration.Settings.General.Language = "ru-RU";
            using (var form = new ClassicVideoOcr("", new Subtitle()))
            {
                form.Size = form.MinimumSize;
                form.Show(); Application.DoEvents();
                var check = (CheckBox)typeof(ClassicVideoOcr).GetField("_keepExisting", Private).GetValue(form);
                Assert.True(check.Width >= check.GetPreferredSize(Size.Empty).Width);
                Assert.Equal(2, ((TableLayoutPanel)check.Parent).GetColumnSpan(check));
                form.Close();
            }
        }

        [Theory]
        [InlineData("ru-RU", "Qwen3Crisp")]
        [InlineData("en-US", "Qwen3Crisp")]
        [InlineData("ru-RU", "KugelAudio")]
        [InlineData("en-US", "KugelAudio")]
        public void LocalSpeechButtonsFitTheirCaptionsAndVoiceRow(string language, string engine)
        {
            Configuration.Settings.General.Language = language;
            LanguageSettings.Current = new Language();
            Configuration.Settings.Tools.TextToSpeechEngine = engine;
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("Sample", 1000, 2000));
            using (var form = new TextToSpeech(subtitle, new SubRip(), "", null))
            {
                form.Show(); Application.DoEvents();
                var download = form.Controls.Find(engine == "Qwen3Crisp" ? "buttonQwenDownload" : "buttonLocalDownload", true).Single();
                var settings = form.Controls.Find(engine == "Qwen3Crisp" ? "buttonQwenSettings" : "buttonLocalSettings", true).Single();
                var test = form.Controls.Find("buttonTestVoice", true).Single();
                var voice = form.Controls.Find("nikseComboBoxVoice", true).Single();
                foreach (var button in new[] { test, download, settings })
                    Assert.True(button.Width >= button.GetPreferredSize(Size.Empty).Width, button.Text + " must fit");
                Assert.True(test.Right < download.Left && download.Right < settings.Left);
                Assert.True(settings.Right <= voice.Right);
                form.Close();
            }
        }
    }
}



