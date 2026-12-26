using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Forms;
using Nikse.SubtitleEdit.Logic.Ocr;
using System.Collections.Generic;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Forms;
using System.Windows.Forms;

namespace Classic54Tests;

public sealed class ClassicRc67Tests
{
    [Fact]
    public void RegexMatchesTheSameMultilineInputThatItReplaces()
    {
        var regex = new Regex("^one\ntwo$", RegexOptions.Multiline);
        foreach (var newline in new[] { "\r\n", "\n", "\r" })
        {
            var input = "zero" + newline + "one" + newline + "two" + newline + "three";
            Assert.True(RegexUtils.IsMatchNewLineSafe(regex, input));
            Assert.Equal("zero" + Environment.NewLine + "replaced" + Environment.NewLine + "three",
                RegexUtils.ReplaceNewLineSafe(regex, input, "replaced"));
        }
    }

    [Fact]
    public void EmptyFontRemovalKeepsRealTextAndLineBreaks()
    {
        var remove = typeof(RemoveTextForHI).GetMethod("RemoveEmptyFontTags", BindingFlags.Static | BindingFlags.NonPublic);
        const string input = "one<font> \r\n </font><font color='>'></font><font>keep</font>two";
        const string expected = "one \r\n <font>keep</font>two";
        Assert.Equal(expected, (string)remove.Invoke(null, new object[] { input }));
    }

    [Fact]
    public void FailedSubtitleWritePreservesExistingFile()
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "safe-save.srt");
        File.WriteAllText(path, "old");
        Assert.Throws<IOException>(() => SubtitleFileWrite.Write(path, stream =>
        {
            stream.WriteByte(42);
            throw new IOException("fixture");
        }));
        Assert.Equal("old", File.ReadAllText(path));
        SubtitleFileWrite.Text(path, "new", Encoding.UTF8);
        Assert.Equal("new", File.ReadAllText(path));
    }

    [Fact]
    public void FullyItalicSentenceIncludesPunctuation()
    {
        var matches = new List<VobSubOcr.CompareMatch>
        {
            new VobSubOcr.CompareMatch("Hello", true, 0, ""),
            new VobSubOcr.CompareMatch("!", false, 0, ""),
        };
        Assert.Equal("<i>Hello!</i>", MatchesToItalicStringConverter.GetStringWithItalicTags(matches, "eng"));
    }

    [Fact]
    public void ShotChangeConfirmationReturnsSelectedTime()
    {
        using var form = new ShotChangesList("example.srt", new List<double> { 2.5, 5 });
        form.Show();
        var list = (ListView)typeof(ShotChangesList).GetField("listViewShotChanges",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
        list.Items[1].Selected = true;
        var confirm = typeof(ShotChangesList).GetMethod("buttonOK_Click", BindingFlags.Instance | BindingFlags.NonPublic);
        confirm.Invoke(form, new object[] { form, EventArgs.Empty });
        Assert.Equal(5d, form.ShotChangeSeconds);
        Assert.Equal(DialogResult.OK, form.DialogResult);
    }
}
