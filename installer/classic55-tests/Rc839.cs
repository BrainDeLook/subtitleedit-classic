using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests;

public sealed class Rc839
{
    private const BindingFlags B = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void BareHostsAndPrivateEndpoints()
    {
        foreach (var endpoint in new[] { GroqTranslate.DefaultUrl, ChatGptTranslate.DefaultUrl,
                     DeepSeekTranslate.DefaultUrl, OpenRouterTranslate.DefaultUrl })
        {
            Assert.Equal(endpoint, AutoTranslateUrl.Complete(new Uri(endpoint).Host, endpoint));
            Assert.Equal("https://proxy.test/custom", AutoTranslateUrl.Complete("proxy.test/custom", endpoint));
        }

        foreach (var host in new[] { "", "api.groq.com" })
            Assert.Equal("openai/gpt-oss-120b", GroqTranslate.ResolveModel("groq/compound", host));

        foreach (var (id, host, path) in new[] {
                     ("opper", "api.opper.ai", "/v3/compat/chat/completions"),
                     ("perplexity", "api.perplexity.ai", "/v1/responses"),
                     ("route", "global.api-route.com", "/v1/chat/completions"),
                     ("nvidia", "integrate.api.nvidia.com", "/v1/chat/completions") })
        {
            var settings = ClassicTranslationSettings.Load(id);
            using var translator = new ClassicNewTranslator(id);
            foreach (var url in new[] { "", host, "https://proxy.test/custom" })
            {
                settings.Api.Url = url;
                settings.Api.Model = "google/gemma-4-31b-it";
                translator.Initialize(settings);
                var custom = url.Contains("proxy");
                Assert.Equal(custom ? url : "https://" + host + path, settings.Api.Url);
                if (id == "nvidia")
                    Assert.Equal(custom ? "google/gemma-4-31b-it" : "nvidia/nemotron-3-ultra-550b-a55b", settings.Api.Model);
            }
        }
    }

    [Fact]
    public void ConfirmExtraNamesThenBatch()
    {
        var g = Configuration.Settings.General;
        var old = g.ExtraCasingNames;
        var file = Path.GetTempFileName();
        try
        {
            g.ExtraCasingNames = "";
            foreach (var manual in new[] { true, false })
            {
                var sub = new Subtitle();
                sub.Paragraphs.Add(new Paragraph("Hello zyxname!", 0, 1000));
                using var form = new ChangeCasingNames();
                form.Initialize(sub);
                if (manual)
                {
                    ((TextBox)typeof(ChangeCasingNames).GetField("textBoxExtraNames", B).GetValue(form)).Text = "ZyxName";
                    typeof(ChangeCasingNames).GetMethod("ButtonOkClick", B).Invoke(form, new object[] { null, EventArgs.Empty });
                    Settings.CustomSerialize(file, Configuration.Settings);
                    Assert.Equal("ZyxName", Settings.CustomDeserialize(file).General.ExtraCasingNames);
                }

                typeof(ChangeCasingNames).GetMethod("FixCasing", B).Invoke(form, null);
                Assert.Equal("Hello ZyxName!", sub.Paragraphs[0].Text);
            }
        }
        finally
        {
            g.ExtraCasingNames = old;
            File.Delete(file);
        }
    }

    [Fact]
    public void ToolbarWidthAndIndependentEncoding()
    {
        var g = Configuration.Settings.General;
        var saved = (g.ShowToolbarFormat, g.ShowToolbarEncoding, g.Language, g.StartLoadLastFile);
        try
        {
            g.Language = "en-US";
            g.StartLoadLastFile = false;
            using var main = new Main { Location = new Point(-30000, -30000), StartPosition = FormStartPosition.Manual, ShowInTaskbar = false };
            main.Show();
            main.WindowState = FormWindowState.Normal;
            main.Width = 2100;
            Application.DoEvents();
            ToolStripItem Item(string name) => (ToolStripItem)typeof(Main).GetField(name, B).GetValue(main);
            foreach (var format in new[] { false, true })
            foreach (var encoding in new[] { false, true })
            {
                g.ShowToolbarFormat = format;
                g.ShowToolbarEncoding = encoding;
                typeof(Main).GetMethod("UpdateToolbarButtonsToCurrentFormat", B).Invoke(main, new object[] { new TimedText10() });
                Assert.Equal(format, Item("comboBoxSubtitleFormats").Available);
                Assert.Equal(encoding, Item("comboBoxEncoding").Available);
                Assert.Equal(format, Item("toolStripButtonXProperties").Available);
            }

            main.Width = 660;
            Application.DoEvents();
            Assert.True(!Item("toolStripLabelSubtitleFormat").Available);
            main.Width = 2100;
            Application.DoEvents();
            Assert.True(Item("comboBoxEncoding").Available && Item("toolStripLabelSubtitleFormat").Available);
        }
        finally
        {
            (g.ShowToolbarFormat, g.ShowToolbarEncoding, g.Language, g.StartLoadLastFile) = saved;
        }
    }
}

