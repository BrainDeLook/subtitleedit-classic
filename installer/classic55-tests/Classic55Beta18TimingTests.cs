using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic.ClassicTiming;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests;

public sealed class Classic55Beta18TimingTests
{
    private const int Rate = 16000;

    /// <summary>Quiet noise with a loud tone in each given (start, end) range.</summary>
    private static float[] Make(double seconds, params (double Start, double End, double Amplitude)[] sounds)
    {
        var random = new Random(1);
        var samples = new float[(int)(seconds * Rate)];
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (double)Rate;
            var x = (random.NextDouble() - 0.5) * 0.004; // about -55 dB
            foreach (var (start, end, amplitude) in sounds)
            {
                if (t >= start && t < end)
                {
                    x += amplitude * Math.Sin(2 * Math.PI * 180 * t);
                }
            }

            samples[i] = (float)x;
        }

        return samples;
    }

    [Fact]
    public void LateStart_IncludesTheQuietSoundBeforeALouderVowel()
    {
        var levels = SpeechOnset.FromSamples(Make(4, (1.72, 1.80, 0.008), (1.80, 3.0, 0.1)), Rate);

        Assert.InRange(SpeechOnset.Find(levels, 1.92, 0)!.Value, 1.70, 1.73);
    }

    [Fact]
    public void Spectrogram_RecoversAQuietLeadOverSteadyLowFrequencyNoise()
    {
        var samples = Make(4, (0, 4, 0.015), (1.80, 3.0, 0.2));
        for (var i = (int)(1.73 * Rate); i < (int)(1.80 * Rate); i++)
        {
            samples[i] += 0.0025f * (float)Math.Sin(2 * Math.PI * 1800 * i / Rate);
        }

        var levels = SpeechOnset.FromSamples(samples, Rate);
        var volumeOnly = new SpeechOnset.Levels(levels.Plain, levels.Bright);

        Assert.InRange(SpeechOnset.Find(volumeOnly, 1.92, 0)!.Value, 1.78, 1.81);
        Assert.InRange(SpeechOnset.Find(levels, 1.92, 0)!.Value, 1.71, 1.74);
    }

    [Fact]
    public void Spectrogram_RecoversAQuietLeadWhenTheStartIsEarly()
    {
        var samples = Make(4, (0, 4, 0.015), (1.80, 3.0, 0.2));
        for (var i = (int)(1.73 * Rate); i < (int)(1.80 * Rate); i++)
        {
            samples[i] += 0.0025f * (float)Math.Sin(2 * Math.PI * 1800 * i / Rate);
        }

        var levels = SpeechOnset.FromSamples(samples, Rate);
        var volumeOnly = new SpeechOnset.Levels(levels.Plain, levels.Bright);

        Assert.InRange(SpeechOnset.Find(volumeOnly, 1.60, 0)!.Value, 1.78, 1.81);
        Assert.InRange(SpeechOnset.Find(levels, 1.60, 0)!.Value, 1.71, 1.74);
    }

    [Fact]
    public void StartInAStopConsonantClosure_FollowsTheSoundBeforeIt()
    {
        var levels = SpeechOnset.FromSamples(Make(4, (1.70, 1.85, 0.1), (1.87, 3.0, 0.1)), Rate);

        Assert.InRange(SpeechOnset.Find(levels, 1.86, 0)!.Value, 1.67, 1.71);
    }

    [Fact]
    public void StartInQuietAfterAClick_MovesLaterToTheSpeech()
    {
        var levels = SpeechOnset.FromSamples(Make(4, (1.80, 1.81, 0.1), (1.88, 3.0, 0.1)), Rate);

        Assert.InRange(SpeechOnset.Find(levels, 1.82, 0)!.Value, 1.86, 1.88);
    }

    [Theory]
    [InlineData(0.2, 1.85, 1.66, 1.74)] // as loud as the voice, like the "rr" in "Sorry": the walk goes on to the vowel
    [InlineData(0.005, 1.88, 1.80, 1.88)] // a near-silent gap is a pause: the voice after it is a word of its own
    public void VoiceStart_StepsOverALoudWeaklyVoicedStretch(double stretchAmplitude, double voiceAgain, double min, double max)
    {
        // Noise, a 180 Hz voice from 1.74 s, unpitched sound from 1.80 s, and the voice again.
        var random = new Random(1);
        var samples = new float[3 * Rate];
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (double)Rate;
            var voice = (t >= 1.74 && t < 1.80) || t >= voiceAgain ? 0.2 * Math.Sin(2 * Math.PI * 180 * t) : 0;
            var stretch = t >= 1.80 && t < voiceAgain ? (random.NextDouble() - 0.5) * 2 * stretchAmplitude : 0;
            samples[i] = (float)(((random.NextDouble() - 0.5) * 0.02) + voice + stretch);
        }

        var fileName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "weak-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            var pcm = typeof(SpeechStartRefiner).GetNestedType("PcmWave", BindingFlags.NonPublic);
            pcm.GetMethod("Write").Invoke(null, new object[] { fileName, samples, Rate });
            var wave = pcm.GetMethod("Open").Invoke(null, new object[] { fileName });
            var method = typeof(SpeechStartRefiner).GetMethod("VoiceStart", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.InRange((double)method.Invoke(null, new[] { wave, (object)(voiceAgain + 0.01) }), min, max);
        }
        finally
        {
            File.Delete(fileName);
        }
    }

    [Theory]
    [InlineData(0, "Mel-Band RoFormer", "vocals", false, 457014016L)]
    [InlineData(1, "HTDemucs", "vocals", false, 84329376L)]
    [InlineData(2, "Inworld Voice Isolator", "voice", true, 129092896L)]
    public void IsolationOptionsUseTheSelectedStemAndThePublishedAssets(int index, string name, string stem, bool cpuOnly, long bytes)
    {
        using var form = new ClassicImproveTimeCodes(new Subtitle(), string.Empty, 0, 25);
        var check = (CheckBox)form.Controls.Find("classicTimingIsolateSpeech", true).Single();
        var models = (ComboBox)form.Controls.Find("classicTimingIsolationModel", true).Single();
        var togglePreview = (CheckBox)form.Controls.Find("classicTimingShowIsolatedWave", true).Single();
        Assert.False(togglePreview.Enabled);
        Assert.Equal(3, models.Items.Count);
        check.Checked = true;
        models.SelectedIndex = index;
        var isolation = models.SelectedItem;
        Assert.StartsWith(name, isolation.ToString());
        var model = (SpeechModel)isolation.GetType().GetProperty("Model").GetValue(isolation);
        var asset = Assert.Single(model.Assets);
        Assert.Equal(bytes, asset.Bytes);
        Assert.Equal(64, asset.Hash.Length);
        var method = typeof(ClassicSpeechExtras).GetMethod("BuildIsolationArguments", BindingFlags.NonPublic | BindingFlags.Static);
        var args = (string)method.Invoke(null, new[] { isolation, "a model.gguf", "source audio.wav", "output folder" });
        Assert.Equal("-m \"a model.gguf\" -f \"source audio.wav\" --separate --stems " + stem +
            " --sep-output-dir \"output folder\"" + (cpuOnly ? " --no-gpu" : string.Empty), args);
    }
}
