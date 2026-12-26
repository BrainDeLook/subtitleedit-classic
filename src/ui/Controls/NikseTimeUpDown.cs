using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Controls
{
    [Category("NikseTimeUpDown"), Description("Subtitle time with better support for color theme")]
    public sealed class NikseTimeUpDown : Control
    {
        // ReSharper disable once InconsistentNaming
        public EventHandler TimeCodeChanged;

        public enum TimeMode
        {
            HHMMSSMS,
            AbsoluteFrames,
            HHMMSSFF
        }

        private bool _loading = true;

        private const int NumericUpDownValue = 50;

        private bool _forceHHMMSSFF;

        public bool UseVideoOffset { get; set; }

        public static double MaxInputTotalMilliseconds { get; set; } = TimeCode.MaxTimeTotalMilliseconds;

        private sealed class TimeCodeMaskedTextBox : MaskedTextBox
        {
            public Func<string, bool> PasteTime;
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x0302 && PasteTime != null) // WM_PASTE, including the native context menu.
                {
                    PasteTime(Clipboard.GetText());
                    return;
                }
                base.WndProc(ref m);
            }
        }

        private static readonly char[] SplitChars = GetSplitChars();

        private bool _dirty;
        private bool _hourEditing;
        private double _initialTotalMilliseconds;

        internal void ForceHHMMSSFF()
        {
            _forceHHMMSSFF = true;
            _maskedTextBox.Mask = GetMaskFrames(_initialTotalMilliseconds);
        }

        public void SetAutoWidth()
        {
            Invalidate();
        }

        public TimeMode Mode
        {
            get
            {
                if (!_forceHHMMSSFF && Configuration.Settings?.General.UseAbsoluteFrameNumbers == true) return TimeMode.AbsoluteFrames;
                if (_forceHHMMSSFF || Configuration.Settings?.General.UseTimeFormatHHMMSSFF == true)
                {
                    return TimeMode.HHMMSSFF;
                }

                return TimeMode.HHMMSSMS;
            }
        }

        [Category("NikseTimeUpDown"), Description("Gets or sets the increment value"), DefaultValue(100)]
        public decimal Increment { get; set; }

        [Category("NikseTimeUpDown"), Description("Allow arrow keys to set increment/decrement value")]
        [DefaultValue(true)]
        public bool InterceptArrowKeys { get; set; }

        private Color _buttonForeColor;
        private Brush _buttonForeColorBrush;
        [Category("NikseTimeUpDown"), Description("Gets or sets the button foreground color"),
         RefreshProperties(RefreshProperties.Repaint)]
        public Color ButtonForeColor
        {
            get => _buttonForeColor;
            set
            {
                if (value.A == 0)
                {
                    return;
                }

                _buttonForeColor = value;
                _buttonForeColorBrush?.Dispose();
                _buttonForeColorBrush = new SolidBrush(_buttonForeColor);
                Invalidate();
            }
        }

        private Color _buttonForeColorOver;
        private Brush _buttonForeColorOverBrush;
        [Category("NikseTimeUpDown"), Description("Gets or sets the button foreground mouse over color"), RefreshProperties(RefreshProperties.Repaint)]
        public Color ButtonForeColorOver
        {
            get => _buttonForeColorOver;

            set
            {
                if (value.A == 0)
                {
                    return;
                }

                _buttonForeColorOver = value;
                _buttonForeColorOverBrush?.Dispose();
                _buttonForeColorOverBrush = new SolidBrush(_buttonForeColorOver);
                Invalidate();
            }
        }

        private Color _buttonForeColorDown;
        private Brush _buttonForeColorDownBrush;
        [Category("NikseTimeUpDown"), Description("Gets or sets the button foreground mouse down color"), RefreshProperties(RefreshProperties.Repaint)]
        public Color ButtonForeColorDown
        {
            get => _buttonForeColorDown;

            set
            {
                if (value.A == 0)
                {
                    return;
                }

                _buttonForeColorDown = value;
                _buttonForeColorDownBrush?.Dispose();
                _buttonForeColorDownBrush = new SolidBrush(_buttonForeColorDown);
                Invalidate();
            }
        }

        private Color _borderColor;
        [Category("NikseTimeUpDown"), Description("Gets or sets the border color"), RefreshProperties(RefreshProperties.Repaint)]
        public Color BorderColor
        {
            get => _borderColor;

            set
            {
                if (value.A == 0)
                {
                    return;
                }

                _borderColor = value;
                Invalidate();
            }
        }

        private Color _backColorDisabled;
        [Category("NikseTimeUpDown"), Description("Gets or sets the button foreground color"),
         RefreshProperties(RefreshProperties.Repaint)]
        public Color BackColorDisabled
        {
            get => _backColorDisabled;
            set
            {
                if (value.A == 0)
                {
                    return;
                }

                _backColorDisabled = value;
                Invalidate();
            }
        }

        private Color _borderColorDisabled;
        [Category("NikseTimeUpDown"), Description("Gets or sets the disabled border color"), RefreshProperties(RefreshProperties.Repaint)]
        public Color BorderColorDisabled
        {
            get => _borderColorDisabled;

            set
            {
                if (value.A == 0)
                {
                    return;
                }

                _borderColorDisabled = value;
                Invalidate();
            }
        }

        private readonly MaskedTextBox _maskedTextBox;

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!_maskedTextBox.Focused && e.KeyCode == (Keys.Control | Keys.C))
            {
                _maskedTextBox.Copy();
                e.Handled = true;
            }
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            Invalidate();
        }

        public NikseTimeUpDown()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable |
                     ControlStyles.AllPaintingInWmPaint, true);

            _maskedTextBox = new TimeCodeMaskedTextBox { PasteTime = TryPasteTime };
            Height = 23;
            _maskedTextBox.FontChanged += (o, args) =>
            {
                base.OnFontChanged(args);
                Invalidate();
            };
            _maskedTextBox.BorderStyle = BorderStyle.None;
            _maskedTextBox.Font = UiUtil.GetDefaultFont();
            _maskedTextBox.Left = 2;
            _maskedTextBox.Top = (Height - _maskedTextBox.Height) / 2;
            _maskedTextBox.KeyPress += TextBox_KeyPress;
            _maskedTextBox.KeyDown += (sender, e) =>
            {
                if (InterceptArrowKeys && e.KeyCode == Keys.Down)
                {
                    AddValue(-Increment);
                    e.Handled = true;
                }
                else if (InterceptArrowKeys && e.KeyCode == Keys.Up)
                {
                    AddValue(Increment);
                    e.Handled = true;
                }
                else if (e.KeyData == Keys.Enter)
                {
                    if (!_maskedTextBox.MaskCompleted)
                    {
                        AddValue(0);
                    }

                    Invalidate();
                }
                if (e.Modifiers == Keys.Control && e.KeyCode == Keys.A)
                {
                    _maskedTextBox.SelectAll();
                    e.SuppressKeyPress = true;
                }
                if (e.Modifiers == Keys.Control && e.KeyCode == Keys.C)
                {
                    _maskedTextBox.Copy();
                    e.SuppressKeyPress = true;
                }
                if (e.Modifiers == Keys.Control && e.KeyCode == Keys.V)
                {
                    _maskedTextBox.Paste();
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyData != (Keys.Tab | Keys.Shift) &&
                         e.KeyData != Keys.Tab &&
                         e.KeyData != Keys.Left &&
                         e.KeyData != Keys.Right)
                {
                    _dirty = true;
                    Invalidate();
                }
            };
            _maskedTextBox.LostFocus += (sender, args) =>
            {
                Invalidate();
            };
            _maskedTextBox.GotFocus += (sender, args) =>
            {
                var milliseconds = GetTotalMilliseconds();
                _hourEditing = true;
                if (milliseconds.HasValue && !new TimeCode(milliseconds.Value).IsMaxTime) SetTotalMilliseconds(milliseconds.Value);
                Invalidate();
            };
            _maskedTextBox.MouseDown += (sender, e) =>
            {
                if (e.Button == MouseButtons.Right)
                {
                    _dirty = true;
                }
            };
            _maskedTextBox.MouseEnter += (sender, args) => { _upDownMouseEntered = true; };
            _maskedTextBox.MouseLeave += (sender, args) => { _upDownMouseEntered = false; };


            Controls.Add(_maskedTextBox);
            ButtonForeColor = DefaultForeColor;
            ButtonForeColorOver = Color.FromArgb(0, 120, 215);
            ButtonForeColorDown = Color.Orange;
            BorderColor = Color.FromArgb(171, 173, 179);
            BorderColorDisabled = Color.FromArgb(120, 120, 120);
            BackColorDisabled = Color.FromArgb(240, 240, 240);
            InterceptArrowKeys = true;
            Increment = 100;
            BackColor = SystemColors.Window;

            _repeatTimer = new Timer();
            _repeatTimer.Tick += (sender, args) =>
            {
                if (_repeatTimerArrowUp)
                {
                    AddValue(Increment);
                }
                else
                {
                    AddValue(-Increment);
                }

                _repeatCount++;
                _repeatTimer.Interval = _repeatCount < 8 ? 75 : 10;
            };

            LostFocus += (sender, args) => _repeatTimer.Stop();

            _maskedTextBox.InsertKeyMode = InsertKeyMode.Overwrite;
            _maskedTextBox.LostFocus += (sender, args) =>
            {
                _hourEditing = false;
                AddValue(0);
            };

            MouseWheel += (sender, e) =>
            {
                if (_maskedTextBox == null)
                {
                    return;
                }

                if (e.Delta > 0)
                {
                    AddValue(Increment);
                }
                else if (e.Delta < 0)
                {
                    AddValue(-Increment);
                }
            };

            TabStop = false;

            _loading = false;
        }

        public MaskedTextBox MaskedTextBox => _maskedTextBox;

        public void SetTotalMilliseconds(double milliseconds)
        {
            _dirty = false;
            _initialTotalMilliseconds = milliseconds;
            string mask;
            if (UseVideoOffset)
            {
                milliseconds += Configuration.Settings.General.CurrentVideoOffsetInMs;
            }

            if (Mode == TimeMode.AbsoluteFrames)
            {
                _maskedTextBox.Mask = "";
                _maskedTextBox.Text = FrameNumberTime.FromMillisecondsLong(milliseconds).ToString(CultureInfo.InvariantCulture);
            }
            else if (Mode == TimeMode.HHMMSSMS)
            {
                mask = GetMask(milliseconds);
                if (_maskedTextBox.Mask != mask)
                {
                    _maskedTextBox.Mask = mask;
                }

                _maskedTextBox.Text = FormatClock(new TimeCode(milliseconds), false);
            }
            else
            {
                var tc = new TimeCode(milliseconds);
                mask = GetMaskFrames(milliseconds);
                if (_maskedTextBox.Mask != mask)
                {
                    _maskedTextBox.Mask = mask;
                }
                _maskedTextBox.Text = FormatClock(tc, true);
            }

            _dirty = false;
        }

        public double? GetTotalMilliseconds()
        {
            return _dirty ? TimeCode?.TotalMilliseconds : _initialTotalMilliseconds;
        }

        [RefreshProperties(RefreshProperties.Repaint)]
        public TimeCode TimeCode
        {
            get
            {
                if (_loading)
                {
                    return new TimeCode();
                }

                if (string.IsNullOrWhiteSpace(_maskedTextBox.Text.RemoveChar('.').Replace(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, string.Empty).RemoveChar(',', ':')))
                {
                    return new TimeCode(TimeCode.MaxTimeTotalMilliseconds);
                }

                if (!_dirty)
                {
                    return new TimeCode(_initialTotalMilliseconds);
                }

                if (Mode == TimeMode.AbsoluteFrames)
                {
                    if (!long.TryParse(_maskedTextBox.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var frames) || frames > FrameNumberTime.FromMillisecondsLong(MaxInputTotalMilliseconds) || frames < -FrameNumberTime.FromMillisecondsLong(MaxInputTotalMilliseconds)) return new TimeCode(_initialTotalMilliseconds);
                    return new TimeCode(FrameNumberTime.ToMilliseconds(frames) - (UseVideoOffset ? Configuration.Settings.General.CurrentVideoOffsetInMs : 0));
                }
                var startTime = _maskedTextBox.Text;
                var isNegative = startTime.StartsWith('-');
                startTime = startTime.TrimStart('-').Replace(' ', '0');
                if (Mode == TimeMode.HHMMSSMS)
                {
                    if (startTime.EndsWith(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal))
                    {
                        startTime += "000";
                    }

                    var times = startTime.Split(SplitChars, StringSplitOptions.RemoveEmptyEntries);

                    if (times.Length == 4)
                    {
                        int.TryParse(times[0], out var hours);

                        int.TryParse(times[1], out var minutes);
                        if (minutes > 59)
                        {
                            minutes = 59;
                        }

                        int.TryParse(times[2], out var seconds);
                        if (seconds > 59)
                        {
                            seconds = 59;
                        }

                        int.TryParse(times[3].PadRight(3, '0'), out var milliseconds);
                        var tc = new TimeCode(hours, minutes, seconds, milliseconds);

                        if (isNegative) tc.TotalMilliseconds *= -1;
                        if (UseVideoOffset) tc.TotalMilliseconds -= Configuration.Settings.General.CurrentVideoOffsetInMs;

                        return Math.Abs(tc.TotalMilliseconds) <= MaxInputTotalMilliseconds ? tc : new TimeCode(_initialTotalMilliseconds);
                    }
                }
                else
                {
                    if (startTime.EndsWith(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal) || startTime.EndsWith(':'))
                    {
                        startTime += "00";
                    }

                    var times = startTime.Split(SplitChars, StringSplitOptions.RemoveEmptyEntries);

                    if (times.Length == 4)
                    {
                        int.TryParse(times[0], out var hours);

                        int.TryParse(times[1], out var minutes);

                        int.TryParse(times[2], out var seconds);

                        if (!int.TryParse(times[3], out var frame) || minutes > 59 || seconds > 59 ||
                            frame >= Core.SubtitleFormats.SubtitleFormat.GetTimeCodeFrameRate(Configuration.Settings.General.CurrentFrameRate)) return new TimeCode(_initialTotalMilliseconds);
                        var milliseconds = Core.SubtitleFormats.SubtitleFormat.FramesToMillisecondsMax999(frame);

                        var tc = new TimeCode(hours, minutes, seconds, milliseconds);
                        if (Configuration.Settings.General.StoreTimesOnVideoFrames) tc.TotalMilliseconds = FrameNumberTime.ParseClock(hours, minutes, seconds, frame);

                        if (isNegative) tc.TotalMilliseconds *= -1;
                        if (UseVideoOffset) tc.TotalMilliseconds -= Configuration.Settings.General.CurrentVideoOffsetInMs;

                        return Math.Abs(tc.TotalMilliseconds) <= MaxInputTotalMilliseconds ? tc : new TimeCode(_initialTotalMilliseconds);
                    }
                }

                return null;
            }
            set
            {
                if (_loading)
                {
                    return;
                }

                if (value != null)
                {
                    _dirty = false;
                    _initialTotalMilliseconds = value.TotalMilliseconds;
                }

                if (value == null || value.IsMaxTime)
                {
                    _maskedTextBox.Text = string.Empty;
                    return;
                }

                var v = new TimeCode(value.TotalMilliseconds);
                if (UseVideoOffset)
                {
                    v.TotalMilliseconds += Configuration.Settings.General.CurrentVideoOffsetInMs;
                }

                if (Mode == TimeMode.AbsoluteFrames)
                {
                    _maskedTextBox.Mask = "";
                    _maskedTextBox.Text = FrameNumberTime.FromMillisecondsLong(v.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
                }
                else if (Mode == TimeMode.HHMMSSMS)
                {
                    _maskedTextBox.Mask = GetMask(v.TotalMilliseconds);
                    _maskedTextBox.Text = FormatClock(v, false);
                }
                else
                {
                    _maskedTextBox.Mask = GetMaskFrames(v.TotalMilliseconds);
                    _maskedTextBox.Text = FormatClock(v, true);
                }

                Invalidate();
            }
        }

        private int HourDigits(double val) => Math.Max(2, ((int)(Math.Max(Math.Abs(val), _hourEditing ? MaxInputTotalMilliseconds : 0) / 3600000)).ToString(CultureInfo.InvariantCulture).Length);

        private string GetMask(double val) => (val < 0 ? "-" : "") + new string('0', HourDigits(val)) + ":00:00.000";

        private string GetMaskFrames(double val) => (val < 0 ? "-" : "") + new string('0', HourDigits(val)) + ":00:00:00";

        private string FormatClock(TimeCode value, bool frames)
        {
            var text = frames ? value.ToHHMMSSFF() : value.ToString();
            var negative = text.StartsWith("-", StringComparison.Ordinal);
            if (negative) text = text.Substring(1);
            var colon = text.IndexOf(':');
            return (negative ? "-" : "") + text.Substring(0, colon).PadLeft(HourDigits(value.TotalMilliseconds), '0') + text.Substring(colon);
        }

        /// <summary>Validate clipboard input once, before it reaches the masked editor.</summary>
        public bool TryPasteTime(string clipboardText)
        {
            if (string.IsNullOrWhiteSpace(clipboardText)) return false;
            var text = clipboardText.Trim();
            var newline = text.IndexOfAny(new[] { '\r', '\n' });
            if (newline >= 0) text = text.Substring(0, newline).Trim();
            var negative = text.StartsWith("-", StringComparison.Ordinal);
            var unsigned = negative ? text.Substring(1).TrimStart() : text;
            double milliseconds;
            if (long.TryParse(unsigned, NumberStyles.None, CultureInfo.InvariantCulture, out var raw))
            {
                if (Mode == TimeMode.AbsoluteFrames)
                {
                    if (raw > FrameNumberTime.FromMillisecondsLong(MaxInputTotalMilliseconds)) return false;
                    milliseconds = FrameNumberTime.ToMilliseconds(raw);
                }
                else milliseconds = raw;
            }
            else
            {
                var parts = unsigned.Split(SplitChars, StringSplitOptions.None);
                if (Mode != TimeMode.HHMMSSFF && parts.Length == 3) parts = new[] { "0", parts[0], parts[1], parts[2] };
                if (parts.Length != 4 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var hours) || hours > 9999 ||
                    !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || minutes > 59 ||
                    !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) || seconds > 59 ||
                    !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var fraction)) return false;
                if (Mode == TimeMode.HHMMSSFF)
                {
                    if (fraction >= Core.SubtitleFormats.SubtitleFormat.GetTimeCodeFrameRate(Configuration.Settings.General.CurrentFrameRate)) return false;
                    milliseconds = Configuration.Settings.General.StoreTimesOnVideoFrames ? FrameNumberTime.ParseClock(hours, minutes, seconds, fraction) :
                        new TimeCode(hours, minutes, seconds, Core.SubtitleFormats.SubtitleFormat.FramesToMillisecondsMax999(fraction)).TotalMilliseconds;
                }
                else
                {
                    if (parts[3].Length > 3) return false;
                    milliseconds = new TimeCode(hours, minutes, seconds, fraction * (parts[3].Length == 1 ? 100 : parts[3].Length == 2 ? 10 : 1)).TotalMilliseconds;
                }
            }
            if (negative) milliseconds = -milliseconds;
            if (UseVideoOffset) milliseconds -= Configuration.Settings.General.CurrentVideoOffsetInMs;
            if (Math.Abs(milliseconds) > MaxInputTotalMilliseconds) return false;
            SetTotalMilliseconds(milliseconds);
            TimeCodeChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        /// <summary>
        /// Allow only digits, Enter and Backspace key.
        /// </summary>
        private void TextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                AddValue(0);
                e.Handled = false;
            }
            else if (e.KeyChar >= '0' && e.KeyChar <= '9' || e.KeyChar == (char)Keys.Back || Mode == TimeMode.AbsoluteFrames && e.KeyChar == '-')
            {
                e.Handled = false;
                Invalidate();
            }
            else
            {
                e.Handled = true;
            }
        }

        /// <summary>
        /// Increment or decrement the TextBox value.
        /// </summary>
        /// <param name="value">Value to increment/decrement</param>
        private void AddValue(decimal value)
        {
            _dirty = true;
            var milliseconds = GetTotalMilliseconds();
            if (milliseconds.HasValue)
            {
                if (new TimeCode(milliseconds.Value).IsMaxTime)
                {
                    milliseconds = 0;
                }

                if (Mode == TimeMode.HHMMSSMS)
                {
                    SetTotalMilliseconds(Math.Max(-MaxInputTotalMilliseconds, Math.Min(MaxInputTotalMilliseconds, milliseconds.Value + (double)value)));
                }
                else
                {
                    if (value == 0)
                    {
                        SetTotalMilliseconds(milliseconds.Value);
                    }
                    else if (value > NumericUpDownValue)
                    {
                        SetTotalMilliseconds(Math.Min(MaxInputTotalMilliseconds, milliseconds.Value + Core.SubtitleFormats.SubtitleFormat.FramesToMilliseconds(1)));
                    }
                    else if (value < NumericUpDownValue)
                    {
                        SetTotalMilliseconds(Math.Max(-MaxInputTotalMilliseconds, milliseconds.Value - Core.SubtitleFormats.SubtitleFormat.FramesToMilliseconds(1)));
                    }
                }

                TimeCodeChanged?.Invoke(this, null);
            }
        }

        private bool _buttonUpActive;
        private bool _buttonDownActive;

        private bool _buttonLeftIsDown;

        private int _mouseX;
        private int _mouseY;

        private readonly Timer _repeatTimer;
        private bool _repeatTimerArrowUp;
        private int _repeatCount;
        private bool _upDownMouseEntered;

        protected override void OnMouseEnter(EventArgs e)
        {
            _buttonUpActive = false;
            _buttonDownActive = false;
            _upDownMouseEntered = true;
            base.OnMouseEnter(e);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _buttonUpActive = false;
            _buttonDownActive = false;
            _upDownMouseEntered = false;
            base.OnMouseLeave(e);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _buttonLeftIsDown = true;

                if (_buttonUpActive)
                {
                    AddValue(Increment);
                    _repeatTimerArrowUp = true;
                    _repeatTimer.Interval = 300;
                    _repeatCount = 0;
                    _repeatTimer.Start();
                }
                else if (_buttonDownActive)
                {
                    AddValue(-Increment);
                    _repeatTimerArrowUp = false;
                    _repeatTimer.Interval = 300;
                    _repeatCount = 0;
                    _repeatTimer.Start();
                }

                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _repeatTimer.Stop();

            if (_buttonLeftIsDown)
            {
                _buttonLeftIsDown = false;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var left = RightToLeft == RightToLeft.Yes ? 0 : Width - ButtonsWidth;
            var right = RightToLeft == RightToLeft.Yes ? ButtonsWidth : Width;
            var height = Height / 2 - 3;
            const int top = 2;

            _mouseX = e.X;
            _mouseY = e.Y;

            if (_mouseX >= left && _mouseX <= right)
            {
                if (_mouseY > top + height)
                {
                    if (!_buttonDownActive)
                    {
                        _buttonUpActive = false;
                        _buttonDownActive = true;
                        Invalidate();
                    }
                }
                else
                {
                    if (!_buttonUpActive)
                    {
                        _buttonUpActive = true;
                        _buttonDownActive = false;
                        Invalidate();
                    }
                }
            }
            else
            {
                if (_buttonUpActive || _buttonDownActive)
                {
                    _buttonUpActive = false;
                    _buttonDownActive = false;
                    Invalidate();
                }
                _repeatTimer.Stop();
            }

            base.OnMouseMove(e);
        }

        private const int ButtonsWidth = 13;

        [RefreshProperties(RefreshProperties.Repaint)]
        public new bool Enabled
        {
            get => base.Enabled;
            set
            {
                if (value == Enabled)
                {
                    return;
                }

                base.Enabled = value;
                Invalidate();
            }
        }

        [RefreshProperties(RefreshProperties.Repaint)]
        public new int Height
        {
            get => base.Height;
            set
            {
                if (_maskedTextBox != null)
                {
                    _maskedTextBox.Height = value - 4;
                }

                base.Height = value;
                Invalidate();
            }
        }

        [RefreshProperties(RefreshProperties.Repaint)]
        public new int Width
        {
            get => base.Width;
            set
            {
                if (_maskedTextBox != null)
                {
                    _maskedTextBox.Width = Width - ButtonsWidth - 3;
                }

                base.Width = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            _maskedTextBox.BackColor = BackColor;
            _maskedTextBox.ForeColor = ButtonForeColor;
            //_maskedTextBox.Top = 2;
            _maskedTextBox.Left = RightToLeft == RightToLeft.Yes ? ButtonsWidth : 3;
            //_maskedTextBox.Height = Height - 4;
            _maskedTextBox.Width = Width - ButtonsWidth - 3;
            _maskedTextBox.Invalidate();

            if (!Enabled)
            {
                DrawDisabled(e);
                return;
            }

            e.Graphics.Clear(BackColor);
            using (var pen = _maskedTextBox.Focused || _upDownMouseEntered ? new Pen(_buttonForeColorOver, 1f) : new Pen(BorderColor, 1f))
            {
                var borderRectangle = new Rectangle(0, 0, Width - 1, Height - 1);
                e.Graphics.DrawRectangle(pen, borderRectangle);
            }

            var brush = _buttonForeColorBrush;
            var left = RightToLeft == RightToLeft.Yes ? 3 : Width - ButtonsWidth;
            var height = Height / 2 - 4;
            var top = 2;
            if (_buttonUpActive)
            {
                brush = _buttonLeftIsDown ? _buttonForeColorDownBrush : _buttonForeColorOverBrush;
            }

            NikseUpDown.DrawArrowUp(e.Graphics, brush, left, top, height);

            if (_buttonDownActive)
            {
                brush = _buttonLeftIsDown ? _buttonForeColorDownBrush : _buttonForeColorOverBrush;
            }
            else
            {
                brush = _buttonForeColorBrush;
            }

            top = height + 5;
            NikseUpDown.DrawArrowDown(e.Graphics, brush, left, top, height);
        }

        [RefreshProperties(RefreshProperties.Repaint)]
        public override RightToLeft RightToLeft
        {
            get => base.RightToLeft;
            set
            {
                base.RightToLeft = value;
                Application.DoEvents();
                Invalidate();
            }
        }

        [RefreshProperties(RefreshProperties.Repaint)]
        public override Color ForeColor
        {
            get => base.ForeColor;
            set
            {
                base.ForeColor = value;
                _maskedTextBox.ForeColor = value;
                Invalidate();
            }
        }

        [RefreshProperties(RefreshProperties.Repaint), DefaultValue(typeof(Color), "0xFFFFFFFF")]
        public override Color BackColor
        {
            get => base.BackColor;
            set
            {
                base.BackColor = value;
                _maskedTextBox.BackColor = value;
                Invalidate();
            }
        }

        private void DrawDisabled(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColorDisabled);
            using (var pen = new Pen(BorderColorDisabled, 1f))
            {
                var borderRectangle = new Rectangle(0, 0, Width - 1, Height - 1);
                e.Graphics.DrawRectangle(pen, borderRectangle);
            }

            var left = RightToLeft == RightToLeft.Yes ? 3 : Width - ButtonsWidth;
            var height = Height / 2 - 4;
            var top = 2;
            using (var brush = new SolidBrush(BorderColorDisabled))
            {
                NikseUpDown.DrawArrowUp(e.Graphics, brush, left, top, height);
                top = height + 5;
                NikseUpDown.DrawArrowDown(e.Graphics, brush, left, top, height);
            }
        }

        private static char[] GetSplitChars()
        {
            var splitChars = new List<char> { ':', ',', '.' };
            var cultureSeparator = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
            if (cultureSeparator.Length == 1)
            {
                var ch = Convert.ToChar(cultureSeparator);
                if (!splitChars.Contains(ch))
                {
                    splitChars.Add(ch);
                }
            }

            return splitChars.ToArray();
        }

    }
}
