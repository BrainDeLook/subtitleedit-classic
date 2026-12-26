using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms.Tts;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicTiming;

namespace Classic54Tests;

public sealed class Classic55Beta16SpeechTests : IDisposable
{
    private const BindingFlags PrivateMethods = BindingFlags.NonPublic | BindingFlags.Instance;
    private const int SampleRate = 16000;
    private readonly string _folder = Directory.CreateDirectory(
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "speech16-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void IrodoriDefaultsToJapaneseAndUsesThePinnedModelAndCodec()
    {
        var definition = ClassicLocalTts.Catalog.Single(engine => engine.Id == "irodori");
        var settings = ClassicLocalTtsSettings.Load(definition.Id);
        using var engine = new ClassicLocalTts(definition.Id, settings);
        var payload = engine.BuildPayload("こんにちは。", settings.Voice, "");

        Assert.Equal("irodori-tts", definition.Backend);
        Assert.True(definition.Codec);
        Assert.True(definition.SupportsAudioOnlyPerLineClone);
        Assert.False(definition.RequiresReferenceTranscript);
        Assert.False(definition.SupportsSpeed);
        Assert.Equal("ja", (string)payload["language"]);
        Assert.Equal("こんにちは。", (string)payload["input"]);
        Assert.Equal("wav", (string)payload["response_format"]);
        Assert.False(payload.ContainsKey("voice"));
        Assert.False(payload.ContainsKey("speed"));

        var files = definition.Model(settings.Model).Files;
        Assert.Equal(new[] { 623279968L, 196142560L }, files.Select(file => file.Bytes));
        Assert.Equal(new[]
        {
            "21a96241aaa71db847854c90c8c39623d39978261eaa3c362829d3937fd0f37d",
            "837df284f23d2690e28868e8e93e3dcb651784b1ac169ed5440acecef64d4135",
        }, files.Select(file => file.Hash));
    }

    [Fact]
    public async Task SpokenTextUsesTheSpeechCopyAndSurvivesExportAndImport()
    {
        var subtitle = new Subtitle();
        var cue = new Paragraph("<i>XYZ</i>", 1000, 2000);
        subtitle.Paragraphs.Add(cue);
        var audioPath = Path.Combine(_folder, "cue.wav");
        WritePcmWave(audioPath, new float[SampleRate]);

        var originalEngine = Configuration.Settings.Tools.TextToSpeechEngine;
        Configuration.Settings.Tools.TextToSpeechEngine = "IrodoriCrisp";
        ClassicTtsSession session;
        try
        {
            using var form = new TextToSpeech(subtitle, new SubRip(), "", null);
            var setOverride = typeof(TextToSpeech).GetMethod("SetSpokenTextOverride", PrivateMethods);
            setOverride.Invoke(form, new object[] { cue, " エックスワイゼット " });
            var speaking = typeof(TextToSpeech).GetMethod("SpeakingSubtitle", PrivateMethods);
            var spoken = (Subtitle)speaking.Invoke(form, new object[] { subtitle, false, null });
            Assert.Equal("エックスワイゼット", Assert.Single(spoken.Paragraphs).Text);
            Assert.Equal("<i>XYZ</i>", cue.Text);

            var clip = new TextToSpeech.FileNameAndSpeedFactor { Filename = audioPath, Factor = 1 };
            session = form.CreateSpeechSession(subtitle, new List<TextToSpeech.FileNameAndSpeedFactor> { clip }, new[] { true });

            form.RestoreSessionRow(cue, new ClassicTtsSessionItem { Text = cue.Text, StartMs = 1000, EndMs = 2000 });
            var restored = (Subtitle)speaking.Invoke(form, new object[] { subtitle, false, null });
            Assert.Equal("<i>XYZ</i>", Assert.Single(restored.Paragraphs).Text);
        }
        finally
        {
            Configuration.Settings.Tools.TextToSpeechEngine = originalEngine;
        }
        var path = Path.Combine(_folder, "session.json");
        await ClassicTtsSession.ExportAsync(session, path, CancellationToken.None).ConfigureAwait(false);

        var copy = ClassicTtsSession.Copy(ClassicTtsSession.Load(path));
        var item = Assert.Single(copy.Items);
        Assert.Equal("<i>XYZ</i>", item.Text);
        Assert.Equal("エックスワイゼット", item.SpokenText);
        Assert.True(File.Exists(item.AudioFileName));
        Assert.False(string.Equals(audioPath, item.AudioFileName, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(4.40, 4.18)]
    [InlineData(4.62, 4.40)]
    public async Task TimingSweepCorrectsDisplacedWordTimesAndRemovesItsPaddedClips(double aligned, double heard)
    {
        const double wordStart = 4.53;
        const float slope = 0.1f;
        var audioPath = Path.Combine(_folder, "source.wav");
        var samples = new float[10 * SampleRate];
        for (var i = (int)(wordStart * SampleRate); i < samples.Length; i++)
        {
            samples[i] = 0.001f + ((i / (float)SampleRate) - (float)wordStart) * slope;
        }

        WritePcmWave(audioPath, samples);

        var clips = 0;
        Task<IReadOnlyList<SpeechToTextCheck.HeardWord>> Transcribe(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            clips++;
            using var reader = new BinaryReader(File.OpenRead(path));
            reader.BaseStream.Position = 44 + SampleRate; // 44-byte header followed by half a second of silence.
            var intoWord = (reader.ReadInt16() / 32768f - 0.001f) / slope;
            var word = intoWord <= 0.1 ? "i" : "more";
            IReadOnlyList<SpeechToTextCheck.HeardWord> words = new[] { new SpeechToTextCheck.HeardWord(word, 9.9, 9.9) };
            return Task.FromResult(words);
        }

        var lines = new[] { new SubtitleRetimer.Line("I know you.", 4.48, 6.1) };
        var results = new[] { new SubtitleRetimer.LineResult(aligned, 6.1, SubtitleRetimer.LineStatus.Retimed) };
        var candidates = new[] { new SpeechToTextCheck.StartCandidate(0, heard, 0) };
        var context = new SpeechStartRefiner.Context(audioPath, _folder, Transcribe);
        await SpeechStartRefiner.ApplyAsync(lines, results, candidates, context, new SubtitleRetimer.Options(), CancellationToken.None);

        Assert.InRange(results[0].StartSeconds, 4.44, 4.535);
        Assert.InRange(clips, 3, 8);
        Assert.Equal(audioPath, Assert.Single(Directory.GetFiles(_folder)));
    }

    private static void WritePcmWave(string path, float[] samples)
    {
        var pcmWave = typeof(SpeechStartRefiner).GetNestedType("PcmWave", BindingFlags.NonPublic);
        pcmWave.GetMethod("Write").Invoke(null, new object[] { path, samples, SampleRate });
    }
}
