using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Controls
{
    public sealed partial class SubtitleListView
    {
        internal event EventHandler ViewportScrolled;

        internal Rectangle GetVisibleTextCell(int index, bool original = false)
        {
            var column = original ? ColumnIndexTextOriginal : ColumnIndexText;
            if (!IsHandleCreated || View != View.Details || index < 0 || index >= Items.Count || column < 0)
            {
                return Rectangle.Empty;
            }

            var cell = Items[index].SubItems[column].Bounds;
            var viewport = ClientRectangle;
            var header = NativeMethods.SendMessage(Handle, 0x101f, IntPtr.Zero, IntPtr.Zero);
            if (header != IntPtr.Zero && GetWindowRect(header, out var bounds))
            {
                viewport = Rectangle.FromLTRB(viewport.Left, PointToClient(new Point(bounds.Left, bounds.Bottom)).Y,
                    viewport.Right, viewport.Bottom);
            }

            return cell.Top < viewport.Top || cell.Bottom > viewport.Bottom ? Rectangle.Empty : Rectangle.Intersect(cell, viewport);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowRect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr window, out WindowRect bounds);
    }
}
