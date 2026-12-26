using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Translate;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests;

public sealed class Classic55Rc1TranslationTests
{
    [Fact]
    public void ClipboardRecoveryHandlesMissingFullWidthSeparatorsAndKeepsFormattingPerCue()
    {
        var source = SubtitleWith("intro", "<i>First speech.</i>", "♪", "Second speech.");
        var translator = new CopyPasteTranslator(source.Paragraphs, ".");
        var block = Assert.Single(translator.BuildBlocks(300, "en", 1));
        Assert.Equal(new[] { "<i>Premier propos.</i>", "♪", "Deuxième propos." },
            translator.GetTranslationResult("fr", "Premier propos. Deuxième propos.", block));
        Assert.Equal(new[] { "<i>Premier propos.</i>", "♪", "Deuxième propos." },
            translator.GetTranslationResult("fr", "Premier propos.\n。\n...\n．\nDeuxième propos.", block));
    }

    [Fact]
    public void OversizeFirstCueDoesNotGenerateAnEmptyBlockAndLaterBlocksHaveTheirOwnTags()
    {
        var source = SubtitleWith("<i>A single longer first line.</i>", "<font color=\"red\">Next.</font>");
        var translator = new CopyPasteTranslator(source.Paragraphs, ".");
        var blocks = translator.BuildBlocks(5, "en", 0);
        Assert.Equal(2, blocks.Count);
        Assert.Equal("<i>Première.</i>", Assert.Single(translator.GetTranslationResult("fr", "Première.", blocks[0])));
        Assert.Equal("<font color=\"red\">Suivante.</font>", Assert.Single(translator.GetTranslationResult("fr", "Suivante.", blocks[1])));
    }

    [Fact]
    public void ClipboardComparisonTreatsWhitespaceAndNewlineConventionsAlike()
    {
        var matches = typeof(TranslateBlock).GetMethod("IsSameClipboardText", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.True((bool)matches.Invoke(null, new object[] { " uno\r\ndos ", "uno\ndos" }));
        Assert.False((bool)matches.Invoke(null, new object[] { "uno\ndos", "uno\ntres" }));
    }

    [Fact]
    public async Task WholeDocumentContextHonorsCharacterBudgetAndPreservesCurrentBatchNumbering()
    {
        var source = SubtitleWith("A much earlier cue.", "Near before", "Current one", "Current two", "Near after", "A considerably later cue.");
        var draft = SubtitleWith("Une réplique beaucoup plus ancienne.", "Proche", "", "", "", "");
        var settings = new ClassicTranslationSettings
        {
            HistoryLines = 0,
            FollowingLines = 0,
            WholeSubtitleAsContext = true,
            MaxContextCharacters = 30,
        };
        using var handler = new TranslationHandler(_ => new JObject { ["1"] = "La première.", ["2"] = "La seconde." });
        using var engine = OpenEngine(handler, settings);
        Assert.Equal(new[] { "La première.", "La seconde." },
            await engine.TranslateDocumentBatchAsync(source, draft, new[] { 2, 3 }, "en", "fr", CancellationToken.None));
        var payload = Assert.Single(handler.Payloads);
        Assert.Equal("Near before", (string)Assert.Single((JArray)payload["history"])["source"]);
        Assert.Equal("Proche", (string)payload["history"][0]["translation"]);
        Assert.Equal("Near after", (string)Assert.Single((JArray)payload["following"])["source"]);
        Assert.Equal(new[] { 1, 2 }, payload["lines"].Select(line => (int)line["n"]));
    }

    [Fact]
    public async Task MissingDialogueLineIsRetriedAloneButOtherValidCuesAreRetained()
    {
        var input = new[] { "[Anna] Get ready.\n[Peter] I am ready.", "Move aside." };
        using var handler = new TranslationHandler(call => call == 1
            ? new JObject { ["1"] = "[Anna] Préparez-vous.", ["2"] = "Écartez-vous." }
            : new JObject { ["1"] = "[Anna] Préparez-vous.\n[Peter] Je suis prêt." });
        using var engine = OpenEngine(handler, new ClassicTranslationSettings());
        var result = await engine.TranslateBatchAsync(input, "en", "fr", CancellationToken.None);
        Assert.Equal(new[] { "[Anna] Préparez-vous." + Environment.NewLine + "[Peter] Je suis prêt.", "Écartez-vous." }, result);
        Assert.Equal(2, handler.Payloads.Count);
        Assert.Equal(2, ((JArray)handler.Payloads[0]["lines"]).Count);
        Assert.Single((JArray)handler.Payloads[1]["lines"]);
        Assert.Empty((JArray)handler.Payloads[1]["following"]);
    }

    [Fact]
    public void SpeakerBreaksHandleFullWidthNamesAndProtectOrdinaryDashes()
    {
        Assert.Equal("探长：你来了？" + Environment.NewLine + "安娜：是我。",
            DialogueMarkers.SpeakerPerLine("探长：你来了？安娜：是我。", "Officer: Is that you?\nAnna: It is me."));
        Assert.Null(DialogueMarkers.SpeakerPerLine("Il y en a 5 - 10.", "- There are five.\n- Or ten."));
    }

    [Fact]
    public void SpanishAndCastilianNamesResolveToTheBatchFileSuffix()
    {
        Assert.Equal("es", Iso639Dash2LanguageCode.GetTwoLetterCodeFromEnglishName(" spanish "));
        Assert.Equal("es", Iso639Dash2LanguageCode.GetTwoLetterCodeFromEnglishName("Castilian"));
        Assert.Equal(string.Empty, Iso639Dash2LanguageCode.GetTwoLetterCodeFromEnglishName("Ndebele"));
        var batchCode = typeof(BatchConvert).GetMethod("BatchTranslationLanguage", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.Equal("es", (string)batchCode.Invoke(null, new object[] { new TranslationPair("Spanish", "Spanish", null) }));
        Assert.Equal("es", (string)batchCode.Invoke(null, new object[] { new TranslationPair("Spanish", "spa_Latn") }));
        Assert.Equal("es-419", (string)batchCode.Invoke(null, new object[] { new TranslationPair("Spanish (Latin America)", "Spanish (Latin America)", "es-419") }));
    }

    [Fact]
    public void PortugueseListsChooseRegionalOverlayAndFallbackToSharedFile()
    {
        var resolver = typeof(Utilities).GetMethod("GetNoBreakAfterListFileName", BindingFlags.Static | BindingFlags.NonPublic);
        var br = Path.Combine(Configuration.DictionariesDirectory, "pt_BR" + NoBreakAfterListFile.FileNameSuffix);
        var user = NoBreakAfterListFile.GetUserFileName(br);
        var pt = Path.Combine(Configuration.DictionariesDirectory, "pt" + NoBreakAfterListFile.FileNameSuffix);
        Assert.Equal("BR", PortugueseRegionDetector.Detect("Me avise quando o ônibus passar. Pegue o celular e vá tomar um sorvete."));
        Assert.Equal("PT", PortugueseRegionDetector.Detect("O autocarro passou pelo comboio. A rapariga deixou o telemóvel."));
        Assert.Equal(pt, (string)resolver.Invoke(null, new object[] { "pt-PT" }));
        NoBreakAfterListFile.SaveItems(user, new[] { new NoBreakAfterListFile.Entry("Dra.", false) });
        try
        {
            Assert.Equal(br, (string)resolver.Invoke(null, new object[] { "pt-br" }));
            Assert.Equal("Dra.", Assert.Single(NoBreakAfterListFile.LoadMerged(br)).Text);
        }
        finally
        {
            File.Delete(user);
            Utilities.ResetNoBreakAfterList();
        }
    }

    [Fact]
    public void MergeKeepsExistingLineBreaksUpToProfileLimit()
    {
        var limit = typeof(Main).GetMethod("LimitMergedLineCount", BindingFlags.Static | BindingFlags.NonPublic);
        var settings = Configuration.Settings.General;
        var original = settings.MaxNumberOfLines;
        try
        {
            settings.MaxNumberOfLines = 2;
            var two = "First." + Environment.NewLine + "Second.";
            Assert.Equal(two, (string)limit.Invoke(null, new object[] { two, SubtitleWith(two) }));
            var three = two + Environment.NewLine + "Third.";
            Assert.InRange(Utilities.GetNumberOfLines((string)limit.Invoke(null, new object[] { three, SubtitleWith(three) })), 1, 2);
            settings.MaxNumberOfLines = 1;
            Assert.Equal(1, Utilities.GetNumberOfLines((string)limit.Invoke(null, new object[] { three, SubtitleWith(three) })));
        }
        finally
        {
            settings.MaxNumberOfLines = original;
        }
    }

    private static Subtitle SubtitleWith(params string[] lines) =>
        new Subtitle(lines.Select((text, i) => new Paragraph(text, i * 1000, i * 1000 + 900)).ToList());

    private static ClassicNewTranslator OpenEngine(TranslationHandler handler, ClassicTranslationSettings settings)
    {
        settings.Api.Url = "https://offline.invalid/v1/chat/completions";
        settings.Api.Model = "offline";
        var engine = new ClassicNewTranslator("compatible-advanced", handler);
        engine.Initialize(settings);
        return engine;
    }

    private sealed class TranslationHandler : HttpMessageHandler
    {
        private readonly Func<int, JObject> _reply;
        public readonly List<JObject> Payloads = new List<JObject>();

        public TranslationHandler(Func<int, JObject> reply)
        {
            _reply = reply;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var body = JObject.Parse(await request.Content.ReadAsStringAsync());
            Payloads.Add(JObject.Parse((string)body["messages"][1]["content"]));
            var text = _reply(Payloads.Count).ToString(Newtonsoft.Json.Formatting.None);
            var response = new JObject { ["choices"] = new JArray(new JObject { ["message"] = new JObject { ["content"] = text } }) };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response.ToString(), Encoding.UTF8, "application/json"),
            };
        }
    }
}
