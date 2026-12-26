using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.AudioToText;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.AudioToText;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests
{
    public sealed class Classic55Beta18AsrTests : IDisposable
    {
        private readonly string _previousData = Configuration.DataDirectory;
        private readonly string _previousWhisperChoice = Configuration.Settings.Tools.HasSavedWhisperChoice
            ? Configuration.Settings.Tools.WhisperChoice : null;
        private readonly string _root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta18-asr-" + Guid.NewGuid().ToString("N"));

        public Classic55Beta18AsrTests()
        {
            Directory.CreateDirectory(_root);
            typeof(Configuration).GetField(nameof(Configuration.DataDirectory)).SetValue(null, _root);
        }

        public void Dispose()
        {
            Configuration.Settings.Tools.WhisperChoice = _previousWhisperChoice;
            typeof(Configuration).GetField(nameof(Configuration.DataDirectory)).SetValue(null, _previousData);
            Directory.Delete(_root, true);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FreshSpeechDialogSelectsCohereTranscribe2AndExistingLegacyChoiceIsKept(bool keepLegacy)
        {
            Configuration.Settings.Tools.WhisperChoice = keepLegacy ? WhisperChoice.Cpp : null;
            using (var form = new WhisperAudioToText("", new Subtitle(), 0, null, null))
            {
                var engines = (NikseComboBox)form.Controls.Find("comboBoxWhisperEngine", true).Single();
                var models = (NikseComboBox)form.Controls.Find("comboBoxModels", true).Single();
                Assert.Equal(keepLegacy ? WhisperChoice.Cpp : ClassicSpeechCatalog.Crisp, engines.SelectedItem);
                if (!keepLegacy)
                {
                    Assert.Equal("cohere-transcribe-2-q8_0.gguf", ((SpeechModel)models.SelectedItem).Name);
                }
            }
        }

        [Theory]
        [InlineData(ClassicSpeechCatalog.WhisperX, "cpu", "whisperx-standalone.exe")]
        [InlineData(ClassicSpeechCatalog.Qwen, "vulkan", "qwen3-asr.exe")]
        public void AdvancedSettingsRecognizeInstalledRuntimeAndExecutableFallback(string engineName, string build, string executable)
        {
            var engine = ClassicSpeechCatalog.Get(engineName, "");
            var runtime = Path.Combine(ClassicSpeechCatalog.EngineDirectory(engine, build), "package");
            Directory.CreateDirectory(runtime);
            File.WriteAllText(Path.Combine(runtime, executable), "");
            using (var form = new ClassicSpeechSettings(engine, new ClassicSpeechOptions { Variant = build }))
            {
                var status = form.Controls.Find("classicSpeechInstalledVersion", true).Single();
                var open = form.Controls.Find("classicSpeechOpenRuntimeFolder", true).Single();
                var download = form.Controls.Find("classicSpeechDownloadRuntime", true).Single();
                Assert.Contains(build, status.Text);
                Assert.Contains(ClassicSpeechCatalog.PinnedVersion(engine), status.Text);
                Assert.True(open.Enabled);
                Assert.False(download.Enabled);
            }
        }

        [Fact]
        public void ModelRemovalOnlyEnumeratesOwnedAssetsAndProtectsSharedFiles()
        {
            var storage = typeof(ClassicSpeechCatalog).Assembly.GetType("Nikse.SubtitleEdit.Logic.SpeechToText.ClassicSpeechModelStorage", true);
            var existing = storage.GetMethod("ExistingFiles", BindingFlags.Static | BindingFlags.NonPublic);
            var models = Directory.CreateDirectory(Path.Combine(_root, "models")).FullName;
            var owned = Path.Combine(models, "model.gguf");
            var shared = Path.Combine(models, "tokenizer.gguf");
            var manual = Path.Combine(_root, "my-custom.gguf");
            var unknown = Path.Combine(models, "custom-source");
            foreach (var file in new[] { owned, shared, manual, unknown })
            {
                File.WriteAllText(file, "");
            }

            var candidates = new[] { owned, shared, manual, Path.Combine(models, "missing.gguf"), owned };
            var files = (IReadOnlyList<string>)existing.Invoke(null, new object[] { models, candidates, new[] { shared } });
            Assert.Equal(owned, Assert.Single(files));
        }
    }
}
