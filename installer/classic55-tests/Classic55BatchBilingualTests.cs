using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.CommandLineConvert;

namespace Classic54Tests
{
    public sealed class Classic55BatchBilingualTests
    {
        private static Subtitle Source()
        {
            var assa = new AdvancedSubStationAlpha();
            var source = new Subtitle { OriginalFormat = assa, Header = AdvancedSubStationAlpha.DefaultHeader.Replace("[Script Info]", "[Script Info]\r\nTitle: Bilingual metadata\r\nLayoutResX: 1920\r\nLayoutResY: 1080\r\nYCbCr Matrix: TV.709"), Footer = "[Fonts]\r\nfontname: fixture.ttf\r\n!!!!\r\n" };
            source.Header = AdvancedSubStationAlpha.UpdateOrAddStyle(source.Header, new SsaStyle { Name = "Original", FontName = "Verdana", FontSize = 29, Alignment = "7" });
            source.Paragraphs.Add(new Paragraph("Hello world.", 1000, 3200) { Actor = "Actor A", Extra = "Original", Effect = "fixture", MarginL = "12", MarginR = "13", MarginV = "14", Forced = true, Bookmark = "review" });
            source.Paragraphs.Add(new Paragraph("How are you?", 3000, 5000) { Actor = "Actor B", Extra = "Original" });
            return source;
        }

        [Fact]
        public void AssaMergeKeepsMetadataActorsAttachmentsAndExistingStylesWithoutNameCollision()
        {
            var source = Source(); var translation = new Subtitle(source, false);
            translation.Paragraphs[0].Text = "Привет мир."; translation.Paragraphs[1].Text = "Как дела?";
            var options = new ClassicBatchBilingualOptions(); options.Original.FontName = "Segoe UI"; options.Translation.FontSize = 31; options.Translation.Primary = Color.Yellow;
            var merged = ClassicBatchBilingual.Merge(source, translation, new AdvancedSubStationAlpha(), options);
            Assert.Equal(4, merged.Paragraphs.Count);
            Assert.Equal(4, merged.Paragraphs.Select(cue => cue.Id).Distinct().Count());
            Assert.Contains("Title: Bilingual metadata", merged.Header); Assert.Contains("LayoutResX: 1920", merged.Header); Assert.Contains("YCbCr Matrix: TV.709", merged.Header);
            Assert.Equal(source.Footer, merged.Footer); Assert.Equal("Original", source.Paragraphs[0].Extra);
            var first = merged.Paragraphs.Single(cue => cue.Text == "Hello world.");
            Assert.Equal("Original_2", first.Extra); Assert.Equal("Actor A", first.Actor); Assert.Equal("fixture", first.Effect); Assert.Equal("12", first.MarginL); Assert.True(first.Forced); Assert.Equal("review", first.Bookmark);
            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(merged.Header);
            Assert.Equal("7", styles.Single(style => style.Name == "Original").Alignment);
            Assert.Equal("8", styles.Single(style => style.Name == "Original_2").Alignment);
            Assert.Equal("Segoe UI", styles.Single(style => style.Name == "Original_2").FontName);
            Assert.Equal(31m, styles.Single(style => style.Name == "Translation").FontSize);
            Assert.Equal(1, merged.Paragraphs.Single(cue => cue.Text == "Привет мир.").Layer);
            var serialized = new AdvancedSubStationAlpha().ToText(merged, "fixture.ass");
            var reload = new Subtitle(); new AdvancedSubStationAlpha().LoadSubtitle(reload, serialized.SplitToLines(), "fixture.ass");
            Assert.Equal(4, reload.Paragraphs.Count); Assert.Equal("Actor A", reload.Paragraphs.First(cue => cue.Text == "Привет мир.").Actor);
            Assert.Contains("fontname: fixture.ttf", reload.Footer); Assert.Contains("Title: Bilingual metadata", reload.Header);
        }

        [Fact]
        public void TextFallbackRetainsUnmatchedLinesAndParagraphMetadata()
        {
            var source = Source(); var translated = new Subtitle(); translated.Paragraphs.Add(new Paragraph("Перевод", 1000, 3200)); translated.Paragraphs.Add(new Paragraph("Только перевод", 7000, 8000));
            var merged = ClassicBatchBilingual.Merge(source, translated, new SubRip(), new ClassicBatchBilingualOptions());
            Assert.Equal(3, merged.Paragraphs.Count); Assert.Equal("Hello world." + Environment.NewLine + "Перевод", merged.Paragraphs[0].Text);
            Assert.Equal("Actor A", merged.Paragraphs[0].Actor); Assert.Equal("How are you?", merged.Paragraphs[1].Text); Assert.Equal("Только перевод", merged.Paragraphs[2].Text);
        }

        [Fact]
        public void SourceNativeFormattingIsConvertedOnBothStreamsAndStyleChangesCannotRealignTheMerge()
        {
            var vtt = new WebVTT(); var source = new Subtitle { OriginalFormat = vtt }; source.Paragraphs.Add(new Paragraph("<c.loud>Hello</c> world.", 1000, 3000));
            var translated = new Subtitle(source, false); translated.Paragraphs[0].Text = "<c.loud>Привет</c> мир.";
            var merged = ClassicBatchBilingual.Merge(source, translated, new AdvancedSubStationAlpha(), new ClassicBatchBilingualOptions());
            Assert.All(merged.Paragraphs, cue => Assert.DoesNotContain("<c.", cue.Text));
            new ClassicBatch53Options { StyleProperties = "Alignment=2\nFontName=Verdana" }.Apply(merged, new AdvancedSubStationAlpha(), CancellationToken.None, true);
            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(merged.Header);
            Assert.Equal("8", styles.Single(style => style.Name == "Original").Alignment);
            Assert.Equal("2", styles.Single(style => style.Name == "Translation").Alignment);
            Assert.Equal("<c.loud>Hello</c> world.", source.Paragraphs[0].Text);
        }

        [Fact]
        public void BilingualStylesRoundTripColorsAndAlignments()
        {
            var options = new ClassicBatchBilingualOptions { Enabled = true }; options.Original.Primary = Color.FromArgb(140, 12, 34, 56); options.Translation.OutlineWidth = 2.5m;
            var reload = JsonConvert.DeserializeObject<ClassicBatchBilingualOptions>(JsonConvert.SerializeObject(options));
            Assert.True(reload.Enabled); Assert.Equal(options.Original.Primary.ToArgb(), reload.Original.Primary.ToArgb()); Assert.Equal("8", reload.Original.Alignment); Assert.Equal(2.5m, reload.Translation.OutlineWidth);
        }

        [Fact]
        public void RepeatedBilingualSettingsSaveLoadsTheNewStylesAndLeavesNoTemporaryFiles()
        {
            var folder = Path.Combine(Configuration.DataDirectory, "ClassicAI"); var file = Path.Combine(folder, "batch-bilingual.json");
            Directory.CreateDirectory(folder);
            var previous = File.Exists(file) ? File.ReadAllText(file) : null;
            var previousTemps = Directory.GetFiles(folder, "batch-bilingual.json.*.tmp");
            try
            {
                var options = new ClassicBatchBilingualOptions { Enabled = true }; options.Save();
                options.Enabled = false; options.Original.FontName = "Verdana"; options.Original.Primary = Color.FromArgb(140, 12, 34, 56);
                options.Translation.FontSize = 31; options.Translation.OutlineWidth = 2.5m; options.Translation.Alignment = "8"; options.Save();
                var loaded = ClassicBatchBilingualOptions.Load();
                Assert.False(loaded.Enabled); Assert.Equal("Verdana", loaded.Original.FontName); Assert.Equal(options.Original.Primary.ToArgb(), loaded.Original.Primary.ToArgb());
                Assert.Equal(31m, loaded.Translation.FontSize); Assert.Equal(2.5m, loaded.Translation.OutlineWidth); Assert.Equal("8", loaded.Translation.Alignment);
                Assert.Empty(Directory.GetFiles(folder, "batch-bilingual.json.*.tmp").Except(previousTemps));
            }
            finally { if (previous == null) File.Delete(file); else File.WriteAllText(file, previous); }
        }

        [Fact]
        public void BilingualBatchPageAndStyleTabsRemainReachableWithoutOverlappingControls()
        {
            using (var form = Create(new FakeTranslator(), "de", true))
            {
                form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-10000, -10000); form.ShowInTaskbar = false;
                form.Show(); Application.DoEvents();
                var items = (IEnumerable<ListViewItem>)typeof(BatchConvert).GetProperty("ClassicBatchActionItems", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
                foreach (var item in items) item.Selected = ((BatchConvert.FixActionItem)item.Tag).Action == CommandLineConverter.BatchAction.AutoTranslate;
                Call(form, "listViewConvertOptions_SelectedIndexChanged", null, EventArgs.Empty); Application.DoEvents();
                var group = (GroupBox)Field(form, "groupBoxAutoTranslate"); Assert.True(group.Visible);
                var check = (CheckBox)Field(form, "_classicBatchBilingual");
                var settings = (Button)Field(form, "_classicBatchTranslateSettings");
                var styles = group.Controls.Find("classicBatchBilingualStyles", true).Single();
                Assert.True(settings.Bottom <= check.Top, "translation settings overlap bilingual checkbox");
                Assert.True(check.Bottom < styles.Top, "bilingual checkbox overlaps style button");
                Assert.True(styles.Parent.ClientRectangle.Contains(styles.Bounds), "bilingual styles clipped by content");
                var scroll = (Panel)group.Controls.Find("classicBatchTranslationScroll", true).Single();
                scroll.ScrollControlIntoView(styles); Application.DoEvents();
                var visibleBounds = scroll.RectangleToClient(styles.RectangleToScreen(styles.ClientRectangle));
                Assert.True(scroll.ClientRectangle.Contains(visibleBounds), "bilingual styles cannot be reached by scrolling");
                using (var bitmap = new Bitmap(group.Width, group.Height))
                { group.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size)); bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "batch-bilingual-55.png")); }
                form.Close();
            }
            var options = new ClassicBatchBilingualOptions();
            using (var form = new ClassicBatchBilingualForm(options))
            {
                form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-10000, -10000); form.ShowInTaskbar = false; form.Size = form.MinimumSize;
                form.Show(); Application.DoEvents();
                var tabs = form.Controls.OfType<TabControl>().Single();
                for (var i = 0; i < tabs.TabCount; i++)
                {
                    tabs.SelectedIndex = i; Application.DoEvents();
                    var scroll = tabs.SelectedTab.Controls.OfType<Panel>().Single();
                    var table = scroll.Controls.OfType<TableLayoutPanel>().Single();
                    var fields = table.Controls.Cast<Control>().Where(control => !(control is Label)).ToArray();
                    foreach (var field in fields)
                    {
                        scroll.ScrollControlIntoView(field); Application.DoEvents();
                        var visibleBounds = scroll.RectangleToClient(field.RectangleToScreen(field.ClientRectangle));
                        Assert.True(scroll.ClientRectangle.Contains(visibleBounds), "style field cannot be reached by scrolling at minimum size: " + field.GetType().Name);
                        Assert.False(fields.Any(other => other != field && other.Bounds.IntersectsWith(field.Bounds)), "style fields overlap");
                    }
                    using (var bitmap = new Bitmap(form.Width, form.Height))
                    { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size)); bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "batch-bilingual-style-55-" + i + ".png")); }
                }
                form.Close();
            }
            Assert.Equal("8", options.Original.Alignment); Assert.Equal("2", options.Translation.Alignment);
        }

        private sealed class FakeTranslator : IAutoTranslator
        {
            public Func<string, string, string> Reply = (text, code) => string.Join(Environment.NewLine, text.SplitToLines().Select(line => "[" + code + "] " + line));
            public string Name => "Offline bilingual fixture";
            public string Url => "";
            public string Error { get; set; }
            public int MaxCharacters => 1000;
            public void Initialize() { }
            public List<TranslationPair> GetSupportedSourceLanguages() => new List<TranslationPair> { new TranslationPair("English", "en") };
            public List<TranslationPair> GetSupportedTargetLanguages() => new List<TranslationPair> { new TranslationPair("German", "de"), new TranslationPair("French", "fr"), new TranslationPair("Hebrew", "he") };
            public Task<string> Translate(string text, string source, string target, CancellationToken token) => Task.FromResult(Reply(text, target));
        }
        private static object Field(BatchConvert form, string name) => typeof(BatchConvert).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
        private static void Set(BatchConvert form, string name, object value) => typeof(BatchConvert).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, value);
        private static object Call(BatchConvert form, string name, params object[] args) => typeof(BatchConvert).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, args);
        private static BatchConvert Create(FakeTranslator engine, string target, bool enabled)
        {
            var form = new BatchConvert(SystemIcons.Application);
            var items = (IEnumerable<ListViewItem>)typeof(BatchConvert).GetProperty("ClassicBatchActionItems", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
            foreach (var item in items) item.Checked = ((BatchConvert.FixActionItem)item.Tag).Action == CommandLineConverter.BatchAction.AutoTranslate;
            var source = (NikseComboBox)Field(form, "comboBoxSource"); source.Items.Clear(); source.Items.Add(new TranslationPair("English", "en")); source.SelectedIndex = 0;
            var destination = (NikseComboBox)Field(form, "comboBoxTarget"); destination.Items.Clear(); destination.Items.Add(new TranslationPair(target, target)); destination.SelectedIndex = 0;
            Set(form, "_autoTranslator", engine); Set(form, "_cancellationTokenSource", new CancellationTokenSource());
            ((CheckBox)Field(form, "_classicBatchBilingual")).Checked = enabled;
            return form;
        }
        private static BatchConvert.ThreadDoWorkParameter Parameter(Subtitle source, bool rtl = false, bool split = false, bool balance = false) => new BatchConvert.ThreadDoWorkParameter(false, false, rtl, split, balance, true, (false, false, false, false), new ListViewItem("fixture.ass"), source, new AdvancedSubStationAlpha(), new TextEncoding(Encoding.UTF8, TextEncoding.Utf8WithoutBom), "en", "fixture.ass", AdvancedSubStationAlpha.NameOfFormat, source.OriginalFormat, null);

        [Fact]
        public void BatchPipelineMergesEveryLanguageAfterSourceTimingFixesAndNeverRunsThemTwice()
        {
            using (var form = Create(new FakeTranslator(), "de", true))
            {
                ((ClassicBatch53Options)Field(form, "_batch53")).TargetLanguages = "de,fr";
                var source = Source(); source.AddTimeToAllParagraphs(TimeSpan.FromMilliseconds(500));
                var parameter = Parameter(source);
                var result = (BatchConvert.TranslateResult)Call(form, "RunAutoTranslate", parameter);
                Assert.True(parameter.BilingualMerged); Assert.Equal(4, result.Subtitle.Paragraphs.Count);
                var original = result.Subtitle.Paragraphs.Where(cue => cue.Layer == 0).ToList(); var translated = result.Subtitle.Paragraphs.Where(cue => cue.Layer == 1).ToList();
                Assert.Equal(original.Select(cue => cue.StartTime.TotalMilliseconds), translated.Select(cue => cue.StartTime.TotalMilliseconds));
                Assert.Equal(original.Select(cue => cue.EndTime.TotalMilliseconds), translated.Select(cue => cue.EndTime.TotalMilliseconds));
                Assert.Equal(1500d, original[0].StartTime.TotalMilliseconds); Assert.True(original[0].EndTime.TotalMilliseconds <= original[1].StartTime.TotalMilliseconds);
                Assert.True(original[0].EndTime.TotalMilliseconds < 3700);
                var extra = (Dictionary<Subtitle, List<BatchConvert.TranslateResult>>)Field(form, "_batch53Translations");
                var french = Assert.Single(extra[result.Subtitle]); Assert.Equal("fr", french.Target.Code);
                Assert.All(french.Subtitle.Paragraphs.Where(cue => cue.Layer == 1), cue => Assert.StartsWith("[fr]", cue.Text));
                parameter.Subtitle = result.Subtitle;
                var before = parameter.Subtitle.Paragraphs.Select(cue => cue.EndTime.TotalMilliseconds).ToArray();
                typeof(BatchConvert).GetMethod("ApplyFixesStep2", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { parameter, "REVERSE_START_END" });
                Assert.Equal(before, parameter.Subtitle.Paragraphs.Select(cue => cue.EndTime.TotalMilliseconds));
            }
        }

        [Fact]
        public void BatchPipelineCleansRtlTranslationAndLeavesOriginalTextUntouched()
        {
            var previous = Configuration.Settings.Tools.BatchConvertFixRtlMode; Configuration.Settings.Tools.BatchConvertFixRtlMode = "REVERSE_START_END";
            try
            {
                using (var form = Create(new FakeTranslator { Reply = (text, code) => "שלום עולם." }, "he", true))
                {
                    var parameter = Parameter(Source(), true);
                    var result = (BatchConvert.TranslateResult)Call(form, "RunAutoTranslate", parameter);
                    Assert.Equal("Hello world.", result.Subtitle.Paragraphs.First(cue => cue.Layer == 0).Text);
                    Assert.Equal(Utilities.ReverseStartAndEndingForRightToLeft("שלום עולם."), result.Subtitle.Paragraphs.First(cue => cue.Layer == 1).Text);
                }
            }
            finally { Configuration.Settings.Tools.BatchConvertFixRtlMode = previous; }
        }

        [Fact]
        public void StructuralSplitFinishesBeforeBothLanguageStreamsAreBuilt()
        {
            using (var form = Create(new FakeTranslator(), "de", true))
            {
                var source = Source(); source.Paragraphs.Clear();
                source.Paragraphs.Add(new Paragraph(string.Join(" ", Enumerable.Repeat("a long subtitle sentence", 12)), 1000, 18000) { Actor = "Actor A", Extra = "Original" });
                var parameter = Parameter(source, split: true);
                var result = (BatchConvert.TranslateResult)Call(form, "RunAutoTranslate", parameter);
                var original = result.Subtitle.Paragraphs.Where(cue => cue.Layer == 0).ToArray(); var translated = result.Subtitle.Paragraphs.Where(cue => cue.Layer == 1).ToArray();
                Assert.True(original.Length > 1); Assert.Equal(original.Length, translated.Length);
                Assert.Equal(original.Select(cue => cue.StartTime.TotalMilliseconds), translated.Select(cue => cue.StartTime.TotalMilliseconds));
                Assert.Equal(original.Select(cue => cue.EndTime.TotalMilliseconds), translated.Select(cue => cue.EndTime.TotalMilliseconds));
                Assert.All(original, cue => Assert.Equal("Actor A", cue.Actor));
            }
        }

        [Fact]
        public void DisabledMergeRetainsOrdinarySingleLanguageBatchResult()
        {
            using (var form = Create(new FakeTranslator(), "de", false))
            {
                var parameter = Parameter(Source());
                var result = (BatchConvert.TranslateResult)Call(form, "RunAutoTranslate", parameter);
                Assert.False(parameter.BilingualMerged); Assert.Equal(2, result.Subtitle.Paragraphs.Count);
                Assert.All(result.Subtitle.Paragraphs, cue => Assert.StartsWith("[de]", cue.Text));
            }
        }
    }
}
