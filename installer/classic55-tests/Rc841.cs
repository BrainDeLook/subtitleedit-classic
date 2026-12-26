using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;

namespace Classic54Tests;

public sealed class Rc841
{
    private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Type Dialog = typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Forms.ClassicFormatProperties");

    private static Form Open(SubtitleFormat format, string header)
    {
        var form = (Form)Activator.CreateInstance(Dialog, Internal, null, new object[] { format, header }, null);
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new System.Drawing.Point(-25000, -25000);
        form.ShowInTaskbar = false;
        form.Show();
        Application.DoEvents();
        return form;
    }

    [Fact]
    public void RosettaRoundTrip()
    {
        var backup = Configuration.Settings.SubtitleSettings;
        var path = Path.Combine(AppContext.BaseDirectory, "rc841-import.imscr");
        try
        {
            Configuration.Settings.SubtitleSettings = new SubtitleSettings();
            var format = new TimedTextImscRosetta();
            var sub = new Subtitle();
            sub.Paragraphs.Add(new Paragraph("Bonjour", 1000, 3000));
            TimedTextImscRosetta.Language = "fr";
            var original = format.ToText(sub, "test").Replace("5.3rh", "8.2rh").Replace("125%", "157%").Replace("<metadata>", "<metadata><!--keep-this-->");
            var imported = original.Replace("8.2rh", "6.4rh").Replace("157%", "normal").Replace("lang=\"fr\"", "lang=\"ru-RU\"");
            File.WriteAllText(path, imported);
            var import = Dialog.GetMethod("ImportRosetta", Internal);
            foreach (var cancel in new[] { true, false })
            {
                using var f = Open(format, original);
                var controls = f.Controls[0].Controls;
                var size = controls.OfType<NumericUpDown>().Single();
                var language = controls.OfType<ComboBox>().Single();
                var line = controls.OfType<TextBox>().Single();
                Assert.Equal(1m, size.Minimum);
                Assert.Equal(100m, size.Maximum);
                Assert.Equal(1, size.DecimalPlaces);
                Assert.Equal(8.2m, size.Value);
                Assert.Equal("157%", line.Text);
                Assert.Equal("fr", language.Text);
                Assert.True(language.Items.Contains("aeb") && language.Items.Contains("zh-Hant-TW"));
                Assert.True((bool)import.Invoke(f, new object[] { path }));
                Assert.Equal("ru-RU", language.Text);
                Assert.Equal("normal", line.Text);
                Assert.Equal(6.4m, size.Value);
                if (cancel)
                {
                    f.CancelButton.PerformClick();
                    Assert.Equal("fr", TimedTextImscRosetta.Language);
                    continue;
                }

                File.WriteAllText(path, "<broken>");
                Assert.True(!(bool)import.Invoke(f, new object[] { path }));
                Assert.Equal("normal", line.Text);
                f.AcceptButton.PerformClick();
                sub.Header = (string)Dialog.GetProperty("Header", Internal).GetValue(f);
                Assert.True(sub.Header.Contains("6.4rh") && sub.Header.Contains("normal") && sub.Header.Contains("ru-RU"));
            }

            TimedTextImscRosetta.LineHeight = "100%";
            TimedTextImscRosetta.Language = "en";
            sub.Paragraphs[0].Text = "Updated";
            var xml = format.ToText(sub, "test");
            Assert.True(xml.Contains("keep-this") && xml.Contains("Updated") && !xml.Contains("Bonjour"), xml);
            Assert.Equal("ru-RU", (string)XElement.Parse(xml).Attribute(XNamespace.Xml + "lang"));
            var loaded = new Subtitle();
            format.LoadSubtitle(loaded, xml.Split('\n').ToList(), path);
            Assert.Equal(1, loaded.Paragraphs.Count);
            using var reopened = Open(format, loaded.Header);
            Assert.Equal("normal", reopened.Controls[0].Controls.OfType<TextBox>().Single().Text);
            Assert.Equal(6.4m, reopened.Controls[0].Controls.OfType<NumericUpDown>().Single().Value);
        }
        finally
        {
            Configuration.Settings.SubtitleSettings = backup;
            File.Delete(path);
        }
    }

    [Fact]
    public void DvbOptionsAndTmpegLimits()
    {
        var backup = Configuration.Settings.SubtitleSettings;
        var path = Path.Combine(AppContext.BaseDirectory, "rc841-settings.xml");
        try
        {
            Configuration.Settings.SubtitleSettings = new SubtitleSettings();
            var header = "<tt xmlns='http://www.w3.org/ns/ttml' xmlns:e='urn:ebu:tt:metadata'><head><metadata><e:documentEbuttVersion>1</e:documentEbuttVersion><teletext xmlns='urn:subtitleedit:metadata' page='777' language='rus' type='hearing-impaired'/></metadata></head></tt>";
            var dvb = new DvbTeletext();
            using var f = Open(dvb, header);
            var controls = f.Controls[0].Controls;
            Assert.Equal(777m, controls.OfType<NumericUpDown>().Single().Value);
            Assert.Equal("rus", controls.OfType<TextBox>().Single().Text);
            Assert.True(controls.OfType<CheckBox>().Single().Checked);
            f.AcceptButton.PerformClick();
            Assert.Equal(DvbTeletext.CreateHeader(777, "rus", true), (string)Dialog.GetProperty("Header", Internal).GetValue(f));
            Settings.CustomSerialize(path, Configuration.Settings);
            Configuration.Settings.SubtitleSettings = Settings.CustomDeserialize(path).SubtitleSettings;
            Assert.Equal(777, dvb.PageNumber);
            Assert.Equal("rus", dvb.LanguageCode);
            Assert.True(dvb.HearingImpaired);
            using var other = Open(dvb, DvbTeletext.CreateHeader(444, "fra", false));
            Assert.Equal(444m, other.Controls[0].Controls.OfType<NumericUpDown>().Single().Value);
            other.CancelButton.PerformClick();
            Assert.Equal(777, dvb.PageNumber);
            using var tmp = Open(new TmpegEncXml(), "");
            var fields = tmp.Controls[0].Controls.OfType<NumericUpDown>().ToArray();
            Assert.Equal(0.067m, fields[0].Value);
            Assert.Equal(0.04m, fields[0].Minimum);
            Assert.Equal(1m, fields[0].Maximum);
            Assert.True(fields.All(n => n.DecimalPlaces == 3 && n.Increment == 0.001m));
            fields[1].Value = -100;
            fields[2].Value = 100;
            tmp.AcceptButton.PerformClick();
            var sub = new Subtitle();
            sub.Paragraphs.Add(new Paragraph("Hello", 1000, 3000));
            var text = new TmpegEncXml().ToText(sub, "test");
            Assert.True(text.Contains("<OffsetX>-100") && text.Contains("<OffsetY>100") && text.Contains("<FontHeight>0.067"));
        }
        finally
        {
            Configuration.Settings.SubtitleSettings = backup;
            File.Delete(path);
        }
    }
}
