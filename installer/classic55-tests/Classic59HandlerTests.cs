using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Assa;
using Nikse.SubtitleEdit.Forms.AudioToText;

namespace Classic54Tests;

public class Classic59HandlerTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Field<T>(Form form, string name) =>
        (T)form.GetType().GetField(name, Flags).GetValue(form);

    private static void Click(Form form, string name) =>
        form.GetType().GetMethod(name, Flags).Invoke(form, new object[] { form, EventArgs.Empty });

    [Fact]
    public void ChapterSelectionAndShortFinalInterval()
    {
        using var form = new AssaProgressBar(new Subtitle(), "", new VideoInfo { Width = 1920, Height = 1080, TotalMilliseconds = 680000 });
        var list = Field<ListView>(form, "listViewChapters");
        _ = list.Handle;
        for (int i = 0; i < 4; i++) Click(form, "buttonAdd_Click");
        var chapters = Field<Subtitle>(form, "_chapters").Paragraphs;
        Assert.Equal(new double[] { 0, 300000, 600000, 620000 }, chapters.Select(c => c.StartTime.TotalMilliseconds).ToArray());
        list.Items[1].Selected = true;
        Click(form, "buttonRemove_Click");
        Assert.Equal(new[] { "Chapter 1", "Chapter 3", "Chapter 4" }, chapters.Select(c => c.Text).ToArray());
        Assert.Equal(1, list.SelectedIndices[0]);
        Click(form, "buttonRemove_Click");
        Assert.Equal("Chapter 4", list.SelectedItems[0].Text);
        Click(form, "buttonRemoveAll_Click");
        Assert.Equal(0, list.Items.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BatchSelectionAfterRemoval(bool whisper)
    {
        using var parent = new Form();
        using Form form = whisper ? new WhisperAudioToText("", new Subtitle(), 0, parent, null) : new VoskAudioToText("", 0, parent);
        var list = Field<ListView>(form, "listViewInputFiles");
        _ = list.Handle;
        list.Items.Clear();
        foreach (var file in new[] { "a", "b", "c" }) list.Items.Add(file);
        list.Items[1].Selected = true;
        Click(form, "buttonRemoveFile_Click");
        Assert.Equal("c", list.SelectedItems[0].Text);
        Click(form, "buttonRemoveFile_Click");
        Assert.Equal("a", list.SelectedItems[0].Text);
        Click(form, "buttonRemoveFile_Click");
        Click(form, "buttonRemoveFile_Click");
        Assert.Equal(0, list.Items.Count);
    }

    [Fact]
    public void DuplicateYttPositionAndWindowStyle()
    {
        using var form = new ClassicYttStyles(new YttHead().ToHeader());
        var lists = Field<ListBox[]>(form, "_lists");
        void Press(string name) => typeof(Control).GetMethod("OnClick", Flags)
            .Invoke(form.Controls.Find(name, true).Single(), new object[] { EventArgs.Empty });
        Press("AddYtt1");
        var position = (YttWindowPosition)lists[1].SelectedItem;
        Assert.Equal(7, position.AnchorPoint.Value);
        Assert.Equal(50, position.Horizontal.Value);
        Assert.Equal(100, position.Vertical.Value);
        position.Horizontal = 35;
        Press("DuplicatePosition");
        var copy = (YttWindowPosition)lists[1].SelectedItem;
        Assert.True(copy.Id > position.Id);
        Assert.Equal(35, copy.Horizontal.Value);
        copy.Horizontal = 25;
        Assert.Equal(35, position.Horizontal.Value);
        Press("AddYtt2");
        var style = (YttWindowStyle)lists[2].SelectedItem;
        Assert.Equal(2, style.Justify.Value);
        style.Justify = 1;
        Press("DuplicateWindowStyle");
        var duplicate = (YttWindowStyle)lists[2].SelectedItem;
        Assert.True(duplicate.Id > style.Id);
        Assert.Equal(1, duplicate.Justify.Value);
    }

    [Fact]
    public void DictionaryExcludesOnlyTheDeletedRowFromTheSave()
    {
        var type = typeof(JoinSubtitles).Assembly.GetType("Nikse.SubtitleEdit.Forms.Translate.ClassicTranslationDictionaryEditor", true);
        using var form = (Form)Activator.CreateInstance(type, new object[] { "ru", "en" });
        var grid = Field<DataGridView>(form, "_grid");
        grid.Rows.Clear();
        grid.Rows.Add("en", "one", "", "один", "", "");
        grid.Rows.Add("en", "two", "", "два", "", "");
        var rules = (System.Collections.IDictionary)type.GetMethod("CurrentRules", Flags).Invoke(form, new object[] { grid.Rows[0] });
        var entries = (System.Collections.IList)rules["en"];
        Assert.Equal(1, entries.Count);
        Assert.Equal("two", entries[0].GetType().GetProperty("Source").GetValue(entries[0]));
        Assert.True(grid.Rows.Count >= 2);
    }

    [Fact]
    public void OcrPresetCoordinates()
    {
        using var form = new ClassicVideoOcr("");
        var crop = Field<NumericUpDown[]>(form, "_crop");
        foreach (var spec in new[] { ("BottomHalf", 50m, 50m), ("FullFrame", 0m, 100m), ("TopThird", 0m, 33.3m), ("BottomThird", 66.7m, 33.3m) })
        {
            var button = form.Controls.Find("crop" + spec.Item1, true).Single();
            typeof(Control).GetMethod("OnClick", Flags).Invoke(button, new object[] { EventArgs.Empty });
            Assert.Equal(new[] { 0m, spec.Item2, 100m, spec.Item3 }, crop.Select(c => c.Value).ToArray());
        }
    }

    [Fact]
    public void JoinSelectionAndButton()
    {
        using var form = new JoinSubtitles();
        var list = Field<ListView>(form, "listViewParts");
        _ = list.Handle;
        var join = Field<Button>(form, "buttonJoin");
        var paths = Field<List<string>>(form, "_fileNamesToJoin");
        Assert.True(!join.Enabled);
        for (int i = 1; i <= 3; i++)
        {
            var file = Path.GetFullPath("join59-" + i + ".srt");
            File.WriteAllText(file, $"1\r\n00:00:0{i},000 --> 00:00:0{i},800\r\nSample {i}\r\n");
            if (i == 1) File.AppendAllText(file, "2\r\n00:00:01,100 --> 00:00:01,300\r\nOverlapping\r\n");
            paths.Add(file);
        }
        form.GetType().GetMethod("SortAndLoad", Flags).Invoke(form, null);
        Assert.Equal(new TimeCode(1800).ToString(), list.Items[0].SubItems[2].Text);
        list.Items[1].Selected = true;
        Click(form, "ButtonRemoveSubtitle_Click");
        Assert.True(join.Enabled);
        Assert.Equal(1, list.SelectedIndices[0]);
        Click(form, "ButtonRemoveSubtitle_Click");
        Assert.True(!join.Enabled);
        Assert.Equal(0, list.SelectedIndices[0]);
        Click(form, "ButtonRemoveSubtitle_Click");
        Assert.Equal(0, form.JoinedSubtitle.Paragraphs.Count);
    }
}
