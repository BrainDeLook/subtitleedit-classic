using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Options;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests;

public class Stable550FollowupTests
{
    [Fact]
    public void PlayerProbePreservesWorkingDirectory()
    {
        if (!System.IO.File.Exists(Nikse.SubtitleEdit.Logic.VideoPlayers.LibVlcDynamic.GetVlcPath("libvlc.dll"))) return;
        var before = Environment.CurrentDirectory;
        using var player = new Nikse.SubtitleEdit.Logic.VideoPlayers.LibVlcDynamic();
        player.Initialize(null, null, null, null);
        var loaded = typeof(Nikse.SubtitleEdit.Logic.VideoPlayers.LibVlcDynamic).GetMethod("AreAllMethodsLoaded", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.True((bool)loaded.Invoke(player, null));
        Assert.Equal(before, Environment.CurrentDirectory);
    }

    [Theory]
    [InlineData(@"{\an7}Upper", "button1")]
    [InlineData(@"{\i1\an5}Middle", "button5")]
    [InlineData("Default", "button8")]
    public void AlignmentShowsCurrentPosition(string text, string expected)
    {
        using var form = new AlignmentPicker(text);
        form.ShowInTaskbar = false;
        form.Opacity = 0;
        form.Show();
        Application.DoEvents();
        var button = form.Controls.Find(expected, true).Single();
        Assert.Equal(SystemColors.Highlight, button.BackColor);
        Assert.Equal(SystemColors.HighlightText, button.ForeColor);
    }

    [Fact]
    public void RussianTimingAndWidthOptionsFit()
    {
        var old = LanguageSettings.Current;
        var lang = Configuration.Settings.General.Language;
        try
        {
            Configuration.Settings.General.Language = "ru-RU";
            LanguageSettings.Current = Language.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "Languages", "ru-RU.xml"));
            using var batch = new BatchConvert(SystemIcons.Application);
            using var settings = new SettingsLineWidth();
            foreach (var name in new[] { "checkBoxMeasureFontBold", "checkBoxEnforceDurationLimits",
                "checkBoxProperCaseOnlyUpper", "checkBoxBeautifyTimeCodesUseExactTimeCodes", "checkBoxFixNames" })
            {
                var form = name == "checkBoxMeasureFontBold" ? (Form)settings : batch;
                var c = form.Controls.Find(name, true).Single();
                Assert.True(c.Left + c.GetPreferredSize(Size.Empty).Width <= c.Parent.ClientSize.Width, name);
            }
        }
        finally
        {
            LanguageSettings.Current = old;
            Configuration.Settings.General.Language = lang;
        }
    }
}
