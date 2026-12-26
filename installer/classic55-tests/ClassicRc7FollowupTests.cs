using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Logic.Ocr;
namespace Classic54Tests;
public sealed class Rc7Checks
{
    private const string ArchiveBase64 = "N3q8ryccAASRme6J7wAAAAAAAAAWAAAAAAAAANtGIGABABZlbmdpbmVleGVjdXRhYmxlbGljZW5zZQDgAlUAzF0AAIEzB64Pz7XvEA/Ual595dfdm+avUngQmcP0+WCm1/B0sii/q/CHmny4m6aKmeaETC1j6oYCbmCvutV7/FCFvtanCgHlX/zjPbLzpoLXTRu5YlZGWdBR+YNjTU+jaIr+BgzCBmucvUyzM93+Zf2XK7H3EeosnQ88EhVRM096o8AbJeFkMSXMddJen437oUr4YA7ZtjnpAZxnmMuFuDTcR0hzuZ2JwNeddfoONNW9EvkwlskRI/+0AJxZRToJCGFpXlUTmVVoSecnAAAAABcGGwEJgNQABwsBAAEhIQEYDIJWAAA=";
    [Fact]
    public void SplitAndWhole7z()
    {
        var bytes = Convert.FromBase64String(ArchiveBase64);
        var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "7zcheck");
        Directory.CreateDirectory(dir);
        var first = Path.Combine(dir, "test.7z");
        File.WriteAllBytes(first, bytes);
        var n = bytes.Length / 2;
        File.WriteAllBytes(first + ".001", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(bytes,n)));
        File.WriteAllBytes(first + ".002", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Skip(bytes,n)));
        foreach (var name in new[]{first, first+".001"})
        {
            var output = name + "-out";
            ClassicSpeechDownload.Extract(name, output, CancellationToken.None);
            Assert.Equal(3, Directory.GetFiles(output, "*", SearchOption.AllDirectories).Length);
            Assert.Equal("engine", File.ReadAllText(Directory.GetFiles(output,"engine.bin",SearchOption.AllDirectories)[0]));
        }
    }

    [Fact]
    public void PreserveOnlyWhileHidden()
    {
        var recent = new RecentFilesSettings();
        recent.Add("a.srt","v.mkv",2,null);
        recent.Add("a.srt",4,5,null,0,null,0,false,true);
        Assert.Equal("v.mkv",recent.Files[0].VideoFileName);
        Assert.Equal(2,recent.Files[0].AudioTrack);
        Assert.Equal(5,recent.Files[0].FirstSelectedIndex);
        recent.Add("a.srt",4,5,null,0,null,0,false);
        Assert.True(recent.Files[0].VideoFileName == null);
    }

    [Fact]
    public void SortedShots()
    {
        using var v = new AudioVisualizer();
        v.ShotChanges = new List<double>{500,10.03,10,20};
        Assert.Equal(0,v.GetShotChangeIndex(10.02));
        Assert.Equal(3,v.GetShotChangeIndex(500));
        Assert.Equal(-1,v.GetShotChangeIndex(501));
    }

    [Fact]
    public void NordicContext()
    {
        var method = typeof(OcrFixEngine).GetMethod("CorrectNordicContext", BindingFlags.Static|BindingFlags.NonPublic);
        string Fix(string text, string code = "sv", bool allowed = true) => (string)method.Invoke(null,
            new object[]{text, code, new Func<string,bool>(_ => allowed), new Func<string,bool>(_ => true)});
        Assert.Equal("- Hej.\r\n—<i>Är du verkligen\nredo?</i>", Fix("- Hej.\r\n—<i>År du verkligen\nredo?</i>"));
        Assert.Equal("År du minns\n- Vilka då?", Fix("År du minns\n- Vilka då?"));
        Assert.Equal("Vilket <i>År du minns?</i>", Fix("Vilket <i>År du minns?</i>"));
        Assert.Equal("Vi modes.dk", Fix("Vi modes.dk","da"));
        Assert.Equal("Vi mødes ved søen.", Fix("Vi modes ved søen.","da"));
        Assert.Equal("Vi modes", Fix("Vi modes","da",false));
        Assert.Equal("Är du redo?!", Fix("År du redo?!"));
        Assert.Equal("År du minns. Vilka då?", Fix("År du minns. Vilka då?"));
        Assert.Equal("År du redo?", Fix("År du redo?", "sv", false));
        var da = new OcrAccentMisreadFixer("dan", w => w=="Accepter" || w=="Accepteret" || w=="biler");
        Assert.True(!da.TryFix("Acceptér", out _));
        Assert.True(da.TryFix("bilér", out var plain));
        Assert.Equal("biler", plain);
    }
}
