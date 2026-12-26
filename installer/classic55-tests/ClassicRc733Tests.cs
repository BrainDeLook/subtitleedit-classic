using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;

namespace Classic54Tests;

public sealed class ClassicRc733Tests
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void EncodingFilterAndHeaderDoubleClick()
    {
        var old = Configuration.Settings.General.Language;
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bom-test.srt");
        File.WriteAllText(path, "1\r\n00:00:01,000 --> 00:00:03,000\r\nExample", new UTF8Encoding(true));
        try
        {
            Configuration.Settings.General.Language = "ru";
            using var form = new ChooseEncoding();
            form.Initialize(path);
            form.Show();
            var view = (ListView)typeof(ChooseEncoding).GetField("listView1", Hidden).GetValue(form);
            var search = (TextBox)typeof(ChooseEncoding).GetField("textBoxSearch", Hidden).GetValue(form);
            search.Text = "с BOM";
            Assert.True(view.Items.Cast<ListViewItem>().Any(item => item.Text == "65001"));
            var click = typeof(ChooseEncoding).GetMethod("listView1_ColumnClick", Hidden);
            for (int i = 0; i < 2; i++) click.Invoke(form, new object[] { view, new ColumnClickEventArgs(1) });
            Assert.True(!((Timer)typeof(ChooseEncoding).GetField("_pendingSort", Hidden).GetValue(form)).Enabled);
        }
        finally { Configuration.Settings.General.Language = old; }
    }

    [Fact]
    public void EmptySpaceDoesNotAcceptOnlineTrack()
    {
        using var form = new ChooseAudioTrack(new List<string>{"one","two"},1);
        form.Show();
        var list = (ListBox)typeof(ChooseAudioTrack).GetField("listBoxTracks", Hidden).GetValue(form);
        typeof(Control).GetMethod("OnMouseDoubleClick", Hidden).Invoke(list,
            new object[] { new MouseEventArgs(MouseButtons.Left,2,1,list.Height-2,0) });
        Assert.Equal(DialogResult.None,form.DialogResult);
        typeof(Control).GetMethod("OnKeyDown", Hidden).Invoke(list,new object[]{new KeyEventArgs(Keys.Enter)});
        Assert.Equal(DialogResult.OK,form.DialogResult);
        Assert.Equal(1,form.SelectedTrack);
    }

    [Fact]
    public void SkiaHandleRebuildAndColorChange()
    {
        var old = Configuration.Settings.VideoControls.UseSkiaWaveformRenderer;
        try
        {
            Configuration.Settings.VideoControls.UseSkiaWaveformRenderer = true;
            using var v = new AudioVisualizer { Size = new Size(200,100), ShowGridLines = false,
                ShowWaveform = true, ShowSpectrogram = false, Color = Color.Lime, BackgroundColor = Color.Black,
                WavePeaks = new WavePeakData(30,Enumerable.Range(0,600).Select(i=>new WavePeak(2000,-1900)).ToArray()) };
            using var image = new Bitmap(200,100);
            v.DrawToBitmap(image,v.ClientRectangle);
            var field = typeof(AudioVisualizer).GetField("_skiaWaveformRaster",Hidden);
            var first = field.GetValue(v);
            Assert.True(first != null);
            typeof(Control).GetMethod("RecreateHandle",Hidden).Invoke(v,null);
            v.Color = Color.Blue;
            v.DrawToBitmap(image,v.ClientRectangle);
            Assert.True(field.GetValue(v) != null && !ReferenceEquals(first,field.GetValue(v)));
            Assert.True(Enumerable.Range(0,200).Any(i=>image.GetPixel(i,44).B>image.GetPixel(i,44).G));
        }
        finally { Configuration.Settings.VideoControls.UseSkiaWaveformRenderer = old; }
    }
}
