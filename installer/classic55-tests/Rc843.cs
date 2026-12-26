using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;

namespace Classic54Tests;

public sealed class Rc843
{
    [Fact]
    public void HiddenPickerTracksEachFormat()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var g = Configuration.Settings.General;
        var saved = (g.ShowToolbarFormat, g.StartLoadLastFile, g.Language, g.ShowToolbarStyleManager, g.ShowToolbarAssProperties, g.ShowToolbarAttachments);
        try
        {
            g.Language = "en-US";
            g.StartLoadLastFile = g.ShowToolbarFormat = false;
            g.ShowToolbarStyleManager = g.ShowToolbarAssProperties = g.ShowToolbarAttachments = true;
            using var main = new Main { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -25000 };
            main.Show();
            Application.DoEvents();
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags).GetValue(main);
            Assert.False(Field<bool>("_converted"));
            var bar = Field<ToolStrip>("toolStrip1");
            var set = typeof(Main).GetMethod("SetFormatTo", flags, null, new[] { typeof(SubtitleFormat) }, null);
            var change = typeof(Main).GetMethod("SetCurrentFormat", flags, null, new[] { typeof(SubtitleFormat) }, null);
            var menu = Field<ToolStripMenuItem>("_formatWithoutToolbar");
            var draw = bar.Items["classicQuick_classicAssaDraw"];
            var drawSetting = Field<ToolStripMenuItem>("_classicQuickVisibility").DropDownItems[draw.Name + "Visible"];
            var errors = 0;
            foreach (var route in new[] { "reset", "load", "menu", "combo" })
            {
                g.ShowToolbarFormat = route == "combo";
                typeof(Main).GetMethod("InitializeToolbarAndImages", flags).Invoke(main, null);
                foreach (var format in new SubtitleFormat[] {new SubRip(), new AdvancedSubStationAlpha(), new SubStationAlpha(), new WebVTT(), new SubRip()})
                {
                    if (route == "menu")
                    {
                        Assert.True(menu.Available);
                        menu.ShowDropDown();
                        var target = menu.DropDownItems.OfType<ToolStripMenuItem>().First(i => i.Text == format.FriendlyName);
                        target.PerformClick();
                        menu.HideDropDown();
                    }
                    else if (route == "combo")
                        Field<Nikse.SubtitleEdit.Controls.ToolStripNikseComboBox>("comboBoxSubtitleFormats").SelectedItem = format.FriendlyName;
                    else
                        (route == "reset" ? set : change).Invoke(main, new object[] { format });
                    Application.DoEvents();
                    var actual = Field<SubtitleFormat>("_currentSubtitleFormat");
                    var ass = format is AdvancedSubStationAlpha;
                    var styles = ass || format is SubStationAlpha;
                    var properties = bar.Items["toolStripButtonAssProperties"].Available;
                    var style = bar.Items["toolStripButtonAssStyleManager"].Available;
                    var attachments = bar.Items["toolStripButtonAssAttachments"].Available;
                    bool expectedDraw = ass && ((ToolStripMenuItem)drawSetting).Checked;
                    Console.WriteLine($"{route} {format.Name} -> {actual.Name}, properties={properties}, styles={style}, attachments={attachments}, draw={draw.Available}");
                    if (actual.GetType()!=format.GetType() || properties!=styles || attachments!=styles ||
                        style!=(styles || format is WebVTT) || draw.Available!=expectedDraw) errors++;
                }
            }
            Assert.Equal(0, errors);
        }
        finally
        {
            (g.ShowToolbarFormat, g.StartLoadLastFile, g.Language, g.ShowToolbarStyleManager, g.ShowToolbarAssProperties, g.ShowToolbarAttachments) = saved;
        }
    }
}
