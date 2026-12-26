using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Enums;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls.Interfaces;

namespace Nikse.SubtitleEdit.Controls
{
    /// <summary>
    /// TextBox that can be either a normal text box or a rich text box.
    /// </summary>
    public sealed class SETextBox : Panel, ISelectedText
    {
        public event Action<string,SpellCheckAction> SpellWordChanged;
        public void ApplyExternalSpellingWord(string word,SpellCheckAction action)=>_uiTextBox?.ApplyExternalSpellingWord(word,action);
        private AdvancedTextBox _uiTextBox;
        private SimpleTextBox _simpleTextBox;
        private Color _inlineErrorBorderColor;

        internal Color InlineErrorBorderColor
        {
            get => _inlineErrorBorderColor;
            set
            {
                if (_inlineErrorBorderColor != value)
                {
                    _inlineErrorBorderColor = value;
                    UpdateBorderColor(ContainsFocus);
                }
            }
        }

        public SETextBox()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable |
                     ControlStyles.AllPaintingInWmPaint, true);

            BorderStyle = BorderStyle.None;
            Padding = new Padding(1);
            BackColor = SystemColors.WindowFrame;

            Initialize(Configuration.Settings.General.SubtitleTextBoxSyntaxColor, false);
        }

        public void Initialize(bool useSyntaxColoring, bool justTextBox)
        {
            if (useSyntaxColoring && !justTextBox)
            {
                if (_uiTextBox is null)
                {
                    _uiTextBox = new AdvancedTextBox();
                    _uiTextBox.SpellWordChanged+=(word,action)=>SpellWordChanged?.Invoke(word,action);
                    ConfigureTextBoxEvents(_uiTextBox);
                }

                _uiTextBox.BorderStyle = BorderStyle.None;
                _uiTextBox.Multiline = true;
                ConfigureTextBoxAppearance(_uiTextBox);
            }
            else
            {
                if (_simpleTextBox is null)
                {
                    _simpleTextBox = new SimpleTextBox();
                    _simpleTextBox.BorderStyle = BorderStyle.None;
                    _simpleTextBox.Multiline = true;
                    ConfigureTextBoxEvents(_simpleTextBox);
                    _simpleTextBox.VisibleChanged += SimpleTextBox_VisibleChanged;
                }

                if (justTextBox)
                {
                    _simpleTextBox.ForeColor = UiUtil.ForeColor;
                    _simpleTextBox.BackColor = UiUtil.BackColor;
                    BackColor = Color.DarkGray;
                }
                else
                {
                    ConfigureTextBoxAppearance(_simpleTextBox);
                }
            }
        }

        private void SimpleTextBox_VisibleChanged(object sender, EventArgs e)
        {
            Padding = new Padding(1);
            if (_inlineErrorBorderColor.IsEmpty)
            {
                BackColor = Color.DarkGray;
            }
            Invalidate();
        }

        private void UpdateBorderColor(bool focused)
        {
            BackColor = !_inlineErrorBorderColor.IsEmpty ? _inlineErrorBorderColor :
                focused ? SystemColors.Highlight : SystemColors.WindowFrame;
        }

        private void ConfigureTextBoxEvents(TextBoxBase textBox)
        {
            textBox.AccessibleName = AccessibleName;
            Controls.Add(textBox);
            textBox.Dock = DockStyle.Fill;
            textBox.Enter += (sender, args) => UpdateBorderColor(true);
            textBox.Leave += (sender, args) => UpdateBorderColor(false);
            textBox.TextChanged += (sender, args) => OnTextChanged(args);
            textBox.KeyDown += (sender, args) =>
            {
                var syncRtlCaret = textBox.RightToLeft == RightToLeft.Yes && textBox.SelectionLength != 0 &&
                    !args.Shift && (args.KeyCode == Keys.Left || args.KeyCode == Keys.Right);
                OnKeyDown(args);
                if (syncRtlCaret && !args.Handled)
                {
                    textBox.BeginInvoke(new Action(() =>
                    {
                        if (textBox.Focused && textBox.SelectionLength == 0) textBox.ScrollToCaret();
                    }));
                }
            };
            textBox.KeyPress += (sender,args)=>OnKeyPress(args);
            textBox.MouseClick += (sender, args) => OnMouseClick(args);
            textBox.Enter += (sender, args) => OnEnter(args);
            textBox.KeyUp += (sender, args) => OnKeyUp(args);
            textBox.Leave += (sender, args) => OnLeave(args);
            textBox.MouseMove += (sender, args) => OnMouseMove(args);
        }
        
        public void ConfigureTextBoxAppearance(Control textBox)
        {
            if (textBox == null)
            {
                return;
            }

            var gs = Configuration.Settings.General;
            var font = UiUtil.CreateSubtitleFont(gs.SubtitleFontName, gs.SubtitleTextBoxFontSize, gs.SubtitleTextBoxFontBold);
            TextBoxFont = font;
            textBox.Font = font;
            textBox.ForeColor = gs.SubtitleFontColor;
            textBox.BackColor = gs.SubtitleBackgroundColor;
        }

        public Font TextBoxFont
        {
            get
            {
                var activeTextBox = GetActiveTextBox();
                return activeTextBox != null ? activeTextBox.Font : Font;
            }
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.Font = value;
                }
            }
        }

        public override string Text
        {
            get => GetActiveTextBox()?.Text ?? string.Empty;
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.Text = value;
                }
            }
        }

        public int SelectionStart
        {
            get
            {
                if (_uiTextBox != null)
                {
                    return _uiTextBox.SelectionStart;
                }
                else if (_simpleTextBox != null)
                {
                    return _simpleTextBox.SelectionStart;
                }

                return 0;
            }
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.SelectionStart = value;
                }
            }
        }

        public int SelectionLength
        {
            get => GetActiveTextBox()?.SelectionLength ?? 0;
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.SelectionLength = value;
                }
            }
        }

        public bool HideSelection
        {
            get => GetActiveTextBox()?.HideSelection == true;
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.HideSelection = value;
                }
            }
        }

        public string SelectedText
        {
            get => GetActiveTextBox()?.SelectedText ?? string.Empty;
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.SelectedText = value;
                }
            }
        }

        public bool Multiline
        {
            get => GetActiveTextBox()?.Multiline == true;
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.Multiline = value;
                }
            }
        }

        public new bool Enabled
        {
            get => GetActiveTextBox()?.Enabled == true;
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.Enabled = value;
                }
            }
        }

        public RichTextBoxScrollBars ScrollBars
        {
            get
            {
                var tb = GetActiveTextBox();
                if (tb is AdvancedTextBox atb)
                {
                    return atb.ScrollBars;
                }

                if (tb is SimpleTextBox stb)
                {
                    switch (stb.ScrollBars)
                    {
                        case System.Windows.Forms.ScrollBars.Both:
                            return RichTextBoxScrollBars.Both;
                        case System.Windows.Forms.ScrollBars.Horizontal:
                            return RichTextBoxScrollBars.Horizontal;
                        case System.Windows.Forms.ScrollBars.Vertical:
                            return RichTextBoxScrollBars.Vertical;
                        default:
                            return RichTextBoxScrollBars.None;
                    }
                }

                return RichTextBoxScrollBars.None;
            }
            set
            {
                var tb = GetActiveTextBox();
                if (tb is SimpleTextBox stb)
                {
                    if (value == RichTextBoxScrollBars.Both || value == RichTextBoxScrollBars.ForcedBoth)
                    {
                        stb.ScrollBars = System.Windows.Forms.ScrollBars.Both;
                    }
                    else if (value == RichTextBoxScrollBars.Horizontal || value == RichTextBoxScrollBars.ForcedHorizontal)
                    {
                        stb.ScrollBars = System.Windows.Forms.ScrollBars.Horizontal;
                    }
                    else if (value == RichTextBoxScrollBars.Vertical || value == RichTextBoxScrollBars.ForcedVertical)
                    {
                        stb.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
                    }
                    else
                    {
                        stb.ScrollBars = System.Windows.Forms.ScrollBars.None;
                    }
                }
                else if (tb is AdvancedTextBox)
                {
                    // auto show/hide for rich text box just works
                }
            }
        }

        public override ContextMenuStrip ContextMenuStrip
        {
            get => GetActiveTextBox()?.ContextMenuStrip;
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.ContextMenuStrip = value;
                }
            }
        }

        public void SelectAll() => GetActiveTextBox()?.SelectAll();

        public void Select(int start, int length) => GetActiveTextBox()?.Select(start, length);

        public void Clear() => GetActiveTextBox()?.Clear();

        public void Undo() => GetActiveTextBox()?.Undo();

        public void ClearUndo() => GetActiveTextBox()?.ClearUndo();

        public void Copy() => GetActiveTextBox()?.Copy();

        public void Cut() => GetActiveTextBox()?.Cut();

        public void Paste() => GetActiveTextBox()?.Paste();

        public override bool Focused => GetActiveTextBox()?.Focused == true;

        internal Func<bool> PrepareFocus { get; set; }

        public new void Focus()
        {
            if (PrepareFocus?.Invoke() != false)
            {
                GetActiveTextBox()?.Focus();
            }
        }

        internal int GetCharacterAt(Point location)
        {
            var textBox = GetActiveTextBox();
            return textBox.GetCharIndexFromPosition(textBox.PointToClient(PointToScreen(location)));
        }

        #region LiveSpellCheck

        public int CurrentLineIndex
        {
            get
            {
                if (_uiTextBox != null)
                {
                    return _uiTextBox.CurrentLineIndex;
                }

                return 0;
            }
            set
            {
                if (_uiTextBox != null)
                {
                    _uiTextBox.CurrentLineIndex = value;
                }
            }
        }

        public string CurrentLanguage
        {
            get
            {
                if (_uiTextBox != null)
                {
                    return _uiTextBox.CurrentLanguage;
                }

                return string.Empty;
            }
            set
            {
                if (_uiTextBox != null)
                {
                    _uiTextBox.CurrentLanguage = value;
                }
            }
        }

        public bool LanguageChanged
        {
            get
            {
                if (_uiTextBox != null)
                {
                    return _uiTextBox.LanguageChanged;
                }

                return false;
            }
            set
            {
                if (_uiTextBox != null)
                {
                    _uiTextBox.LanguageChanged = value;
                }
            }
        }

        public bool IsWrongWord
        {
            get
            {
                if (_uiTextBox != null)
                {
                    return _uiTextBox.IsWrongWord;
                }

                return false;
            }
            set
            {
                if (_uiTextBox != null)
                {
                    _uiTextBox.IsWrongWord = value;
                }
            }
        }

        public bool IsSpellCheckerInitialized
        {
            get
            {
                if (_uiTextBox != null)
                {
                    return _uiTextBox.IsSpellCheckerInitialized;
                }

                return false;
            }
            set
            {
                if (_uiTextBox != null)
                {
                    _uiTextBox.IsSpellCheckerInitialized = value;
                }
            }
        }

        public bool IsDictionaryDownloaded
        {
            get
            {
                if (_uiTextBox != null)
                {
                    return _uiTextBox.IsDictionaryDownloaded;
                }

                return true;
            }
            set
            {
                if (_uiTextBox != null)
                {
                    _uiTextBox.IsDictionaryDownloaded = value;
                }
            }
        }

        public bool IsSpellCheckRequested
        {
            get
            {
                if (_uiTextBox != null)
                {
                    return _uiTextBox.IsSpellCheckRequested;
                }

                return false;
            }
            set
            {
                if (_uiTextBox != null)
                {
                    _uiTextBox.IsSpellCheckRequested = value;
                }
            }
        }

        public int MaxLength
        {
            get
            {
                var tb = GetActiveTextBox();
                return tb?.MaxLength ?? 0;
            }
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.MaxLength = value;
                }
            }
        }

        public bool UseSystemPasswordChar
        {
            get
            {
                if (GetActiveTextBox() is SimpleTextBox advancedTextBox)
                {
                    return advancedTextBox.UseSystemPasswordChar;
                }

                return false;
            }
            set
            {
                if (GetActiveTextBox() is SimpleTextBox stb)
                {
                    stb.UseSystemPasswordChar = value;
                }
            }
        }

        public bool ReadOnly
        {
            get => GetActiveTextBox()?.ReadOnly == true;
            set
            {
                var tb = GetActiveTextBox();
                if (tb != null)
                {
                    tb.ReadOnly = value;
                }
            }
        }

        public string[] Lines => GetActiveTextBox()?.Lines ?? Array.Empty<string>();

        public void CheckForLanguageChange(Subtitle subtitle)
        {
            _uiTextBox?.CheckForLanguageChange(subtitle);
        }

        public void InitializeLiveSpellCheck(Subtitle subtitle, int lineNumber)
        {
            _uiTextBox?.InitializeLiveSpellCheck(subtitle, lineNumber);
        }

        public void DisposeHunspellAndDictionaries() => _uiTextBox?.DisposeHunspellAndDictionaries();

        public void AddSuggestionsToMenu() => _uiTextBox?.AddSuggestionsToMenu();

        public void DoAction(SpellCheckAction action) => _uiTextBox?.DoAction(action);

        #endregion

        public void SetDarkTheme()
        {
            var activeTextBox = GetActiveTextBox();
            if (activeTextBox == null)
            {
                return;
            }

            activeTextBox.BackColor = DarkTheme.BackColor;
            activeTextBox.ForeColor = DarkTheme.ForeColor;
            activeTextBox.HandleCreated += SeTextBoxBoxHandleCreated;
            DarkTheme.SetWindowThemeDark(activeTextBox);
            DarkTheme.SetWindowThemeDark(this);
        }

        public void UndoDarkTheme()
        {
            var textBox = GetActiveTextBox();
            if (textBox == null)
            {
                return;
            }

            textBox.BackColor = SystemColors.Window;
            textBox.ForeColor = DefaultForeColor;
            textBox.HandleCreated -= SeTextBoxBoxHandleCreated;
            DarkTheme.SetWindowThemeNormal(this);
        }

        private static void SeTextBoxBoxHandleCreated(object sender, EventArgs e) => DarkTheme.SetWindowThemeDark((Control)sender);

        public void ScrollToCaret() => GetActiveTextBox()?.ScrollToCaret();

        private TextBoxBase GetActiveTextBox()
        {
            if (_uiTextBox != null)
            {
                return _uiTextBox;
            }

            return _simpleTextBox;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _uiTextBox?.Dispose();
                _simpleTextBox?.Dispose();
                _uiTextBox = null;
                _simpleTextBox = null;
            }

            base.Dispose(disposing);
        }
    }
}
