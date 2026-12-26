using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic.VideoPlayers;

namespace Classic54Tests;

public sealed class Classic55Rc2EditingMediaTests
{
    private const BindingFlags Internal = BindingFlags.Static | BindingFlags.NonPublic;

    [Fact]
    public void EncodingWarningListsDistinctUnsupportedCharactersWithoutSplittingEmoji()
    {
        var encoding = Encoding.GetEncoding(1252);
        Assert.Equal("Ж|📽", string.Join("|", encoding.GetUnencodableCharacters("é Ж📽Ж📽")));
        Assert.Empty(Encoding.UTF8.GetUnencodableCharacters("Ж📽"));
        Assert.Empty(Encoding.GetEncoding(1251).GetUnencodableCharacters("Ж"));
    }

    [Theory]
    [InlineData("First\r\n<i>Second</i>", "- First\r\n<i>- Second</i>", 14, 18)]
    [InlineData("- First\r\n<i>- Second</i>", "First\r\n<i>Second</i>", 18, 14)]
    [InlineData("- First", "First", 1, 0)]
    public void TogglingDialogDashesKeepsTheSameCaretCharacter(string before, string after, int oldCaret, int newCaret)
    {
        var map = typeof(Main).GetMethod("MoveClassicDialogDashCaret", Internal);
        Assert.Equal(newCaret, (int)map.Invoke(null, new object[] { before, after, oldCaret }));
    }

    [Theory]
    [InlineData("one two", 4)]
    [InlineData("ألف بَاء", 4)]
    [InlineData("a <i>", 2)]
    [InlineData("a\r\n", 1)]
    public void DeletingThePreviousWordPreservesTheSeparator(string text, int start)
    {
        var ui = typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Logic.UiUtil");
        Assert.Equal(start, (int)ui.GetMethod("GetControlBackspaceStart", Internal)
            .Invoke(null, new object[] { text, text.Length }));
    }

    [Fact]
    public void ArrowKeysAtTheEdgesMoveTheCaretToTheStartAndEnd()
    {
        using var editor = new TextBox { Multiline = true, Text = "First\r\nLast", Width = 220 };
        editor.CreateControl();
        _ = editor.Handle;
        var move = typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Logic.UiUtil")
            .GetMethod("MoveEditorCaretAtVerticalEdge", Internal);
        editor.SelectionStart = 2;
        move.Invoke(null, new object[] { editor, new KeyEventArgs(Keys.Up) });
        Assert.Equal(0, editor.SelectionStart);
        editor.SelectionStart = 8;
        move.Invoke(null, new object[] { editor, new KeyEventArgs(Keys.Down) });
        Assert.Equal(editor.TextLength, editor.SelectionStart);
    }

    [Fact]
    public void FfmpegPreviewUsesAbsoluteSubtitleTimingAfterASeek()
    {
        var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "preview path " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var file = Path.Combine(dir, "test 'captions' [RC2].ass");
            File.WriteAllText(file, @"[Script Info]
ScriptType: v4.00+
PlayResX: 320
PlayResY: 180
[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Default,Arial,26,&H00FFFFFF,&H00FFFFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,1,0,2,10,10,12,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
Dialogue: 0,0:00:02.00,0:00:03.00,Default,,0,0,0,,Preview");
            var makeFilter = typeof(ClassicFfmpegPlayer).GetMethod("PreviewVideoFilter", Internal);
            Assert.NotEqual(RenderCheckFrame((string)makeFilter.Invoke(null, new object[] { 320, 180, 0.0, file })),
                RenderCheckFrame((string)makeFilter.Invoke(null, new object[] { 320, 180, 2.25, file })));
        }
        finally
        {
            File.Delete(Path.Combine(dir, "test 'captions' [RC2].ass"));
            Directory.Delete(dir);
        }
    }

    private static string RenderCheckFrame(string filter)
    {
        var args = "-nostdin -loglevel error -f lavfi -i color=black:s=320x180:r=25 -vf \"" + filter +
                   "\" -frames:v 1 -f md5 pipe:1";
        using var process = Process.Start(new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        });
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, error);
        return output.Trim();
    }
}
