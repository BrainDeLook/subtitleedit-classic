using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private ClassicEditor55Settings _classicEditor55 = ClassicEditor55Settings.Load();
        private ComboBox _classicActorEdit;
        private Label _classicActorEditLabel;
        private bool _classicActorRefreshing;
        private sealed class ClassicToolbarIcon55
        {
            public Image Source;
            public Bitmap Applied;
            public Color Color;
        }
        private readonly Dictionary<ToolStripItem, ClassicToolbarIcon55> _classicToolbarIcons55 = new Dictionary<ToolStripItem, ClassicToolbarIcon55>();

        private void InitializeClassicEditor55()
        {
            _classicEditor55 = ClassicEditor55Settings.Load();
            ApplyClassicGridPreferences();
            audioVisualizer.BookmarkColors = _classicEditor55.BookmarkColors;
            _classicTracks?.SetAppearance(Color.FromArgb(_classicEditor55.TimelineBarColor), _classicEditor55.TimelineFontSize);
            RefreshClassicBookmarkImages55();
            if (_classicActorEdit == null)
            {
                _classicActorEdit = new ComboBox { Name = "classicActorEdit", DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems, Width = 165 };
                _classicActorEditLabel = new Label { AutoSize = true, Text = LanguageSettings.Current.General.Actor };
                groupBoxEdit.Controls.Add(_classicActorEditLabel); groupBoxEdit.Controls.Add(_classicActorEdit);
                _classicActorEdit.SelectionChangeCommitted += (s, e) => CommitClassicActorEdit();
                _classicActorEdit.Validated += (s, e) => CommitClassicActorEdit();
                _classicActorEdit.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { CommitClassicActorEdit(); textBoxListViewText.Focus(); e.SuppressKeyPress = true; } else if (e.KeyCode == Keys.Escape) { RefreshClassicActorEdit(true); textBoxListViewText.Focus(); e.SuppressKeyPress = true; } };
                SubtitleListview1.SelectedIndexChanged += (s, e) => RefreshClassicActorEdit();
                comboBoxSubtitleFormats.SelectedIndexChanged += (s, e) => RefreshClassicActorEdit();
                Shown += (sender, args) =>
                {
                    var viewport = new TimingViewport(textBoxListViewText.Left, groupBoxEdit.Height,
                        new Control[] { labelStartTime, labelDuration, labelAutoDuration, timeUpDownStartTime,
                            numericUpDownDuration, labelStartTimeWarning, buttonPrevious, buttonNext, pictureBoxRecord,
                            pictureBoxBookmark, labelLayer, numericUpDownLayer });
                    groupBoxEdit.Controls.Add(viewport);
                    viewport.SendToBack();
                    pictureBoxBookmark.LocationChanged += (sender2, args2) => panelBookmark.Hide();
                };
                groupBoxEdit.SizeChanged += (s, e) => RefreshClassicActorEdit();
                Activated += (s, e) =>
                {
                    var oldThemeIcons = _classicEditor55.ThemeForegroundIcons;
                    _classicEditor55 = ClassicEditor55Settings.Load();
                    ApplyClassicGridPreferences();
                    audioVisualizer.BookmarkColors = _classicEditor55.BookmarkColors;
                    _classicTracks?.SetAppearance(Color.FromArgb(_classicEditor55.TimelineBarColor), _classicEditor55.TimelineFontSize);
                    RefreshClassicBookmarkImages55();
                    RefreshClassicActorEdit();
                    if (oldThemeIcons != _classicEditor55.ThemeForegroundIcons) InitializeClassicQuickToolbar();
                };
                Disposed += (s, e) => { foreach (var icon in _classicToolbarIcons55.Values) icon.Applied.Dispose(); _classicToolbarIcons55.Clear(); };
            }
            RefreshClassicActorEdit();
        }

        private void ApplyClassicGridPreferences()
        {
            SubtitleListview1.SelectedRowPositionPercent = _classicEditor55.CenterSelectedRow
                ? (int?)_classicEditor55.CenterSelectedRowPositionPercent
                : null;
            SubtitleListview1.IgnoreGridFormattingFontSize = _classicEditor55.IgnoreGridFormattingFontSize;
            if (SubtitleListview1.FlagAsterisk != _classicEditor55.FlagAsterisk)
            {
                SubtitleListview1.FlagAsterisk = _classicEditor55.FlagAsterisk;
                SubtitleListview1.SyntaxColorAllLines(_subtitle);
            }

            SubtitleListview1.Invalidate();
        }

        private static IEnumerable<ToolStripItem> ClassicToolbarItems55(Control parent)
        {
            if (parent is ToolStrip strip)
                foreach (ToolStripItem item in strip.Items) yield return item;
            foreach (Control child in parent.Controls)
                foreach (var item in ClassicToolbarItems55(child)) yield return item;
        }

        private void RefreshClassicToolbarIconColors55()
        {
            var color = UiUtil.ForeColor;
            foreach (var item in ClassicToolbarItems55(this).Where(item => item.Image != null && item != _replaceMany && item != _syncPoints && !item.Name.StartsWith("classicQuick_", StringComparison.Ordinal)))
            {
                _classicToolbarIcons55.TryGetValue(item, out var icon);
                // Icon-set reloads replace the image; a new source must then replace the cached original.
                if (icon != null && !ReferenceEquals(item.Image, icon.Applied))
                {
                    icon.Applied.Dispose();
                    _classicToolbarIcons55.Remove(item);
                    icon = null;
                }
                if (!_classicEditor55.ThemeForegroundIcons)
                {
                    if (icon == null) continue;
                    item.Image = icon.Source;
                    icon.Applied.Dispose(); _classicToolbarIcons55.Remove(item);
                    continue;
                }
                if (icon != null && icon.Color == color) continue;
                if (icon == null)
                {
                    icon = new ClassicToolbarIcon55 { Source = item.Image };
                    _classicToolbarIcons55.Add(item, icon);
                }
                var tinted = new Bitmap(icon.Source.Width, icon.Source.Height);
                using (var graphics = Graphics.FromImage(tinted))
                using (var attributes = new ImageAttributes())
                {
                    attributes.SetColorMatrix(new ColorMatrix(new[] {
                        new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 },
                        new float[] { 0, 0, 0, 1, 0 }, new[] { color.R / 255f, color.G / 255f, color.B / 255f, 0f, 1f } }));
                    graphics.DrawImage(icon.Source, new Rectangle(Point.Empty, tinted.Size), 0, 0, icon.Source.Width, icon.Source.Height, GraphicsUnit.Pixel, attributes);
                }
                item.Image = tinted;
                icon.Applied?.Dispose();
                icon.Applied = tinted; icon.Color = color;
            }
        }

        private void RefreshClassicBookmarkImages55()
        {
            imageListBookmarks.Images.Clear();
            foreach (var argb in _classicEditor55.BookmarkColors)
            using (var image = new Bitmap(16, 16))
            using (var graphics = Graphics.FromImage(image))
            using (var brush = new SolidBrush(Color.FromArgb(argb)))
            {
                var points = new[] { new Point(3, 1), new Point(12, 1), new Point(12, 14), new Point(8, 10), new Point(3, 14) };
                graphics.FillPolygon(brush, points); graphics.DrawPolygon(Pens.DimGray, points); imageListBookmarks.Images.Add(image);
            }
        }

        private void RefreshClassicActorEdit(bool discardEdit = false)
        {
            if (_classicActorEdit == null) return;
            _classicActorEditLabel.Left = labelText.Right + 12; _classicActorEditLabel.Top = Math.Max(0, textBoxListViewText.Top - _classicActorEdit.Height) + 4;
            _classicActorEdit.Left = _classicActorEditLabel.Right + 5; _classicActorEdit.Top = Math.Max(0, textBoxListViewText.Top - _classicActorEdit.Height);
            var selected = SubtitleListview1.GetSelectedIndices();
            var p = _subtitle.GetParagraphOrDefault(selected.FirstOrDefault());
            if (p?.Bookmark != null) panelBookmark.BackColor = Color.FromArgb(_classicEditor55.BookmarkColors[p.BookmarkColor]);
            var right = labelCharactersPerSecond.Visible
                ? Math.Min(textBoxListViewText.Right, labelCharactersPerSecond.Left - 5)
                : textBoxListViewText.Right;
            var showLabel = right - _classicActorEdit.Left >= 85;
            if (!showLabel) _classicActorEdit.Left = _classicActorEditLabel.Left;
            var available = right - _classicActorEdit.Left;
            var visible = _classicEditor55.ActorEditBox && ClassicPickersSupported && available >= 55;
            _classicActorEdit.Width = Math.Max(55, Math.Min(165, available));
            _classicActorEdit.DropDownWidth = Math.Max(165, _classicActorEdit.Width);
            _classicActorEditLabel.Visible = visible && showLabel;
            _classicActorEdit.Visible = visible;
            if (!visible || (_classicActorEdit.Focused && !discardEdit)) return;
            _classicActorRefreshing = true;
            _classicActorEdit.Enabled = selected.Length > 0;
            _classicActorEdit.BeginUpdate(); _classicActorEdit.Items.Clear();
            _classicActorEdit.Items.AddRange(_subtitle.Paragraphs.Select(p => p.Actor ?? "").Distinct().OrderBy(name => name).Cast<object>().ToArray());
            var values = selected.Select(i => _subtitle.GetParagraphOrDefault(i)?.Actor ?? "").Distinct().ToArray();
            _classicActorEdit.Text = values.Length == 1 ? values[0] : "";
            _classicActorEdit.EndUpdate(); _classicActorRefreshing = false;
        }

        private void CommitClassicActorEdit()
        {
            if (_classicActorRefreshing || !ClassicPickersSupported || !_classicActorEdit.Visible) return;
            ApplyClassicPickerChoice(_subtitle, AssistedContent(_subtitle), _subtitle.Header, SubtitleListview1.GetSelectedIndices(), false, _classicActorEdit.Text.Trim(), false);
        }
    }
}
