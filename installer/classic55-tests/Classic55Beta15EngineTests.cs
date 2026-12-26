using System;
using System.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55Beta15EngineTests
    {
        [Fact]
        public void HyMt3CatalogPreservesModelSamplingIncludingPreviouslyDownloadedHyMt2()
        {
            var models = ClassicLlamaCatalog.TranslateModels.Where(model =>
                model.FileName.StartsWith("Hy-MT3-", StringComparison.Ordinal)).ToArray();
            Assert.Equal(4, models.Length);
            Assert.False(ClassicLlamaCatalog.TranslateModels.Any(model =>
                model.FileName.StartsWith("Hy-MT2-", StringComparison.OrdinalIgnoreCase)));

            foreach (var model in models)
            {
                var custom = ClassicLlamaCatalog.CustomTranslationModel(model.FileName);
                Assert.Equal(model.TopK, custom.TopK);
                Assert.Equal(model.TopP, custom.TopP);
                Assert.Equal(model.RepeatPenalty, custom.RepeatPenalty);
                Assert.Equal(model.PromptTemplate, custom.PromptTemplate);
                Assert.False(custom.CompletionOnly);
            }

            var legacy = ClassicLlamaCatalog.CustomTranslationModel("HY-MT2-7B-Q8_0.gguf");
            Assert.Equal(20, legacy.TopK);
            Assert.Equal(0.6, legacy.TopP);
            Assert.Equal(1.05, legacy.RepeatPenalty);
            Assert.True(legacy.PromptTemplate.Contains("{1}"));
        }

        [Fact]
        public void RubberbandProbeReusesTheInFlightOrCompletedResultForOneExecutable()
        {
            var previous = Configuration.Settings.General.FFmpegLocation;
            try
            {
                Configuration.Settings.General.FFmpegLocation = Environment.GetEnvironmentVariable("CLASSIC_TEST_FFMPEG");
                var first = VideoPreviewGenerator.IsRubberbandAvailableAsync();
                var second = VideoPreviewGenerator.IsRubberbandAvailableAsync();
                Assert.Same(first, second);
                first.GetAwaiter().GetResult();

                using var standard = VideoPreviewGenerator.ChangeSpeed("in.wav", "out.wav", 1.25f);
                using var highQuality = VideoPreviewGenerator.ChangeSpeed("in.wav", "out.wav", 1.25f, rubberband: true);
                Assert.True(standard.StartInfo.Arguments.Contains("atempo=1.25"));
                Assert.True(highQuality.StartInfo.Arguments.Contains("rubberband=tempo=1.25"));

                Configuration.Settings.General.FFmpegLocation += ".missing";
                Assert.False(VideoPreviewGenerator.IsRubberbandAvailableAsync().GetAwaiter().GetResult());
            }
            finally
            {
                Configuration.Settings.General.FFmpegLocation = previous;
            }
        }
    }
}
