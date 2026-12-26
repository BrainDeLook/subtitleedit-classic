using System;
using System.IO;
using System.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Classic54Tests;

public sealed class Classic55Beta15PacTests
{
    private sealed class CancelPicker : Pac.IGetPacEncodingWithSuggestion
    {
        public int Suggestion { get; private set; }

        public int GetPacEncoding(byte[] previewBuffer, string fileName) => -2;

        public int GetPacEncoding(byte[] previewBuffer, string fileName, int suggestedCodePage)
        {
            Suggestion = suggestedCodePage;
            return -2;
        }
    }

    [Fact]
    public void CancelledInteractiveSaveKeepsExistingFileAndSuggestsTheTextCodePage()
    {
        var previous = Pac.GetPacEncodingImplementation;
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N") + ".pac");
        var picker = new CancelPicker();
        try
        {
            File.WriteAllText(path, "keep existing");
            Pac.GetPacEncodingImplementation = picker;
            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph("Да, это меня.", 1000, 2000));
            Assert.False(new Pac().Save(path, source));
            Assert.Equal(Pac.CodePageCyrillic, picker.Suggestion);
            Assert.Equal("keep existing", File.ReadAllText(path));
        }
        finally
        {
            Pac.GetPacEncodingImplementation = previous;
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(Pac.CodePageCyrillic, "Да, это меня.", "Нет, я не знаю.")]
    [InlineData(Pac.CodePageGreek, "Είναι καλά.", "Αυτό μου αρέσει.")]
    [InlineData(Pac.CodePageJapanese, "シンジ、だいじょうぶ？", "ありがとう、シュン。")]
    public void BatchSavePicksCodePageFromTextOnlyForThatSave(int codePage, string first, string second)
    {
        var source = new Subtitle();
        source.Paragraphs.Add(new Paragraph(first, 1000, 2000));
        source.Paragraphs.Add(new Paragraph(second, 3000, 4000));
        var pac = new Pac { BatchMode = true };
        using var stream = new MemoryStream();

        Assert.True(pac.Save("test.pac", stream, source));
        Assert.Equal(-1, pac.CodePage);
        var loaded = new Subtitle();
        new Pac { CodePage = codePage }.LoadSubtitle(loaded, stream.ToArray());
        Assert.Equal(new[] { first, second }, loaded.Paragraphs.Select(cue => cue.Text));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SpanishCapsUseLatinWithOrWithoutLanguageHeader(bool hasHeader)
    {
        var source = new Subtitle();
        if (hasHeader)
        {
            source.Paragraphs.Add(new Paragraph("STORY: 0001168019 OM" + Environment.NewLine + "LANG: ESP", 0, 1000));
        }

        source.Paragraphs.Add(new Paragraph("SE BUSCA POR ASESINATO", 2000, 3000));
        source.Paragraphs.Add(new Paragraph("HA SIDO CAPTADO POR UNA CÁMARA", 4000, 5000));
        source.Paragraphs.Add(new Paragraph("8 DE FEBRERO DE 2003, 08:50 DE LA MAÑANA", 6000, 7000));
        using var stream = new MemoryStream();
        new Pac { BatchMode = true, CodePage = Pac.CodePageLatin }.Save("test.pac", stream, source);

        var buffer = stream.ToArray();
        Assert.Equal(Pac.CodePageLatin, Pac.AutoDetectEncoding(buffer));
        var loaded = new Subtitle();
        new Pac { BatchMode = true }.LoadSubtitle(loaded, buffer);
        Assert.Contains(loaded.Paragraphs, cue => cue.Text.Contains("CÁMARA"));
    }
}
