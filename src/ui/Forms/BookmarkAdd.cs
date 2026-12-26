using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System.Drawing;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class BookmarkAdd : PositionAndSizeForm
    {
        private readonly ComboBox _color = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        public int BookmarkColor => _color.SelectedIndex;

        public BookmarkAdd(Paragraph p)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            Text = p?.Bookmark == null ? LanguageSettings.Current.Bookmarks.AddBookmark : LanguageSettings.Current.Bookmarks.EditBookmark;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            textBoxBookmarkComment.Text = p?.Bookmark;
            textBoxBookmarkComment.AcceptsReturn = true;
            ClientSize = new System.Drawing.Size(ClientSize.Width, ClientSize.Height + 35);
            _color.SetBounds(13, buttonOK.Top, 210, 23);
            _color.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            var colors = ClassicEditor55Settings.Load().BookmarkColors;
            _color.Name = "bookmarkColor";
            _color.AccessibleName = ClassicEditor55Settings.L("Цвет закладки", "Bookmark color");
            _color.DrawMode = DrawMode.OwnerDrawFixed;
            for (var index = 0; index < colors.Length; index++)
            {
                _color.Items.Add(_color.AccessibleName + " " + (index + 1));
            }

            _color.DrawItem += (_, args) =>
            {
                args.DrawBackground();
                if (args.Index < 0)
                {
                    return;
                }

                var sample = new Rectangle(args.Bounds.Left + 4, args.Bounds.Top + 2, 14, args.Bounds.Height - 4);
                using var brush = new SolidBrush(Color.FromArgb(colors[args.Index]));
                args.Graphics.FillRectangle(brush, sample);
                args.Graphics.DrawRectangle(SystemPens.ControlDark, sample);
                var label = new Rectangle(sample.Right + 6, args.Bounds.Top, args.Bounds.Right - sample.Right - 6, args.Bounds.Height);
                TextRenderer.DrawText(args.Graphics, _color.Items[args.Index].ToString(), _color.Font, label, args.ForeColor, TextFormatFlags.VerticalCenter);
                args.DrawFocusRectangle();
            };
            _color.SelectedIndex = p?.BookmarkColor ?? 0;
            Controls.Add(_color);
            var hint = new Label { Text = "Shift+Enter: " + ClassicEditor55Settings.L("новая строка", "new line"), AutoSize = true, Left = 13, Top = textBoxBookmarkComment.Bottom + 3, Anchor = AnchorStyles.Left | AnchorStyles.Bottom };
            textBoxBookmarkComment.Height -= 23;
            hint.Top = textBoxBookmarkComment.Bottom + 3;
            Controls.Add(hint);
        }

        public string Comment { get; private set; }

        private void buttonOK_Click(object sender, System.EventArgs e)
        {
            Comment = textBoxBookmarkComment.Text;
            DialogResult = DialogResult.OK;
        }

        private void BookmarkAdd_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
            else if (e.Modifiers == Keys.None && e.KeyCode == Keys.Enter)
            {
                buttonOK_Click(null, null);
                e.SuppressKeyPress = true;
            }
            else if (e.KeyData == UiUtil.HelpKeys)
            {
                UiUtil.ShowHelp("#bookmarks");
                e.SuppressKeyPress = true;
            }
        }
    }
}
