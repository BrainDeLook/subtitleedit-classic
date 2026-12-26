using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms.Tts;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicMusic;

namespace Classic54Tests;

public sealed class Classic55Beta17TtsTests : IDisposable
{
    private const int SampleRate = 24000;
    private readonly string _directory = Directory.CreateDirectory(Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory, "tts-beta17-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    [Theory]
    [InlineData(null, "FireRedTTS3")]
    [InlineData("Piper", "Piper")]
    [InlineData("IrodoriCrisp", "Irodori")]
    public void FirstRunDefaultsToFireRedAndSavedEngineStillWins(string saved, string expected)
    {
        var original = Configuration.Settings.Tools.TextToSpeechEngine;
        try
        {
            Configuration.Settings.Tools.TextToSpeechEngine = saved;
            using var form = new TextToSpeech(new Subtitle(), new SubRip(), "", null);
            var engines = (Nikse.SubtitleEdit.Controls.NikseComboBox)form.Controls.Find("nikseComboBoxEngine", true).Single();
            Assert.StartsWith(expected, (string)engines.SelectedItem);
            var names = engines.Items.Cast<string>().ToList();
            var fireRed = names.FindIndex(name => name.StartsWith("FireRedTTS3", StringComparison.Ordinal));
            var higgs = names.FindIndex(name => name.StartsWith("Higgs", StringComparison.Ordinal));
            Assert.StartsWith("MOSS-TTS", names[fireRed + 1]);
            Assert.StartsWith("Qwen3", names[higgs + 1]);
        }
        finally
        {
            Configuration.Settings.Tools.TextToSpeechEngine = original;
        }
    }

    [Fact]
    public void PackagedPiperUpgradeUsesTheNewExecutableAndRetainsLegacyAndModels()
    {
        var root = Directory.CreateDirectory(Path.Combine(_directory, "Piper")).FullName;
        var previous = Path.Combine(root, "piper.exe");
        var model = Path.Combine(root, "custom.onnx");
        File.WriteAllText(previous, "old");
        File.WriteAllText(model, "voice data");
        File.WriteAllText(model + ".json", "voice configuration");
        Assert.Equal(previous, ClassicPiperRuntime.Executable(root));

        var archivePath = Path.Combine(_directory, "piper.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            using var file = new StreamWriter(archive.CreateEntry("piper/engine-1.8.0/piper.exe").Open());
            file.Write("current");
        }

        ClassicPiperRuntime.Install(archivePath, root, CancellationToken.None);
        Assert.True(ClassicPiperRuntime.CurrentVersionInstalled(root));
        Assert.Equal("current", File.ReadAllText(ClassicPiperRuntime.Executable(root)));
        Assert.Equal("old", File.ReadAllText(previous));
        Assert.Equal("voice data", File.ReadAllText(model));
        Assert.Equal("voice configuration", File.ReadAllText(model + ".json"));

        var invalidPath = Path.Combine(_directory, "invalid.zip");
        using (var archive = ZipFile.Open(invalidPath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("piper/engine-1.8.0/missing-executable.txt");
        }

        Assert.Throws<InvalidDataException>(() => ClassicPiperRuntime.Install(invalidPath, root, CancellationToken.None));
        Assert.Equal("current", File.ReadAllText(ClassicPiperRuntime.Executable(root)));
        Assert.Empty(Directory.GetDirectories(root).Where(path => !path.EndsWith("engine-1.8.0", StringComparison.Ordinal)));
    }

    [Fact]
    public void PiperEmbeddedCatalogIncludesBothUrduVoices()
    {
        var voices = ClassicPiperVoices.Load();
        Assert.True(voices.Count >= 189);
        Assert.Contains(voices, voice => voice.ModelShort == "ur_PK-fasih-medium.onnx");
        Assert.Contains(voices, voice => voice.ModelShort == "ur_PK-aegis_female-medium.onnx");
    }

    [Fact]
    public void HiggsTrimsDarkHissButPreservesTheQuietFinalConsonant()
    {
        var vowel = Tone(300, 1.0, 0.5f);
        var consonant = Tone(5700, 0.12, 0.012f);
        var hiss = Tone(2000, 0.28, 0.012f);
        var clip = vowel.Concat(consonant).Concat(hiss).ToArray();
        var path = Path.Combine(_directory, "noisy.wav");
        new MusicAudio(SampleRate, 1, clip).WritePcm16Wav(path);

        Assert.InRange(ClassicCloneOutputTail.TrimFile(path), 180, 220);
        var trimmed = MusicAudio.ReadWav(path);
        Assert.InRange(trimmed.FrameCount, vowel.Length + consonant.Length, clip.Length - 1);
        Assert.Equal(0f, trimmed.Samples[trimmed.Samples.Length - 1]);
        Assert.Null(ClassicCloneOutputTail.FindKeepLength(vowel, SampleRate));
        Assert.Null(ClassicCloneOutputTail.FindKeepLength(new float[SampleRate], SampleRate));
        Assert.Single(Directory.GetFiles(_directory));
    }

    private static float[] Tone(int frequency, double duration, float amplitude)
    {
        var samples = new float[(int)(SampleRate * duration)];
        for (var index = 0; index < samples.Length; index++)
        {
            samples[index] = amplitude * (float)Math.Sin(2 * Math.PI * frequency * index / SampleRate);
        }

        return samples;
    }
}
