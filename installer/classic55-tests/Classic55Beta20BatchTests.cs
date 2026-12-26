using System;
using System.Collections.Generic;
using System.Drawing;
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
using Nikse.SubtitleEdit.Logic.CommandLineConvert;

namespace Classic54Tests;

public sealed class Classic55Beta20BatchTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly TextEncoding Utf8 = new TextEncoding(Encoding.UTF8, TextEncoding.Utf8WithoutBom);

    [Fact]
    public void DvdStudioProPropertiesSavesSharedHeaderAndResetRespectsCancel()
    {
        var settings = Configuration.Settings.SubtitleSettings;
        var previous = settings.DvdStudioProHeader;
        var header = string.Join(Environment.NewLine, "$FontName = Arial", "$FontSize = 32", "$Bold = TRUE");
        try
        {
            using (var form = new DvdStudioProProperties())
            {
                var editor = (TextBox)form.Controls.Find("textBoxHeader", true).Single();
                editor.Text = "$FontName = Arial\n$FontSize = 32\r$Bold = TRUE";
                typeof(DvdStudioProProperties).GetMethod("buttonOK_Click", Instance).Invoke(form, new object[] { null, EventArgs.Empty });
                Assert.Equal(header + Environment.NewLine, settings.DvdStudioProHeader);
                Assert.Equal(settings.DvdStudioProHeader, Settings.CustomDeserialize(Configuration.SettingsFileName).SubtitleSettings.DvdStudioProHeader);
            }

            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("Hello", 1000, 2000));
            var writers = SubtitleFormat.AllSubtitleFormats.Where(DvdStudioPro.SupportsHeader)
                .Concat(new SubtitleFormat[] { new DvdStudioProSpaceGraphic() }).ToList();
            Assert.Equal(5, writers.Count);
            foreach (var writer in writers)
            {
                var text = writer.ToText(subtitle, "Movie");
                Assert.StartsWith(header + Environment.NewLine, text);
                Assert.Contains("Hello", text);
                Assert.DoesNotContain("$TextContrast", text);
            }

            using var reset = new DvdStudioProProperties();
            var resetEditor = (TextBox)reset.Controls.Find("textBoxHeader", true).Single();
            typeof(DvdStudioProProperties).GetMethod("ButtonResetClick", Instance).Invoke(reset, new object[] { null, EventArgs.Empty });
            Assert.Contains("$TextContrast", resetEditor.Text);
            Assert.Equal(header + Environment.NewLine, settings.DvdStudioProHeader);
            resetEditor.Text = " \t";
            typeof(DvdStudioProProperties).GetMethod("buttonOK_Click", Instance).Invoke(reset, new object[] { null, EventArgs.Empty });
            Assert.Contains("$TextContrast", settings.DvdStudioProHeader);
        }
        finally
        {
            settings.DvdStudioProHeader = previous;
            Configuration.Settings.Save();
        }
    }

    [Fact]
    public void BatchOffersHeaderSettingsForEachDvdStudioProTextVariant()
    {
        using var form = new BatchConvert(SystemIcons.Application) { Opacity = 0, ShowInTaskbar = false };
        form.Show();
        var formats = (NikseComboBox)form.Controls.Find("comboBoxSubtitleFormats", true).Single();
        var settings = (Button)form.Controls.Find("buttonStyles", true).Single();
        foreach (var dvd in SubtitleFormat.AllSubtitleFormats.Where(DvdStudioPro.SupportsHeader))
        {
            formats.SelectedIndex = formats.Items.Cast<object>().ToList().FindIndex(item =>
                Utilities.GetSubtitleFormatByFriendlyName(item.ToString())?.Name == dvd.Name);
            Assert.True(formats.SelectedIndex >= 0);
            Assert.True(settings.Visible, dvd.Name);
            Assert.Equal(LanguageSettings.Current.BatchConvert.Settings, settings.Text);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BatchRebreaksLongLinesButLeavesShortLinesJoined(bool gui)
    {
        var settings = Configuration.Settings;
        var oldRules = settings.CommonErrors;
        var oldLanguage = settings.Tools.BatchConvertLanguage;
        var oldMaximum = settings.General.SubtitleLineMaximumLength;
        try
        {
            settings.CommonErrors = new FixCommonErrorsSettings();
            settings.CommonErrors.LoadUserDefaultFixes("BreakLongLinesTicked");
            settings.Tools.BatchConvertLanguage = "en";
            settings.General.SubtitleLineMaximumLength = 42;
            var lines = "I will see you at the station." + Environment.NewLine + "The last train leaves before ten.";
            var source = new Subtitle();
            source.Paragraphs.Add(new Paragraph(lines, 1000, 4000));
            source.Paragraphs.Add(new Paragraph("See you." + Environment.NewLine + "Bye.", 5000, 7000));
            var format = new SubRip();
            Subtitle result;
            if (gui)
            {
                using var form = new BatchConvert(SystemIcons.Application);
                var items = (IEnumerable<ListViewItem>)typeof(BatchConvert).GetProperty("ClassicBatchActionItems", Instance).GetValue(form);
                foreach (var item in items)
                {
                    item.Checked = ((BatchConvert.FixActionItem)item.Tag).Action == CommandLineConverter.BatchAction.RemoveLineBreaks;
                }

                var joined = (Subtitle)typeof(BatchConvert).GetMethod("ApplyFixesStep1", Instance).Invoke(form, new object[] { source, null });
                Assert.DoesNotContain(Environment.NewLine, joined.Paragraphs[0].Text);
                var job = new BatchConvert.ThreadDoWorkParameter(true, false, false, false, false, false, default, null, joined,
                    format, Utf8, "en", null, "srt", format, null);
                typeof(BatchConvert).GetMethod("ApplyFixesStep2", Static).Invoke(null, new object[] { job, string.Empty });
                Assert.True(string.IsNullOrEmpty(job.Error), job.Error);
                result = job.Subtitle;
            }
            else
            {
                var actions = new List<string> { "/FixCommonErrors", "/RemoveLineBreaks" };
                result = (Subtitle)typeof(CommandLineConverter).GetMethod("RunActions", Static).Invoke(
                    null, new object[] { Utf8, source, format, actions, false });
            }

            Assert.Equal(lines, result.Paragraphs[0].Text);
            Assert.Equal("See you. Bye.", result.Paragraphs[1].Text);
        }
        finally
        {
            settings.CommonErrors = oldRules;
            settings.Tools.BatchConvertLanguage = oldLanguage;
            settings.General.SubtitleLineMaximumLength = oldMaximum;
        }
    }
}
