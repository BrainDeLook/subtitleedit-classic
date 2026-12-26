using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Assa;
using Nikse.SubtitleEdit.Forms.Ocr;

namespace Classic54Tests;

public class Classic53ButtonsTests
{
    private static void Invoke(Form form, string name, params object[] args)
    {
        var method = form.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        method.Invoke(form, args.Length == 0 ? new object[] { form, EventArgs.Empty } : args);
    }

    [Fact]
    public void GoToPreviewAndClamp()
    {
        using var form = new GoToLine();
        form.Initialize(1, 3, 2, i => ("00:00:0" + i, "<i>A & B</i>\r\nLine " + i));
        var input = form.Controls.Find("textBox1", true).Single();
        var preview = form.Controls.Find("previewText", true).Single();
        Assert.Equal("2", input.Text);
        Assert.Equal("A & B Line 1", preview.Text);
        Assert.Equal("00:00:01", form.Controls.Find("previewTime", true).Single().Text);
        Assert.True(preview.Bottom <= form.Controls.Find("buttonOK", true).Single().Top);
        input.Text = "";
        Assert.Equal("", preview.Text);
        input.Text = "3";
        Assert.Equal("A & B Line 2", preview.Text);
        input.Text = "999";
        Assert.Equal("", preview.Text);
        Invoke(form, "ButtonOkClick");
        Assert.Equal(3, form.LineNumber);
        Assert.Equal(DialogResult.OK, form.DialogResult);
    }

    [Fact]
    public void GoToCancelAndEnter()
    {
        using var form = new GoToLine();
        form.Initialize(1, 7, 10);
        Assert.Equal("1", form.Controls.Find("textBox1", true).Single().Text);
        var key = new KeyEventArgs(Keys.Enter);
        Invoke(form, "TextBox1KeyDown", form, key);
        Assert.True(key.SuppressKeyPress);
        Assert.Equal(1, form.LineNumber);
        Invoke(form, "ButtonCancelClick");
        Assert.Equal(DialogResult.Cancel, form.DialogResult);
    }

    [Fact]
    public void MissingOrExistingLanguage()
    {
        using var empty = new TimedTextNewLanguage(new List<CultureInfo>(), "");
        Assert.False(empty.Controls.Find("buttonOK", true).Single().Enabled);
        Invoke(empty,"ButtonOK_Click");
        Assert.Equal(DialogResult.None,empty.DialogResult);
        using var form = new TimedTextNewLanguage(new List<CultureInfo>{new CultureInfo("ru-RU"),new CultureInfo("en-US")},"en");
        Invoke(form,"ButtonOK_Click");
        Assert.Equal("en", form.Language);
    }

    [Fact]
    public void ProgressWithoutTimer()
    {
        var s = new Subtitle();
        using var form = new AssaProgressBar(s, "", new VideoInfo{Width=1920,Height=1080,TotalMilliseconds=3200});
        Invoke(form,"buttonOK_Click");
        Assert.True(s.Header.Contains("SE-progress-bar-bg"));
        Assert.Equal(3200d,s.Paragraphs.First().EndTime.TotalMilliseconds);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PickStyleCategory(bool duplicate)
    {
        var cats = new List<AssaStorageCategory>
        {
            new AssaStorageCategory { Styles=new List<SsaStyle>(), Name="one", IsDefault=duplicate },
            new AssaStorageCategory { Styles=new List<SsaStyle>(), Name="two", IsDefault=duplicate },
            new AssaStorageCategory { Styles=new List<SsaStyle>(), Name="three" }
        };
        using var form = new SubStationAlphaStylesCategoriesManager(cats,"three");
        var list = (ListView)form.Controls.Find("listViewCategories",true).Single();
        var handle = list.Handle;
        list.SelectedIndices.Clear();
        list.Items[2].Selected = true;
        Invoke(form,"ButtonSetDefaultCategory_Click");
        Assert.Equal("three",cats.Single(c=>c.IsDefault).Name);
    }

    [Fact]
    public void Alignments()
    {
        var positions = new[]{ContentAlignment.TopLeft,ContentAlignment.TopCenter,ContentAlignment.TopRight,
            ContentAlignment.MiddleLeft,ContentAlignment.MiddleCenter,ContentAlignment.MiddleRight,
            ContentAlignment.BottomLeft,ContentAlignment.BottomCenter,ContentAlignment.BottomRight};
        for(int i=0;i<positions.Length;i++)
        {
            using var form = new AlignmentPicker("Test");
            Invoke(form,"button"+(i+1)+"_Click");
            Assert.Equal(positions[i],form.Alignment);
            Assert.Equal(DialogResult.OK,form.DialogResult);
        }
        foreach(var pair in new Dictionary<int,string>{{2,""},{4,@"{\an7}"},{5,@"{\an5}"},{6,@"{\an9}"},{8,@"{\an8}"}})
        {
            using var form = new AlignmentPickerJapanese("Test");
            Invoke(form,"button"+pair.Key+"_Click");
            Assert.Equal(pair.Value,form.ContentAlignment);
        }
    }

    [Fact]
    public void InitializedEditors()
    {
        var s = new Subtitle();
        s.Paragraphs.Add(new Paragraph("First line\r\nSecond line",1000,4000));
        s.Renumber();
        using var breaks = new AutoBreakUnbreakLines();
        breaks.Initialize(s,false);
        Invoke(breaks,"ButtonOkClick");
        Assert.Equal(DialogResult.OK,breaks.DialogResult);
        using var karaoke = new EffectKaraoke();
        Invoke(karaoke,"Initialize",s.Paragraphs[0]);
        Invoke(karaoke,"ButtonOkClick");
        Assert.Equal(DialogResult.OK,karaoke.DialogResult);
    }

    [Fact]
    public void UseOcrCharacterOnce()
    {
        using var form = new VobSubOcrNOcrCharacter();
        using var bmp = new Bitmap(60,40);
        var item = new ImageSplitterItem(2,2,new NikseBitmap(bmp));
        Invoke(form,"Initialize",bmp,item,Point.Empty,false,false,false,"Ж");
        Invoke(form,"buttonOnce_Click");
        Assert.Equal("Ж",form.NOcrChar.Text);
        Assert.True(form.UseOnce);
    }

    [Fact]
    public void PiperButtonBindings()
    {
        using var form = new Nikse.SubtitleEdit.Forms.Tts.TextToSpeech(new Subtitle(),new Nikse.SubtitleEdit.Core.SubtitleFormats.SubRip(),"",null);
        Invoke(form,"UpdatePiperImportButton",Nikse.SubtitleEdit.Forms.Tts.TextToSpeech.TextToSpeechEngineId.Piper);
        var events=typeof(System.ComponentModel.Component).GetProperty("Events",BindingFlags.NonPublic|BindingFlags.Instance);
        var click=typeof(Control).GetField("EventClick",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        foreach (var name in new[]{"buttonImportPiperVoice","buttonUpdatePiper"})
        {
            var button=form.Controls.Find(name,true).Single();
            var handler=((System.ComponentModel.EventHandlerList)events.GetValue(button))[click];
            Assert.True(handler.Method.Name.Contains("UpdatePiperImportButton"));
            System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(handler.Method.MethodHandle);
        }
    }

    [Fact]
    public void OffsetHistory()
    {
        var settings = Configuration.Settings.General;
        var original = settings.DefaultVideoOffsetInMsList;
        try
        {
            settings.DefaultVideoOffsetInMsList = "0;invalid;0";
            using var form = new SetVideoOffset();
            var menu = (ContextMenuStrip)typeof(SetVideoOffset).GetField("contextMenuStripDefaultOffsets", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
            Assert.Equal(2,menu.Items.Count);
            menu.Items[0].PerformClick();
            Assert.Equal(3600000d,form.VideoOffset.TotalMilliseconds);
            menu.Items[1].PerformClick();
            Assert.Equal(36000000d,form.VideoOffset.TotalMilliseconds);
            int applied = 0;
            form.OffsetApplied += (_,__) => applied++;
            for (var n = 1; n <= 12; n++)
            {
                form.VideoOffset = new TimeCode(n * 1000);
                Invoke(form,"ApplyInput",false);
            }
            Invoke(form,"buttonOK_Click");
            Assert.Equal(12,applied);
            Assert.Equal(10,settings.DefaultVideoOffsetInMsList.Split(';').Length);
            Assert.Equal(12000L, (long)menu.Items[0].Tag);
            Assert.Equal(36000000L, (long)menu.Items[menu.Items.Count-1].Tag);
            using var reopened = new SetVideoOffset();
            var history=(ContextMenuStrip)typeof(SetVideoOffset).GetField("contextMenuStripDefaultOffsets", BindingFlags.NonPublic|BindingFlags.Instance).GetValue(reopened);
            Assert.Equal(12000L, (long)history.Items[0].Tag);
        }
        finally
        {
            settings.DefaultVideoOffsetInMsList = original;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResetThenConfirm(bool change)
    {
        var g=Configuration.Settings.General;
        var history=g.DefaultVideoOffsetInMsList;
        try
        {
            using var form=new SetVideoOffset();
            ((CheckBox)form.Controls.Find("checkBoxFromCurrentPosition",true).Single()).Checked=true;
            form.VideoOffset=new TimeCode(5000);
            var results=new List<bool>();
            form.OffsetApplied+=(_,__)=>results.Add(form.Reset);
            Invoke(form,"buttonReset_Click");
            Assert.Equal(DialogResult.None,form.DialogResult);
            Assert.Equal(0d,form.VideoOffset.TotalMilliseconds);
            Assert.True(form.Reset);
            if (change)
            {
                form.VideoOffset=new TimeCode(7000);
                Invoke(form,"ApplyInput",false);
                Invoke(form,"ApplyInput",false);
                Assert.False(form.Reset);
            }
            Invoke(form,"buttonOK_Click");
            Assert.Equal(change?3:1,results.Count);
            Assert.Equal(!change,results.Last());
            Assert.Equal(DialogResult.OK,form.DialogResult);
        }
        finally
        {
            g.DefaultVideoOffsetInMsList=history;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(99999)]
    public void RenumberFrom(int number)
    {
        using var form = new StartNumberingFrom();
        form.Controls.Find("textBox1", true).Single().Text = number.ToString();
        var key = new KeyEventArgs(Keys.Enter);
        Invoke(form, "TextBox1KeyDown", form, key);
        Assert.True(key.SuppressKeyPress);
        Assert.Equal(DialogResult.OK, form.DialogResult);
        Assert.Equal(number, form.StartFromNumber);
    }

    [Fact]
    public void DigitalCinemaIds()
    {
        using var interop = new Nikse.SubtitleEdit.Forms.DCinema.DCinemaPropertiesInterop();
        using var smpte = new Nikse.SubtitleEdit.Forms.DCinema.DCinemaPropertiesSmpte();
        foreach (var form in new Form[] { interop, smpte })
        {
            var field = form.Controls.Find("textBoxSubtitleID", true).Single();
            Invoke(form,"buttonGenerateID_Click");
            var first = field.Text;
            Assert.True(Guid.TryParse(first.Replace("urn:uuid:", ""), out _));
            Invoke(form,"buttonGenerateID_Click");
            Assert.NotEqual(first, field.Text);
        }
        Invoke(smpte,"buttonToday_Click");
        Assert.True(DateTime.TryParse(smpte.Controls.Find("textBoxIssueDate",true).Single().Text,out _));
    }

    [Fact]
    public void WhisperTogglesKeepOtherArguments()
    {
        using var form = new Nikse.SubtitleEdit.Forms.AudioToText.WhisperAdvanced("CTranslate2");
        var input = form.Controls.Find("comboBoxWhisperExtra", true).Single();
        input.Text = "--beam_size 3 --vad_filter False --word_timestamps False";
        Invoke(form, "buttonHighlightWord_Click");
        Assert.Equal("--beam_size 3 --vad_filter True --highlight_words True --word_timestamps True", input.Text);
        Invoke(form, "buttonHighlightWord_Click");
        Assert.Equal("--beam_size 3 --vad_filter True", input.Text);
        Invoke(form, "buttonCTranslateVad_Click");
        Assert.Equal("--beam_size 3", input.Text);
        Invoke(form, "buttonCTranslateVad_Click");
        Assert.Equal("--beam_size 3 --vad_filter True", input.Text);
        input.Text = "--vad --vad-model \"C:\\My Files\\test.bin\" --vad-threshold 0.6";
        Invoke(form, "buttonCppVad_Click");
        Assert.Equal("--vad-threshold 0.6", input.Text);
        Invoke(form, "buttonXxlHighlightWord_Click");
        Assert.Equal("--highlight_words true --max_line_width 43 --max_line_count 2", input.Text);
    }
}
