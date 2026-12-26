using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SkiaSharp;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Controls
{
    public sealed partial class AudioVisualizer
    {
        private Bitmap _skiaWaveformRaster;
        private WavePeakData _skiaWaveformSource;
        private Bitmap _skiaSelectedWaveformRaster;
        private (int Height, double Scale, double SamplesPerPixel, int Normal, int Selected, ClassicWaveformStyle Style) _skiaWaveformAppearance;
        private long _skiaFirstColumn;
        private readonly List<(float X, float Top, float Bottom)> _skiaEnvelope = new();
        private (int Height, double Scale, double Samples, int Width, int Pitch, long First) _envelopeKey;

        private void DrawSkiaWaveform(Graphics graphics, int height, ClassicWaveformStyle style)
        {
            if (Width <= 0) return;
            var samplesPerPixel = 1 / _zoomFactor;
            var firstColumn = Math.Max(0, (long)Math.Floor(_startPositionSeconds * _wavePeaks.SampleRate * _zoomFactor));
            var scale = height * _verticalZoomFactor / (2 * Math.Max(1, _wavePeaks.HighestPeak));
            var normal = System.Drawing.Color.FromArgb(WaveformAlpha, Color);
            var selected = System.Drawing.Color.FromArgb(WaveformAlpha, SelectedColor);
            var appearance = (height, scale, samplesPerPixel, normal.ToArgb(), selected.ToArgb(), style);
            var width = Width * 2 + 8;
            var sizeChanged = _skiaWaveformRaster == null || _skiaWaveformRaster.Width != width || _skiaWaveformRaster.Height != height;
            if (sizeChanged || _skiaWaveformSource != _wavePeaks || _skiaWaveformAppearance != appearance ||
                firstColumn < _skiaFirstColumn || firstColumn - _skiaFirstColumn + Width + 2 > width)
            {
                if (sizeChanged)
                {
                    _skiaWaveformRaster?.Dispose();
                    _skiaSelectedWaveformRaster?.Dispose();
                    _skiaWaveformRaster = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                    _skiaSelectedWaveformRaster = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                }

                var pitch = style == ClassicWaveformStyle.Classic ? 1 : style == ClassicWaveformStyle.Pens ? 4 : 2;
                var origin = Math.Max(0, firstColumn - Width / 2) / 4 * 4;
                var key = (height, scale, samplesPerPixel, width, pitch, origin);
                if (_skiaWaveformSource != _wavePeaks || _envelopeKey != key)
                {
                    _skiaEnvelope.Clear();
                    for (var x = 0; x < width; x += pitch)
                    {
                        if (!TryGetWaveformEnvelope((origin + x) * samplesPerPixel, pitch * samplesPerPixel,
                            height, scale, out var top, out var bottom)) break;
                        _skiaEnvelope.Add((x, top, bottom));
                    }
                    _envelopeKey = key;
                }
                _skiaWaveformSource = _wavePeaks;
                _skiaWaveformAppearance = appearance;
                _skiaFirstColumn = origin;
                RenderSkiaWaveformLayer(_skiaWaveformRaster, height, pitch, normal, style);
                RenderSkiaWaveformLayer(_skiaSelectedWaveformRaster, height, pitch, selected, style);
            }

            var offset = -(int)(firstColumn - _skiaFirstColumn);
            var state = graphics.Save();
            graphics.SetClip(new Rectangle(0, 0, Width, height), CombineMode.Intersect);
            if (_allSelectedParagraphs.Count == 0)
            {
                graphics.DrawImageUnscaled(_skiaWaveformRaster, offset, 0);
            }
            else
            {
                using var selection = new Region();
                selection.MakeEmpty();
                var secondsPerPixel = samplesPerPixel / _wavePeaks.SampleRate;
                var firstSecond = firstColumn * secondsPerPixel;
                foreach (var cue in _allSelectedParagraphs)
                {
                    var start = (int)Math.Max(0, Math.Min(Width, Math.Ceiling((cue.StartTime.TotalSeconds - firstSecond) / secondsPerPixel)));
                    var end = (int)Math.Max(0, Math.Min(Width, Math.Floor((cue.EndTime.TotalSeconds - firstSecond) / secondsPerPixel) + 1));
                    if (end > start) selection.Union(new Rectangle(start, 0, end - start, height));
                }

                var visible = graphics.Save();
                graphics.ExcludeClip(selection);
                graphics.DrawImageUnscaled(_skiaWaveformRaster, offset, 0);
                graphics.Restore(visible);
                graphics.SetClip(selection, CombineMode.Intersect);
                graphics.DrawImageUnscaled(_skiaSelectedWaveformRaster, offset, 0);
            }

            graphics.Restore(state);
        }

        private void RenderSkiaWaveformLayer(Bitmap raster, int height, int pitch,
            Color waveformColor, ClassicWaveformStyle style)
        {
            var area = new Rectangle(0, 0, raster.Width, height);
            var pixels = raster.LockBits(area, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                using var surface = SKSurface.Create(new SKImageInfo(area.Width, height, SKColorType.Bgra8888, SKAlphaType.Premul), pixels.Scan0, pixels.Stride);
                using var paint = new SKPaint { Color = new SKColor(waveformColor.R, waveformColor.G, waveformColor.B, waveformColor.A) };
                var canvas = surface.Canvas;
                canvas.Clear(SKColors.Transparent);
                if (style == ClassicWaveformStyle.Ribbon)
                {
                    DrawSkiaRibbon(canvas, _skiaEnvelope, paint.Color, height);
                }
                else
                {
                    foreach (var (x, top, bottom) in _skiaEnvelope)
                    {
                        canvas.DrawRect(x, (float)Math.Floor(top), pitch == 1 ? 1 : 3,
                            (float)Math.Ceiling(bottom) - (float)Math.Floor(top), paint);
                    }
                }
                canvas.Flush();
            }
            finally
            {
                raster.UnlockBits(pixels);
            }
        }

        private static void DrawSkiaRibbon(SKCanvas canvas, List<(float X, float Top, float Bottom)> columns, SKColor color, int height)
        {
            if (columns.Count == 0) return;
            const float columnWidth = 2;
            using var path = new SKPath();
            path.MoveTo(columns[0].X, columns[0].Top);
            foreach (var column in columns)
            {
                path.LineTo(column.X, column.Top);
                path.LineTo(column.X + columnWidth, column.Top);
            }

            for (var i = columns.Count - 1; i >= 0; i--)
            {
                var column = columns[i];
                path.LineTo(column.X + columnWidth, column.Bottom);
                path.LineTo(column.X, column.Bottom);
            }

            path.Close();
            var edge = color.WithAlpha((byte)(color.Alpha * 0.79));
            using var shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, height),
                new[] { edge, color.WithAlpha((byte)(color.Alpha * 0.44)), edge }, new[] { 0f, 0.5f, 1f }, SKShaderTileMode.Clamp);
            using var fill = new SKPaint { Shader = shader, IsAntialias = true };
            using var outline = new SKPaint { Color = color, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.15f };
            canvas.DrawPath(path, fill);
            canvas.DrawPath(path, outline);
        }

        private void DrawClassicWaveformStyle(Graphics graphics, int height, ClassicWaveformStyle style)
        {
            var selection = new IsSelectedHelper(_allSelectedParagraphs, _wavePeaks.SampleRate);
            var startPixel = _startPositionSeconds * _wavePeaks.SampleRate * _zoomFactor;
            var samplesPerPixel = 1 / _zoomFactor;
            var yScale = height * _verticalZoomFactor / (2 * Math.Max(1, _wavePeaks.HighestPeak));
            var state = graphics.Save();
            using var normal = new SolidBrush(Color.FromArgb(WaveformAlpha, Color));
            using var selected = new SolidBrush(Color.FromArgb(WaveformAlpha, SelectedColor));
            using var normalOutline = new Pen(Color.FromArgb(WaveformAlpha, Color), 1.15f);
            using var selectedOutline = new Pen(Color.FromArgb(WaveformAlpha, SelectedColor), 1.15f);
            var columns = style == ClassicWaveformStyle.Ribbon ? new List<(PointF Top, PointF Bottom)>() : null;
            var pitch = columns == null ? 4 : 2;
            var first = Math.Max(0, Math.Floor(startPixel / pitch) * pitch);
            var last = startPixel + Width + pitch;
            var wasSelected = false;
            graphics.SetClip(new Rectangle(0, 0, Width, height), CombineMode.Intersect);
            if (columns != null) graphics.SmoothingMode = SmoothingMode.AntiAlias;
            for (var pixel = first; pixel < last; pixel += pitch)
            {
                var sample = pixel * samplesPerPixel;
                if (!TryGetWaveformEnvelope(sample, pitch * samplesPerPixel, height, yScale, out var top, out var bottom))
                {
                    break;
                }

                var x = (float)(pixel - startPixel);
                var highlighted = selection.IsSelected((int)sample);
                if (columns == null)
                {
                    graphics.FillRectangle(highlighted ? selected : normal, x, top, 3, bottom - top);
                }
                else
                {
                    var column = (new PointF(x, top), new PointF(x, bottom));
                    if (columns.Count > 0 && highlighted != wasSelected)
                    {
                        columns.Add(column);
                        DrawRibbonSegment(graphics, columns, wasSelected ? selectedOutline : normalOutline, height);
                    }

                    columns.Add(column);
                }

                wasSelected = highlighted;
            }

            if (columns != null)
            {
                DrawRibbonSegment(graphics, columns, wasSelected ? selectedOutline : normalOutline, height);
            }

            graphics.Restore(state);
        }

        private static void DrawRibbonSegment(Graphics graphics, List<(PointF Top, PointF Bottom)> columns, Pen outline, int height)
        {
            if (columns.Count == 0) return;
            if (columns.Count == 1)
            {
                var column = columns[0];
                column.Top.X += 2;
                column.Bottom.X += 2;
                columns.Add(column);
            }

            var points = new PointF[columns.Count * 2];
            for (var i = 0; i < columns.Count; i++)
            {
                points[i] = columns[i].Top;
                points[points.Length - 1 - i] = columns[i].Bottom;
            }

            var color = outline.Color;
            using var fill = new LinearGradientBrush(new RectangleF(0, 0, 1, height),
                Color.FromArgb((int)(color.A * 0.79), color), Color.FromArgb((int)(color.A * 0.79), color),
                LinearGradientMode.Vertical);
            fill.InterpolationColors = new ColorBlend
            {
                Colors = new[] { fill.LinearColors[0], Color.FromArgb((int)(color.A * 0.44), color), fill.LinearColors[1] },
                Positions = new[] { 0f, 0.5f, 1f },
            };
            graphics.FillPolygon(fill, points);
            graphics.DrawPolygon(outline, points);
            columns.Clear();
        }

        private bool TryGetWaveformEnvelope(double sample, double span, int height, double yScale, out float top, out float bottom)
        {
            var peaks = _wavePeaks.Peaks;
            top = bottom = 0;
            if (sample >= peaks.Count) return false;

            var index = (int)sample;
            var peak = peaks[index];
            double maximum = peak.Max;
            double minimum = peak.Min;
            if (span < 1)
            {
                var next = peaks[Math.Min(index + 1, peaks.Count - 1)];
                var fraction = sample - index;
                maximum += (next.Max - maximum) * fraction;
                minimum += (next.Min - minimum) * fraction;
            }
            else
            {
                var end = (int)Math.Min(peaks.Count, Math.Ceiling(sample + span));
                for (var i = index + 1; i < end; i++)
                {
                    maximum = Math.Max(maximum, peaks[i].Max);
                    minimum = Math.Min(minimum, peaks[i].Min);
                }
            }

            var center = height / 2.0;
            top = (float)Math.Max(0, Math.Min(height - 1, center - maximum * yScale));
            bottom = (float)Math.Min(height, Math.Max(top + 1, center - minimum * yScale));
            return true;
        }
    }
}
