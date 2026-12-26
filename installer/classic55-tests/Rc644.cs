using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;

namespace Classic54Tests;

public sealed class Rc644
{
    [Theory]
    [InlineData("023")]
    [InlineData("12")]
    [InlineData("3")]
    [InlineData("0123")]
    public void DuplicateSelectionKeepsAllCopiesSelected(string rows)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var settings = Configuration.Settings.General;
        var restore = (settings.StartLoadLastFile, settings.Language);
        settings.Language = "en-US";
        settings.StartLoadLastFile = false;
        using var main = new Main { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -25000 };
        main.Show();
        Application.DoEvents();
        (settings.StartLoadLastFile, settings.Language) = restore;
        T Field<T>(string name) => (T)typeof(Main).GetField(name, flags).GetValue(main);
        var list = Field<SubtitleListView>("SubtitleListview1");
        var sub = Field<Subtitle>("_subtitle");
        var selection = rows.Select(c => c - '0').ToArray();
        sub.Paragraphs.Clear();
        for (var i = 0; i < 4; i++)
            sub.Paragraphs.Add(new Paragraph("Row " + i, 1000, 2000) { Number = i + 1, Actor = "Actor " + i });
        typeof(SubtitleListView).GetMethod("Fill", flags, null, new[] { typeof(Subtitle), typeof(Subtitle) }, null)
            .Invoke(list, new object[] { sub, null });
        list.SelectNone();
        foreach (var index in selection)
            list.Items[index].Selected = true;
        Field<ToolStripMenuItem>("_classicDuplicateSelected").PerformClick();
        Application.DoEvents();
        var copies = selection.Select((index, offset) => index + offset + 1).ToArray();
        Console.WriteLine("Selected copies " + string.Join(",", list.SelectedIndices.Cast<int>()));
        Assert.Equal(4 + selection.Length, sub.Paragraphs.Count);
        Assert.True(list.SelectedIndices.Cast<int>().SequenceEqual(copies));
        Assert.Equal(sub.Paragraphs.Count, sub.Paragraphs.Select(p => p.Id).Distinct().Count());
        foreach (var index in copies)
        {
            Assert.Equal("Row " + selection[Array.IndexOf(copies, index)], sub.Paragraphs[index].Text);
            Assert.Equal(sub.Paragraphs[index - 1].Actor, sub.Paragraphs[index].Actor);
            Assert.Equal(sub.Paragraphs[index - 1].Text, sub.Paragraphs[index].Text);
        }
    }
}
