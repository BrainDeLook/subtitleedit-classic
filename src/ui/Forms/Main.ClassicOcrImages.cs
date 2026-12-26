using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
using Column = Nikse.SubtitleEdit.Controls.SubtitleListView.SubtitleColumn;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private readonly Dictionary<string, byte[]> _classicOcrImages = new Dictionary<string, byte[]>();

        private void AppendClassicOcrResult(VobSubOcr ocr)
        {
            _classicOcrImages.Clear();
            _subtitle.Paragraphs.AddRange(ocr.GetSubtitleFromOcr(_classicOcrImages).Paragraphs);
            SubtitleListview1.OcrImageProvider = id => _classicOcrImages.TryGetValue(id, out var image) ? image : null;
            RefreshClassicOcrImageColumn();
        }

        private void RefreshClassicOcrImageColumn()
        {
            var enabled = _classicColumns?.Any(preference => preference.Key == nameof(Column.OcrImage) && preference.Visible) == true;
            if (enabled && _classicOcrImages.Count > 0 &&
                _subtitle.Paragraphs.Any(cue => _classicOcrImages.ContainsKey(cue.Id)))
            {
                SubtitleListview1.ShowDetailColumn(Column.OcrImage, ColumnLabel(Column.OcrImage));
            }
            else
            {
                SubtitleListview1.HideColumn(Column.OcrImage);
            }
        }

        private void AddClassicOcrImageMenu()
        {
            if (SubtitleListview1.SelectedItems.Count != 1 || !(SubtitleListview1.SelectedItems[0].Tag is Paragraph cue) ||
                !_classicOcrImages.ContainsKey(cue.Id))
            {
                return;
            }

            var preview = new ToolStripMenuItem(ClassicAssistedText.L("Показать исходное изображение OCR…", "Show OCR source image…"))
            {
                Name = "classicOcrSourceImage",
                Tag = "(REMOVE)",
            };
            UiUtil.FixFonts(preview);
            preview.Click += (sender, args) => ShowClassicOcrImage();
            toolStripMenuItemSelectedLines.DropDownItems.Insert(0, preview);
        }

        private void ShowClassicOcrImage()
        {
            if (SubtitleListview1.SelectedItems.Count != 1)
            {
                return;
            }

            var rows = SubtitleListview1.Items.Cast<ListViewItem>().Where(row =>
                row.Tag is Paragraph cue && _classicOcrImages.ContainsKey(cue.Id)).ToList();
            var index = rows.IndexOf(SubtitleListview1.SelectedItems[0]);
            if (index < 0)
            {
                return;
            }

            using (var dialog = new Form
            {
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(760, 380),
                MinimumSize = new Size(450, 245),
                MinimizeBox = false,
                ShowInTaskbar = false,
                KeyPreview = true,
            })
            using (var picture = new PictureBox
            {
                BackColor = Color.Black,
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
            })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 3 };
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var text = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                var close = new Button { AutoSize = true, DialogResult = DialogResult.Cancel, Text = LanguageSettings.Current.General.Close };
                var previous = new Button { AutoSize = true, Text = ClassicAssistedText.L("Назад", "Previous") };
                var next = new Button { AutoSize = true, Text = ClassicAssistedText.L("Далее", "Next") };
                buttons.Controls.AddRange(new Control[] { close, next, previous });
                dialog.CancelButton = close;
                layout.Controls.Add(picture, 0, 0);
                layout.Controls.Add(text, 0, 1);
                layout.Controls.Add(buttons, 0, 2);
                dialog.Controls.Add(layout);

                void ShowRow()
                {
                    var row = rows[index];
                    var cue = (Paragraph)row.Tag;
                    using (var source = new MemoryStream(_classicOcrImages[cue.Id], false))
                    using (var original = Image.FromStream(source))
                    {
                        var old = picture.Image;
                        picture.Image = new Bitmap(original);
                        old?.Dispose();
                    }
                    dialog.Text = ColumnLabel(Column.OcrImage) + " — #" + cue.Number;
                    text.Text = cue.Text;
                    next.Enabled = index < rows.Count - 1;
                    previous.Enabled = index > 0;
                    SubtitleListview1.SelectedIndices.Clear();
                    row.Selected = true;
                    row.EnsureVisible();
                }

                void MoveRow(int direction)
                {
                    var target = index + direction;
                    if (target >= 0 && target < rows.Count)
                    {
                        index = target;
                        ShowRow();
                    }
                }

                next.Click += (sender, args) => MoveRow(1);
                previous.Click += (sender, args) => MoveRow(-1);
                dialog.KeyDown += (sender, args) =>
                {
                    if (!(dialog.ActiveControl is TextBox) && (args.KeyCode == Keys.Left || args.KeyCode == Keys.Right))
                    {
                        MoveRow(args.KeyCode == Keys.Left ? -1 : 1);
                        args.SuppressKeyPress = true;
                    }
                };
                ShowRow();
                UiUtil.FixFonts(dialog);
                dialog.ShowDialog(this);
                picture.Image?.Dispose();
            }
        }
    }
}
