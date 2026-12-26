using Nikse.SubtitleEdit.Logic;
using System;
using System.Drawing;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class GoToLine : Form
    {
        private int _max;
        private int _min;
        private int _lineNumber;

        public GoToLine()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            Text = LanguageSettings.Current.GoToLine.Title;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        public int LineNumber => _lineNumber;

        public void Initialize(ListView list)
        {
            var current = list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] + 1 : 1;
            if (list is SubtitleListView subtitles)
            {
                Initialize(1, list.Items.Count, current, index =>
                {
                    var cells = list.Items[index].SubItems;
                    var start = subtitles.ColumnIndexStart;
                    var text = subtitles.ColumnIndexText;
                    return (start >= 0 && start < cells.Count ? cells[start].Text : string.Empty,
                        text >= 0 && text < cells.Count ? cells[text].Text : string.Empty);
                });
                return;
            }

            Initialize(1, list.Items.Count, current, index =>
            {
                var cells = list.Items[index].SubItems;
                var values = new string[cells.Count];
                for (var i = 0; i < cells.Count; i++)
                {
                    values[i] = cells[i].Text;
                }
                return (string.Empty, string.Join("  ", values));
            });
        }

        public void Initialize(int min, int max, int current = 1, Func<int, (string Time, string Text)> preview = null)
        {
            _min = min;
            _max = max;
            labelGoToLine.Text = string.Format(Text + " ({0} - {1})", min, max);
            buttonOK.Enabled = max >= min;
            if (preview != null)
            {
                var space = Font.Height + 4;
                ClientSize = new Size(Math.Max(ClientSize.Width, 30 * Font.Height), ClientSize.Height + 3 * space);
                var time = new Label { Name = "previewTime", UseMnemonic = false, AutoEllipsis = true };
                var text = new Label { Name = "previewText", UseMnemonic = false, AutoEllipsis = true };
                time.SetBounds(textBox1.Left, textBox1.Bottom + 6, ClientSize.Width - 2 * textBox1.Left, space);
                text.SetBounds(time.Left, time.Bottom, time.Width, 2 * space);
                Controls.AddRange(new Control[] { time, text });
                textBox1.TextChanged += (_, __) =>
                {
                    var valid = int.TryParse(textBox1.Text, out var n) && n >= min && n <= max;
                    var row = valid ? preview(n - min) : (string.Empty, string.Empty);
                    time.Text = row.Item1;
                    text.Text = string.Join(" ", HtmlUtil.RemoveHtmlTags(row.Item2, true).SplitToLines());
                };
            }

            textBox1.Text = max < min ? string.Empty : (current >= min && current <= max ? current : min).ToString();
            textBox1.SelectAll();
        }

        private void FormGoToLine_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void TextBox1KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Validate(textBox1.Text);
            }
            else
            {
                if (e.KeyCode == Keys.D0 ||
                    e.KeyCode == Keys.D1 ||
                    e.KeyCode == Keys.D2 ||
                    e.KeyCode == Keys.D3 ||
                    e.KeyCode == Keys.D4 ||
                    e.KeyCode == Keys.D5 ||
                    e.KeyCode == Keys.D6 ||
                    e.KeyCode == Keys.D7 ||
                    e.KeyCode == Keys.D8 ||
                    e.KeyCode == Keys.D9 ||
                    e.KeyCode == Keys.Delete ||
                    e.KeyCode == Keys.Left ||
                    e.KeyCode == Keys.Right ||
                    e.KeyCode == Keys.Back ||
                    e.KeyCode == Keys.Home ||
                    e.KeyCode == Keys.End ||
                    e.KeyValue >= 96 && e.KeyValue <= 105)
                {
                }
                else if (e.KeyData == (Keys.Control | Keys.V) && Clipboard.GetText(TextDataFormat.UnicodeText).Length > 0)
                {
                    string p = Clipboard.GetText(TextDataFormat.UnicodeText);
                    if (!int.TryParse(p, out _))
                    {
                        e.SuppressKeyPress = true;
                    }
                }
                else if (e.Modifiers != Keys.Control && e.Modifiers != Keys.Alt)
                {
                    e.SuppressKeyPress = true;
                }
            }
        }

        private void ButtonOkClick(object sender, EventArgs e)
        {
            Validate(textBox1.Text);
        }

        private void ButtonCancelClick(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void Validate(string inp)
        {
            if (int.TryParse(inp, out _lineNumber) && _lineNumber >= _min && _min <= _max)
            {
                _lineNumber = Math.Min(_max, _lineNumber);
                DialogResult = DialogResult.OK;
            }
            else
            {
                MessageBox.Show(string.Format(LanguageSettings.Current.GoToLine.XIsNotAValidNumber, textBox1.Text));
            }
        }
    }
}
