using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic.Ocr;

namespace Classic54Tests;

public sealed class Classic55Beta20OcrEncodingTests
{
    [Theory]
    [InlineData("fra", "RÍO", "rio")]
    [InlineData("fra", "MÌO", "mio")]
    [InlineData("eng", "DÏAZ", "diaz")]
    [InlineData("fra", "dîner", "diner")]
    [InlineData("fra", "croître", "croitre")]
    [InlineData("fra", "enchaînement", "enchainement")]
    [InlineData("fra", "flûte", "flute")]
    [InlineData("fra", "DÎNER", "diner")]
    [InlineData("fra", "FLÛTE", "flute")]
    public void ImageMatcherKeepsAccentsEvenWhenTheDictionaryKnowsThePlainWord(string language, string input, string known)
    {
        var repairs = new OcrImageMatcherRepairs(word => word.Equals(known, StringComparison.OrdinalIgnoreCase), language);
        Assert.Equal(input, repairs.RepairWord(input));
    }

    [Theory]
    [InlineData("fra", "oû", "où")]
    [InlineData("fra", "ìcí", "ici")]
    [InlineData("fra", "MAÏTRE", "MAÎTRE")]
    [InlineData("eng", "movíes", "movies")]
    public void ImageMatcherStillRepairsActualAccentConfusions(string language, string input, string known)
    {
        var repairs = new OcrImageMatcherRepairs(word => word.Equals(known, StringComparison.Ordinal), language);
        Assert.Equal(known, repairs.RepairWord(input));
    }

    [Fact]
    public void NOcrCorrectionPipelineKeepsFrenchCircumflexesAndCorrectsWhereAccent()
    {
        using var parent = new Form();
        using var engine = new OcrFixEngine("fra", string.Empty, parent, true);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var known = (HashSet<string>)typeof(OcrFixEngine).GetField("_wordSpellOkList", flags).GetValue(engine);
        known.UnionWith(new[] { "diner", "flute", "où", "ou", "rio" });
        var input = "RÍO, un dîner et une flûte. Cole, oû es-tu ?";
        Assert.Equal("RÍO, un dîner et une flûte. Cole, où es-tu ?",
            engine.FixOcrErrors(input, new Subtitle(), 0, string.Empty, string.Empty, false, OcrFixEngine.AutoGuessLevel.None));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CharacterTrainingKeepsExtraActionsTogetherBeforeOk(bool nOcr)
    {
        using var form = nOcr ? (Form)new VobSubOcrNOcrCharacter() : new VobSubOcrCharacter();
        var actions = new[] { "buttonOnce", nOcr ? "buttonCancel" : "buttonSkip", "buttonAbort", "buttonOK" }
            .Select(name => Assert.Single(form.Controls.Find(name, true))).ToArray();
        for (var index = 1; index < actions.Length; index++)
        {
            Assert.True(actions[index - 1].Right <= actions[index].Left);
            Assert.True(actions[index - 1].TabIndex < actions[index].TabIndex);
        }
    }

    [Theory]
    [InlineData(874, 30, "สวัสดีครับ วันนี้เป็นอย่างไรบ้าง", "ผมไม่รู้ว่าคุณต้องการอะไร", "นี่เป็นคำถามที่ดีมาก", "เราต้องไปตอนนี้")]
    [InlineData(1252, 5, "«¡Únete a nosotros!»", "¡Última oportunidad! No hay otra opción.", "¡Úsalo para abrir la puerta!", "¡Únete al equipo!", "¡Úsalo con cuidado!")]
    [InlineData(1252, 5, "On entend un «Ô» dans la salle.", "Je ne sais pas qui a dit «Ô».", "Il a dit «Ô» pour rire.", "Tu as entendu le «Ô»?", "Elle a dit «Ô» tout bas.")]
    [InlineData(1253, 1, "ΑΥΤΗ Η ΓΥΝΑΙΚΑ ΕΙΝΑΙ Η ΜΗΤΕΡΑ ΜΑΣ.")]
    [InlineData(1253, 1, "Έλα. ΑΥΤΗ Η ΓΥΝΑΙΚΑ ΕΙΝΑΙ Η ΜΗΤΕΡΑ ΜΑΣ.")]
    [InlineData(1253, 2, "Έλα, ΜΙΧΑΛΗ. Η ΓΥΝΑΙΚΑ ΕΙΝΑΙ Η ΜΗΤΕΡΑ ΜΑΣ.", "20 €")]
    [InlineData(1253, 2, "Έλα, ΜΙΧΑΛΗ. Η ΓΥΝΑΙΚΑ ΕΙΝΑΙ Η ΜΗΤΕΡΑ ΜΑΣ.", "20 °C")]
    [InlineData(1253, 2, "Έλα, ΜΙΧΑΛΗ. Η ΓΥΝΑΙΚΑ ΕΙΝΑΙ Η ΜΗΤΕΡΑ ΜΑΣ.", "½ kg")]
    [InlineData(1253, 2, "Έλα, ΜΙΧΑΛΗ. Η ΓΥΝΑΙΚΑ ΕΙΝΑΙ Η ΜΗΤΕΡΑ ΜΑΣ.", "20 µg")]
    [InlineData(1253, 2, "Έλα, ΜΙΧΑΛΗ. Η ΓΥΝΑΙΚΑ ΕΙΝΑΙ Η ΜΗΤΕΡΑ ΜΑΣ.", "“20 µg”")]
    [InlineData(1253, 2, "Έλα, ΜΙΧΑΛΗ. Η ΓΥΝΑΙΚΑ ΕΙΝΑΙ Η ΜΗΤΕΡΑ ΜΑΣ.", "20 µg — 5 €")]
    public void OpeningLegacySrtPreservesThaiGreekAndWesternText(int codePage, int cueCount, params string[] lines)
    {
        var content = new StringBuilder();
        for (var cue = 0; cue < cueCount; cue++)
        {
            content.Append(cue + 1).Append("\r\n")
                .Append(TimeSpan.FromSeconds(cue * 2).ToString(@"hh\:mm\:ss\,fff")).Append(" --> ")
                .Append(TimeSpan.FromSeconds(cue * 2 + 1).ToString(@"hh\:mm\:ss\,fff")).Append("\r\n")
                .Append(lines[cue % lines.Length]).Append("\r\n\r\n");
        }

        var text = content.ToString();
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"legacy-{Guid.NewGuid():N}.srt");
        var settings = Configuration.Settings.General;
        var autoGuessAnsiEncoding = settings.AutoGuessAnsiEncoding;
        var defaultEncoding = settings.DefaultEncoding;
        try
        {
            settings.AutoGuessAnsiEncoding = true;
            settings.DefaultEncoding = "UTF-8";
            File.WriteAllBytes(path, Encoding.GetEncoding(codePage).GetBytes(text));
            var detected = LanguageAutoDetect.GetEncodingFromFile(path);
            Assert.Equal(text, File.ReadAllText(path, detected));
            if (codePage == 874 || text.Contains('µ'))
            {
                Assert.Equal(codePage, detected.CodePage);
            }
        }
        finally
        {
            settings.AutoGuessAnsiEncoding = autoGuessAnsiEncoding;
            settings.DefaultEncoding = defaultEncoding;
            File.Delete(path);
        }
    }
}
