using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public class PositionAndSizeForm : Form
    {
        private static readonly Dictionary<string, Rectangle> _positionsAndSizes = new Dictionary<string, Rectangle>();

        private string PositionKey => string.IsNullOrEmpty(Name) ? GetType().Name : Name;

        public bool IsPositionAndSizeSaved => _positionsAndSizes.ContainsKey(PositionKey);

        public static void SetPositionAndSize(string name, Rectangle bounds)
        {
            if (_positionsAndSizes.ContainsKey(name))
            {
                _positionsAndSizes[name] = bounds;
            }
            else
            {
                _positionsAndSizes.Add(name, bounds);
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            if (_positionsAndSizes.TryGetValue(PositionKey, out var ps))
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = ps;
            }
            Nikse.SubtitleEdit.Logic.ClassicWindowPlacement.Restore(this, GetType().FullName);
            base.OnLoad(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SetPositionAndSize(PositionKey, Bounds);
            Nikse.SubtitleEdit.Logic.ClassicWindowPlacement.Save(this, GetType().FullName);
            base.OnFormClosed(e);
        }
    }
}
