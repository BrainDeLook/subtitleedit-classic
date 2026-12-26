using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Enums;
using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Controls.Interfaces;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Logic
{
    public class FindReplaceDialogHelper
    {
        private Regex _regEx;
        private Regex _wholeWordRegex;
        private Regex _reverseWholeWordRegex;
        private ReplaceType _findReplaceType;
        private string _rawFindText = string.Empty;
        private string _searchText = string.Empty;

        public bool Success { get; set; }
        public ReplaceType FindReplaceType
        {
            get => _findReplaceType;
            set
            {
                _findReplaceType = value;
                PrepareFindText();
            }
        }
        public int SelectedLineIndex { get; set; }
        public int SelectedPosition { get; set; }
        public int ReplaceFromPosition { get; set; }
        public int StartLineIndex { get; set; }
        public string StartFindText { get; set; }
        public bool MatchInOriginal { get; set; }
        public bool InProgress { get; set; }

        public int FindTextLength { get; set; }

        public string FindText
        {
            get => _searchText;
            set
            {
                _rawFindText = value;
                PrepareFindText();
            }
        }

        public string ReplaceText { get; }

        public FindReplaceDialogHelper(ReplaceType findType, string findText, Regex regEx, string replaceText, int startLineIndex)
        {
            FindReplaceType = findType;
            FindText = findText;

            if (!string.IsNullOrEmpty(replaceText) && findText != FindText)
            {
                if (char.IsWhiteSpace(findText[0]))
                {
                    replaceText = replaceText.TrimStart();
                }

                if (char.IsWhiteSpace(findText[findText.Length - 1]))
                {
                    replaceText = replaceText.TrimEnd();
                }
            }

            ReplaceText = replaceText == null ? null : RegexUtils.FixNewLine(replaceText);
            _regEx = regEx;
            StartLineIndex = startLineIndex;
            if (StartLineIndex == 0)
            {
                StartFindText = FindText;
            }

            MatchInOriginal = false;
        }

        private void PrepareFindText()
        {
            _wholeWordRegex = null;
            _reverseWholeWordRegex = null;
            _searchText = _rawFindText;
            if (FindReplaceType.WholeWord && FindReplaceType.FindType != FindType.RegEx && _searchText.Length > 0)
            {
                var trimmed = _searchText.Trim();
                if (trimmed.Length > 0)
                {
                    _searchText = trimmed;
                }

                var options = RegexOptions.CultureInvariant;
                if (FindReplaceType.FindType == FindType.Normal)
                {
                    options |= RegexOptions.IgnoreCase;
                }

                _wholeWordRegex = new Regex(RegexUtils.BuildWholeWordPattern(_searchText), options);
            }

            FindTextLength = _searchText.Length;
        }

        public bool Find(Subtitle subtitle, Subtitle originalSubtitle, int startIndex, int startPosition = 0)
        {
            return FindNext(subtitle, originalSubtitle, startIndex, startPosition, Configuration.Settings.General.AllowEditOfOriginalSubtitle);
        }

        public bool Find(TextBox textBox, int startIndex)
        {
            return FindNext(textBox.Text, startIndex);
        }

        private int FindPositionInText(string text, int startIndex)
        {
            if (startIndex >= text.Length && !(FindReplaceType.FindType == FindType.RegEx && startIndex == 0))
            {
                return -1;
            }

            if (FindReplaceType.FindType == FindType.CaseSensitive || FindReplaceType.FindType == FindType.Normal)
            {
                if (FindText.Length == 0)
                {
                    return -1;
                }

                FindTextLength = FindText.Length;
                if (_wholeWordRegex != null)
                {
                    var wholeWordMatch = _wholeWordRegex.Match(text, startIndex);
                    return wholeWordMatch.Success ? wholeWordMatch.Index : -1;
                }

                return text.IndexOf(FindText, startIndex, GetComparison());
            }


            Match match;
            try
            {
                if (_regEx == null)
                {
                    _regEx = new Regex(FindText, RegexOptions.None, TimeSpan.FromSeconds(5));
                }

                match = _regEx.Match(text, startIndex);
            }
            catch (RegexMatchTimeoutException exception)
            {
                MessageBox.Show(exception.Message + Environment.NewLine +
                                Environment.NewLine +
                                "Input: " + exception.Input);
                return -1;
            }

            if (match.Success)
            {
                var groupName = RegexUtils.GetRegExGroup(FindText);
                if (groupName != null && match.Groups[groupName] != null && match.Groups[groupName].Success)
                {
                    FindTextLength = match.Groups[groupName].Length;
                    return match.Groups[groupName].Index;
                }
                FindTextLength = match.Length;
                return match.Index;
            }

            return -1;
        }

        public bool FindNext(Subtitle subtitle, Subtitle originalSubtitle, int startIndex, int position, bool allowEditOfOriginalSubtitle)
        {
            Success = false;
            var index = 0;
            if (position < 0)
            {
                position = 0;
            }

            var first = true;
            foreach (var p in subtitle.Paragraphs)
            {
                if (index >= startIndex)
                {
                    if (!first)
                    {
                        position = 0;
                        MatchInOriginal = false;
                    }

                    int pos;
                    if (!MatchInOriginal && FindReplaceType.SearchTranslation)
                    {
                        pos = FindPositionInText(p.Text, position);
                        if (pos >= 0)
                        {
                            MatchInOriginal = false;
                            SelectedLineIndex = index;
                            SelectedPosition = pos;
                            ReplaceFromPosition = pos;
                            Success = true;
                            return true;
                        }
                        position = 0;

                        if (index < subtitle.Paragraphs.Count - 1)
                        {
                            MatchInOriginal = false;
                        }
                    }

                    if (originalSubtitle != null && allowEditOfOriginalSubtitle && FindReplaceType.SearchOriginal)
                    {
                        var o = Utilities.GetOriginalParagraph(index, p, originalSubtitle.Paragraphs);
                        if (o != null)
                        {
                            pos = FindPositionInText(o.Text, position);
                            if (pos >= 0)
                            {
                                MatchInOriginal = true;
                                SelectedLineIndex = index;
                                SelectedPosition = pos;
                                ReplaceFromPosition = pos;
                                Success = true;
                                return true;
                            }
                        }
                    }

                    first = false;
                }

                index++;
            }

            return false;
        }

        public bool FindPrevious(Subtitle subtitle, Subtitle originalSubtitle, int startIndex, int position, bool allowEditOfOriginalSubtitle)
        {
            Success = false;
            var row = Math.Min(startIndex, subtitle.Paragraphs.Count - 1);
            for (var index = row; index >= 0; index--)
            {
                var cue = subtitle.Paragraphs[index];
                if (allowEditOfOriginalSubtitle && originalSubtitle != null && FindReplaceType.SearchOriginal &&
                    (index != row || MatchInOriginal || !FindReplaceType.SearchTranslation))
                {
                    var original = Utilities.GetOriginalParagraph(index, cue, originalSubtitle.Paragraphs);
                    if (original != null && FindLastPositionInText(original.Text, index == row ? position : original.Text.Length, index, true))
                    {
                        return true;
                    }
                }

                if (FindReplaceType.SearchTranslation && FindLastPositionInText(cue.Text,
                    index == row && !MatchInOriginal ? position : cue.Text.Length, index, false))
                {
                    return true;
                }
            }

            return false;
        }

        private bool FindLastPositionInText(string text, int limit, int row, bool original)
        {
            var last = -1;
            var length = 0;
            var next = 0;
            while (next <= limit && next <= text.Length)
            {
                var match = FindPositionInText(text, next);
                if (match < 0 || match > limit)
                {
                    break;
                }

                last = match;
                length = FindTextLength;
                next = match + Math.Max(1, length);
            }

            if (last < 0)
            {
                return false;
            }

            FindTextLength = length;
            SelectedLineIndex = row;
            SelectedPosition = ReplaceFromPosition = last;
            MatchInOriginal = original;
            return Success = true;
        }

        public static ContextMenuStrip GetRegExContextMenu(ISelectedText textBox)
        {
            var cm = new ContextMenuStrip();
            var l = LanguageSettings.Current.RegularExpressionContextMenu;
            cm.Items.Add(l.WordBoundary, null, delegate { textBox.SelectedText = "\\b"; });
            cm.Items.Add(l.NonWordBoundary, null, delegate { textBox.SelectedText = "\\B"; });
            cm.Items.Add(l.NewLine, null, delegate { textBox.SelectedText = "\\r\\n"; });
            cm.Items.Add(l.AnyDigit, null, delegate { textBox.SelectedText = "\\d"; });
            cm.Items.Add(l.NonDigit, null, delegate { textBox.SelectedText = "\\D"; });
            cm.Items.Add(l.AnyCharacter, null, delegate { textBox.SelectedText = "."; });
            cm.Items.Add(l.AnyWhitespace, null, delegate { textBox.SelectedText = "\\s"; });
            cm.Items.Add(l.NonSpaceCharacter, null, delegate { textBox.SelectedText = "\\S"; });
            cm.Items.Add(l.ZeroOrMore, null, delegate { textBox.SelectedText = "*"; });
            cm.Items.Add(l.OneOrMore, null, delegate { textBox.SelectedText = "+"; });
            cm.Items.Add(l.InCharacterGroup, null, delegate { textBox.SelectedText = "[test]"; });
            cm.Items.Add(l.NotInCharacterGroup, null, delegate { textBox.SelectedText = "[^test]"; });

            if (Configuration.Settings.General.UseDarkTheme)
            {
                DarkTheme.SetDarkTheme(cm);
            }

            return cm;
        }

        public static ContextMenuStrip GetReplaceTextContextMenu(TextBox textBox)
        {
            var cm = new ContextMenuStrip();
            cm.Items.Add(LanguageSettings.Current.RegularExpressionContextMenu.NewLineShort, null, delegate { textBox.SelectedText = "\\n"; });
            return cm;
        }

        public static ContextMenuStrip GetReplaceTextContextMenu(SETextBox textBox)
        {
            var cm = new ContextMenuStrip();
            cm.Items.Add(LanguageSettings.Current.RegularExpressionContextMenu.NewLineShort, null, delegate { textBox.SelectedText = "\\n"; });
            return cm;
        }

        public bool FindNext(string text, int startIndex)
        {
            Success = false;
            startIndex++;
            if (startIndex < text.Length)
            {
                if (FindReplaceType.FindType == FindType.RegEx)
                {
                    var match = _regEx.Match(text, startIndex);
                    if (match.Success)
                    {
                        var groupName = RegexUtils.GetRegExGroup(FindText);
                        if (groupName != null && match.Groups[groupName] != null && match.Groups[groupName].Success)
                        {
                            FindTextLength = match.Groups[groupName].Length;
                            SelectedLineIndex = match.Groups[groupName].Index;
                        }
                        else
                        {
                            FindTextLength = match.Length;
                            SelectedLineIndex = match.Index;
                        }
                        Success = true;
                    }
                    return match.Success;
                }

                var pos = FindPositionInText(text, startIndex);
                if (pos >= 0)
                {
                    SelectedLineIndex = pos;
                    return Success = true;
                }
            }

            return false;
        }

        public bool FindPrevious(string text, int startIndex)
        {
            Success = false;
            if (startIndex > 0 && startIndex <= text.Length)
            {
                if (FindReplaceType.FindType == FindType.RegEx)
                {
                    var matches = _regEx.Matches(text.Substring(0, startIndex));
                    if (matches.Count > 0)
                    {
                        string groupName = RegexUtils.GetRegExGroup(FindText);
                        var last = matches[matches.Count - 1];
                        if (groupName != null && last.Groups[groupName] != null && last.Groups[groupName].Success)
                        {
                            FindTextLength = last.Groups[groupName].Length;
                            SelectedLineIndex = last.Groups[groupName].Index;
                        }
                        else
                        {
                            FindTextLength = last.Length;
                            SelectedLineIndex = last.Index;
                        }
                        Success = true;
                    }

                    return Success;
                }

                if (FindText.Length == 0)
                {
                    return false;
                }

                int pos;
                if (_wholeWordRegex != null)
                {
                    _reverseWholeWordRegex = _reverseWholeWordRegex ?? new Regex(
                        _wholeWordRegex.ToString(), _wholeWordRegex.Options | RegexOptions.RightToLeft);
                    var match = _reverseWholeWordRegex.Match(text, startIndex);
                    pos = match.Success ? match.Index : -1;
                }
                else
                {
                    pos = text.LastIndexOf(FindText, startIndex - 1, GetComparison());
                }

                if (pos >= 0)
                {
                    FindTextLength = FindText.Length;
                    SelectedLineIndex = pos;
                    return Success = true;
                }
            }

            return false;
        }


        public int FindCount(Subtitle subtitle, bool wholeWord)
        {
            var count = 0;
            //  validate pattern if find type is regex
            if (FindReplaceType.FindType == FindType.RegEx)
            {
                var findText = RegexUtils.FixNewLine(FindText);
                if (!RegexUtils.IsValidRegex(findText))
                {
                    MessageBox.Show(LanguageSettings.Current.General.RegularExpressionIsNotValid);
                    return count;
                }
                _regEx = new Regex(findText, RegexOptions.None, TimeSpan.FromSeconds(5));
            }
            var comparison = GetComparison();
            foreach (var p in subtitle.Paragraphs)
            {
                if (FindReplaceType.FindType == FindType.RegEx)
                {
                    try
                    {
                        count += _regEx.Matches(p.Text).Count;
                    }
                    catch (RegexMatchTimeoutException exception)
                    {
                        MessageBox.Show(exception.Message + Environment.NewLine +
                                        Environment.NewLine +
                                        "Input: " + exception.Input);
                        return count;
                    }
                }
                else
                {
                    if (p.Text.Length < FindText.Length)
                    {
                        continue;
                    }
                    count += wholeWord && _wholeWordRegex != null
                        ? _wholeWordRegex.Matches(p.Text).Count
                        : GetLiteralCount(p.Text, FindText, comparison);
                }
            }
            return count;
        }

        private static int GetLiteralCount(string text, string pattern, StringComparison comparison)
        {
            if (pattern.Length == 0)
            {
                return 0;
            }

            var idx = text.IndexOf(pattern, comparison);
            var count = 0;
            while (idx >= 0)
            {
                count++;
                idx = text.IndexOf(pattern, idx + pattern.Length, comparison);
            }
            return count;
        }

        private StringComparison GetComparison() => FindReplaceType.FindType == FindType.Normal ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        public void SetRegex(Regex regex)
        {
            _regEx = regex;
        }
    }
}
