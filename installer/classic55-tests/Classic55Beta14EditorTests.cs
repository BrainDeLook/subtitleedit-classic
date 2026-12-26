using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic.Plugins;

namespace Classic54Tests
{
    public sealed class Classic55Beta14EditorTests
    {
        private static readonly Assembly Ui = typeof(Main).Assembly;
        private static Type Logic(string name) => Ui.GetType("Nikse.SubtitleEdit.Logic." + name, true);

        [Fact]
        public void AllBundledDictionariesValidateAndRulesSaveAndReload()
        {
            var dictionary = Logic("ClassicTranslationDictionary");
            var languages = (IEnumerable<string>)dictionary.GetProperty("Languages").GetValue(null);
            var read = dictionary.GetMethod("Read");
            Assert.Equal(55, languages.Count());
            foreach (var language in languages)
            {
                Assert.True(read.Invoke(null, new object[] { language, null }) is IDictionary);
            }

            var rules = (IDictionary)read.Invoke(null, new object[] { "ru", null });
            Assert.True(((IList)rules["en"]).Count > 0);
            var directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "translation-rules-" + Guid.NewGuid().ToString("N"));
            try
            {
                var save = dictionary.GetMethod("Save");
                save.Invoke(null, new object[] { "ru", rules, directory });
                rules.Remove("en");
                save.Invoke(null, new object[] { "ru", rules, directory });
                Assert.False(((IDictionary)read.Invoke(null, new object[] { "ru", directory })).Contains("en"));
                Assert.Equal(1, Directory.GetFiles(directory).Length);
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        [Fact]
        public void TranslationLineRepairUsesTargetLanguageAndKeepsProtectedText()
        {
            var repair = Logic("TranslationLineBreaks").GetMethod("Repair", BindingFlags.Static | BindingFlags.NonPublic);
            string Apply(string source, string translated, string target) => (string)repair.Invoke(null, new object[] { source, translated, 42, target });

            Assert.Equal("次の駅で降ります。", Apply("We'll get off at the next station.", "次の駅で\r\n降ります。", "ja"));
            Assert.Equal("Давайте встретимся завтра.", Apply("Let's meet tomorrow.", "Давайте встретимся\r\nзавтра.", "ru"));
            Assert.Equal("- Bonjour.\r\n- Salut.", Apply("- Hello.\r\n- Hi.", "- Bonjour. - Salut.", "fr"));
            Assert.Equal("<i>Привет\r\nещё раз</i>", Apply("<i>Hello again</i>", "<i>Привет\r\nещё раз</i>", "ru"));
        }

        [Fact]
        public void WrappedPasteReflowsRunningTextButKeepsDialogueBlocks()
        {
            var looksWrapped = typeof(Main).GetMethod("LooksLikeWrappedPaste", BindingFlags.Static | BindingFlags.NonPublic);
            var compose = typeof(Main).GetMethod("ComposeWrappedPaste", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.True((bool)looksWrapped.Invoke(null, new object[] { "This is\nwrapped\ntext.", 2 }));
            Assert.False((bool)looksWrapped.Invoke(null, new object[] { "- First\n- Second\n- Third", 2 }));
            Assert.False((bool)looksWrapped.Invoke(null, new object[] { "First\n\nOther paragraph\ncontinues", 2 }));
            Assert.Equal("First wrapped text. Last", compose.Invoke(null, new object[] { "First OMIT Last", 6, 4, "wrapped\ntext.", "en" }));
        }

        [Fact]
        public void DictionaryEditorControlsFitAndPluginRequestCarriesBothFormats()
        {
            var editor = Ui.GetType("Nikse.SubtitleEdit.Forms.Translate.ClassicTranslationDictionaryEditor", true);
            using (var form = (Form)Activator.CreateInstance(editor, new object[] { "ru", "en" }))
            {
                form.CreateControl();
                var grid = form.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<DataGridView>().Single();
                Assert.True(grid.Rows.Count > 1);
                Assert.Equal(6, grid.Columns.Count);
            }

            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph("Draft", 1000, 2500));
            var original = new Subtitle();
            original.Paragraphs.Add(new Paragraph("Reference", 1000, 2500));
            var request = new PluginRequest
            {
                Subtitle = ClassicBatchPlugin.DescribeSubtitle(source, new SubRip(), "translation.srt"),
                OriginalSubtitle = ClassicBatchPlugin.DescribeSubtitle(original, new AdvancedSubStationAlpha(), "original.ass"),
            };
            var json = JObject.Parse(JsonConvert.SerializeObject(request, new JsonSerializerSettings
            {
                ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver(),
            }));
            Assert.Equal("Draft", (string)json["subtitle"]["paragraphs"][0]["text"]);
            Assert.Equal("Reference", (string)json["originalSubtitle"]["paragraphs"][0]["text"]);
            Assert.Equal("original.ass", (string)json["originalSubtitle"]["fileName"]);
        }
    }
}
