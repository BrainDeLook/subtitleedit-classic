using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Linq;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Core.Settings;

namespace Classic54Tests;

public sealed class Rc842
{
    private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void ToolbarSwitchesAndFormatChanges()
    {
        var g = Configuration.Settings.General;
        var switches = new[] { "Layout", "MultipleReplace", "PointSync", "StyleManager", "AssProperties", "Attachments" };
        var buttons = new[] { "toolStripButtonLayout", "classicMultipleReplace", "classicPointSync",
            "toolStripButtonAssStyleManager", "toolStripButtonAssProperties", "toolStripButtonAssAttachments" };
        var props = switches.Select(n => g.GetType().GetProperty("ShowToolbar" + n)).ToArray();
        var original = props.Select(p => p.GetValue(g)).ToArray();
        var saved = (g.ShowToolbarFormat, g.ShowToolbarEncoding, g.ShowFrameRate, g.Language, g.StartLoadLastFile);
        var path = Path.Combine(AppContext.BaseDirectory, "toolbar42.xml");
        try
        {
            g.Language = "ru-RU";
            g.StartLoadLastFile = false;
            using var main = new Main { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -25000 };
            main.Show();
            Application.DoEvents();
            var bar = (ToolStrip)typeof(Main).GetField("toolStrip1", Internal).GetValue(main);
            void Update(SubtitleFormat f) => typeof(Main).GetMethod("UpdateToolbarButtonsToCurrentFormat", Internal).Invoke(main, new object[] { f });
            g.ShowToolbarFormat = g.ShowToolbarEncoding = g.ShowFrameRate = false;
            for (var selected = 0; selected < buttons.Length; selected++)
            {
                for (var j = 0; j < buttons.Length; j++) props[j].SetValue(g, selected == j);
                typeof(Main).GetMethod("InitializeToolbarAndImages", Internal).Invoke(main, null);
                Update(new AdvancedSubStationAlpha());
                Settings.CustomSerialize(path, Configuration.Settings);
                var restored = Settings.CustomDeserialize(path).General;
                for (var j = 0; j < buttons.Length; j++)
                {
                    Assert.Equal(selected == j, (bool)props[j].GetValue(restored));
                    Assert.Equal(selected == j, bar.Items[buttons[j]].Available);
                    Assert.Equal(1, bar.Items.Cast<ToolStripItem>().Count(item => item.Name == buttons[j]));
                }
                Update(new WebVTT());
                Assert.Equal(selected == 3, bar.Items[buttons[3]].Available);
                Assert.False(bar.Items[buttons[4]].Available);
                Assert.False(bar.Items[buttons[5]].Available);
                Update(new SubRip());
                Assert.False(bar.Items[buttons[3]].Available);
                Update(new SubStationAlpha());
                Assert.Equal(selected == 5, bar.Items[buttons[5]].Available);
            }
            Update(new SubRip());
            foreach (ToolStripItem item in bar.Items) item.Available = false;
            bar.Items[buttons[0]].Available = true;
            typeof(Main).GetMethod("UpdateClassicToolbarVisibility", Internal).Invoke(main, null);
            Assert.True(bar.Visible);
            bar.Items[buttons[0]].Available = false;
            typeof(Main).GetMethod("UpdateClassicToolbarVisibility", Internal).Invoke(main, null);
            Assert.False(bar.Visible);
        }
        finally
        {
            (g.ShowToolbarFormat, g.ShowToolbarEncoding, g.ShowFrameRate, g.Language, g.StartLoadLastFile) = saved;
            for (var i = 0; i < props.Length; i++) props[i].SetValue(g, original[i]);
            File.Delete(path);
        }
    }

    [Fact]
    public void RosettaParagraphStyleAndPartialImport()
    {
        var backup = Configuration.Settings.SubtitleSettings;
        var path = Path.Combine(AppContext.BaseDirectory, "rc842.imscr");
        try
        {
            Configuration.Settings.SubtitleSettings = new SubtitleSettings();
            var format = new TimedTextImscRosetta();
            var sub = new Subtitle();
            sub.Paragraphs.Add(new Paragraph("Test", 1000, 3000));
            var header = format.ToText(sub, "test").Replace("125%", "157%");
            var type = typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Forms.ClassicFormatProperties");
            foreach (var height in new[] { "normal", "", "135%" })
            {
                using var f = (Form)Activator.CreateInstance(type, Internal, null, new object[] { format, header }, null);
                f.StartPosition = FormStartPosition.Manual;
                f.Left = -25000;
                f.ShowInTaskbar = false;
                f.Show();
                var line = f.Controls[0].Controls.OfType<TextBox>().Single();
                var prior = line.Text;
                File.WriteAllText(path, "<tt xmlns='http://www.w3.org/ns/ttml' xml:lang='fr'/>");
                Assert.True((bool)type.GetMethod("ImportRosetta", Internal).Invoke(f, new object[] { path }));
                Assert.Equal(prior, line.Text);
                Assert.Equal("fr", f.Controls[0].Controls.OfType<ComboBox>().Single().Text);
                line.Text = height;
                f.AcceptButton.PerformClick();
                Assert.Equal(DialogResult.OK, f.DialogResult);
                sub.Header = (string)type.GetProperty("Header", Internal).GetValue(f);
                header = format.ToText(sub, "test");
                foreach (var xml in new[] { sub.Header, header })
                {
                    var root = XElement.Parse(xml);
                    foreach (var id in new[] { "_r_default", "p_font1" })
                    {
                        var style = root.Descendants().Single(e => (string)e.Attribute(XNamespace.Xml + "id") == id);
                        Assert.Equal(height, (string)style.Attribute(XName.Get("lineHeight", "http://www.w3.org/ns/ttml#styling")) ?? "");
                    }
                }
            }
        }
        finally
        {
            Configuration.Settings.SubtitleSettings = backup;
            File.Delete(path);
        }
    }
}
