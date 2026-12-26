using System;
using System.IO;
using System.Linq;
using System.Text;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.VobSub;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests;

public sealed class Classic55Rc4Tests
{
    [Fact]
    public void FailingSubtitleWritePreservesOriginalBytesAndCleansUpTemporaryFile()
    {
        var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "safe-save-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, "file.srt");
        try
        {
            var encoding = new UnicodeEncoding(false, true);
            SubtitleFileWrite.Text(target, "First", encoding);
            Assert.Throws<IOException>(() => SubtitleFileWrite.Write(target, stream =>
            {
                stream.WriteByte(42);
                throw new IOException("fixture");
            }));
            Assert.Equal("First", File.ReadAllText(target));
            Assert.Single(Directory.GetFiles(folder));
            SubtitleFileWrite.Text(target, "Second", encoding);
            Assert.Equal("Second", File.ReadAllText(target));
        }
        finally
        {
            File.Delete(target);
            Directory.Delete(folder);
        }
    }

    [Theory]
    [InlineData("movie.deu", "en", "movie.eng")]
    [InlineData("movie_ger.sdh", "fr", "movie_fre.sdh")]
    [InlineData("movie-fr-CA", "en", "movie-en")]
    [InlineData("movie.de", "fr-CA", "movie.fr-CA")]
    public void ReplacesLanguageWhilePreservingSubtitleNameConvention(string source, string target, string expected) =>
        Assert.Equal(expected, SubtitleFileNameLanguage.Parse(source).ForTranslation(target));

    [Fact]
    public void VobSubIndexKeepsTrackIdsAndLanguage()
    {
        var idx = new Idx(new System.Collections.Generic.List<string>
        {
            "id: en, index: 0", "timestamp: 00:00:01:000, filepos: 000000000",
            "id: da, index: 4", "timestamp: 00:00:02:000, filepos: 000000800"
        });
        Assert.Equal(new[] { 0, 4 }, idx.IdxParagraphs.Select(p => p.TrackIndex));
        Assert.Equal(new[] { "en", "da" }, idx.IdxParagraphs.Select(p => p.LanguageCode));
    }

    [Fact]
    public void HaasDialogueVariantsUseJapanese()
    {
        var engine = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, "parakeet");
        var models = engine.Models.Where(model => model.Name.StartsWith("haas-ja-v1.0-dialogue-", StringComparison.Ordinal)).ToArray();
        Assert.Equal(3, models.Length);
        Assert.All(models, model => Assert.Equal("ja", Assert.Single(ClassicSpeechCatalog.ModelLanguages(engine, model)).Code));
    }
}
