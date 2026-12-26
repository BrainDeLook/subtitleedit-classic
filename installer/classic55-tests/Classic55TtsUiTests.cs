using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms.Tts;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55TtsUiTests : IDisposable
    {
        private readonly string _engine = Configuration.Settings.Tools.TextToSpeechEngine;
        private readonly bool _promptDelete = Configuration.Settings.General.PromptDeleteLines;
        private readonly ClassicQwenReference[] _references = Enumerable.Range(0, 2).Select(i => new ClassicQwenReference { Id = "voice_" + Guid.NewGuid().ToString("N"), Name = "beta8-ui-" + i, Consent = true }).ToArray();
        public Classic55TtsUiTests() { Configuration.Settings.Tools.TextToSpeechEngine = "KugelAudio"; Directory.CreateDirectory(ClassicQwenReference.Folder); }
        public void Dispose()
        {
            Configuration.Settings.Tools.TextToSpeechEngine = _engine;
            Configuration.Settings.General.PromptDeleteLines = _promptDelete;
            foreach (var voice in _references) foreach (var ext in new[] { ".wav", ".txt", ".json" }) File.Delete(Path.Combine(ClassicQwenReference.Folder, voice.Id + ext));
        }

        [Fact]
        public void NewTtsDialogs_KeepKeyboardFocusOnInputsAndListsWhileKeepingAcceptActions()
        {
            using (var local = new ClassicLocalTtsSettingsForm("kugel", new ClassicLocalTtsSettings { Model = "Q4_K" }))
            using (var qwen = new ClassicQwenCloneSettings(new ClassicQwenTtsSettings()))
            using (var import = new ClassicQwenReferenceImport(false))
            {
                Assert.True(local.ActiveControl is ComboBox); Assert.NotNull(local.AcceptButton);
                Assert.True(qwen.ActiveControl is ComboBox); Assert.NotNull(qwen.AcceptButton);
                Assert.Equal("textVoiceName", import.ActiveControl.Name); Assert.NotNull(import.AcceptButton);
            }
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("Hej", 1000, 2000));
            using (var speech = new TextToSpeech(subtitle, new SubRip(), "", null))
            using (var review = new ReviewAudioClips(speech, subtitle, new System.Collections.Generic.List<TextToSpeech.FileNameAndSpeedFactor> { new TextToSpeech.FileNameAndSpeedFactor { Filename = "unloaded.wav", Factor = 1 } }, speech.GetParagraphEngine(subtitle.Paragraphs[0])))
            using (var regenerate = new RegenerateAudioClip(speech, subtitle, 0, speech.GetParagraphEngine(subtitle.Paragraphs[0])))
            {
                Assert.True(review.ActiveControl is ListView); Assert.Equal(DialogResult.None, review.DialogResult);
                Assert.True(regenerate.ActiveControl is TextBox); Assert.Equal("Hej", regenerate.ActiveControl.Text);
                Assert.Equal(DialogResult.None, regenerate.DialogResult);
            }
        }

        [Fact]
        public void VoiceDelete_HonorsDisabledPromptAndPreservesOtherReferences()
        {
            Directory.CreateDirectory(ClassicQwenReference.Folder);
            foreach (var voice in _references)
            {
                // The manager can list an unloaded reference without decoding or playing it.
                File.WriteAllBytes(Path.Combine(ClassicQwenReference.Folder, voice.Id + ".wav"), new byte[0]);
                File.WriteAllText(Path.Combine(ClassicQwenReference.Folder, voice.Id + ".txt"), "");
                File.WriteAllText(Path.Combine(ClassicQwenReference.Folder, voice.Id + ".json"), JsonConvert.SerializeObject(voice));
            }
            Configuration.Settings.General.PromptDeleteLines = false;
            using (var manager = new ClassicVoiceManager())
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var voices = (ListBox)typeof(ClassicVoiceManager).GetField("_voices", flags).GetValue(manager);
                var toolbar = (FlowLayoutPanel)typeof(ClassicVoiceManager).GetField("_toolbar", flags).GetValue(manager);
                var timer = (System.Windows.Forms.Timer)typeof(ClassicVoiceManager).GetField("_previewTimer", flags).GetValue(manager);
                timer.Stop(); timer.Dispose();
                voices.ClearSelected();
                voices.SelectedItem = voices.Items.Cast<ClassicQwenReference>().Single(v => v.Id == _references[0].Id);
                Assert.Equal(_references[0].Id, ((ClassicQwenReference)voices.SelectedItem).Id);
                Assert.Same(voices, manager.ActiveControl);
                var delete = toolbar.Controls.OfType<Button>().Single(b => b.Text == ClassicLocalization.Text("Удалить", "Delete"));
                typeof(Control).GetMethod("OnClick", flags).Invoke(delete, new object[] { EventArgs.Empty });
                foreach (var ext in new[] { ".wav", ".txt", ".json" })
                {
                    Assert.False(File.Exists(Path.Combine(ClassicQwenReference.Folder, _references[0].Id + ext)));
                    Assert.True(File.Exists(Path.Combine(ClassicQwenReference.Folder, _references[1].Id + ext)));
                }
                Assert.DoesNotContain(voices.Items.Cast<ClassicQwenReference>(), v => v.Id == _references[0].Id);
                Assert.Contains(voices.Items.Cast<ClassicQwenReference>(), v => v.Id == _references[1].Id);
            }
        }
    }
}
