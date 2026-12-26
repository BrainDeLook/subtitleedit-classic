using Nikse.SubtitleEdit.Core.ContainerFormats.Matroska;
using Nikse.SubtitleEdit.Core.ContainerFormats.Mp4.Boxes;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Nikse.SubtitleEdit.Core.Common;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class MatroskaSubtitleChooser : PositionAndSizeForm
    {
        public MatroskaSubtitleChooser(string fileType)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            Text = fileType.Equals("mp4", StringComparison.Ordinal) ? LanguageSettings.Current.MatroskaSubtitleChooser.TitleMp4 : LanguageSettings.Current.MatroskaSubtitleChooser.Title;
            labelChoose.Text = LanguageSettings.Current.MatroskaSubtitleChooser.PleaseChoose;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        public int SelectedIndex { get; private set; }

        internal void Initialize(List<MatroskaTrackInfo> subtitleInfoList)
        {
            listBox1.Visible = false;
            listView1.Visible = true;
            var format = LanguageSettings.Current.MatroskaSubtitleChooser.TrackXLanguageYTypeZ;
            foreach (var info in subtitleInfoList)
            {
                AddListViewItem(info);
            }
            if (listView1.Items.Count > 0) { listView1.Items[0].Selected = true; listView1.FocusedItem = listView1.Items[0]; }
        }

        private void AddListViewItem(MatroskaTrackInfo info)
        {
            var item = new ListViewItem(info.TrackNumber.ToString());
            item.SubItems.Add(info.Name);
            item.SubItems.Add(info.Language);
            item.SubItems.Add(info.CodecId);
            item.SubItems.Add(info.IsDefault ? "✓" : "");
            item.SubItems.Add(info.IsForced ? "✓" : "");
            listView1.Items.Add(item);
        }

        internal void Initialize(List<Trak> mp4SubtitleTracks)
        {
            listBox1.Visible = false;
            listView1.Visible = true;
            listView1.Items.Clear(); listView1.Columns.Clear();
            listView1.Columns.Add("#", 40);
            listView1.Columns.Add(LanguageSettings.Current.ChooseLanguage.Language, 150);
            listView1.Columns.Add(ClassicEditor55Settings.L("Название", "Name"), 210);
            listView1.Columns.Add(ClassicEditor55Settings.L("Формат", "Format"), 100);
            listView1.Columns.Add(ClassicEditor55Settings.L("Реплик", "Cues"), 60);
            var preview = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Left = listView1.Left, Width = listView1.Width, Height = 84, Top = listView1.Bottom - 84, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
            listView1.Height -= preview.Height + 6; Controls.Add(preview);
            foreach (var track in mp4SubtitleTracks)
            {
                var text = track.Mdia.Minf?.Stbl?.GetParagraphs() ?? new System.Collections.Generic.List<Paragraph>();
                var language = track.LanguageDisplayName;
                if (string.IsNullOrEmpty(language) && text.Count > 0)
                {
                    var detected = LanguageAutoDetect.AutoDetectGoogleLanguageOrNull(new Subtitle(text));
                    if (!string.IsNullOrEmpty(detected)) language = detected + " *";
                }
                var name = track.TrackName;
                if (string.IsNullOrEmpty(name))
                {
                    var handler = (track.Mdia.HandlerName ?? "").Trim('\0', ' ');
                    if (handler.Length > 0 && !new[] { "SubtitleHandler", "TextHandler", "Subtitle Handler", "Core Media Subtitle", "GPAC Streaming Text Handler" }.Contains(handler, StringComparer.OrdinalIgnoreCase)) name = handler;
                }
                var item = new ListViewItem((listView1.Items.Count + 1).ToString(CultureInfo.InvariantCulture)) { Tag = string.Join(Environment.NewLine, text.Take(8).Select(p => p.Text)), ToolTipText = name };
                item.SubItems.Add(language); item.SubItems.Add(name); item.SubItems.Add(track.Mdia.Minf?.Stbl?.Stsd?.Name ?? track.Mdia.HandlerType); item.SubItems.Add(text.Count.ToString(CultureInfo.InvariantCulture)); listView1.Items.Add(item);
            }
            listView1.ShowItemToolTips = true;
            listView1.SelectedIndexChanged += (sender, args) => { preview.Text = listView1.SelectedItems.Count == 0 ? "" : listView1.SelectedItems[0].Tag as string; };
            if (listView1.Items.Count > 0) listView1.Items[0].Selected = true;
        }

        private void FormMatroskaSubtitleChooser_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void FormMatroskaSubtitleChooser_ResizeEnd(object sender, EventArgs e)
        {
            if (!listView1.Visible || listView1.Columns.Count == 0) return;
            listView1.AutoResizeColumns(ColumnHeaderAutoResizeStyle.ColumnContent);
            foreach (ColumnHeader column in listView1.Columns) column.Width = Math.Max(column.Width, TextRenderer.MeasureText(column.Text + "  ", listView1.Font).Width);
            listView1.AutoSizeLastColumn();
        }

        private void FormMatroskaSubtitleChooser_Shown(object sender, EventArgs e)
        {
            FormMatroskaSubtitleChooser_ResizeEnd(sender, e);
        }

        private void ButtonOkClick(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
        }

        private void listBox1_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || listBox1.IndexFromPoint(e.Location) < 0) return;
            DialogResult = DialogResult.OK;
        }

        private void listView1_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listView1.SelectedItems.Count > 0)
            {
                SelectedIndex = listView1.SelectedItems[0].Index;
            }
        }

        private void listBox1_SelectedIndexChanged(object sender, EventArgs e)
        {
            SelectedIndex = listBox1.SelectedIndex;
        }

        private void listView1_DoubleClick(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || listView1.GetItemAt(e.X, e.Y) == null) return;
            DialogResult = DialogResult.OK;
        }

        private void listView1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (listView1.SelectedIndices.Count == 0) return;
                DialogResult = DialogResult.OK;
            }
        }

        private void listBox1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (listBox1.SelectedIndices.Count == 0) return;
                DialogResult = DialogResult.OK;
            }
        }
    }
}
