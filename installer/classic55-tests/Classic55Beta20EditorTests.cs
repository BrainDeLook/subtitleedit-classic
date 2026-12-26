using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpellCheck;

namespace Classic54Tests;

public sealed class Classic55Beta20EditorTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void CurlyApostropheUsesTheDictionaryAndSurvivesItsSuggestions()
    {
        var path = Path.Combine(Configuration.DictionariesDirectory, "beta20_it_apostrophe");
        File.WriteAllText(path + ".aff", "SET UTF-8\nTRY abcdefghijklmnopqrstuvwxyz'\n", new UTF8Encoding(false));
        File.WriteAllText(path + ".dic", "2\ndell'artista\nl'autunno\n", new UTF8Encoding(false));
        using var dictionary = Hunspell.GetHunspell(path);
        Assert.True(dictionary.Spell("dell’artista"));
        Assert.False(dictionary.Spell("dell’artsta"));
        Assert.Contains("dell’artista", dictionary.Suggest("dell’artsta"));
        Assert.Contains("dell'artista", dictionary.Suggest("dell'artsta"));
    }

    [Fact]
    public void ChangingTheLanguageRefreshesReviewAndPreservesCheckedRules()
    {
        var settings = Configuration.Settings;
        var oldLanguages = settings.General.DefaultLanguages;
        var oldRules = settings.CommonErrors;
        try
        {
            settings.General.DefaultLanguages = "en;es";
            settings.CommonErrors = new FixCommonErrorsSettings();
            settings.CommonErrors.LoadUserDefaultFixes("SpanishInvertedQuestionAndExclamationMarksTicked");
            var subtitle = MakeSubtitle(new Paragraph("Hablas bien castellano?", 1000, 4000));
            using var form = new FixCommonErrors { Opacity = 0, ShowInTaskbar = false };
            form.Initialize(subtitle, new SubRip(), Encoding.UTF8);
            form.Show();
            form.Language = "English";
            var rules = (ListView)form.Controls.Find("listView1", true).Single();
            var englishName = LanguageSettings.Current.FixCommonErrors.FixLowercaseIToUppercaseI;
            var english = rules.Items.Cast<ListViewItem>().Single(item => item.SubItems[1].Text == englishName);
            english.Checked = !english.Checked;
            var englishChecked = english.Checked;
            Call(form, "ButtonFixClick", null, EventArgs.Empty);
            var languagePicker = form.Controls.Find("comboBoxLanguage", true).Single();
            Assert.True(languagePicker.Visible);
            Assert.Equal("groupBox2", languagePicker.Parent.Name);
            var fixes = (ListView)form.Controls.Find("listViewFixes", true).Single();
            Assert.Empty(fixes.Items);
            form.Language = "Spanish";
            Assert.Contains(fixes.Items.Cast<ListViewItem>(), item => item.SubItems[4].Text == "¿Hablas bien castellano?");
            form.Language = "English";
            Assert.Empty(fixes.Items);
            Assert.Equal(englishChecked, rules.Items.Cast<ListViewItem>().Single(item => item.SubItems[1].Text == englishName).Checked);
            Call(form, "ButtonBackClick", null, EventArgs.Empty);
            Assert.True(languagePicker.Visible);
            Assert.Equal("groupBoxStep1", languagePicker.Parent.Name);
        }
        finally
        {
            settings.CommonErrors = oldRules;
            settings.General.DefaultLanguages = oldLanguages;
        }
    }

    [Fact]
    public void ManualTimingInFixCommonErrorsCanBeSavedWithoutApplyingAnyRule()
    {
        var settings = Configuration.Settings;
        var oldRules = settings.CommonErrors;
        try
        {
            settings.CommonErrors = new FixCommonErrorsSettings();
            settings.CommonErrors.LoadUserDefaultFixes(string.Empty);
            var subtitle = MakeSubtitle(new Paragraph("A short cue.", 1000, 3000));
            using var form = new FixCommonErrors { Opacity = 0, ShowInTaskbar = false };
            form.Initialize(subtitle, new SubRip(), Encoding.UTF8);
            form.Show();
            Call(form, "ButtonFixClick", null, EventArgs.Empty);
            var grid = (SubtitleListView)form.Controls.Find("subtitleListView1", true).Single();
            grid.SelectIndexAndEnsureVisible(0, true);
            var start = (NikseTimeUpDown)form.Controls.Find("timeUpDownStartTime", true).Single();
            var duration = (NikseUpDown)form.Controls.Find("numericUpDownDuration", true).Single();
            var save = (Button)form.Controls.Find("buttonNextFinish", true).Single();
            start.SetTotalMilliseconds(2000);
            Assert.Equal(2000.0, form.FixedSubtitle.Paragraphs[0].DurationTotalMilliseconds);
            duration.Value = 2.5m;
            Assert.Equal(2000.0, form.FixedSubtitle.Paragraphs[0].StartTime.TotalMilliseconds);
            Assert.Equal(4500.0, form.FixedSubtitle.Paragraphs[0].EndTime.TotalMilliseconds);
            Assert.True(save.Enabled);
            Assert.Equal(1000.0, subtitle.Paragraphs[0].StartTime.TotalMilliseconds);
        }
        finally
        {
            settings.CommonErrors = oldRules;
        }
    }

    [Fact]
    public void PromotedCueIsLaidOutOnTheWaveformAndItsInlineBorderFollowsTextErrors()
    {
        var settings = Configuration.Settings;
        var oldMaximum = settings.General.SubtitleLineMaximumLength;
        var oldColorLongLines = settings.Tools.ListViewSyntaxColorLongLines;
        var oldPreview = settings.General.ShowOriginalAsPreviewIfAvailable;
        var oldLayout = settings.General.LayoutNumber;
        var oldLoadLastFile = settings.General.StartLoadLastFile;
        var oldLanguage = settings.General.Language;
        try
        {
            settings.General.SubtitleLineMaximumLength = 12;
            settings.Tools.ListViewSyntaxColorLongLines = true;
            settings.General.ShowOriginalAsPreviewIfAvailable = false;
            settings.General.LayoutNumber = LayoutManager.LayoutNoVideo;
            settings.General.StartLoadLastFile = false;
            settings.General.Language = "en-US";
            using var main = new Main
            {
                Location = new Point(-30000, -30000),
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                Size = new Size(1350, 900),
            };
            main.Show();
            Application.DoEvents();
            var working = MakeSubtitle(new Paragraph("First", 1000, 2000));
            var extra = new Paragraph("An unusually long original cue", 4000, 5000);
            var original = MakeSubtitle(new Paragraph("First", 1000, 2000), extra);
            typeof(Main).GetField("_subtitle", PrivateInstance).SetValue(main, working);
            typeof(Main).GetField("_subtitleOriginal", PrivateInstance).SetValue(main, original);
            typeof(Main).GetField("_isOriginalActive", PrivateInstance).SetValue(main, true);
            var visualizer = main.audioVisualizer;
            visualizer.WavePeaks = new WavePeakData(10, new WavePeak[600]);
            Call(main, "PromoteClassicReferenceCue", extra);

            var grid = Get<SubtitleListView>(main, "SubtitleListview1");
            var editor = Get<SETextBox>(main, "textBoxListViewText");
            var displayed = Get<List<Paragraph>>(visualizer, "_displayableParagraphs");
            var promoted = working.Paragraphs[1];
            Assert.Equal(extra.Text, promoted.Text);
            Assert.NotEqual(extra.Id, promoted.Id);
            Assert.Contains(promoted, displayed);

            grid.SelectIndexAndEnsureVisible(1, true);
            Call(main, "EnableOrDisableEditControls");
            Get<ClassicEditor55Settings>(main, "_classicEditor55").SubtitleEditBoxPosition = ClassicSubtitleEditBoxPosition.Inline;
            Call(main, "ApplyClassicTextEditorPlacement");
            Assert.Equal(true, Call(main, "PrepareClassicInlineEditor", editor));
            var border = typeof(SETextBox).GetProperty("InlineErrorBorderColor", PrivateInstance);
            Assert.Equal(Color.FromArgb(255, settings.Tools.ListViewSyntaxErrorColor), (Color)border.GetValue(editor));
            editor.Text = "Shorter";
            Assert.Equal(Color.Empty, (Color)border.GetValue(editor));
            Assert.Equal("Shorter", promoted.Text);
        }
        finally
        {
            settings.General.SubtitleLineMaximumLength = oldMaximum;
            settings.Tools.ListViewSyntaxColorLongLines = oldColorLongLines;
            settings.General.ShowOriginalAsPreviewIfAvailable = oldPreview;
            settings.General.LayoutNumber = oldLayout;
            settings.General.StartLoadLastFile = oldLoadLastFile;
            settings.General.Language = oldLanguage;
        }
    }

    private static Subtitle MakeSubtitle(params Paragraph[] paragraphs)
    {
        var subtitle = new Subtitle();
        subtitle.Paragraphs.AddRange(paragraphs);
        subtitle.Renumber();
        return subtitle;
    }

    private static T Get<T>(object instance, string name) =>
        (T)instance.GetType().GetField(name, PrivateInstance).GetValue(instance);

    private static object Call(object instance, string name, params object[] args) =>
        instance.GetType().GetMethods(PrivateInstance)
            .Single(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(instance, args);
}
