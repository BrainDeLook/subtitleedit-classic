using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Logic
{
    public enum MoveCaptionsMode { IntoBars, IntoPicture }
    public enum MoveCaptionsAlignment { Baseline, KeepRelativePositions }

    public readonly struct BinaryCaptionPosition
    {
        public int Y { get; }
        public int Height { get; }
        public BinaryCaptionPosition(int y, int height) { Y = y; Height = height; }
    }

    /// <summary>Y-only letterbox movement, matching upstream #16360 without coupling to bitmap ownership.</summary>
    public static class BinaryCaptionMover
    {
        public static int GetNewY(BinaryCaptionPosition item, int screenHeight, int barHeight, int offset, MoveCaptionsMode mode)
        {
            if (screenHeight <= 0 || item.Height <= 0) return item.Y;
            var isTop = item.Y + item.Height / 2.0 < screenHeight / 2.0;
            var y = mode == MoveCaptionsMode.IntoBars
                ? isTop ? offset : screenHeight - item.Height - offset
                : isTop ? barHeight + offset : screenHeight - barHeight - item.Height - offset;
            return Math.Max(0, Math.Min(Math.Max(0, screenHeight - item.Height), y));
        }

        public static int[] GetNewYs(IReadOnlyList<BinaryCaptionPosition> subtitles, int screenHeight, int barHeight, int offset, MoveCaptionsMode mode, MoveCaptionsAlignment alignment, IReadOnlyList<int> descents)
        {
            var result = subtitles.Select(s => s.Y).ToArray();
            if (screenHeight <= 0) return result;
            var movable = Enumerable.Range(0, subtitles.Count).Where(i => subtitles[i].Height > 0).ToList();
            if (alignment == MoveCaptionsAlignment.Baseline)
            {
                foreach (var i in movable)
                {
                    var item = subtitles[i];
                    var y = GetNewY(item, screenHeight, barHeight, offset, mode);
                    if (descents != null && item.Y + item.Height / 2.0 >= screenHeight / 2.0) y += descents[i];
                    result[i] = Math.Max(0, Math.Min(Math.Max(0, screenHeight - item.Height), y));
                }
                return result;
            }
            var top = movable.Where(i => subtitles[i].Y + subtitles[i].Height / 2.0 < screenHeight / 2.0).ToList();
            var bottom = movable.Except(top).ToList();
            MoveZone(top, i => subtitles[i].Y);
            MoveZone(bottom, i => -(subtitles[i].Y + subtitles[i].Height));
            return result;

            void MoveZone(List<int> zone, Func<int, int> protrusion)
            {
                if (zone.Count == 0) return;
                var anchor = subtitles[zone.OrderBy(protrusion).First()];
                var delta = GetNewY(anchor, screenHeight, barHeight, offset, mode) - anchor.Y;
                foreach (var i in zone) result[i] = Math.Max(0, Math.Min(Math.Max(0, screenHeight - subtitles[i].Height), subtitles[i].Y + delta));
            }
        }
    }
}
