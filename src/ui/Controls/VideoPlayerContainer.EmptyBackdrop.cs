using Nikse.SubtitleEdit.Logic;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Controls;

public sealed partial class VideoPlayerContainer
{
    private Timer _emptyBackdropTimer;
    private bool _animateEmptyBackdrop;

    internal bool AnimateEmptyBackdrop
    {
        get => _animateEmptyBackdrop;
        set
        {
            _animateEmptyBackdrop = value;
            if (!value) _emptyBackdropTimer?.Stop();
            PanelPlayer.Invalidate();
        }
    }

    internal string EmptyBackdropTheme { get; set; }

    private void DrawEmptyBackdrop(Graphics graphics, bool forest)
    {
        var area = PanelPlayer.ClientRectangle;
        if (area.Width <= 0 || area.Height <= 0) return;
        if (forest)
        {
            using var sky = new LinearGradientBrush(area, Color.FromArgb(0x35, 0x28, 0x1E), Color.FromArgb(0x6B, 0x51, 0x35), 70);
            graphics.FillRectangle(sky, area);
            var scale = Math.Max(area.Width / 300f, area.Height / 180f);
            var state = graphics.Save();
            graphics.TranslateTransform((area.Width - 300 * scale) / 2, (area.Height - 180 * scale) / 2);
            graphics.ScaleTransform(scale, scale);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var farTrees = new SolidBrush(Color.FromArgb(0x51, 0x43, 0x30));
            using var nearTrees = new SolidBrush(Color.FromArgb(0x38, 0x40, 0x32));
            using var ridge = new GraphicsPath();
            ridge.AddBeziers(new Point[]
            {
                new Point(-20, 119), new Point(32, 71), new Point(50, 124), new Point(108, 104),
                new Point(145, 86), new Point(233, 118), new Point(320, 96),
            });
            ridge.AddLines(new Point[] { new Point(320, 96), new Point(320, 191), new Point(-20, 191) });
            ridge.CloseFigure();
            graphics.FillPath(farTrees, ridge);

            var treeLine = new Point[2 + 23 * 3];
            treeLine[0] = new Point(-12, 190);
            for (var tree = 0; tree < 23; tree++)
            {
                var x = -12 + tree * 14;
                var y = 144 + tree * 13 % 25;
                treeLine[tree * 3 + 1] = new Point(x - 6, y + 9);
                treeLine[tree * 3 + 2] = new Point(x, y - 10 - tree * 19 % 23);
                treeLine[tree * 3 + 3] = new Point(x + 7, y + 7);
            }
            treeLine[treeLine.Length - 1] = new Point(310, 190);
            graphics.FillPolygon(nearTrees, treeLine);
            graphics.Restore(state);
        }

        if (!AnimateEmptyBackdrop || !IsEmptyBackdropVisible()) return;
        if (_emptyBackdropTimer == null)
        {
            _emptyBackdropTimer = new Timer { Interval = 70 };
            _emptyBackdropTimer.Tick += (sender, args) =>
            {
                if (!IsEmptyBackdropVisible()) _emptyBackdropTimer.Stop();
                else PanelPlayer.Invalidate();
            };
        }
        _emptyBackdropTimer.Start();

        var seconds = (uint)Environment.TickCount / 1000.0;
        var cinema = EmptyBackdropTheme == "Dark";
        var tint = forest || cinema ? DarkTheme.BrownForestAccentColor : Color.White;
        if (cinema)
        {
            using var star = new SolidBrush(Color.White);
            for (int i = 0; i < 70; i++)
            {
                var x = (i * 0.61803399 + 0.03) % 1;
                var y = (i * 0.41421356 + 0.12) % 1;
                if (Math.Abs(x - 0.5) < 0.24 && Math.Abs(y - 0.5) < 0.19) continue;
                star.Color = Color.FromArgb(54 + (int)(38 * Math.Sin(i * 5.3 + seconds * (0.55 + i % 7 * 0.16))), 213, 227, 255);
                var radius = i % 5 == 0 ? 2 : 1;
                graphics.FillEllipse(star, (float)(x * area.Width), (float)(y * area.Height), radius, radius);
            }
            return;
        }
        using var glow = new SolidBrush(Color.FromArgb(18, tint));
        for (var index = 0; index < 17; index++)
        {
            var x = (index * 0.618 + seconds * 0.021) % 1;
            var y = (index * 0.371 + Math.Sin(index + seconds * 0.35) * 0.038 + 1) % 1;
            var size = 1 + index % 4;
            graphics.FillEllipse(glow, (float)(x * area.Width), (float)(y * area.Height), size, size);
        }
    }

    private bool IsEmptyBackdropVisible() =>
        _videoPlayer == null && (EmptyArtwork != null || DarkTheme.BrownForest) &&
        PanelPlayer.Visible && FindForm()?.WindowState != FormWindowState.Minimized;
}
