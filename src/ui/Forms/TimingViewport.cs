using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    // Keep scrolling confined to the timing column. Numeric editors otherwise consume the wheel.
    internal sealed class TimingViewport : Panel, IMessageFilter
    {
        private readonly Control[] _items;
        private readonly Rectangle[] _original;
        private int _wheel;

        public TimingViewport(int width, int height, Control[] items)
        {
            Bounds = new Rectangle(0, 0, width, height);
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom;
            _items = items;
            _original = items.Select(item => item.Bounds).ToArray();
            Controls.AddRange(items);
            FitColumn();
            foreach (var item in items)
                item.VisibleChanged += (s, e) => FitColumn();
            SizeChanged += (s, e) => FitColumn();
            VisibleChanged += (s, e) => FitColumn();
            Application.AddMessageFilter(this);
            Disposed += (s, e) => Application.RemoveMessageFilter(this);
        }

        private void FitColumn()
        {
            if (!Visible || IsDisposed) return;
            var overflow = _items.Any(item => item.Visible && item.Bottom - AutoScrollPosition.Y > Height);
            if (overflow == AutoScroll) return;
            SuspendLayout();
            AutoScrollPosition = Point.Empty;
            AutoScroll = overflow;
            var space = overflow ? SystemInformation.VerticalScrollBarWidth : 0;
            for (var i = 0; i < _items.Length; i++)
            {
                var rect = _original[i];
                if (overflow && rect.Right > Width - space)
                {
                    if (rect.Left > Width / 2) rect.X -= space;
                    else rect.Width = Width - space - rect.Left;
                }
                else if (overflow && (_items[i].Name == "timeUpDownStartTime" || _items[i].Name == "labelAutoDuration"))
                {
                    if (_items[i].Name == "timeUpDownStartTime") rect.Width -= space;
                    else rect.X -= space;
                }
                _items[i].Bounds = rect;
            }
            ResumeLayout(true);
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x020A || !Visible || !VerticalScroll.Visible || FindForm()?.ContainsFocus != true) return false;
            var screen = new Point(unchecked((int)m.LParam.ToInt64()));
            if (!ClientRectangle.Contains(PointToClient(screen))) return false;
            _wheel += (short)(m.WParam.ToInt64() >> 16);
            var steps = _wheel / SystemInformation.MouseWheelScrollDelta;
            _wheel %= SystemInformation.MouseWheelScrollDelta;
            AutoScrollPosition = new Point(0, Math.Max(0, -AutoScrollPosition.Y - steps * Font.Height * 3));
            return true;
        }
    }
}
