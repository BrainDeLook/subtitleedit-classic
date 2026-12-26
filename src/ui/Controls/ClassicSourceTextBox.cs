using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Controls
{
    // Keep the native EDIT window for input, selection, clipboard, accessibility and undo.
    // Repaint only visible, unselected source tokens after the native window has painted.
    internal sealed class ClassicSourceTextBox : NikseTextBox
    {
        private const int PaintMessage = 0x000f;
        private const int PrintClientMessage = 0x0318;
        private string _sourceExtension = string.Empty;
        private string _paintText;
        private readonly Dictionary<int, SourceLine> _visibleTokens = new Dictionary<int, SourceLine>();

        internal string SourceExtension
        {
            get => _sourceExtension;
            set
            {
                if (_sourceExtension == value) return;
                _sourceExtension = value;
                _visibleTokens.Clear();
                Invalidate();
            }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            _paintText = null;
            _visibleTokens.Clear();
            base.OnTextChanged(e);
        }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if ((message.Msg != PaintMessage && message.Msg != PrintClientMessage) ||
                !ClassicSourceSyntax.Supports(_sourceExtension) || !Configuration.Settings.General.SubtitleTextBoxSyntaxColor ||
                TextLength == 0 || !IsHandleCreated)
            {
                return;
            }

            using var graphics = message.Msg == PrintClientMessage && message.WParam != IntPtr.Zero
                ? Graphics.FromHdc(message.WParam) : CreateGraphics();
            PaintTokens(graphics);
        }

        private void PaintTokens(Graphics graphics)
        {
            var rightToLeft = RightToLeft == RightToLeft.Yes;
            var edge = rightToLeft ? ClientSize.Width - 2 : 1;
            var topLine = GetLineFromCharIndex(GetCharIndexFromPosition(new Point(edge, 1)));
            var bottomLine = GetLineFromCharIndex(GetCharIndexFromPosition(new Point(edge, ClientSize.Height - 1)));
            var selectionStart = SelectionStart;
            var selectionEnd = selectionStart + SelectionLength;
            var dark = Configuration.Settings.General.UseDarkTheme;
            if (_visibleTokens.Count > Math.Max(32, (bottomLine - topLine + 1) * 4)) _visibleTokens.Clear();
            _paintText ??= Text;
            using var background = new SolidBrush(BackColor);
            for (var line = topLine; line >= 0 && line <= bottomLine; line++)
            {
                var start = GetFirstCharIndexFromLine(line);
                if (start < 0 || start >= _paintText.Length) continue;
                if (!_visibleTokens.TryGetValue(start, out var source))
                {
                    var end = _paintText.IndexOfAny(Newline, start);
                    if (end < 0) end = _paintText.Length;
                    var value = _paintText.Substring(start, end - start);
                    source = new SourceLine(value, ClassicSourceSyntax.Tokenize(value, _sourceExtension).ToArray());
                    _visibleTokens.Add(start, source);
                }

                foreach (var token in source.Tokens)
                {
                    var index = start + token.Start;
                    var end = index + token.Length;
                    if (selectionEnd > selectionStart && index < selectionEnd && end > selectionStart) continue;
                    var point = GetPositionFromCharIndex(index);
                    var sample = source.Text.Substring(token.Start, token.Length);
                    var measured = TextRenderer.MeasureText(graphics, sample, Font, Size.Empty, TextFlags);
                    var flags = TextFlags;
                    var width = measured.Width;
                    if (rightToLeft)
                    {
                        // A token's following character can be in a different directional run.
                        // Use the native positions within the token instead of that boundary.
                        var last = GetPositionFromCharIndex(end - 1);
                        if (last.Y != point.Y) continue;
                        if (last.X < point.X)
                        {
                            point.X = last.X;
                            flags |= TextFormatFlags.RightToLeft;
                        }
                    }
                    else if (end < _paintText.Length && _paintText[end] != '\r' && _paintText[end] != '\n')
                    {
                        var next = GetPositionFromCharIndex(end);
                        if (next.Y != point.Y || next.X <= point.X) continue;
                        width = next.X - point.X;
                    }

                    if (point.X >= ClientSize.Width || point.X + width <= 0) continue;
                    var bounds = new Rectangle(point.X, point.Y, width, Font.Height);
                    var saved = graphics.Save();
                    graphics.SetClip(bounds, System.Drawing.Drawing2D.CombineMode.Intersect);
                    graphics.FillRectangle(background, bounds);
                    TextRenderer.DrawText(graphics, sample, Font, point, TokenColor(token.Kind, dark), flags);
                    graphics.Restore(saved);
                }
            }
        }

        private static readonly char[] Newline = { '\r', '\n' };
        private const TextFormatFlags TextFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
            TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping;

        private static Color TokenColor(ClassicSourceTokenKind kind, bool dark) => kind switch
        {
            ClassicSourceTokenKind.Header => dark ? Color.LightSkyBlue : Color.RoyalBlue,
            ClassicSourceTokenKind.Property => dark ? Color.LightSkyBlue : Color.RoyalBlue,
            ClassicSourceTokenKind.Number => dark ? Color.LightGreen : Color.DarkOliveGreen,
            ClassicSourceTokenKind.Key => dark ? Color.Plum : Color.Purple,
            ClassicSourceTokenKind.Time => dark ? Color.Turquoise : Color.Teal,
            ClassicSourceTokenKind.Value => dark ? Color.PeachPuff : Color.SaddleBrown,
            ClassicSourceTokenKind.Comment => dark ? Color.LightGreen : Color.DarkGreen,
            ClassicSourceTokenKind.Command => dark ? Color.Khaki : Color.Maroon,
            ClassicSourceTokenKind.Padding => dark ? Color.DarkGray : Color.DimGray,
            _ => dark ? Color.LightSteelBlue : Color.DarkSlateBlue,
        };

        private sealed class SourceLine
        {
            public string Text { get; }
            public (int Start, int Length, ClassicSourceTokenKind Kind)[] Tokens { get; }
            public SourceLine(string text, (int Start, int Length, ClassicSourceTokenKind Kind)[] tokens)
            {
                Text = text;
                Tokens = tokens;
            }
        }
    }
}
