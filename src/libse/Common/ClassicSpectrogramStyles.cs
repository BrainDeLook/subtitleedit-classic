using System;
using System.Drawing;
namespace Nikse.SubtitleEdit.Core.Common
{
    internal sealed class ClassicSpectrogramStyles
    {
        public const string HarmonicTraces = "Harmonic Traces";
        public const string MelBands = "Mel Bands";
        private readonly bool _isMel;
        private readonly int _height;
        private readonly double _secondsPerColumn;
        private readonly (int First, double[] Weights)[] _bands;
        private readonly Color[] _palette = new Color[256];
        private readonly int _levelCount;

        public ClassicSpectrogramStyles(string style, int height, double secondsPerColumn)
        {
            _height = height;
            _secondsPerColumn = secondsPerColumn;
            _isMel = style == MelBands;
            _bands = _isMel ? CreateMelFilters(height, secondsPerColumn) : Array.Empty<(int, double[])>();
            _levelCount = _isMel ? _bands.Length : height;
            var stops = _isMel
                ? new[] { Color.FromArgb(23, 21, 24), Color.FromArgb(72, 39, 38), Color.FromArgb(151, 72, 46), Color.FromArgb(235, 155, 81), Color.FromArgb(255, 241, 190) }
                : new[] { Color.FromArgb(16, 26, 33), Color.FromArgb(25, 48, 55), Color.FromArgb(50, 114, 108), Color.FromArgb(103, 185, 162), Color.FromArgb(211, 248, 223) };
            for (var i = 0; i < _palette.Length; i++)
            {
                var weight = Math.Max(0, Math.Min(1, (i - 45) / 180.0)) * (stops.Length - 1);
                var first = Math.Min((int)weight, stops.Length - 2);
                var a = stops[first];
                var b = stops[first + 1];
                var part = weight - first;
                _palette[i] = Color.FromArgb((int)(a.R + (b.R - a.R) * part),
                    (int)(a.G + (b.G - a.G) * part), (int)(a.B + (b.B - a.B) * part));
            }
        }

        public static string CacheSuffix(string appearance) => appearance switch
        {
            HarmonicTraces => "-harmonic-traces",
            MelBands => "-mel-bands",
            "Classic" => "-classic",
            "Heat" => "-heat",
            "Cyan to orange" => "-cyan-orange",
            _ => string.Empty,
        };

        public byte[] CreateLevels(int width) => new byte[width * _levelCount];

        public void AddColumn(byte[] levels, int width, int x, double[] first, double[] second, Func<double, int> map)
        {
            for (var level = 0; level < _levelCount; level++)
            {
                var magnitude = (first[level] + second[level]) / 2;
                if (_isMel)
                {
                    var (offset, weights) = _bands[level];
                    var power = 0d;
                    for (var i = 0; i < weights.Length; i++)
                    {
                        var bin = offset + i;
                        power += (first[bin] * first[bin] + second[bin] * second[bin]) * weights[i];
                    }

                    magnitude = Math.Sqrt(power / 2);
                }

                levels[level * width + x] = (byte)map(magnitude);
            }
        }

        public Bitmap Draw(byte[] levels, int width)
        {
            var output = new FastBitmap(new Bitmap(width, _height));
            output.LockImage();
            if (_isMel)
            {
                var decay = Math.Max(1, (int)Math.Ceiling(_secondsPerColumn * 255 / 0.45));
                for (var band = 0; band < _levelCount; band++)
                {
                    var row = band * width;
                    var bottom = _height - band * _height / _levelCount;
                    var top = _height - (band + 1) * _height / _levelCount;
                    var previous = (int)levels[row];
                    var trail = 0;
                    for (var x = 0; x < width; x++)
                    {
                        var level = levels[row + x];
                        trail = Math.Max(Math.Min(255, Math.Max(0, level - previous - 9) * 3), trail - decay);
                        var baseline = 45 + Math.Max(0, level - 45) * 3 / 5;
                        var color = new FastBitmap.PixelData(_palette[Math.Min(255, baseline + trail * 4 / 5)]);
                        for (var y = top; y < bottom; y++) output.SetPixel(x, y, color);
                        previous = level;
                    }
                }
            }
            else
            {
                var lastRow = _height - 1;
                var logRange = Math.Log(_height);
                for (var row = 0; row < _height; row++)
                {
                    var bin = Math.Exp(logRange * (lastRow - row) / Math.Max(1, lastRow)) - 1;
                    var lower = Math.Min(lastRow, (int)bin);
                    var upper = Math.Min(lastRow, lower + 1);
                    var fraction = bin - lower;
                    for (var x = 0; x < width; x++)
                    {
                        var first = levels[lower * width + x];
                        var second = levels[upper * width + x];
                        output.SetPixel(x, row, new FastBitmap.PixelData(_palette[(int)((first + (second - first) * fraction) * 0.78)]));
                    }
                }
            }

            output.UnlockImage();
            var bitmap = output.GetBitmap();
            if (!_isMel) DrawHarmonics(bitmap, levels, width);
            return bitmap;
        }

        private void DrawHarmonics(Bitmap bitmap, byte[] levels, int width)
        {
            using var graphics = Graphics.FromImage(bitmap);
            using var pen = new Pen(Color.FromArgb(197, 255, 229));
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var lastRow = _height - 1;
            var logRange = Math.Log(_height);
            var previousPeaks = new float[_height];
            var currentPeaks = new float[_height];
            for (var i = 0; i < _height; i++) previousPeaks[i] = -1;
            for (var x = 0; x < width; x++)
            {
                for (var i = 0; i < _height; i++) currentPeaks[i] = -1;
                for (var bin = 1; bin < lastRow; bin++)
                {
                    var level = levels[bin * width + x];
                    var lower = levels[(bin - 1) * width + x];
                    var higher = levels[(bin + 1) * width + x];
                    if (level < 145 || level <= lower || level < higher || level - Math.Min(lower, higher) < 4) continue;

                    var fraction = 0.5 * (higher - lower) / (2 * level - lower - higher);
                    var y = (float)(lastRow * (1 - Math.Log(1 + bin + fraction) / logRange));
                    currentPeaks[bin] = y;
                    var previous = previousPeaks[bin];
                    if (previous < 0)
                    {
                        var below = previousPeaks[bin - 1];
                        var above = previousPeaks[bin + 1];
                        previous = below >= 0 && (above < 0 || Math.Abs(y - below) < Math.Abs(y - above)) ? below : above;
                    }

                    if (previous >= 0 && Math.Abs(y - previous) <= 5) graphics.DrawLine(pen, x - 0.5f, previous, x + 0.5f, y);
                    else graphics.DrawLine(pen, x, y, x + 1, y);
                }

                (previousPeaks, currentPeaks) = (currentPeaks, previousPeaks);
            }
        }

        private static (int First, double[] Weights)[] CreateMelFilters(int fftBins, double secondsPerColumn)
        {
            var filters = new (int, double[])[Math.Min(40, fftBins)];
            var maximumHz = Math.Min(8000, (fftBins - 0.5) / secondsPerColumn);
            var maximumMel = Math.Log(1 + maximumHz / 700);
            double BinForEdge(int edge) => 700 * (Math.Exp(maximumMel * edge / (filters.Length + 1)) - 1) * secondsPerColumn;

            for (var band = 0; band < filters.Length; band++)
            {
                var left = BinForEdge(band);
                var center = BinForEdge(band + 1);
                var right = BinForEdge(band + 2);
                var first = Math.Max(0, (int)Math.Floor(left));
                var last = Math.Min(fftBins - 1, (int)Math.Ceiling(right));
                var weights = new double[last - first + 1];
                var total = 0d;
                for (var i = 0; i < weights.Length; i++)
                {
                    var start = Math.Max(left, first + i - 0.5);
                    var end = Math.Min(right, first + i + 0.5);
                    if (end <= start) continue;
                    var middle = (start + end) / 2;
                    weights[i] = (end - start) * (middle <= center ? (middle - left) / (center - left) : (right - middle) / (right - center));
                    total += weights[i];
                }

                for (var i = 0; i < weights.Length; i++) weights[i] /= total;
                filters[band] = (first, weights);
            }

            return filters;
        }
    }
}
