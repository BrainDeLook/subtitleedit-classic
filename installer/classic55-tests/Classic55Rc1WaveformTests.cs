using System;
using System.Drawing;
using System.IO;
using System.Linq;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;

namespace Classic54Tests;

public sealed class Classic55Rc1WaveformTests
{
    [Fact]
    public void PensAndRibbonAreDistinctNativeWaveformDrawings()
    {
        var old = Configuration.Settings.VideoControls.WaveformDrawStyle;
        using var visualizer = new AudioVisualizer
        {
            Size = new Size(160, 90),
            ShowGridLines = false,
            ShowSpectrogram = false,
            ShowWaveform = true,
            Color = Color.Lime,
            BackgroundColor = Color.Black,
            WavePeaks = new WavePeakData(30, Enumerable.Range(0, 1000)
                .Select(i => new WavePeak((short)(1250 + (i % 40) * 70), (short)(-900 - (i % 30) * 65))).ToArray()),
        };
        try
        {
            Bitmap Image(ClassicWaveformStyle style)
            {
                Configuration.Settings.VideoControls.WaveformDrawStyle = style;
                var result = new Bitmap(160, 90);
                visualizer.DrawToBitmap(result, new Rectangle(0, 0, 160, 90));
                return result;
            }

            using var classic = Image(ClassicWaveformStyle.Classic);
            using var pens = Image(ClassicWaveformStyle.Pens);
            using var ribbon = Image(ClassicWaveformStyle.Ribbon);
            var pixels = from x in Enumerable.Range(0, 160)
                         from y in Enumerable.Range(12, 52)
                         select new { x, y };
            Assert.True(pixels.Any(p => classic.GetPixel(p.x, p.y) != pens.GetPixel(p.x, p.y)));
            Assert.True(pixels.Any(p => ribbon.GetPixel(p.x, p.y) != pens.GetPixel(p.x, p.y)));
            foreach (var style in new[] { classic, pens, ribbon })
                Assert.True(pixels.Any(p => style.GetPixel(p.x, p.y).G >= 100));
        }
        finally
        {
            Configuration.Settings.VideoControls.WaveformDrawStyle = old;
        }
    }

    [Fact]
    public void SpectrogramStylesKeepSeparateCachesAndVisualizeTheSignal()
    {
        const int nfft = 256;
        const double secondsPerColumn = nfft / 16000d;
        var samples = Enumerable.Range(0, nfft * 24)
            .Select(i => i < nfft * 5 ? 0d : Math.Sin(2 * Math.PI * i * 0.045) * 0.8).ToArray();
        var harmonicStyle = WavePeakGenerator.SpectrogramDrawer.HarmonicTraces;
        var melStyle = WavePeakGenerator.SpectrogramDrawer.MelBands;
        using var harmonic = new WavePeakGenerator.SpectrogramDrawer(nfft, harmonicStyle, secondsPerColumn).Draw(samples);
        using var mel = new WavePeakGenerator.SpectrogramDrawer(nfft, melStyle, secondsPerColumn).Draw(samples);
        Assert.Equal(new Size(24, 128), harmonic.Size);
        Assert.Equal(harmonic.Size, mel.Size);
        Assert.True(Enumerable.Range(0, harmonic.Height).Any(y => harmonic.GetPixel(2, y) != harmonic.GetPixel(11, y)));
        Assert.True(Enumerable.Range(0, mel.Height).Any(y => mel.GetPixel(2, y) != mel.GetPixel(11, y)));
        Assert.True(Enumerable.Range(0, mel.Height).Any(y => mel.GetPixel(11, y) != harmonic.GetPixel(11, y)));
        var folder = WavePeakGenerator.SpectrogramDrawer.GetSpectrogramFolder("https://example.invalid/video", 0, harmonicStyle);
        Assert.True(folder.EndsWith("-harmonic-traces", StringComparison.Ordinal));
        var melFolder = WavePeakGenerator.SpectrogramDrawer.GetSpectrogramFolder("https://example.invalid/video", 0, melStyle);
        Assert.True(melFolder.EndsWith("-mel-bands", StringComparison.Ordinal));
        Assert.False(WavePeakGenerator.SpectrogramDrawer.HasCachedSpectrogram(Path.Combine(folder, "missing")));
    }
}
