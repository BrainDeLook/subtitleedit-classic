using System;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private SplitterPanel _classicOriginalEditPanel;
        private Splitter _classicAboveEditSplitter;
        private int _classicAboveEditHeight;
        private Panel _classicInlinePlaceholder;
        private SETextBox _classicInlineEditor;
        private int _classicInlineIndex = -1;
        private Timer _classicGridFocusTimer;
        private Point _classicClickPoint;
        private int _classicClickedIndex;
        private bool _classicClickOnText;
        private bool _classicClickOnOriginal;

        private bool IsClassicInlineEditing => _classicEditor55.SubtitleEditBoxPosition == ClassicSubtitleEditBoxPosition.Inline;

        private void InitializeClassicTextEditor()
        {
            _classicGridFocusTimer = new Timer(components) { Interval = SystemInformation.DoubleClickTime };
            _classicGridFocusTimer.Tick += (_, _) =>
            {
                _classicGridFocusTimer.Stop();
                if (!SubtitleListview1.Focused || SubtitleListview1.SelectedIndices.Count != 1 ||
                    SubtitleListview1.SelectedIndices[0] != _classicClickedIndex)
                {
                    return;
                }

                var editor = _classicClickOnOriginal ? textBoxListViewTextOriginal : textBoxListViewText;
                editor.Focus();
                if (_classicClickOnText && _classicInlineIndex == _classicClickedIndex)
                {
                    var point = editor.PointToClient(SubtitleListview1.PointToScreen(_classicClickPoint));
                    editor.SelectionStart = editor.GetCharacterAt(point);
                    editor.SelectionLength = 0;
                }
            };

            Deactivate += (_, _) => _classicGridFocusTimer.Stop();

            textBoxListViewText.PrepareFocus = PrepareClassicInlineEditor;
            textBoxListViewTextOriginal.PrepareFocus = () => PrepareClassicInlineEditor(textBoxListViewTextOriginal);
            foreach (var editor in new[] { textBoxListViewText, textBoxListViewTextOriginal })
            {
                editor.TextChanged += (_, _) => UpdateClassicInlineEditor();
                editor.Leave += (_, _) =>
                {
                    if (_classicInlineEditor == editor && IsHandleCreated)
                    {
                        BeginInvoke(new Action(() =>
                        {
                            if (_classicInlineEditor == editor && !editor.Focused && ContainsFocus)
                            {
                                CloseClassicInlineEditor();
                            }
                        }));
                    }
                };
            }
            SubtitleListview1.SelectedIndexChanged += (_, _) => UpdateClassicInlineEditor();
            SubtitleListview1.ViewportScrolled += (_, _) => UpdateClassicInlineEditor();
            SubtitleListview1.SizeChanged += (_, _) => UpdateClassicInlineEditor();
            SubtitleListview1.ColumnWidthChanged += (_, _) => UpdateClassicInlineEditor();
            SubtitleListview1.ColumnReordered += (_, _) =>
            {
                if (!IsHandleCreated)
                {
                    return;
                }

                BeginInvoke(new Action(() =>
                {
                    MainResize();
                    UpdateClassicInlineEditor();
                }));
            };
        }

        private void ScheduleClassicGridFocus(MouseEventArgs args)
        {
            if (args.Button != MouseButtons.Left || args.Clicks != 1 || ModifierKeys != Keys.None ||
                SubtitleListview1.SelectedIndices.Count != 1 ||
                (!_classicEditor55.FocusTextOnSingleClick && !IsClassicInlineEditing))
            {
                return;
            }

            var hit = SubtitleListview1.HitTest(args.Location);
            if (hit.Item == null || hit.Item.Index != SubtitleListview1.SelectedIndices[0])
            {
                return;
            }

            var textIndex = SubtitleListview1.ColumnIndexText;
            var originalIndex = SubtitleListview1.ColumnIndexTextOriginal;
            _classicClickOnOriginal = IsClassicInlineEditing && CanClassicEditOriginal && originalIndex >= 0 &&
                                      hit.Item.SubItems[originalIndex] == hit.SubItem && textBoxListViewTextOriginal.Enabled &&
                                      !textBoxListViewTextOriginal.ReadOnly;
            _classicClickOnText = _classicClickOnOriginal ||
                IsClassicInlineEditing && textIndex >= 0 && hit.Item.SubItems[textIndex] == hit.SubItem;
            if (_classicClickOnText || _classicEditor55.FocusTextOnSingleClick)
            {
                _classicClickPoint = args.Location;
                _classicClickedIndex = hit.Item.Index;
                _classicGridFocusTimer.Start();
            }
        }

        private bool PrepareClassicInlineEditor() => PrepareClassicInlineEditor(textBoxListViewText);

        private bool PrepareClassicInlineEditor(SETextBox editor)
        {
            if (!IsClassicInlineEditing)
            {
                return true;
            }

            if (InSourceView || !SubtitleListview1.Visible || SubtitleListview1.SelectedIndices.Count != 1)
            {
                return false;
            }

            var original = editor == textBoxListViewTextOriginal;
            var index = SubtitleListview1.SelectedIndices[0];
            if (index != _subtitleListViewIndex || index >= _subtitle.Paragraphs.Count)
            {
                return false;
            }

            SubtitleListview1.Items[index].EnsureVisible();
            if (original && (!CanClassicEditOriginal || editor.ReadOnly || !editor.Enabled))
            {
                return true;
            }

            var cell = SubtitleListview1.GetVisibleTextCell(index, original);
            if (cell.Width < 10 || cell.Height < 5)
            {
                return false;
            }

            if (_classicInlineEditor != editor)
            {
                CloseClassicInlineEditor();
                _classicInlinePlaceholder = new Panel
                {
                    Bounds = editor.Bounds,
                    Anchor = editor.Anchor,
                    Visible = false,
                };
                groupBoxEdit.Controls.Add(_classicInlinePlaceholder);
                _classicInlineIndex = index;
                _classicInlineEditor = editor;
                editor.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                // Keep the text control out of the list's native mirrored window. The
                // editor already carries the direction of the selected subtitle column.
                var host = SubtitleListview1.RightToLeftLayout ? SubtitleListview1.Parent : SubtitleListview1;
                host.Controls.Add(editor);
            }

            PositionClassicInlineEditor(cell);
            UpdateClassicInlineErrorBorder();
            editor.Show();
            editor.BringToFront();
            return true;
        }

        private void PositionClassicInlineEditor(Rectangle cell)
        {
            var editHeight = Math.Max(cell.Height, _classicInlineEditor.TextBoxFont.Height *
                Math.Min(4, _classicInlineEditor.Lines.Length) + 4);
            cell.Height = Math.Min(editHeight, SubtitleListview1.ClientSize.Height - cell.Top);
            if (_classicInlineEditor.Parent != SubtitleListview1)
            {
                var host = _classicInlineEditor.Parent;
                var first = host.PointToClient(SubtitleListview1.PointToScreen(cell.Location));
                var last = host.PointToClient(SubtitleListview1.PointToScreen(new Point(cell.Right, cell.Bottom)));
                cell = Rectangle.FromLTRB(Math.Min(first.X, last.X), Math.Min(first.Y, last.Y),
                    Math.Max(first.X, last.X), Math.Max(first.Y, last.Y));
            }
            if (_classicInlineEditor.Bounds != cell)
            {
                _classicInlineEditor.Bounds = cell;
            }
        }

        private void UpdateClassicInlineErrorBorder()
        {
            if (_classicInlineEditor != textBoxListViewText)
            {
                return;
            }

            var cue = _subtitle.Paragraphs[_classicInlineIndex];
            SubtitleListview1.SyntaxColorLine(_subtitle.Paragraphs, _classicInlineIndex, cue);
            var cell = SubtitleListview1.Items[_classicInlineIndex].SubItems[SubtitleListview1.ColumnIndexText];
            var color = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
            _classicInlineEditor.InlineErrorBorderColor = SubtitleListview1.UseSyntaxColoring && cell.BackColor == color
                ? Color.FromArgb(255, color)
                : Color.Empty;
        }

        private void UpdateClassicInlineEditor()
        {
            if (_classicInlineIndex < 0) return;

            if (SubtitleListview1.SelectedIndices.Count != 1 || SubtitleListview1.SelectedIndices[0] != _classicInlineIndex)
            {
                CloseClassicInlineEditor();
                return;
            }

            var cell = SubtitleListview1.GetVisibleTextCell(_classicInlineIndex, _classicInlineEditor == textBoxListViewTextOriginal);
            if (cell.Width < 10 || cell.Height < 5)
            {
                CloseClassicInlineEditor();
            }
            else
            {
                PositionClassicInlineEditor(cell);
            }
        }

        private void CloseClassicInlineEditor()
        {
            if (_classicInlineIndex < 0 || Disposing || IsDisposed) return;

            _classicInlineIndex = -1;
            var editor = _classicInlineEditor;
            _classicInlineEditor = null;
            editor.InlineErrorBorderColor = Color.Empty;
            editor.Hide();
            groupBoxEdit.Controls.Add(editor);
            editor.Anchor = _classicInlinePlaceholder.Anchor;
            editor.Bounds = _classicInlinePlaceholder.Bounds;
            _classicInlinePlaceholder.Dispose();
            _classicInlinePlaceholder = null;
            editor.Visible = editor == textBoxListViewTextOriginal ? _isOriginalActive : !IsClassicInlineEditing;
        }

        private void ApplyClassicTextEditorPlacement()
        {
            CloseClassicInlineEditor();
            RestoreClassicBelowEditBox();
            textBoxListViewText.Visible = !IsClassicInlineEditing;

            if (_classicEditor55.SubtitleEditBoxPosition != ClassicSubtitleEditBoxPosition.Above ||
                !(groupBoxEdit.Parent is SplitterPanel currentPanel) ||
                !(SubtitleListview1.Parent is SplitterPanel gridPanel))
            {
                return;
            }

            var container = (SplitContainer)currentPanel.Parent;
            _classicOriginalEditPanel = currentPanel;
            _classicAboveEditHeight = Math.Max(LayoutManager.EditTextPanelMinimumHeight,
                _classicAboveEditHeight > 0 ? _classicAboveEditHeight : groupBoxEdit.Height);
            _classicAboveEditSplitter = new Splitter
            {
                Dock = DockStyle.Top, Height = 4, MinSize = 105, MinExtra = 50,
                AccessibleName = ClassicEditor55Settings.L("Высота поля текста", "Subtitle text box height"),
            };
            _classicAboveEditSplitter.SplitterMoved += (_, _) =>
            {
                _classicAboveEditHeight = groupBoxEdit.Height;
                MainResize();
            };

            gridPanel.SuspendLayout();
            groupBoxEdit.Dock = DockStyle.Top;
            gridPanel.Controls.Add(groupBoxEdit);
            gridPanel.Controls.Add(_classicAboveEditSplitter);
            _classicAboveEditSplitter.SendToBack();
            groupBoxEdit.SendToBack();
            if (currentPanel == container.Panel1) container.Panel1Collapsed = true;
            else container.Panel2Collapsed = true;
            groupBoxEdit.Height = _classicAboveEditHeight;
            gridPanel.ResumeLayout();
        }

        private void RestoreClassicBelowEditBox()
        {
            if (_classicOriginalEditPanel == null) return;

            var panel = _classicOriginalEditPanel;
            _classicOriginalEditPanel = null;
            var container = (SplitContainer)panel.Parent;
            _classicAboveEditSplitter.Dispose();
            _classicAboveEditSplitter = null;
            panel.Controls.Add(groupBoxEdit);
            groupBoxEdit.Dock = DockStyle.Fill;
            if (panel == container.Panel1) container.Panel1Collapsed = false;
            else container.Panel2Collapsed = false;
        }
    }
}
