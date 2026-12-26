using SkiaSharp;

namespace Nikse.SubtitleEdit.Logic.ClassicImageExport
{
    internal static class SkiaExt
    {
        internal struct NonTransparentBounds
        {
            public int Top, Left, Right, Bottom;
            public bool IsEmpty => Top > Bottom || Left > Right;
        }

        public static unsafe NonTransparentBounds GetNonTransparentBounds(this SKBitmap bitmap)
        {
            var width = bitmap.Width;
            var height = bitmap.Height;
            var bounds = new NonTransparentBounds { Top = height, Left = width, Right = -1, Bottom = -1 };
            var pixels = (byte*)bitmap.GetPixels().ToPointer();
            if (pixels != null && bitmap.AlphaType != SKAlphaType.Opaque &&
                (bitmap.ColorType == SKColorType.Bgra8888 || bitmap.ColorType == SKColorType.Rgba8888))
            {
                var stride = bitmap.RowBytes;
                for (var y = 0; y < height; y++)
                {
                    var row = pixels + y * stride;
                    var first = 0;
                    while (first < width && row[first * 4 + 3] == 0) first++;
                    if (first == width) continue;

                    var last = width - 1;
                    while (last > first && row[last * 4 + 3] == 0) last--;
                    bounds.Top = System.Math.Min(bounds.Top, y);
                    bounds.Bottom = y;
                    bounds.Left = System.Math.Min(bounds.Left, first);
                    bounds.Right = System.Math.Max(bounds.Right, last);
                }

                System.GC.KeepAlive(bitmap);
                return bounds;
            }

            // GetPixel also handles opaque, indexed and packed pixel formats correctly.
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    if (bitmap.GetPixel(x, y).Alpha != 0)
                    {
                        bounds.Top = System.Math.Min(bounds.Top, y);
                        bounds.Left = System.Math.Min(bounds.Left, x);
                        bounds.Right = System.Math.Max(bounds.Right, x);
                        bounds.Bottom = y;
                    }
            return bounds;
        }

        public static SKBitmap AddTransparentMargins(this SKBitmap bitmap, int left, int top, int right, int bottom)
        {
            var result = new SKBitmap(bitmap.Width + left + right, bitmap.Height + top + bottom, bitmap.ColorType, bitmap.AlphaType);
            using (var canvas = new SKCanvas(result))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawBitmap(bitmap, left, top);
            }
            return result;
        }
    }
}
