using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Controls
{
    public sealed partial class SubtitleListView
    {
        public Func<string, byte[]> OcrImageProvider { get; set; }

        private void DrawOcrImageCell(DrawListViewSubItemEventArgs e)
        {
            var bounds = Rectangle.Inflate(e.Bounds, -3, -1);
            var data = e.Item.Tag is Paragraph cue ? OcrImageProvider?.Invoke(cue.Id) : null;
            if (data == null || bounds.Width <= 0 || bounds.Height <= 0)
            {
                e.DrawDefault = true;
                return;
            }

            using (var source = new MemoryStream(data, false))
            using (var image = Image.FromStream(source))
            {
                e.DrawBackground();
                var scale = Math.Min(bounds.Width / (float)image.Width, bounds.Height / (float)image.Height);
                var width = Math.Max(1, (int)(image.Width * scale));
                var height = Math.Max(1, (int)(image.Height * scale));
                e.Graphics.FillRectangle(Brushes.Black, bounds);
                e.Graphics.DrawImage(image, bounds.X + (bounds.Width - width) / 2,
                    bounds.Y + (bounds.Height - height) / 2, width, height);
            }
        }
    }
}
