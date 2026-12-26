using System;
using System.IO;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.ClassicTiming;

namespace Classic54Tests;

public sealed class Classic55Rc3SpeechModelTests : IDisposable
{
    private const string Ultra = "parakeet-ultra-f16.gguf";
    private const string Multilingual = "parakeet-tdt-0.6b-v3-q4_k.gguf";
    private const string EnglishOnly = "parakeet-rnnt-0.6b-q4_k.gguf";

    private readonly string _previousData = Configuration.DataDirectory;
    private readonly string _root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rc3-speech-model-" + Guid.NewGuid().ToString("N"));
    private readonly string _models;

    public Classic55Rc3SpeechModelTests()
    {
        _models = Path.Combine(_root, "ClassicSpeechToText", "Models", "crisp");
        Directory.CreateDirectory(_models);
        typeof(Configuration).GetField(nameof(Configuration.DataDirectory)).SetValue(null, _root);
    }

    public void Dispose()
    {
        typeof(Configuration).GetField(nameof(Configuration.DataDirectory)).SetValue(null, _previousData);
        Directory.Delete(_root, true);
    }

    [Theory]
    [InlineData("ru", Multilingual, Multilingual)]
    [InlineData("en", Multilingual, Multilingual)]
    [InlineData("auto", Multilingual, Multilingual)]
    [InlineData("en", EnglishOnly, EnglishOnly)]
    [InlineData("ru", EnglishOnly, Ultra)]
    [InlineData("auto", EnglishOnly, Ultra)]
    public void ReusesOnlyAnInstalledCompatibleModel(string language, string cachedModel, string expected)
    {
        WriteModel(cachedModel, 1_000_001);
        WriteModel(Ultra, 1_000_001); // A partial pinned file must not shadow a working fallback.
        var preparation = ClassicRetimingJob.Prepare("cpu", "canary-ctc", true, language);

        Assert.Equal(expected, preparation.SpeechCheck.Name);
        if (expected == Ultra)
        {
            Assert.Contains(Ultra, preparation.MissingAssets());
        }
        else
        {
            Assert.DoesNotContain(expected, preparation.MissingAssets());
        }
    }

    [Fact]
    public void MultilingualModelTakesPriorityAndDisabledSpeechCheckNeedsNoModel()
    {
        WriteModel(EnglishOnly, 1_000_001);
        WriteModel(Multilingual, 1_000_001);
        Assert.Equal(Multilingual, ClassicRetimingJob.Prepare("cpu", "canary-ctc", true, "en").SpeechCheck.Name);
        Assert.Null(ClassicRetimingJob.Prepare("cpu", "canary-ctc", false, "en").SpeechCheck);
    }

    private void WriteModel(string name, long size)
    {
        using var file = File.Create(Path.Combine(_models, name));
        file.SetLength(size);
    }
}
