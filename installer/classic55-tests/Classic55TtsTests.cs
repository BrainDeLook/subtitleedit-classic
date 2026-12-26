using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms.Tts;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicCast;

namespace Classic54Tests
{
    public sealed class Classic55TtsTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tts55-" + Guid.NewGuid().ToString("N"));
        private readonly string _originalEngine = Configuration.Settings.Tools.TextToSpeechEngine;
        public Classic55TtsTests() { Directory.CreateDirectory(_folder); Configuration.Settings.Tools.TextToSpeechEngine = "KugelAudio"; }
        public void Dispose() { Configuration.Settings.Tools.TextToSpeechEngine = _originalEngine; Directory.Delete(_folder, true); }
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        private static object Call(object target, string name, params object[] values) => target.GetType().GetMethod(name, Private).Invoke(target, values);
        private string Wave(string name)
        {
            var file = Path.Combine(_folder, name + ".wav");
            using (var output = new BinaryWriter(File.Create(file)))
            {
                output.Write(Encoding.ASCII.GetBytes("RIFF")); output.Write(48036);
                output.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); output.Write(16);
                output.Write((short)1); output.Write((short)1); output.Write(24000); output.Write(48000);
                output.Write((short)2); output.Write((short)16); output.Write(Encoding.ASCII.GetBytes("data")); output.Write(48000);
                for (var i = 0; i < 24000; i++) output.Write((short)(Math.Sin(i / 20.0) * 1200));
            }
            return file;
        }
        [Theory]
        [InlineData("cpu", 10878971L, "35cded35f79e3268d6db2c9e7e95cab7820c69aa4bb3ad5a079cd0b91e6da7d6")]
        [InlineData("cuda", 843616333L, "ad216cd48cc96448f1d6aa2854b6f9250e4c568de7efc56d10d21deb791c46d6")]
        [InlineData("vulkan", 37940045L, "62769001ed931fd93b221c73404a5cc03ae54a9697ef118f7da8d28537067ef1")]
        public void RuntimeArchive_MatchesPublishedRc5Assets(string variant, long bytes, string hash)
        {
            var package = ClassicAudioCpp.GetRuntimeArchive(variant);
            Assert.Equal(bytes, package.Bytes); Assert.Equal(hash, package.Hash);
            Assert.Contains("/audiocpp-indextts25-2026-12-14/", package.Url);
            Assert.EndsWith("windows-x86_64-" + variant + ".zip", package.Url);
            Assert.Throws<ArgumentException>(() => ClassicAudioCpp.GetRuntimeArchive("cuda13"));
        }

        [Fact]
        public void Zonos3_MapsPresetToMatchedEmbeddingAndLeavesDefaultUnconditioned()
        {
            var definition = ClassicLocalTts.Catalog.Single(engine => engine.Id == "zonos");
            var settings = new ClassicLocalTtsSettings { Model = definition.Models[0].Key };
            var preset = definition.Presets.Single(voice => voice.StartsWith("Chinese - Meilin", StringComparison.Ordinal));
            var payload = ClassicExtendedTts.Payload(definition, settings, "你好", preset, false);
            Assert.Equal("Meilin_zh-energetic_F_1", (string)payload["voice"]);
            Assert.False(payload.ContainsKey("language"));
            Assert.False(ClassicExtendedTts.Payload(definition, settings, "Hi", "Default", false).ContainsKey("voice"));
            var files = definition.Model(settings.Model).Files;
            Assert.Equal(27, files.Count(file => file.File.EndsWith(".embedding.npy", StringComparison.Ordinal)));
            Assert.Contains("Mandarin%20Chinese", files.Single(file => file.File == "voices/Meilin_zh-energetic_F_1.embedding.npy").Url);
            var arguments = ClassicExtendedTts.ServerArguments(definition, settings, preset, "", _folder, 9123);
            Assert.Contains("--backend zonos3", arguments);
            Assert.Contains("--codec-model", arguments);
            Assert.Contains(Path.Combine("models", "voices"), arguments);
            Assert.False(definition.SupportsCloning);
        }
        [Theory]
        [InlineData("Q4_K")]
        [InlineData("Q8_0")]
        public void KugelCloneConfig_UsesSelectedGgufAndSeparateEncoderWithSpecOverride(string model)
        {
            var definition = ClassicLocalTts.Catalog.Single(d => d.Id == "kugel");
            var config = JObject.FromObject(ClassicAudioCpp.Config(definition, new ClassicLocalTtsSettings { Model = model, Variant = "cpu" }, 9123));
            var entry = config["models"][0];
            Assert.Equal("tts", (string)entry["task"]); Assert.Equal("kugelaudio", (string)entry["family"]);
            Assert.EndsWith(definition.Model(model).Files[0].File.Replace('/', Path.DirectorySeparatorChar), ((string)entry["path"]).Replace('/', Path.DirectorySeparatorChar));
            Assert.EndsWith(ClassicAudioCpp.KugelModelSpec, (string)entry["model_spec_override"]);
            Assert.EndsWith(ClassicAudioCpp.KugelReferenceEncoder, (string)entry["session_options"]["kugelaudio.reference_encoder_path"]);
            Assert.Equal(687428480L, definition.Model(model).Files.Single(f => f.File.EndsWith(ClassicAudioCpp.KugelReferenceEncoder)).Bytes);
            Assert.True(definition.SupportsCloning); Assert.True(definition.SupportsAudioOnlyPerLineClone);
            Assert.False(definition.RequiresReferenceTranscript);
        }
        [Theory]
        [InlineData("")]
        [InlineData("Shared reference transcript from Qwen")]
        public void KugelPayload_DistinguishesPresetFromReferenceWithoutTranscript(string transcript)
        {
            var definition = ClassicLocalTts.Catalog.Single(d => d.Id == "kugel");
            var settings = new ClassicLocalTtsSettings { Model = "Q4_K" };
            var preset = JObject.FromObject(ClassicAudioCpp.Payload(definition, settings, "Hej", "clear", "", _folder));
            Assert.Equal("clear", (string)preset["options"]["voice_id"]); Assert.Null(preset["voice_ref"]);
            var reference = JObject.FromObject(ClassicAudioCpp.Payload(definition, settings, "Hej", "voice_123", transcript, _folder));
            Assert.Equal("path", (string)reference["voice_ref"]["type"]);
            Assert.Equal(Path.Combine(_folder, "voice_123.wav"), (string)reference["voice_ref"]["path"]);
            Assert.Null(reference["options"]); Assert.Equal("kugel", (string)reference["model"]);
            Assert.Throws<ArgumentException>(() => ClassicAudioCpp.Payload(ClassicLocalTts.Catalog.Single(d => d.Id == "voxtraltts"), settings, "Hi", "foreign", "", _folder));
        }
        [Theory]
        [InlineData(false, true, 0.0, 0.0, false)]
        [InlineData(false, true, 0.5, 0.5, false)]
        [InlineData(true, true, 0.0, 0.5, false)]
        [InlineData(true, true, 0.1, 0.5, false)]
        [InlineData(true, true, 0.4, 0.5, false)]
        [InlineData(true, false, 0.5, 0.5, false)]
        [InlineData(true, true, 0.49, 0.5, true)]
        [InlineData(true, true, 1.7, 2.0, false)]
        [InlineData(true, true, 1.99, 2.0, true)]
        [InlineData(true, true, 0.0, 0.0, false)]
        [InlineData(true, true, double.NaN, 0.5, false)]
        [InlineData(true, true, double.PositiveInfinity, 0.5, false)]
        [InlineData(true, true, 0.5, double.NaN, false)]
        [InlineData(true, true, 0.5, double.PositiveInfinity, false)]
        public void ReviewAutoContinue_WaitsForLoadedAudioAndItsActualEnd(bool loaded, bool paused, double position, double duration, bool expected)
        {
            var check = typeof(ReviewAudioClips).GetMethod("ReviewClipHasFinished", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.Equal(expected, (bool)check.Invoke(null, new object[] { loaded, paused, position, duration }));
        }
        [Fact]
        public async Task SessionExport_PreservesAudioOnlyPerLineReferenceAfterOriginalFilesAreRemoved()
        {
            var clip = Wave("clip"); var reference = Wave("reference");
            var source = new ClassicTtsSession();
            source.Items.Add(new ClassicTtsSessionItem { Text = "Hej", StartMs = 1000, EndMs = 2000, EngineName = "KugelAudio (audio.cpp)", VoiceName = "temporary", VoiceDisplayName = "Line voice", VoiceFileName = reference, VoiceTranscript = "", PerLineVoice = true, AudioFileName = clip });
            var file = Path.Combine(_folder, "session.json");
            await ClassicTtsSession.ExportAsync(source, file, CancellationToken.None);
            File.Delete(clip); File.Delete(reference);
            var loaded = ClassicTtsSession.Load(file); var item = Assert.Single(loaded.Items);
            Assert.True(item.PerLineVoice); Assert.Equal("", item.VoiceTranscript);
            Assert.True(File.Exists(item.VoiceFileName)); Assert.True(File.Exists(item.AudioFileName));
            Assert.Equal(1.0, ClassicVoiceAssets.WaveSeconds(item.VoiceFileName), 0.001);
        }
        [Fact]
        public void ReviewVoiceRefresh_KeepsCloneChoiceAndDoesNotResetAnExplicitPreset()
        {
            var subtitle = new Subtitle(); var paragraph = new Paragraph("Hej", 1000, 2000); subtitle.Paragraphs.Add(paragraph);
            using (var form = new TextToSpeech(subtitle, new SubRip(), "", null))
            using (var combo = new NikseComboBox())
            {
                Set(form, "_perLineOriginal", subtitle);
                var saved = new ClassicTtsSessionItem { Text = "Hej", StartMs = 1000, EndMs = 2000, EngineName = "KugelAudio (audio.cpp)", VoiceName = "expired_reference", VoiceFileName = Wave("saved"), PerLineVoice = true };
                form.RestoreSessionRow(paragraph, saved);
                form.SetCurrentVoices(combo, paragraph);
                Assert.True(combo.SelectedItem is TextToSpeech.CloneFromVideoVoice);
                combo.Items.Clear(); form.SetCurrentVoices(combo, paragraph);
                Assert.True(combo.SelectedItem is TextToSpeech.CloneFromVideoVoice);
                saved.PerLineVoice = false; saved.VoiceName = "clear";
                form.RestoreSessionRow(paragraph, saved); form.SetCurrentVoices(combo, paragraph);
                Assert.Equal("clear", combo.SelectedItem);
                Assert.Contains(combo.Items.Cast<object>(), v => v is TextToSpeech.CloneFromVideoVoice);
            }
        }
        [Fact]
        public async Task ReviewExplicitVoice_BypassesVideoExtractionAndRemovesPerLineBinding()
        {
            var subtitle = new Subtitle(); var paragraph = new Paragraph("Hej", 1000, 2000); subtitle.Paragraphs.Add(paragraph);
            using (var form = new TextToSpeech(subtitle, new SubRip(), "missing-video.mkv", null))
            {
                SynchronizationContext.SetSynchronizationContext(null);
                Set(form, "_perLineOriginal", subtitle); Set(form, "_castRegenerationVoice", "clear");
                form.RestoreSessionRow(paragraph, new ClassicTtsSessionItem { Text = "Hej", StartMs = 1000, EndMs = 2000, EngineName = "KugelAudio (audio.cpp)", VoiceName = "deleted", VoiceFileName = "missing-reference.wav", PerLineVoice = true });
                Assert.Null(await (Task<string>)Call(form, "PerLineReferenceAsync", paragraph, CancellationToken.None, "kugel"));
                Call(form, "RememberRegeneratedSessionRow", paragraph, "clear", new TextToSpeech.FileNameAndSpeedFactor { Filename = Wave("manual") });
                var item = form.CaptureSessionRow(paragraph, null, true);
                Assert.False(item.PerLineVoice); Assert.Equal("clear", item.VoiceName); Assert.Equal("", item.VoiceFileName);
            }
        }
        [Fact]
        public async Task ReviewSavedClone_ReusesDurableReferenceWithoutOriginalVideoAndSurvivesTemporaryCleanup()
        {
            var subtitle = new Subtitle(); var paragraph = new Paragraph("Hej", 1000, 2000); subtitle.Paragraphs.Add(paragraph);
            using (var form = new TextToSpeech(subtitle, new SubRip(), "missing-video.mkv", null))
            {
                SynchronizationContext.SetSynchronizationContext(null);
                Set(form, "_waveFolder", _folder); Set(form, "_castRegenerationVoice", TextToSpeech.CloneFromVideoVoiceId);
                form.RestoreSessionRow(paragraph, new ClassicTtsSessionItem { Text = "Hej", StartMs = 1000, EndMs = 2000, EngineName = "KugelAudio (audio.cpp)", VoiceName = "deleted", VoiceDisplayName = "Saved line", VoiceFileName = Wave("original-line"), PerLineVoice = true });
                var voice = await (Task<string>)Call(form, "PerLineReferenceAsync", paragraph, CancellationToken.None, "kugel");
                Assert.True(ClassicExtendedTts.IsPerLineVoice(voice));
                var staged = form.CaptureSessionRow(paragraph, null, true);
                Assert.True(staged.PerLineVoice); Assert.Contains("session-refs", staged.VoiceFileName);
                Assert.True(File.Exists(staged.VoiceFileName));
                Call(form, "CleanupPerLineReferences");
                Assert.False(File.Exists(Path.Combine(ClassicQwenReference.Folder, voice + ".wav")));
                Assert.True(File.Exists(form.CaptureSessionRow(paragraph, null, true).VoiceFileName));
            }
        }
    }
}
