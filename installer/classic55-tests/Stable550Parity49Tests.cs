using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Forms.FixCommonErrors;
using Nikse.SubtitleEdit.Core.Interfaces;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Core.Forms;
using System.Windows.Forms;
using System.Reflection;

namespace Classic54Tests;

public class Stable550Parity49Tests
{
    private sealed class RecordingCallback : IFixCallbacks
    {
        public List<(int number, string before, string after)> FixesAdded { get; } = new();
        public bool AllowFix(Paragraph p, string action) => true;
        public void AddFixToListView(Paragraph p, string action, string before, string after)
            => FixesAdded.Add((p.Number, before, after));
        public void AddFixToListView(Paragraph p, string action, string before, string after, bool isChecked)
            => FixesAdded.Add((p.Number, before, after));
        public List<string> Logged { get; } = new();
        public void LogStatus(string sender, string message) => Logged.Add(message);
        public void LogStatus(string sender, string message, bool isImportant) => Logged.Add(message);
        public void UpdateFixStatus(int fixes, string message) { }
        public bool IsName(string candidate) => false;
        public HashSet<string> GetAbbreviations() => new();
        public void AddToTotalErrors(int count) { }
        public void AddToDeleteIndices(int index) { }
        public SubtitleFormat Format => new SubRip();
        public Encoding Encoding => Encoding.UTF8;
        public string Language => "en";
    }

    [Theory]
    [InlineData(" 23,976 ", 23.976)]
    [InlineData("29.9704", 29.97)]
    [InlineData("1000", 1000.0)]
    [InlineData("1", 1.0)]
    [InlineData("0.0001", 0.0)]
    [InlineData("1000.01", 0.0)]
    [InlineData("NaN", 0.0)]
    [InlineData("-5", 0.0)]
    public void TypedRates(string text, double expected)
    {
        Assert.Equal(expected > 0, FrameRateHelper.TryParseTypedFrameRate(text, out var actual));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void FrameRateDialogSelectsCounterpartAndSwaps()
    {
        using var form = new ChangeFrameRate();
        var tools = Configuration.Settings.Tools;
        var old = tools.ChangeFrameRateTo;
        tools.ChangeFrameRateTo = 25;
        try
        {
            form.Initialize("25,000");
            var from = form.Controls.Find("comboBoxFrameRateFrom", true).Single();
            var to = form.Controls.Find("comboBoxFrameRateTo", true).Single();
            Assert.Equal("23.976", to.Text.Replace(',', '.'));
            typeof(ChangeFrameRate).GetMethod("buttonSwap_Click", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(form, new object[] { form, EventArgs.Empty });
            Assert.Equal("25", to.Text);
            Assert.Equal("23.976", from.Text.Replace(',', '.'));
        }
        finally { tools.ChangeFrameRateTo = old; }
    }

    [Fact]
    public void FrameRateRoundsDurationsAndPreservesIntentionalOverlaps()
    {
        var sub = new Subtitle();
        for (int i = 0; i < 250; i++) sub.Paragraphs.Add(new Paragraph("Test", i * 1001, i * 1001 + 1001));
        sub.Paragraphs.Add(new Paragraph("Overlap", 249900, 252000));
        sub.ChangeFrameRateWholeMilliseconds(24,25);
        for (int i = 0; i < 249; i++)
        {
            var cue = sub.Paragraphs[i];
            var next = sub.Paragraphs[i + 1];
            Assert.Equal(Math.Round(i * 1001 * 0.96, MidpointRounding.AwayFromZero), cue.StartTime.TotalMilliseconds);
            Assert.Equal(Math.Min(next.StartTime.TotalMilliseconds, cue.StartTime.TotalMilliseconds + 961), cue.EndTime.TotalMilliseconds);
        }
        Assert.True(sub.Paragraphs[249].EndTime.TotalMilliseconds > sub.Paragraphs[250].StartTime.TotalMilliseconds);
    }

    [Fact]
    public void UppercaseExceptions()
    {
        var settings = new RemoveTextForHISettings(new Subtitle()) { RemoveIfAllUppercase = true };
        settings.SetUppercaseWhitelist("OK, ТВ; МЧС");
        var hi = new RemoveTextForHI(settings);
        foreach (var word in new[] {"OK,", "\"OK\"", "ТВ!", "<i>МЧС</i>", "Я", "123", "Привет"})
            Assert.Equal(word, hi.RemoveLineIfAllUppercase(word));
        Assert.Equal("", hi.RemoveLineIfAllUppercase("МУЗЫКА"));
        settings.SetUppercaseWhitelist("");
        Assert.Equal("", hi.RemoveLineIfAllUppercase("OK"));
    }

    [Fact]
    public void HearingImpairedPreviewUsesNewWords()
    {
        var sub = new Subtitle();
        sub.Paragraphs.Add(new Paragraph("ТВ",1000,2000));
        using var main = new Main();
        using var form = new FormRemoveTextForHearImpaired(main, sub);
        var box = form.Controls.Find("uppercaseWhitelist", true).Single();
        ((CheckBox)form.Controls.Find("checkBoxRemoveIfAllUppercase", true).Single()).Checked = true;
        box.Text = "ТВ, МЧС";
        Assert.True(box.Enabled && box.Width > 80 && box.Parent.ClientRectangle.Contains(box.Bounds));
        Assert.True(form.GetSettings(sub).UppercaseWhitelist.Contains("мчс"));
    }

    [Fact]
    public void MultipleMissingSpacesAndAbbreviation()
    {
        var sub = new Subtitle();
        sub.Paragraphs.Add(new Paragraph("He got his ph.d yesterday.", 0, 1000));
        sub.Paragraphs.Add(new Paragraph("Hello.World.Again", 2000, 3000));
        sub.Paragraphs.Add(new Paragraph("Well,I know,<i>maybe</i>.", 4000, 5000));
        new FixMissingSpaces().Fix(sub, new RecordingCallback());
        Assert.Equal("He got his ph.d yesterday.", sub.Paragraphs[0].Text);
        Assert.Equal("Hello.World.Again", sub.Paragraphs[1].Text);
        Assert.Equal("Well, I know,<i>maybe</i>.", sub.Paragraphs[2].Text);
    }
}
