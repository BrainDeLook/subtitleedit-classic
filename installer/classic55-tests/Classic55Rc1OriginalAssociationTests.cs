using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Enums;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests;

public sealed class Classic55Rc1OriginalAssociationTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void OriginalPairsSurviveSortingReverseAndAddingAWorkingCue()
    {
        var settings = Configuration.Settings.General;
        var (language, layout, loadLast) = (settings.Language, settings.LayoutNumber, settings.StartLoadLastFile);
        try
        {
            settings.Language = "en-US";
            settings.LayoutNumber = LayoutManager.LayoutNoVideo;
            settings.StartLoadLastFile = false;
            using var main = new Main { Location = new Point(-30000, -30000), StartPosition = FormStartPosition.Manual, ShowInTaskbar = false };
            main.Show();
            Application.DoEvents();

            var a = new Paragraph("Z", 1000, 1500);
            var b = new Paragraph("A", 5000, 5500);
            var c = new Paragraph("M", 7000, 7500);
            var originalA = new Paragraph("Original Z", 1000, 1500);
            var originalB = new Paragraph("Original A", 5000, 5500);
            var originalC = new Paragraph("Original M", 7000, 7500);
            var working = new Subtitle();
            var original = new Subtitle();
            working.Paragraphs.AddRange(new[] { a, b, c });
            original.Paragraphs.AddRange(new[] { originalA, originalB, originalC });
            typeof(Main).GetField("_subtitle", Instance).SetValue(main, working);
            typeof(Main).GetField("_subtitleOriginal", Instance).SetValue(main, original);

            var map = typeof(Main).GetMethod("ClassicOriginalSelectionMap", Instance);
            var find = typeof(Main).GetMethod("ClassicOriginalForCurrent", Instance);
            IReadOnlyDictionary<int, int> Reverse() => (IReadOnlyDictionary<int, int>)map.Invoke(main, null);
            Paragraph Find(int index, Paragraph anchor) => (Paragraph)find.Invoke(main, new object[] { index, anchor });

            Assert.Equal(0, Reverse()[0]);
            Assert.Same(originalA, Find(0, a));
            a.StartTime.TotalMilliseconds = 8100;
            a.EndTime.TotalMilliseconds = 8600;

            working.Sort(SubtitleSortCriteria.Text);
            Assert.Equal(2, Reverse()[0]);
            Assert.Equal(0, Reverse()[1]);
            original.Paragraphs.Reverse();
            Assert.Equal(2, Reverse()[2]);
            Assert.Equal(0, Reverse()[1]);
            Assert.Same(originalA, Find(2, new Paragraph(a, false)));

            var added = new Paragraph("New", 1000, 1500);
            working.Paragraphs.Insert(0, added);
            Assert.Equal(3, Reverse()[2]);
            Assert.Same(originalA, Find(3, a));
            Assert.Null(Find(0, added));
        }
        finally
        {
            settings.Language = language;
            settings.LayoutNumber = layout;
            settings.StartLoadLastFile = loadLast;
        }
    }

    [Fact]
    public void WaveformBorderDragKeepsTheCueIdInItsUndoSnapshot()
    {
        using var waveform = new AudioVisualizer
        {
            Size = new Size(800, 170),
            WavePeaks = new WavePeakData(30, new WavePeak[600]),
        };
        var cue = new Paragraph("A cue", 1000, 3000);
        var document = new Subtitle();
        document.Paragraphs.Add(cue);
        waveform.SetPosition(0, document, 0, 0, null);

        var hit = typeof(AudioVisualizer).GetMethod("SetParagraphBorderHit", Instance, null, new[] { typeof(int), typeof(Paragraph) }, null);
        Assert.Equal(true, hit.Invoke(waveform, new object[] { 1000, cue }));
        var before = (Paragraph)typeof(AudioVisualizer).GetField("_oldParagraph", Instance).GetValue(waveform);
        Assert.Equal(cue.Id, before.Id);
        Assert.Equal(1000d, before.StartTime.TotalMilliseconds);
    }
}
