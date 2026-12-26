using System;
using System.IO;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Core.AutoTranslate;
namespace Classic54Tests;

public sealed class Rc838
{
    [Fact]
    public void GroqRetiredOnlyOnOfficialServer()
    {
        foreach (var model in new[] {
            "llama-3.3-70b-versatile", "llama-3.1-8b-instant", "groq/compound", "groq/compound-mini",
            "qwen/qwen3.6-27b", "qwen/qwen3-32b", "meta-llama/llama-4-scout-17b-16e-instruct",
            "meta-llama/llama-4-maverick-17b-128e-instruct", "moonshotai/kimi-k2-instruct-0905" })
        {
            Assert.Equal("openai/gpt-oss-120b", GroqTranslate.ResolveModel(model, "https://API.GROQ.COM/openai/v1/chat/completions"));
            Assert.Equal(model, GroqTranslate.ResolveModel(model, "https://api.groq.com.example.org/v1"));
        }
        Assert.Equal("openai/gpt-oss-20b", GroqTranslate.ResolveModel("openai/gpt-oss-20b", "https://api.groq.com"));
    }

    [Fact]
    public void NewAndSavedModels()
    {
        foreach (var (id, model) in new[] { ("nvidia", "nvidia/nemotron-3-ultra-550b-a55b"),
            ("route", "claude-sonnet-5"), ("opper", "claude-sonnet-5-5"), ("perplexity", "perplexity/sonar") })
        {
            var path = ClassicTranslationSettings.FileName(id);
            Assert.True(path.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase));
            var original = File.Exists(path) ? File.ReadAllBytes(path) : null;
            try
            {
                if (original != null) File.Delete(path);
                var settings = ClassicTranslationSettings.Load(id);
                Assert.Equal(model, settings.Api.Model);
                settings.Api.Model = "";
                settings.Save(id);
                Assert.Equal(model, ClassicTranslationSettings.Load(id).Api.Model);
                using var translator = new ClassicNewTranslator(id);
                translator.Initialize(settings);
                Assert.Equal(model, settings.Api.Model);
                if (id != "nvidia") continue;
                foreach (var retired in new[] { "google/gemma-4-31b-it", "mistralai/mistral-large-4-1t-a52b" })
                {
                    settings.Api.Model = retired;
                    settings.Api.Url = "https://integrate.api.nvidia.com/v1/chat/completions";
                    settings.Save(id);
                    Assert.Equal(model, ClassicTranslationSettings.Load(id).Api.Model);
                    settings.Api.Url = "https://integrate.api.nvidia.com.example.org/v1";
                    settings.Save(id);
                    Assert.Equal(retired, ClassicTranslationSettings.Load(id).Api.Model);
                }
            }
            finally
            {
                if (original == null) File.Delete(path);
                else File.WriteAllBytes(path, original);
            }
        }
    }
}
