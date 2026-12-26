using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Settings;

namespace Nikse.SubtitleEdit.Controls
{
    public sealed partial class SubtitleListView : ListView
    {
        public enum SubtitleColumn
        {
            Number,
            Start,
            End,
            Duration,
            CharactersPerSeconds,
            WordsPerMinute,
            Gap,
            Actor,
            Region,
            Text,
            TextOriginal,
            Extra,
            Network,
            Forced,
            ShotIn,
            ShotOut,
            Layer,
            PixelWidth,
            Teletext,
            OcrImage
        }

        private List<SubtitleColumn> SubtitleColumns { get; }
        private Dictionary<SubtitleColumn,bool> _columnVisibility;
        private List<SubtitleColumn> _columnOrder;
        public bool ApplyingColumnOrder { get; private set; }
        public SubtitleColumn[] GetColumnDisplayOrder() => SubtitleColumns.OrderBy(c=>Columns[GetColumnIndex(c)].DisplayIndex).ToArray();
        private bool ColumnSuppressed(SubtitleColumn column) => _columnVisibility!=null && _columnVisibility.TryGetValue(column,out var visible) && !visible;
        public void SetColumnPreferences(IEnumerable<ClassicColumnPreference> preferences)
        {
            if(preferences==null) { _columnVisibility=null;_columnOrder=null;return; }
            var normalized=ClassicColumnPreference.Normalize(preferences,c=>true);
            _columnOrder=normalized.Select(p=>(SubtitleColumn)Enum.Parse(typeof(SubtitleColumn),p.Key)).ToList();
            _columnVisibility=normalized.ToDictionary(p=>(SubtitleColumn)Enum.Parse(typeof(SubtitleColumn),p.Key),p=>p.Visible);
            ApplyColumnOrder();
        }
        private void ApplyColumnOrder()
        {
            if(_columnOrder==null || ApplyingColumnOrder)return;
            ApplyingColumnOrder=true;
            try
            {
                var order=SubtitleColumns.OrderBy(c=>_columnOrder.IndexOf(c)<0?int.MaxValue:_columnOrder.IndexOf(c)).ToArray();
                for(var i=0;i<order.Length;i++)Columns[GetColumnIndex(order[i])].DisplayIndex=i;
            }
            finally { ApplyingColumnOrder=false; }
        }

        public int GetColumnIndex(SubtitleColumn column)
        {
            return SubtitleColumns.IndexOf(column);
        }

        public const int InvalidIndex = -1;
        public int SelectedIndex => SelectedIndices.Count == 1 ? SelectedIndices[0] : InvalidIndex;

        public int ColumnIndexNumber { get; private set; }
        public int ColumnIndexStart { get; private set; }
        public int ColumnIndexEnd { get; private set; }
        public int ColumnIndexDuration { get; private set; }
        public int ColumnIndexWpm { get; private set; }
        public int ColumnIndexCps { get; private set; }
        public int ColumnIndexGap { get; private set; }
        public int ColumnIndexActor { get; private set; }
        public int ColumnIndexRegion { get; private set; }
        public int ColumnIndexText { get; private set; }
        public int ColumnIndexTextOriginal { get; private set; }
        public int ColumnIndexExtra { get; private set; }
        public int ColumnIndexNetwork { get; private set; }
        public int ColumnIndexForced { get; private set; }
        public int ColumnIndexShotIn { get; private set; }
        public int ColumnIndexShotOut { get; private set; }
        public int ColumnIndexLayer { get; private set; }
        public int ColumnIndexPixelWidth { get; private set; }
        public int ColumnIndexTeletext { get; private set; }
        public int ColumnIndexOcrImage { get; private set; } = -1;

        public bool IsOriginalTextColumnVisible => ColumnIndexTextOriginal >= 0;
        private string _lineSeparatorString = " || ";

        public string SubtitleFontName { get; set; } = "Tahoma";
        public bool SubtitleFontBold { get; set; }
        public int SubtitleFontSize { get; set; } = 8;

        public bool UseSyntaxColoring { get; set; }
        private readonly ClassicGridPainter _gridPainter = new ClassicGridPainter();
        private ClassicGridFormattingMode _gridFormattingMode;
        public bool IgnoreGridFormattingFontSize { get; set; }
        public bool FlagAsterisk { get; set; }
        internal Func<int, Paragraph, Paragraph> OriginalCueResolver { get; set; }
        public ClassicGridFormattingMode GridFormattingMode
        {
            get => _gridFormattingMode;
            set
            {
                if (!Enum.IsDefined(typeof(ClassicGridFormattingMode), value)) throw new ArgumentOutOfRangeException(nameof(value));
                _gridFormattingMode = value;
                _gridPainter.Clear();
                Invalidate();
            }
        }
        private Settings _settings;
        private bool _saveColumnWidthChanges;
        private readonly Dictionary<SubtitleColumn, int> _resizedColumnWidths = new Dictionary<SubtitleColumn, int>();
        private readonly Timer _setLastColumnWidthTimer;

        public class SyntaxColorLineParameter
        {
            public List<Paragraph> Paragraphs { get; set; }
            public int Index { get; set; }
            public Paragraph Paragraph { get; set; }
        }

        public struct SetStartAndDurationParameter
        {
            public int Index { get; set; }
            public Paragraph Paragraph { get; set; }
            public Paragraph Next { get; set; }
            public Paragraph Prev { get; set; }
        }

        private readonly Dictionary<int, SyntaxColorLineParameter> _syntaxColorList = new Dictionary<int, SyntaxColorLineParameter>();
        private SetStartAndDurationParameter[] _pendingTimes = Array.Empty<SetStartAndDurationParameter>();
        private readonly List<int> _editedTimes = new List<int>();
        private int _timingGeneration;

        private void ResetPendingTimes()
        {
            lock (SetStartTimeAndDurationLock)
            {
                _timingGeneration++;
                _editedTimes.Clear();
                Array.Clear(_pendingTimes, 0, _pendingTimes.Length);
            }
        }
        private static readonly object SyntaxColorListLock = new object();
        private static readonly object SetStartTimeAndDurationLock = new object();
        private readonly Timer _syntaxColorLineTimer;
        private readonly Timer _setStartAndDurationTimer;

        public int FirstVisibleIndex { get; set; } = -1;

        public void InitializeLanguage(LanguageStructure.General general, Settings settings)
        {
            int idx = GetColumnIndex(SubtitleColumn.Number);
            if (idx >= 0)
            {
                Columns[idx].Text = general.NumberSymbol;
            }

            idx = GetColumnIndex(SubtitleColumn.Start);
            if (idx >= 0)
            {
                Columns[idx].Text = general.StartTime;
            }

            idx = GetColumnIndex(SubtitleColumn.End);
            if (idx >= 0)
            {
                Columns[idx].Text = general.EndTime;
            }

            idx = GetColumnIndex(SubtitleColumn.Duration);
            if (idx >= 0)
            {
                Columns[idx].Text = general.Duration;
            }

            idx = GetColumnIndex(SubtitleColumn.CharactersPerSeconds);
            if (idx >= 0)
            {
                Columns[idx].Text = general.CharsPerSec;
            }

            idx = GetColumnIndex(SubtitleColumn.WordsPerMinute);
            if (idx >= 0)
            {
                Columns[idx].Text = general.WordsPerMin;
            }

            idx = GetColumnIndex(SubtitleColumn.Gap);
            if (idx >= 0)
            {
                Columns[idx].Text = general.Gap;
            }

            idx = GetColumnIndex(SubtitleColumn.Actor);
            if (idx >= 0)
            {
                Columns[idx].Text = general.Actor;
            }

            idx = GetColumnIndex(SubtitleColumn.Region);
            if (idx >= 0)
            {
                Columns[idx].Text = general.Region;
            }

            idx = GetColumnIndex(SubtitleColumn.Text);
            if (idx >= 0)
            {
                Columns[idx].Text = general.Text;
            }

            if (settings.General.ListViewLineSeparatorString != null)
            {
                _lineSeparatorString = settings.General.ListViewLineSeparatorString;
            }

            if (!string.IsNullOrEmpty(settings.General.SubtitleFontName))
            {
                SubtitleFontName = settings.General.SubtitleFontName;
            }

            SubtitleFontBold = settings.General.SubtitleListViewFontBold;
            if (settings.General.SubtitleListViewFontSize > 6 && settings.General.SubtitleListViewFontSize < 72)
            {
                SubtitleFontSize = settings.General.SubtitleListViewFontSize;
            }

            ForeColor = settings.General.SubtitleFontColor;
            BackColor = settings.General.SubtitleBackgroundColor;
            _settings = settings;
        }

        public void InitializeTimestampColumnWidths(Control parentForm)
        {
            if (_settings != null && _settings.General.ListViewColumnsRememberSize && _settings.General.ListViewNumberWidth > 1 &&
                _settings.General.ListViewStartWidth > 1 && _settings.General.ListViewEndWidth > 1 && _settings.General.ListViewDurationWidth > 1)
            {
                int idx = GetColumnIndex(SubtitleColumn.Number);
                if (idx >= 0)
                {
                    Columns[idx].Width = Configuration.Settings.General.ListViewNumberWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.Start);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewStartWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.End);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewEndWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.Duration);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewDurationWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.CharactersPerSeconds);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewCpsWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.WordsPerMinute);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewWpmWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.Gap);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewGapWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.Actor);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewActorWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.Region);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewRegionWidth;
                }

                idx = GetColumnIndex(SubtitleColumn.Text);
                if (idx >= 0)
                {
                    Columns[idx].Width = _settings.General.ListViewTextWidth;
                }

                _saveColumnWidthChanges = true;
            }
            else if (parentForm != null)
            {
                using (var graphics = parentForm.CreateGraphics())
                {
                    var timestampSizeF = graphics.MeasureString(new TimeCode(0, 0, 33, 527).ToDisplayString(), Font);
                    var timestampWidth = (int)(timestampSizeF.Width + 0.5) + 11;

                    var idx = GetColumnIndex(SubtitleColumn.Start);
                    if (idx >= 0)
                    {
                        Columns[idx].Width = timestampWidth;
                    }

                    idx = GetColumnIndex(SubtitleColumn.End);
                    if (idx >= 0)
                    {
                        Columns[idx].Width = timestampWidth;
                    }

                    idx = GetColumnIndex(SubtitleColumn.Duration);
                    if (idx >= 0)
                    {
                        Columns[idx].Width = (int)(timestampWidth * 0.8);
                    }
                }
            }

            SubtitleListViewLastColumnFill(this, null);
        }

        public SubtitleListView()
        {
            DoubleBuffered = true;
            UseSyntaxColoring = true;
            Font = new Font("Tahoma", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            AllowColumnReorder = true;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;

            ColumnIndexNumber = -1;
            ColumnIndexStart = -1;
            ColumnIndexEnd = -1;
            ColumnIndexDuration = -1;
            ColumnIndexWpm = -1;
            ColumnIndexCps = -1;
            ColumnIndexGap = -1;
            ColumnIndexActor = -1;
            ColumnIndexRegion = -1;
            ColumnIndexText = -1;
            ColumnIndexTextOriginal = -1;
            ColumnIndexExtra = -1;
            ColumnIndexNetwork = -1;

            SubtitleColumns = new List<SubtitleColumn>
            {
                SubtitleColumn.Number,
                SubtitleColumn.Start,
                SubtitleColumn.End,
                SubtitleColumn.Duration,
                SubtitleColumn.Text
            };
            UpdateColumnIndexes();

            foreach (var c in SubtitleColumns)
            {
                switch (c)
                {
                    case SubtitleColumn.Number:
                        Columns.Add(new ColumnHeader { Width = 50 });
                        break;
                    case SubtitleColumn.Start:
                        Columns.Add(new ColumnHeader { Width = 80 });
                        break;
                    case SubtitleColumn.End:
                        Columns.Add(new ColumnHeader { Width = 80 });
                        break;
                    case SubtitleColumn.Duration:
                        Columns.Add(new ColumnHeader { Width = 55 });
                        break;
                    case SubtitleColumn.CharactersPerSeconds:
                        Columns.Add(new ColumnHeader { Width = 60 });
                        break;
                    case SubtitleColumn.WordsPerMinute:
                        Columns.Add(new ColumnHeader { Width = 65 });
                        break;
                    case SubtitleColumn.Gap:
                        Columns.Add(new ColumnHeader { Width = 60 });
                        break;
                    case SubtitleColumn.Actor:
                        Columns.Add(new ColumnHeader { Width = 80 });
                        break;
                    case SubtitleColumn.Region:
                        Columns.Add(new ColumnHeader { Width = 60 });
                        break;
                    case SubtitleColumn.Text:
                        Columns.Add(new ColumnHeader { Width = 300 });
                        break;
                }
            }

            if (Configuration.Settings != null && !Configuration.Settings.Tools.ListViewShowColumnStartTime)
            {
                HideColumn(SubtitleColumn.Start);
            }

            if (Configuration.Settings != null && !Configuration.Settings.Tools.ListViewShowColumnEndTime)
            {
                HideColumn(SubtitleColumn.End);
            }

            if (Configuration.Settings != null && !Configuration.Settings.Tools.ListViewShowColumnDuration)
            {
                HideColumn(SubtitleColumn.Duration);
            }

            if (Configuration.Settings != null && Configuration.Settings.Tools.ListViewShowColumnCharsPerSec)
            {
                ShowCharsSecColumn(LanguageSettings.Current.General.CharsPerSec);
            }

            if (Configuration.Settings != null && Configuration.Settings.Tools.ListViewShowColumnWordsPerMin)
            {
                ShowWordsMinColumn(LanguageSettings.Current.General.WordsPerMin);
            }

            if (Configuration.Settings != null && Configuration.Settings.Tools.ListViewShowColumnGap)
            {
                ShowGapColumn(LanguageSettings.Current.General.Gap);
            }

            _syntaxColorLineTimer = new Timer { Interval = 41 };
            _syntaxColorLineTimer.Tick += SyntaxColorLineTimerTick;

            _setStartAndDurationTimer = new Timer { Interval = 3 };
            _setStartAndDurationTimer.Tick += SetStartAndDurationTimerTick;

            SubtitleListViewLastColumnFill(this, null);

            FullRowSelect = true;
            View = View.Details;
            Resize += SubtitleListViewLastColumnFill;
            GridLines = true;
            ColumnWidthChanged += SubtitleListViewColumnWidthChanged;
            OwnerDraw = true;
            DrawItem += SubtitleListView_DrawItem;
            DrawSubItem += SubtitleListView_DrawSubItem;
            DrawColumnHeader += SubtitleListView_DrawColumnHeader;

            _setLastColumnWidthTimer = new Timer { Interval = 50 };
            _setLastColumnWidthTimer.Tick += SetLastColumnWidthTimer_Tick;
        }

        private void SetLastColumnWidthTimer_Tick(object sender, EventArgs e)
        {
            _setLastColumnWidthTimer.Stop();
            if (Columns.Count > 0)
            {
                var fill = Columns.Count - 1;
                if (_columnOrder != null && ColumnIndexText >= 0)
                    fill = ColumnIndexTextOriginal >= 0 && Columns[ColumnIndexTextOriginal].DisplayIndex > Columns[ColumnIndexText].DisplayIndex ? ColumnIndexTextOriginal : ColumnIndexText;
                if (_resizedColumnWidths.ContainsKey(SubtitleColumns[fill]))
                {
                    if (fill == ColumnIndexTextOriginal && ColumnIndexText >= 0 && !_resizedColumnWidths.ContainsKey(SubtitleColumn.Text))
                    {
                        fill = ColumnIndexText;
                    }
                    else if (fill == ColumnIndexText && ColumnIndexTextOriginal >= 0 && !_resizedColumnWidths.ContainsKey(SubtitleColumn.TextOriginal))
                    {
                        fill = ColumnIndexTextOriginal;
                    }
                    else
                    {
                        return;
                    }
                }
                var width = 0;
                for (var i = 0; i < Columns.Count; i++)
                {
                    if(i!=fill) width += Columns[i].Width;
                }
                SetColumnWidthRetry(fill, ClientSize.Width - width);
            }
        }

        private void UpdateColumnIndexes()
        {
            ColumnIndexNumber = GetColumnIndex(SubtitleColumn.Number);
            ColumnIndexStart = GetColumnIndex(SubtitleColumn.Start);
            ColumnIndexEnd = GetColumnIndex(SubtitleColumn.End);
            ColumnIndexDuration = GetColumnIndex(SubtitleColumn.Duration);
            ColumnIndexCps = GetColumnIndex(SubtitleColumn.CharactersPerSeconds);
            ColumnIndexWpm = GetColumnIndex(SubtitleColumn.WordsPerMinute);
            ColumnIndexGap = GetColumnIndex(SubtitleColumn.Gap);
            ColumnIndexActor = GetColumnIndex(SubtitleColumn.Actor);
            ColumnIndexRegion = GetColumnIndex(SubtitleColumn.Region);
            ColumnIndexText = GetColumnIndex(SubtitleColumn.Text);
            ColumnIndexTextOriginal = GetColumnIndex(SubtitleColumn.TextOriginal);
            ColumnIndexExtra = GetColumnIndex(SubtitleColumn.Extra);
            ColumnIndexNetwork = GetColumnIndex(SubtitleColumn.Network);
            ColumnIndexForced = GetColumnIndex(SubtitleColumn.Forced);
            ColumnIndexShotIn = GetColumnIndex(SubtitleColumn.ShotIn);
            ColumnIndexShotOut = GetColumnIndex(SubtitleColumn.ShotOut);
            ColumnIndexLayer = GetColumnIndex(SubtitleColumn.Layer);
            ColumnIndexPixelWidth = GetColumnIndex(SubtitleColumn.PixelWidth);
            ColumnIndexTeletext = GetColumnIndex(SubtitleColumn.Teletext);
            ColumnIndexOcrImage = GetColumnIndex(SubtitleColumn.OcrImage);
            ApplyColumnOrder();
        }

        private static void SubtitleListView_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            e.DrawDefault = true;
        }

        private void SubtitleListView_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            if (e.ColumnIndex == ColumnIndexOcrImage)
            {
                DrawOcrImageCell(e);
                return;
            }

            if ((GridFormattingMode != ClassicGridFormattingMode.ShowTags || GridSpelling?.Ready==true) &&
                (e.ColumnIndex == ColumnIndexText || e.ColumnIndex == ColumnIndexTextOriginal))
            {
                DrawFormattedSubtitleCell(e);
                return;
            }
            var rtl = Configuration.Settings?.General.RightToLeftMode == true;
            var backgroundColor = e.SubItem.BackColor;
            if (backgroundColor.IsEmpty) backgroundColor = BackColor;
            var hasCustomColor = backgroundColor != BackColor;
            var foreColor = UiUtil.ForeColor;
            if (e.Item.Selected || (!rtl && Focused && hasCustomColor))
            {
                var rect = e.Bounds;
                if (e.Item.Selected)
                {
                    backgroundColor = SelectionBackground(e.ItemIndex, backgroundColor);
                }

                foreColor = EnsureReadableText(foreColor, backgroundColor);
                using (var brush = new SolidBrush(backgroundColor))
                {
                    e.Graphics.FillRectangle(brush, rect);
                }

                var addX = 0;
                if (e.ColumnIndex == 0 && StateImageList?.Images.Count > 0)
                {
                    addX = 20;
                }

                if (e.ColumnIndex == 0 && e.Item.StateImageIndex >= 0 && StateImageList?.Images.Count > e.Item.StateImageIndex)
                {
                    var r = rtl
                        ? new Rectangle(rect.Right - 21, rect.Y + 3, 16, 16)
                        : new Rectangle(rect.X + 4, rect.Y + 3, 16, 16);

                    e.Graphics.DrawImage(StateImageList.Images[e.Item.StateImageIndex], r);
                }

                var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
                if (rtl || RightToLeftLayout)
                {
                    flags |= TextFormatFlags.RightToLeft;
                }

                if (Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Center)
                {
                    flags |= TextFormatFlags.HorizontalCenter;
                }
                else if (rtl || Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right)
                {
                    flags |= TextFormatFlags.Right;
                }

                var textBounds = new Rectangle(rect.Left + 2 + (rtl ? 0 : addX), rect.Top,
                    Math.Max(0, rect.Width - 4 - addX), rect.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, e.SubItem.Font, textBounds, foreColor, flags);
            }
            else
            {
                e.DrawDefault = true;
            }
        }

        private static Color EnsureReadableText(Color foreground, Color background)
        {
            if (ClassicGridPainter.ContrastRatio(foreground, background) >= 4.5)
            {
                return foreground;
            }

            return ClassicGridPainter.ContrastRatio(Color.White, background) >= 4.5 ? Color.White : Color.Black;
        }

        private void DrawFormattedSubtitleCell(DrawListViewSubItemEventArgs e)
        {
            var background = e.SubItem.BackColor;
            var foreground = e.SubItem.ForeColor;
            if (foreground.IsEmpty) foreground = ForeColor;
            if (background.IsEmpty) background = BackColor;
            var customColor = background != BackColor;
            if (e.Item.Selected)
            {
                background = SelectionBackground(e.ItemIndex, background);
            }
            if (customColor || e.Item.Selected)
            {
                foreground = EnsureReadableText(foreground, background);
            }

            using (var brush = new SolidBrush(background)) e.Graphics.FillRectangle(brush, e.Bounds);
            var bounds = new Rectangle(e.Bounds.Left + 3, e.Bounds.Top + 2, Math.Max(0, e.Bounds.Width - 7), Math.Max(0, e.Bounds.Height - 3));
            var rtl = RightToLeftLayout || RightToLeft == RightToLeft.Yes || Configuration.Settings?.General.RightToLeftMode == true;
            var key=e.ItemIndex+":"+e.ColumnIndex;
            _gridSpellingHits.Remove(key);
            if(_gridSpellingHits.Count>512)_gridSpellingHits.Clear();
            var hits=new List<ClassicGridSpellHit>();
            var text=e.ColumnIndex==ColumnIndexText && e.Item.Tag is Paragraph p?p.Text:e.SubItem.Text;
            _gridPainter.Draw(e.Graphics, bounds, text??string.Empty, e.SubItem.Font ?? Font, foreground, background, e.Item.Selected, rtl, GridFormattingMode, _lineSeparatorString,
                e.ColumnIndex==ColumnIndexText && GridSpelling?.Ready==true?(Func<string,List<Nikse.SubtitleEdit.Core.SpellCheck.SpellCheckWord>>)GridSpelling.Check:null,h=>hits.Add(h), IgnoreGridFormattingFontSize);
            if(hits.Count>0)_gridSpellingHits[key]=hits;
        }

        internal static StringFormat CreateStringFormat(Control control)
        {
            var stringFormat = new StringFormat
            {
                FormatFlags = 0,
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Near,
                HotkeyPrefix = HotkeyPrefix.None,
                Trimming = StringTrimming.None
            };
            stringFormat.Alignment = StringAlignment.Near;
            stringFormat.Trimming = StringTrimming.EllipsisCharacter;
            stringFormat.FormatFlags |= StringFormatFlags.LineLimit;
            if (control.RightToLeft == RightToLeft.Yes)
            {
                stringFormat.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
            }

            if (control.AutoSize)
            {
                stringFormat.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            }

            return stringFormat;
        }

        private Color SelectionBackground(int row, Color color)
        {
            var active = Focused || row == _hoverSelection;
            if (color != BackColor)
            {
                // Keep syntax and actor colours visible in both selection states.
                var offset = active ? 39 : 18;
                return Color.FromArgb(color.A, Math.Max(color.R - offset, 0),
                    Math.Max(color.G - offset, 0), Math.Max(color.B - offset, 0));
            }

            if (Configuration.Settings.General.UseDarkTheme)
            {
                return active ? Color.FromArgb(24, 52, 75) : Color.FromArgb(39, 45, 50);
            }

            return active ? Color.FromArgb(0, 120, 215) : Color.FromArgb(204, 232, 255);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            var row = HitTest(PointToClient(Cursor.Position)).Item;
            SetHoverSelection(row?.Selected == true ? row.Index : -1);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            SetHoverSelection(-1);
            Invalidate();
        }

        private void SubtitleListView_DrawItem(object sender, DrawListViewItemEventArgs e)
        {
            if (!Focused && (e.State & ListViewItemStates.Selected) != 0)
            {
                if (e.Item.Focused)
                {
                    e.DrawFocusRectangle();
                }
            }
            else if (Focused)
            {
            }
            else
            {
                e.DrawDefault = true;
            }
        }

        private void SubtitleListViewColumnWidthChanged(object sender, ColumnWidthChangedEventArgs e)
        {
            if (_settings != null && _saveColumnWidthChanges)
            {
                if (e.ColumnIndex == ColumnIndexNumber)
                {
                    Configuration.Settings.General.ListViewNumberWidth = Columns[ColumnIndexNumber].Width;
                }
                else if (e.ColumnIndex == ColumnIndexStart)
                {
                    Configuration.Settings.General.ListViewStartWidth = Columns[ColumnIndexStart].Width;
                }
                else if (e.ColumnIndex == ColumnIndexEnd)
                {
                    Configuration.Settings.General.ListViewEndWidth = Columns[ColumnIndexEnd].Width;
                }
                else if (e.ColumnIndex == ColumnIndexDuration)
                {
                    Configuration.Settings.General.ListViewDurationWidth = Columns[ColumnIndexDuration].Width;
                }
                else if (e.ColumnIndex == ColumnIndexCps)
                {
                    Configuration.Settings.General.ListViewCpsWidth = Columns[ColumnIndexCps].Width;
                }
                else if (e.ColumnIndex == ColumnIndexWpm)
                {
                    Configuration.Settings.General.ListViewWpmWidth = Columns[ColumnIndexWpm].Width;
                }
                else if (e.ColumnIndex == ColumnIndexGap)
                {
                    Configuration.Settings.General.ListViewGapWidth = Columns[ColumnIndexGap].Width;
                }
                else if (e.ColumnIndex == ColumnIndexActor)
                {
                    Configuration.Settings.General.ListViewActorWidth = Columns[ColumnIndexActor].Width;
                }
                else if (e.ColumnIndex == ColumnIndexRegion)
                {
                    Configuration.Settings.General.ListViewRegionWidth = Columns[ColumnIndexRegion].Width;
                }
                if (e.ColumnIndex == ColumnIndexText)
                {
                    Configuration.Settings.General.ListViewTextWidth = Columns[ColumnIndexText].Width;
                }
            }
        }

        protected override void OnColumnWidthChanging(ColumnWidthChangingEventArgs e)
        {
            base.OnColumnWidthChanging(e);
            if (!e.Cancel && e.NewWidth > 0 && e.ColumnIndex >= 0 && e.ColumnIndex < SubtitleColumns.Count)
            {
                _resizedColumnWidths[SubtitleColumns[e.ColumnIndex]] = e.NewWidth;
            }
        }

        public void AutoSizeColumns()
        {
            _resizedColumnWidths.Clear();
            var numberIdx = GetColumnIndex(SubtitleColumn.Number);
            if (numberIdx >= 0)
            {
                SetColumnWidthRetry(numberIdx, 50);
            }

            var startIdx = GetColumnIndex(SubtitleColumn.Start);
            var endIdx = GetColumnIndex(SubtitleColumn.End);
            var durationIdx = GetColumnIndex(SubtitleColumn.Duration);
            int timeStampWidth;
            try
            {
                using (var graphics = CreateGraphics())
                {
                    var timestampSizeF = graphics.MeasureString(new TimeCode(0, 0, 33, 527).ToDisplayString(), Font);
                    timeStampWidth = (int)(timestampSizeF.Width + 0.5) + 11;
                }
            }
            catch
            {
                timeStampWidth = 65;
            }
            if (startIdx >= 0)
            {
                Columns[startIdx].Width = timeStampWidth;
            }
            if (endIdx >= 0)
            {
                Columns[endIdx].Width = timeStampWidth;
            }
            if (durationIdx >= 0)
            {
                Columns[durationIdx].Width = (int)(timeStampWidth * 0.8);
            }

            var cpsIdx = GetColumnIndex(SubtitleColumn.CharactersPerSeconds);
            if (cpsIdx >= 0)
            {
                SetColumnWidthRetry(cpsIdx, 60);
            }

            var wpmIdx = GetColumnIndex(SubtitleColumn.WordsPerMinute);
            if (wpmIdx >= 0)
            {
                SetColumnWidthRetry(wpmIdx, 65);
            }

            var gapIdx = GetColumnIndex(SubtitleColumn.Gap);
            if (gapIdx >= 0)
            {
                SetColumnWidthRetry(gapIdx, 60);
            }

            var actorIdx = GetColumnIndex(SubtitleColumn.Actor);
            if (actorIdx >= 0)
            {
                SetColumnWidthRetry(actorIdx, 80);
            }

            var regionIdx = GetColumnIndex(SubtitleColumn.Region);
            if (regionIdx >= 0)
            {
                SetColumnWidthRetry(regionIdx, 60);
            }

            var extraIdx = GetColumnIndex(SubtitleColumn.Extra);
            if (extraIdx >= 0)
            {
                SetColumnWidthRetry(extraIdx, 120);
            }

            int w = 0;
            for (int index = 0; index < SubtitleColumns.Count; index++)
            {
                var column = SubtitleColumns[index];
                int cw = Columns[index].Width;
                if (column != SubtitleColumn.Text && column != SubtitleColumn.TextOriginal)
                {
                    w += cw;
                }
            }
            int lengthAvailable = Width - w;
            if (ColumnIndexTextOriginal >= 0)
            {
                lengthAvailable /= 2;
                SetColumnWidthRetry(ColumnIndexTextOriginal, lengthAvailable);
            }
            SetColumnWidthRetry(ColumnIndexText, lengthAvailable);
            SubtitleListViewLastColumnFill(this, null);
        }

        public void AutoSizeAllColumns(Form parentForm)
        {
            InitializeTimestampColumnWidths(parentForm);

            var numberIdx = GetColumnIndex(SubtitleColumn.Number);
            if (numberIdx >= 0)
            {
                if (_settings != null && _settings.General.ListViewColumnsRememberSize && _settings.General.ListViewNumberWidth > 1)
                {
                    Columns[numberIdx].Width = _settings.General.ListViewNumberWidth;
                }
                else
                {
                    Columns[numberIdx].Width = 50;
                }
            }

            var startIdx = GetColumnIndex(SubtitleColumn.Start);
            var endIdx = GetColumnIndex(SubtitleColumn.End);
            int timeStampWidth;
            try
            {
                using (var graphics = CreateGraphics())
                {
                    var timestampSizeF = graphics.MeasureString(new TimeCode(0, 0, 33, 527).ToDisplayString(), Font);
                    timeStampWidth = (int)(timestampSizeF.Width + 0.5) + 11;
                }
            }
            catch
            {
                timeStampWidth = 65;
            }
            if (startIdx >= 0)
            {
                if (_settings != null && _settings.General.ListViewColumnsRememberSize && _settings.General.ListViewStartWidth > 1)
                {
                    Columns[startIdx].Width = _settings.General.ListViewStartWidth;
                }
                else
                {
                    Columns[startIdx].Width = timeStampWidth;
                }
            }
            if (endIdx >= 0)
            {
                if (_settings != null && _settings.General.ListViewColumnsRememberSize && _settings.General.ListViewEndWidth > 1)
                {
                    Columns[endIdx].Width = _settings.General.ListViewEndWidth;
                }
                else
                {
                    Columns[endIdx].Width = timeStampWidth;
                }
            }

            int w = 0;
            for (int index = 0; index < SubtitleColumns.Count; index++)
            {
                var column = SubtitleColumns[index];
                int cw = Columns[index].Width;
                if (cw < 10 || column == SubtitleColumn.Extra || column == SubtitleColumn.Network)
                {
                    cw = 55;
                    if (column == SubtitleColumn.CharactersPerSeconds)
                    {
                        cw = 65;
                    }
                    else if (column == SubtitleColumn.WordsPerMinute)
                    {
                        cw = 70;
                    }
                    else if (column == SubtitleColumn.Gap)
                    {
                        cw = 60;
                    }
                    else if (column == SubtitleColumn.Actor)
                    {
                        cw = 70;
                    }
                    else if (column == SubtitleColumn.Region)
                    {
                        cw = 60;
                    }
                    else if (column != SubtitleColumn.Number)
                    {
                        cw = 120;
                    }

                    SetColumnWidthRetry(index, cw);
                }
                if (column != SubtitleColumn.Text && column != SubtitleColumn.TextOriginal)
                {
                    w += cw;
                }
            }

            int lengthAvailable = Width - w;
            if (ColumnIndexTextOriginal >= 0 && Columns.Count > ColumnIndexTextOriginal)
            {
                lengthAvailable /= 2;
                SetColumnWidthRetry(ColumnIndexTextOriginal, lengthAvailable);
            }

            SetColumnWidthRetry(ColumnIndexText, lengthAvailable);
            foreach (var width in _resizedColumnWidths)
            {
                var index = GetColumnIndex(width.Key);
                if (index >= 0)
                {
                    SetColumnWidthRetry(index, width.Value);
                }
            }
            SubtitleListViewLastColumnFill(this, null);
        }

        internal void ResizeTextColumns()
        {
            // During a window drag the fixed columns keep their widths. Only the
            // text columns need to follow the available space; no font measuring.
            if (ColumnIndexText < 0 || ColumnIndexText >= Columns.Count)
            {
                return;
            }

            if (_resizedColumnWidths.ContainsKey(SubtitleColumn.Text) || _resizedColumnWidths.ContainsKey(SubtitleColumn.TextOriginal))
            {
                SubtitleListViewLastColumnFill(this, null);
                return;
            }

            var fixedWidth = 0;
            for (var index = 0; index < Columns.Count; index++)
            {
                if (index != ColumnIndexText && index != ColumnIndexTextOriginal)
                {
                    fixedWidth += Columns[index].Width;
                }
            }

            var available = Math.Max(10, Width - fixedWidth);
            if (ColumnIndexTextOriginal >= 0 && ColumnIndexTextOriginal < Columns.Count)
            {
                available = Math.Max(10, available / 2);
                if (Columns[ColumnIndexTextOriginal].Width != available)
                {
                    SetColumnWidthRetry(ColumnIndexTextOriginal, available);
                }
            }

            if (Columns[ColumnIndexText].Width != available)
            {
                SetColumnWidthRetry(ColumnIndexText, available);
            }
            SubtitleListViewLastColumnFill(this, null);
        }

        public void ShowStartColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.Start)) return;
            if (GetColumnIndex(SubtitleColumn.Start) == -1)
            {
                var ch = new ColumnHeader { Text = title };
                if (ColumnIndexNumber >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexNumber + 1, SubtitleColumn.Start);
                    Columns.Insert(ColumnIndexNumber + 1, ch);
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.Start);
                    Columns.Insert(0, ch);
                }
                UpdateColumnIndexes();

                try
                {
                    using (var graphics = Parent.CreateGraphics())
                    {
                        var timestampSizeF = graphics.MeasureString(new TimeCode(0, 0, 33, 527).ToDisplayString(), Font);
                        var timestampWidth = (int)(timestampSizeF.Width + 0.5) + 11;
                        Columns[ColumnIndexStart].Width = timestampWidth;
                    }
                }
                catch
                {
                    Columns[ColumnIndexStart].Width = 65;
                }

                AutoSizeAllColumns(null);
            }
        }

        public void ShowEndColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.End)) return;
            if (GetColumnIndex(SubtitleColumn.End) == -1)
            {
                var ch = new ColumnHeader { Text = title };
                if (ColumnIndexStart >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexStart + 1, SubtitleColumn.End);
                    Columns.Insert(ColumnIndexStart + 1, ch);
                }
                else if (ColumnIndexNumber >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexNumber + 1, SubtitleColumn.End);
                    Columns.Insert(ColumnIndexNumber + 1, ch);
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.End);
                    Columns.Insert(0, ch);
                }
                UpdateColumnIndexes();

                try
                {
                    using (var graphics = Parent.CreateGraphics())
                    {
                        var timestampSizeF = graphics.MeasureString(new TimeCode(0, 0, 33, 527).ToDisplayString(), Font);
                        var timestampWidth = (int)(timestampSizeF.Width + 0.5) + 11;
                        Columns[ColumnIndexEnd].Width = timestampWidth;
                    }
                }
                catch
                {
                    Columns[ColumnIndexEnd].Width = 65;
                }

                AutoSizeAllColumns(null);
            }
        }

        public void ShowDurationColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.Duration)) return;
            if (GetColumnIndex(SubtitleColumn.Duration) == -1)
            {
                var ch = new ColumnHeader { Text = title };
                if (ColumnIndexEnd >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexEnd + 1, SubtitleColumn.Duration);
                    Columns.Insert(ColumnIndexEnd + 1, ch);
                }
                else if (ColumnIndexStart >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexStart + 1, SubtitleColumn.Duration);
                    Columns.Insert(ColumnIndexStart + 1, ch);
                }
                else if (ColumnIndexNumber >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexNumber + 1, SubtitleColumn.Duration);
                    Columns.Insert(ColumnIndexNumber + 1, ch);
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.Duration);
                    Columns.Insert(0, ch);
                }
                UpdateColumnIndexes();

                try
                {
                    using (var graphics = Parent.CreateGraphics())
                    {
                        var timestampSizeF = graphics.MeasureString(new TimeCode(0, 0, 33, 527).ToDisplayString(), Font);
                        var timestampWidth = (int)(timestampSizeF.Width + 0.5) + 11;
                        Columns[ColumnIndexDuration].Width = (int)(timestampWidth * 0.8);
                    }
                }
                catch
                {
                    Columns[ColumnIndexDuration].Width = 55;
                }

                AutoSizeAllColumns(null);
            }
        }

        public void ShowOriginalTextColumn(string title)
        {
            if (GetColumnIndex(SubtitleColumn.TextOriginal) == -1)
            {
                if (ColumnIndexText >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexText + 1, SubtitleColumn.TextOriginal);
                    Columns.Insert(ColumnIndexText + 1, new ColumnHeader { Text = title });
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.TextOriginal);
                    Columns.Add(new ColumnHeader { Text = title });
                }
                UpdateColumnIndexes();
                SetColumnWidthRetry(ColumnIndexTextOriginal, 300);
                AutoSizeAllColumns(null);
            }
            else
            {
                Columns[ColumnIndexTextOriginal].Text = title;
            }
        }

        public void ShowForcedColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.Forced)) return;
            if (ColumnIndexForced >= 0) { Columns[ColumnIndexForced].Text = title; return; }
            var index = ColumnIndexText >= 0 ? ColumnIndexText : SubtitleColumns.Count;
            SubtitleColumns.Insert(index, SubtitleColumn.Forced);
            Columns.Insert(index, new ColumnHeader { Text = title, Width = 65 });
            UpdateColumnIndexes();
            foreach (ListViewItem item in Items)
                item.SubItems.Insert(index, new ListViewItem.ListViewSubItem(item, item.Tag is Paragraph p && p.Forced ? "✓" : string.Empty));
            AutoSizeAllColumns(null);
        }

        public void SetForced(int index, bool forced)
        {
            if (ColumnIndexForced >= 0 && IsValidIndex(index))
                Items[index].SubItems[ColumnIndexForced].Text = forced ? "✓" : string.Empty;
        }

        public void ShowExtraColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.Extra)) return;
            if (GetColumnIndex(SubtitleColumn.Extra) == -1)
            {
                if (ColumnIndexNetwork >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexNetwork, SubtitleColumn.Extra);
                    Columns.Insert(ColumnIndexNetwork, new ColumnHeader { Text = title, Width = 120 });
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.Extra);
                    Columns.Add(new ColumnHeader { Text = title, Width = 120 });
                }
                UpdateColumnIndexes();
                SetColumnWidthRetry(ColumnIndexExtra, 120);
                AutoSizeAllColumns(null);
            }
            else
            {
                Columns[ColumnIndexExtra].Text = title;
            }
        }

        public void ShowNetworkColumn(string title)
        {
            if (GetColumnIndex(SubtitleColumn.Network) == -1)
            {
                SubtitleColumns.Add(SubtitleColumn.Network);
                Columns.Add(new ColumnHeader { Text = title, Width = 120 });
                UpdateColumnIndexes();
                AutoSizeAllColumns(null);
            }
        }

        public void ShowCharsSecColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.CharactersPerSeconds)) return;
            if (GetColumnIndex(SubtitleColumn.CharactersPerSeconds) == -1)
            {
                var ch = new ColumnHeader { Text = title };
                if (ColumnIndexDuration >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexDuration + 1, SubtitleColumn.CharactersPerSeconds);
                    Columns.Insert(ColumnIndexDuration + 1, ch);
                }
                else if (ColumnIndexEnd >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexEnd + 1, SubtitleColumn.CharactersPerSeconds);
                    Columns.Insert(ColumnIndexEnd + 1, ch);
                }
                else if (ColumnIndexStart >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexStart + 1, SubtitleColumn.CharactersPerSeconds);
                    Columns.Insert(ColumnIndexStart + 1, ch);
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.CharactersPerSeconds);
                    Columns.Add(ch);
                }
                UpdateColumnIndexes();
                SetColumnWidthRetry(ColumnIndexCps, 65);
                AutoSizeAllColumns(null);
            }
        }

        public void ShowWordsMinColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.WordsPerMinute)) return;
            if (GetColumnIndex(SubtitleColumn.WordsPerMinute) == -1)
            {
                var ch = new ColumnHeader { Text = title };
                if (ColumnIndexCps >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexCps + 1, SubtitleColumn.WordsPerMinute);
                    Columns.Insert(ColumnIndexCps + 1, ch);
                }
                else if (ColumnIndexDuration >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexDuration + 1, SubtitleColumn.WordsPerMinute);
                    Columns.Insert(ColumnIndexDuration + 1, ch);
                }
                else if (ColumnIndexEnd >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexEnd + 1, SubtitleColumn.WordsPerMinute);
                    Columns.Insert(ColumnIndexEnd + 1, ch);
                }
                else if (ColumnIndexStart >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexStart + 1, SubtitleColumn.WordsPerMinute);
                    Columns.Insert(ColumnIndexStart + 1, ch);
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.WordsPerMinute);
                    Columns.Add(ch);
                }
                UpdateColumnIndexes();
                SetColumnWidthRetry(ColumnIndexWpm, 70);
                AutoSizeAllColumns(null);
            }
        }

        public void ShowGapColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.Gap)) return;
            if (GetColumnIndex(SubtitleColumn.Gap) == -1)
            {
                var ch = new ColumnHeader { Text = title };
                if (ColumnIndexWpm >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexWpm + 1, SubtitleColumn.Gap);
                    Columns.Insert(ColumnIndexWpm + 1, ch);
                }
                else if (ColumnIndexCps >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexCps + 1, SubtitleColumn.Gap);
                    Columns.Insert(ColumnIndexCps + 1, ch);
                }
                else if (ColumnIndexDuration >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexDuration + 1, SubtitleColumn.Gap);
                    Columns.Insert(ColumnIndexDuration + 1, ch);
                }
                else if (ColumnIndexEnd >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexEnd + 1, SubtitleColumn.Gap);
                    Columns.Insert(ColumnIndexEnd + 1, ch);
                }
                else if (ColumnIndexStart >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexStart + 1, SubtitleColumn.Gap);
                    Columns.Insert(ColumnIndexStart + 1, ch);
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.Gap);
                    Columns.Add(ch);
                }
                UpdateColumnIndexes();
                SetColumnWidthRetry(ColumnIndexGap, 80);
                AutoSizeAllColumns(null);
            }
        }

        public void ShowActorColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.Actor)) return;
            if (GetColumnIndex(SubtitleColumn.Actor) == -1)
            {
                var ch = new ColumnHeader { Text = title };
                if (ColumnIndexGap >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexGap + 1, SubtitleColumn.Actor);
                    Columns.Insert(ColumnIndexGap + 1, ch);
                }
                else if (ColumnIndexWpm >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexWpm + 1, SubtitleColumn.Actor);
                    Columns.Insert(ColumnIndexWpm + 1, ch);
                }
                else if (ColumnIndexCps >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexCps + 1, SubtitleColumn.Actor);
                    Columns.Insert(ColumnIndexCps + 1, ch);
                }
                else if (ColumnIndexDuration >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexDuration + 1, SubtitleColumn.Actor);
                    Columns.Insert(ColumnIndexDuration + 1, ch);
                }
                else if (ColumnIndexEnd >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexEnd + 1, SubtitleColumn.Actor);
                    Columns.Insert(ColumnIndexEnd + 1, ch);
                }
                else if (ColumnIndexStart >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexStart + 1, SubtitleColumn.Actor);
                    Columns.Insert(ColumnIndexStart + 1, ch);
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.Actor);
                    Columns.Add(ch);
                }
                UpdateColumnIndexes();
                SetColumnWidthRetry(ColumnIndexActor, 80);
                AutoSizeAllColumns(null);
            }
            else
            {
                Columns[GetColumnIndex(SubtitleColumn.Actor)].Text = title;
            }
        }

        public void ShowRegionColumn(string title)
        {
            if (ColumnSuppressed(SubtitleColumn.Region)) return;
            if (GetColumnIndex(SubtitleColumn.Region) == -1)
            {
                var ch = new ColumnHeader { Text = title };
                if (ColumnIndexActor >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexActor + 1, SubtitleColumn.Region);
                    Columns.Insert(ColumnIndexActor + 1, ch);
                }
                else if (ColumnIndexGap >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexGap + 1, SubtitleColumn.Region);
                    Columns.Insert(ColumnIndexGap + 1, ch);
                }
                else if (ColumnIndexWpm >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexWpm + 1, SubtitleColumn.Region);
                    Columns.Insert(ColumnIndexWpm + 1, ch);
                }
                else if (ColumnIndexCps >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexCps + 1, SubtitleColumn.Region);
                    Columns.Insert(ColumnIndexCps + 1, ch);
                }
                else if (ColumnIndexDuration >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexDuration + 1, SubtitleColumn.Region);
                    Columns.Insert(ColumnIndexDuration + 1, ch);
                }
                else if (ColumnIndexEnd >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexEnd + 1, SubtitleColumn.Region);
                    Columns.Insert(ColumnIndexEnd + 1, ch);
                }
                else if (ColumnIndexStart >= 0)
                {
                    SubtitleColumns.Insert(ColumnIndexStart + 1, SubtitleColumn.Region);
                    Columns.Insert(ColumnIndexStart + 1, ch);
                }
                else
                {
                    SubtitleColumns.Add(SubtitleColumn.Region);
                    Columns.Add(ch);
                }
                UpdateColumnIndexes();
                SetColumnWidthRetry(ColumnIndexRegion, 80);
                AutoSizeAllColumns(null);
            }
        }

        public void HideColumn(SubtitleColumn column)
        {
            var idx = GetColumnIndex(column);
            if (idx >= 0)
            {
                SubtitleColumns.RemoveAt(idx);
                UpdateColumnIndexes();
                Columns.RemoveAt(idx);
                foreach (ListViewItem lvi in Items)
                {
                    if (lvi.SubItems.Count > idx && lvi.SubItems[idx] != null)
                    {
                        lvi.SubItems.RemoveAt(idx);
                    }
                }
                AutoSizeAllColumns(null);
            }
        }

        public void SubtitleListViewLastColumnFill(object sender, EventArgs e)
        {
            if (DesignMode || _setLastColumnWidthTimer == null || !Visible)
            {
                return;
            }

            _setLastColumnWidthTimer.Stop();
            _setLastColumnWidthTimer.Start();
        }

        public void SaveFirstVisibleIndex()
        {
            if (TopItem != null)
            {
                FirstVisibleIndex = Items.Count > 0 ? TopItem.Index : -1;
            }
        }

        private void RestoreFirstVisibleIndex()
        {
            if (IsValidIndex(FirstVisibleIndex))
            {
                if (FirstVisibleIndex + 1 < Items.Count)
                {
                    FirstVisibleIndex++;
                }

                Items[Items.Count - 1].EnsureVisible();
                Items[FirstVisibleIndex].EnsureVisible();
            }
        }

        internal void Fill(Subtitle subtitle, Subtitle subtitleOriginal = null)
        {
            if(!ReferenceEquals(_assFilterDocument,subtitle))SetAssRowFilter(null);
            _assFilterDocument=subtitle;
            if (subtitleOriginal == null || subtitleOriginal.Paragraphs.Count == 0)
            {
                Fill(subtitle.Paragraphs);
            }
            else
            {
                Fill(subtitle.Paragraphs, subtitleOriginal.Paragraphs);
            }
        }

        internal void Fill(List<Paragraph> paragraphs)
        {
            lock (SyntaxColorListLock) _syntaxColorList.Clear();
            ResetPendingTimes();
            _hoverSelection = -1;
            if(_assFilterDocument!=null && !ReferenceEquals(_assFilterDocument.Paragraphs,paragraphs)){SetAssRowFilter(null);_assFilterDocument=null;}
            SaveFirstVisibleIndex();
            BeginUpdate();
            Items.Clear();
            var x = ListViewItemSorter;
            ListViewItemSorter = null;
            var font = new Font(SubtitleFontName, SubtitleFontSize, GetFontStyle());
            var items = new ListViewItem[paragraphs.Count];
            for (var index = 0; index < paragraphs.Count; index++)
            {
                var paragraph = paragraphs[index];
                Paragraph next = null;
                if (index + 1 < paragraphs.Count)
                {
                    next = paragraphs[index + 1];
                }
                items[index] = MakeListViewItem(paragraph, next, null, font);
            }

            Items.AddRange(items);

            if (UseSyntaxColoring && _settings != null)
            {
                for (var index = 0; index < paragraphs.Count; index++)
                {
                    var paragraph = paragraphs[index];
                    var item = items[index];
                    SyntaxColorListViewItem(paragraphs, index, paragraph, item);
                }
            }

            ListViewItemSorter = x;
            EndUpdate();

            if (FirstVisibleIndex == 0)
            {
                FirstVisibleIndex = -1;
            }
        }

        internal void Fill(List<Paragraph> paragraphs, List<Paragraph> paragraphsOriginal)
        {
            lock (SyntaxColorListLock) _syntaxColorList.Clear();
            ResetPendingTimes();
            _hoverSelection = -1;
            if(_assFilterDocument!=null && !ReferenceEquals(_assFilterDocument.Paragraphs,paragraphs)){SetAssRowFilter(null);_assFilterDocument=null;}
            SaveFirstVisibleIndex();
            BeginUpdate();
            Items.Clear();
            var x = ListViewItemSorter;
            ListViewItemSorter = null;
            var items = new ListViewItem[paragraphs.Count];
            var font = new Font(SubtitleFontName, SubtitleFontSize, GetFontStyle());
            for (var index = 0; index < paragraphs.Count; index++)
            {
                var paragraph = paragraphs[index];
                var original = OriginalCueResolver == null
                    ? Utilities.GetOriginalParagraph(index, paragraph, paragraphsOriginal)
                    : OriginalCueResolver(index, paragraph);
                Paragraph next = null;
                if (index + 1 < paragraphs.Count)
                {
                    next = paragraphs[index + 1];
                }
                items[index] = MakeListViewItem(paragraph, next, original, font);
            }

            Items.AddRange(items);

            if (UseSyntaxColoring && _settings != null)
            {
                for (var index = 0; index < paragraphs.Count; index++)
                {
                    var paragraph = paragraphs[index];
                    var item = items[index];
                    SyntaxColorListViewItem(paragraphs, index, paragraph, item);
                }
            }

            ListViewItemSorter = x;
            EndUpdate();

            if (FirstVisibleIndex == 0)
            {
                FirstVisibleIndex = -1;
            }
        }

        public void SyntaxColorAllLines(Subtitle subtitle)
        {
            if (UseSyntaxColoring && _settings != null)
            {
                for (int index = 0; index < subtitle.Paragraphs.Count; index++)
                {
                    var paragraph = subtitle.Paragraphs[index];
                    SyntaxColorListViewItem(subtitle.Paragraphs, index, paragraph, Items[index]);
                }
            }
        }

        private void SyntaxColorLineTimerTick(object sender, EventArgs e)
        {
            SyntaxColorLineParameter[] pending;
            lock (SyntaxColorListLock)
            {
                _syntaxColorLineTimer.Stop();
                pending = _syntaxColorList.Values.ToArray();
                _syntaxColorList.Clear();
            }
            // An edit triggered by a repaint belongs to the next tick.
            if (pending.Length > 1) BeginUpdate();
            try
            {
                foreach (var item in pending)
                {
                    if (IsValidIndex(item.Index)) SyntaxColorListViewItem(item.Paragraphs, item.Index, item.Paragraph, Items[item.Index]);
                }
            }
            finally
            {
                if (pending.Length > 1) EndUpdate();
            }
        }

        private void SetStartAndDurationTimerTick(object sender, EventArgs e)
        {
            SetStartAndDurationParameter[] pending;
            lock (SetStartTimeAndDurationLock)
            {
                _setStartAndDurationTimer.Stop();
                pending = new SetStartAndDurationParameter[_editedTimes.Count];
                if (_editedTimes.Count > 1) _editedTimes.Sort();
                for (int i = 0; i < pending.Length; i++)
                {
                    int row = _editedTimes[i];
                    pending[i] = _pendingTimes[row];
                    _pendingTimes[row] = default;
                }
                _editedTimes.Clear();
            }
            // An edit triggered by a repaint belongs to the next tick.
            if (pending.Length > 1) BeginUpdate();
            try
            {
                int generation = _timingGeneration;
                int previous = -2;
                var sweep = new CutSweep();
                foreach (var item in pending)
                {
                    if (generation != _timingGeneration) break;
                    if (!IsValidIndex(item.Index)) continue;
                    SetStartTimeAndDuration(item.Index, item.Paragraph, item.Next, item.Prev, ref sweep, previous + 1 != item.Index);
                    previous = item.Index;
                }
            }
            finally
            {
                if (pending.Length > 1) EndUpdate();
            }
        }

        /// <summary>
        /// Can handle multiple events to same line - but not line adding/splitting.
        /// </summary>
        public void SyntaxColorLineBackground(List<Paragraph> paragraphs, int i, Paragraph paragraph)
        {
            if (!UseSyntaxColoring || _settings == null)
            {
                return;
            }

            lock (SyntaxColorListLock)
            {
                _syntaxColorLineTimer.Stop();
                _syntaxColorList[i] = new SyntaxColorLineParameter { Index = i, Paragraphs = paragraphs, Paragraph = paragraph };
                _syntaxColorLineTimer.Start();
            }
        }

        /// <summary>
        /// Can handle multiple events to same line - but not line adding/splitting.
        /// </summary>
        public void SetStartTimeAndDurationBackground(int index, Paragraph paragraph, Paragraph next, Paragraph prev)
        {
            if (_settings == null)
            {
                return;
            }

            lock (SetStartTimeAndDurationLock)
            {
                if (index < 0 || paragraph == null) return;
                if (index >= _pendingTimes.Length)
                    Array.Resize(ref _pendingTimes, Math.Max(index + 1, Math.Max(32, _pendingTimes.Length * 2)));
                if (_pendingTimes[index].Paragraph == null) _editedTimes.Add(index);
                _pendingTimes[index] = new SetStartAndDurationParameter { Index = index, Paragraph = paragraph, Next = next, Prev = prev };
                if (!_setStartAndDurationTimer.Enabled) _setStartAndDurationTimer.Start();
            }
        }

        public void SyntaxColorLine(List<Paragraph> paragraphs, int i, Paragraph paragraph)
        {
            if (UseSyntaxColoring && _settings != null && IsValidIndex(i))
            {
                SyntaxColorListViewItem(paragraphs, i, paragraph, Items[i]);
            }
        }

        private void SyntaxColorListViewItem(List<Paragraph> paragraphs, int i, Paragraph paragraph, ListViewItem item)
        {
            try
            {
                if (item.UseItemStyleForSubItems)
                {
                    item.UseItemStyleForSubItems = false;
                    item.SubItems[ColumnIndexDuration].BackColor = BackColor;
                }
                if (ColumnIndexCps >= 0)
                {
                    item.SubItems[ColumnIndexCps].BackColor = BackColor;
                }
                if (ColumnIndexWpm >= 0)
                {
                    item.SubItems[ColumnIndexWpm].BackColor = paragraph.WordsPerMinute > Configuration.Settings.General.SubtitleMaximumWordsPerMinute ? Configuration.Settings.Tools.ListViewSyntaxErrorColor : BackColor;
                }
                if (ColumnIndexDuration >= 0)
                {
                    item.SubItems[ColumnIndexDuration].BackColor = BackColor;
                }

                if (_settings.Tools.ListViewSyntaxColorDurationSmall && !paragraph.StartTime.IsMaxTime)
                {
                    double charactersPerSecond = paragraph.GetCharactersPerSecond();
                    if (charactersPerSecond > Configuration.Settings.General.SubtitleMaximumCharactersPerSeconds)
                    {
                        if (ColumnIndexCps >= 0)
                        {
                            item.SubItems[ColumnIndexCps].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                        }
                        else if (ColumnIndexDuration >= 0)
                        {
                            item.SubItems[ColumnIndexDuration].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                        }
                    }
                    if (paragraph.DurationTotalMilliseconds < Configuration.Settings.General.SubtitleMinimumDisplayMilliseconds && ColumnIndexDuration >= 0)
                    {
                        item.SubItems[ColumnIndexDuration].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                    }
                }
                if (_settings.Tools.ListViewSyntaxColorDurationBig &&
                    paragraph.DurationTotalMilliseconds > Configuration.Settings.General.SubtitleMaximumDisplayMilliseconds &&
                    ColumnIndexDuration >= 0)
                {
                    item.SubItems[ColumnIndexDuration].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                }

                if (ColumnIndexDuration >= 0 && ClassicErrorReport.HasZeroDuration(paragraph))
                {
                    item.SubItems[ColumnIndexDuration].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                }

                var previous = i > 0 ? paragraphs[i - 1] : null;
                var next = i + 1 < paragraphs.Count ? paragraphs[i + 1] : null;
                if (ColumnIndexStart >= 0)
                {
                    item.SubItems[ColumnIndexStart].BackColor = GetGapSyntaxColor(previous, paragraph, false);
                }

                if (ColumnIndexEnd >= 0)
                {
                    item.SubItems[ColumnIndexEnd].BackColor = GetGapSyntaxColor(paragraph, next, false);
                }

                if (ColumnIndexGap >= 0)
                {
                    item.SubItems[ColumnIndexGap].BackColor = GetGapSyntaxColor(paragraph, next, true);
                }

                if (ColumnIndexTextOriginal >= 0 && item.SubItems.Count >= ColumnIndexTextOriginal)
                {
                    item.SubItems[ColumnIndexTextOriginal].BackColor = BackColor;
                }

                if (ColumnIndexText >= item.SubItems.Count)
                {
                    return;
                }

                item.SubItems[ColumnIndexText].BackColor = BackColor;
                var plainText = HtmlUtil.RemoveHtmlTags(paragraph.Text ?? string.Empty, true);
                if (TextQualityChecker.FindDoublePunctuation(plainText) >= 0 ||
                    TextQualityChecker.FindDoubleSpace(plainText) >= 0 ||
                    (FlagAsterisk && TextQualityChecker.FindAsterisk(plainText) >= 0))
                {
                    item.SubItems[ColumnIndexText].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                    return;
                }

                if (_settings.Tools.ListViewSyntaxColorLongLines)
                {
                    var s = plainText;
                    foreach (var line in s.SplitToLines())
                    {
                        if (line.CountCharacters(false) > Configuration.Settings.General.SubtitleLineMaximumLength)
                        {
                            item.SubItems[ColumnIndexText].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                            return;
                        }
                    }
                    var noOfLines = paragraph.NumberOfLines;
                    if (s.CountCharacters(false) <= Configuration.Settings.General.SubtitleLineMaximumLength * noOfLines)
                    {
                        if (noOfLines > Configuration.Settings.General.MaxNumberOfLines && _settings.Tools.ListViewSyntaxMoreThanXLines)
                        {
                            item.SubItems[ColumnIndexText].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                        }
                        else
                        {
                            item.SubItems[ColumnIndexText].BackColor = BackColor;
                        }
                    }
                    else
                    {
                        item.SubItems[ColumnIndexText].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                    }
                }
                if (_settings.Tools.ListViewSyntaxColorWideLines)
                {
                    if (TextWidth.WidestLine(paragraph.Text, _assFilterDocument?.Header, paragraph.Extra) > Configuration.Settings.General.SubtitleLineMaximumPixelWidth)
                    {
                        item.SubItems[ColumnIndexText].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                        return;
                    }
                }
                if (_settings.Tools.ListViewSyntaxMoreThanXLines &&
                    item.SubItems[ColumnIndexText].BackColor != Configuration.Settings.Tools.ListViewSyntaxErrorColor)
                {
                    if (paragraph.NumberOfLines > Configuration.Settings.General.MaxNumberOfLines)
                    {
                        item.SubItems[ColumnIndexText].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
                    }
                }
            }
            catch
            {
                // ignore
            }
            finally
            {
                var custom = Nikse.SubtitleEdit.Logic.ClassicCustomErrorRules.Match(paragraph.Text);
                if (custom != null) item.SubItems[ColumnIndexText].BackColor = Configuration.Settings.Tools.ListViewSyntaxErrorColor;
            }
        }

        private static string GetDisplayTime(TimeCode timeCode)
        {
            if (Configuration.Settings.General.CurrentVideoOffsetInMs != 0)
            {
                return new TimeCode(timeCode.TotalMilliseconds + Configuration.Settings.General.CurrentVideoOffsetInMs).ToDisplayString();
            }

            return timeCode.ToDisplayString();
        }

        private ListViewItem MakeListViewItem(Paragraph paragraph, Paragraph next, Paragraph paragraphOriginal, Font font)
        {
            var item = new ListViewItem(paragraph.Number.ToString(CultureInfo.InvariantCulture))
            {
                Tag = paragraph,
                UseItemStyleForSubItems = false,
                StateImageIndex = paragraph.Bookmark != null ? paragraph.BookmarkColor : -1,
                Font = font,
                ForeColor = ForeColor,
            };
            foreach (var column in SubtitleColumns)
            {
                switch (column)
                {
                    case SubtitleColumn.Start:
                        item.SubItems.Add(GetDisplayTime(paragraph.StartTime));
                        break;
                    case SubtitleColumn.End:
                        item.SubItems.Add(GetDisplayTime(paragraph.EndTime));
                        break;
                    case SubtitleColumn.Duration:
                        item.SubItems.Add(GetDisplayDuration(paragraph));
                        break;
                    case SubtitleColumn.CharactersPerSeconds:
                        item.SubItems.Add($"{paragraph.GetCharactersPerSecond():0.00}");
                        break;
                    case SubtitleColumn.WordsPerMinute:
                        item.SubItems.Add($"{paragraph.WordsPerMinute:0.00}");
                        break;
                    case SubtitleColumn.Gap:
                        item.SubItems.Add(GetGap(paragraph, next));
                        break;
                    case SubtitleColumn.Actor:
                        item.SubItems.Add(paragraph.Actor);
                        break;
                    case SubtitleColumn.Region:
                        item.SubItems.Add(paragraph.Region);
                        break;
                    case SubtitleColumn.Text:
                        item.SubItems.Add(paragraph.Text.Replace(Environment.NewLine, _lineSeparatorString));
                        break;
                    case SubtitleColumn.TextOriginal:
                        var text = paragraphOriginal != null ? paragraphOriginal.Text : string.Empty;
                        item.SubItems.Add(text.Replace(Environment.NewLine, _lineSeparatorString));
                        break;
                    case SubtitleColumn.Extra:
                        item.SubItems.Add(paragraph.Extra);
                        break;
                    case SubtitleColumn.Network:
                        item.SubItems.Add(string.Empty);
                        break;
                    case SubtitleColumn.Teletext:
                    case SubtitleColumn.OcrImage:
                    case SubtitleColumn.Layer:
                    case SubtitleColumn.PixelWidth:
                    case SubtitleColumn.ShotIn:
                    case SubtitleColumn.ShotOut:
                        item.SubItems.Add(string.Empty);
                        break;
                    case SubtitleColumn.Forced:
                        item.SubItems.Add(paragraph.Forced ? "✓" : string.Empty);
                        break;
                }
            }

            UpdateShotCells(item, paragraph);
            UpdateDetailCells(item, paragraph);
            return item;
        }

        private static string GetDisplayDuration(Paragraph paragraph)
        {
            if (paragraph.StartTime.IsMaxTime || paragraph.EndTime.IsMaxTime)
            {
                return "-";
            }

            return paragraph.Duration.ToShortDisplayString();
        }

        public void SelectNone()
        {
            SelectedIndices.Clear();
        }

        public int? SelectedRowPositionPercent { get; set; }

        private bool TryPlaceSelectedRow(ListViewItem item)
        {
            if (!SelectedRowPositionPercent.HasValue || !IsHandleCreated)
            {
                return false;
            }

            var topItem = TopItem;
            var rowHeight = item.Bounds.Height;
            if (topItem == null || rowHeight == 0)
            {
                return false;
            }

            var firstRowTop = topItem.Bounds.Top;
            var visibleRows = Math.Max(1, (ClientSize.Height - firstRowTop) / rowHeight);
            var rowsAbove = ((visibleRows - 1) * SelectedRowPositionPercent.Value + 50) / 100;
            var desiredTopIndex = Math.Min(Math.Max(0, item.Index - rowsAbove), Math.Max(0, Items.Count - visibleRows));
            if (desiredTopIndex != topItem.Index)
            {
                TopItem = Items[desiredTopIndex];
            }

            return true;
        }

        public void SelectIndexAndEnsureVisibleFaster(int index)
        {
            if(HasAssRowFilter){SelectAssFilteredIndex(index,false);return;}
            var topItem = TopItem;
            if (!IsValidIndex(index) || topItem == null)
            {
                return;
            }

            var itemHeight = GetItemRect(topItem.Index).Height;
            if (itemHeight == 0)
            {
                return;
            }

            BeginUpdate();
            SelectedIndices.Clear();

            var selectedItem = Items[index];
            selectedItem.Selected = true;
            selectedItem.Focused = true;

            if (TryPlaceSelectedRow(selectedItem))
            {
                EndUpdate();
                return;
            }

            var topIndex = topItem.Index;
            var numberOfVisibleItems = (Height - 30) / itemHeight;
            var bottomIndex = topIndex + numberOfVisibleItems;
            if (index >= bottomIndex)
            {
                Items[Math.Min(Items.Count - 1, index + numberOfVisibleItems / 2)].EnsureVisible();
            }
            else if (index < topIndex)
            {
                Items[Math.Max(0, index - numberOfVisibleItems / 2)].EnsureVisible();
            }

            EndUpdate();
        }

        public void SelectIndexAndEnsureVisible(int index, bool focus)
        {
            if(HasAssRowFilter){SelectAssFilteredIndex(index,focus);return;}
            if (!IsValidIndex(index))
            {
                return;
            }

            if (SelectedRowPositionPercent.HasValue && TopItem != null)
            {
                SelectNone();
                var selectedItem = Items[index];
                selectedItem.Selected = true;
                if (focus)
                {
                    selectedItem.Focused = true;
                }

                if (!TryPlaceSelectedRow(selectedItem))
                {
                    selectedItem.EnsureVisible();
                }

                return;
            }

            if (TopItem == null)
            {
                EnsureVisible(index);
                if (focus)
                {
                    Items[index].Focused = true;
                }
                return;
            }

            var itemHeight = GetItemRect(0).Height;
            if (itemHeight == 0)
            {
                return;
            }

            int bottomIndex = TopItem.Index + (Height - 30) / itemHeight;
            int itemsBeforeAfterCount = (bottomIndex - TopItem.Index) / 2 - 1;
            if (itemsBeforeAfterCount < 0)
            {
                itemsBeforeAfterCount = 1;
            }

            int beforeIndex = index - itemsBeforeAfterCount;
            if (beforeIndex < 0)
            {
                beforeIndex = 0;
            }

            int afterIndex = index + itemsBeforeAfterCount;
            if (afterIndex >= Items.Count)
            {
                afterIndex = Items.Count - 1;
            }

            SelectNone();
            var currentItem = Items[index];
            if (TopItem.Index <= beforeIndex && bottomIndex > afterIndex)
            {
                EnsureVisible(index);
                currentItem.Selected = true;
                if (focus)
                {
                    currentItem.Focused = true;
                }

                return;
            }

            EnsureVisible(beforeIndex);
            EnsureVisible(afterIndex);
            currentItem.Selected = true;
            if (focus)
            {
                currentItem.Focused = true;
            }
        }

        public void SelectIndexAndEnsureVisible(int index)
        {
            SelectIndexAndEnsureVisible(index, false);
        }

        public void SelectIndexAndEnsureVisible(Paragraph p)
        {
            SelectNone();
            if (p == null)
            {
                return;
            }

            for (int index = 0; index < Items.Count; index++)
            {
                ListViewItem item = Items[index];
                if (item.Tag as Paragraph == p ||
                    item.Text == p.Number.ToString(CultureInfo.InvariantCulture) &&
                    (ColumnIndexStart < 0 || item.SubItems[ColumnIndexStart].Text == GetDisplayTime(p.StartTime)) &&
                    (ColumnIndexEnd < 0 || item.SubItems[ColumnIndexEnd].Text == GetDisplayTime(p.EndTime)) &&
                    item.SubItems[ColumnIndexText].Text == p.Text)
                {
                    RestoreFirstVisibleIndex();
                    item.Selected = true;
                    item.EnsureVisible();
                    return;
                }
            }
        }

        public Paragraph GetSelectedParagraph(Subtitle subtitle)
        {
            if (subtitle != null && SelectedItems.Count > 0)
            {
                return subtitle.GetParagraphOrDefault(SelectedItems[0].Index);
            }

            return null;
        }

        public string GetText(int index)
        {
            if (IsValidIndex(index))
            {
                return Items[index].SubItems[ColumnIndexText].Text.Replace(_lineSeparatorString, Environment.NewLine);
            }

            return null;
        }

        public void SetText(int index, string text)
        {
            if (IsValidIndex(index))
            {
                ListViewItem item = Items[index];
                if (ColumnIndexText == 0)
                {
                    item.Text = text;
                }
                else if (ColumnIndexText > 0 && ColumnIndexText < item.SubItems.Count)
                {
                    item.SubItems[ColumnIndexText].Text = text.Replace(Environment.NewLine, _lineSeparatorString);
                }

                if (item.Tag is Paragraph paragraph)
                {
                    UpdateCpsAndWpm(item, paragraph);
                    UpdateDetailCells(item, paragraph, text);
                }
            }
        }

        public void SetTimeAndText(int index, Paragraph paragraph, Paragraph next)
        {
            if (paragraph == null)
            {
                return;
            }

            if (IsValidIndex(index))
            {
                ListViewItem item = Items[index];
                if (ColumnIndexStart >= 0)
                {
                    item.SubItems[ColumnIndexStart].Text = GetDisplayTime(paragraph.StartTime);
                }

                if (ColumnIndexEnd >= 0)
                {
                    item.SubItems[ColumnIndexEnd].Text = GetDisplayTime(paragraph.EndTime);
                }

                if (ColumnIndexDuration >= 0)
                {
                    item.SubItems[ColumnIndexDuration].Text = GetDisplayDuration(paragraph);
                }

                if (ColumnIndexGap >= 0)
                {
                    item.SubItems[ColumnIndexGap].Text = GetGap(paragraph, next);
                }

                if (ColumnIndexActor >= 0)
                {
                    item.SubItems[ColumnIndexActor].Text = paragraph.Actor;
                }

                if (ColumnIndexRegion >= 0)
                {
                    item.SubItems[ColumnIndexRegion].Text = paragraph.Region;
                }

                if (ColumnIndexText >= 0)
                {
                    item.SubItems[ColumnIndexText].Text = paragraph.Text.Replace(Environment.NewLine, _lineSeparatorString);
                }

                SetForced(index, paragraph.Forced);
                UpdateShotCells(Items[index], paragraph);
                UpdateDetailCells(item, paragraph);

                UpdateCpsAndWpm(item, paragraph);
            }
        }

        private void UpdateCpsAndWpm(ListViewItem item, Paragraph paragraph)
        {
            if (ColumnIndexCps >= 0)
            {
                item.SubItems[ColumnIndexCps].Text = $"{paragraph.GetCharactersPerSecond():0.00}";
            }
            if (ColumnIndexWpm >= 0)
            {
                item.SubItems[ColumnIndexWpm].Text = $"{paragraph.WordsPerMinute:0.00}";
            }
        }

        public void SetExtraText(int index, string text, Color color)
        {
            if (IsValidIndex(index))
            {
                if (GetColumnIndex(SubtitleColumn.Extra) == -1)
                {
                    ShowExtraColumn(string.Empty);
                }
                while (ColumnIndexExtra >= Items[index].SubItems.Count)
                {
                    Items[index].SubItems.Add(string.Empty);
                }

                if (ColumnIndexExtra >= 0)
                {
                    Items[index].SubItems[ColumnIndexExtra].Text = text;
                    Items[index].UseItemStyleForSubItems = false;
                    Items[index].SubItems[ColumnIndexExtra].BackColor = BackColor;
                    Items[index].SubItems[ColumnIndexExtra].ForeColor = color;
                }
            }
        }

        public void SetNetworkText(int index, string text, Color color)
        {
            if (IsValidIndex(index))
            {
                if (GetColumnIndex(SubtitleColumn.Network) == -1)
                {
                    ShowNetworkColumn(string.Empty);
                }
                while (ColumnIndexNetwork >= Items[index].SubItems.Count)
                {
                    Items[index].SubItems.Add(string.Empty);
                }

                if (ColumnIndexNetwork >= 0)
                {
                    Items[index].SubItems[ColumnIndexNetwork].Text = text;
                    Items[index].UseItemStyleForSubItems = false;
                    Items[index].SubItems[ColumnIndexNetwork].BackColor = Color.AntiqueWhite;
                    Items[index].SubItems[ColumnIndexNetwork].ForeColor = color;
                }
            }
        }

        public void SetOriginalText(int index, string text)
        {
            if (IsValidIndex(index) && Columns.Count >= ColumnIndexTextOriginal + 1)
            {
                if (GetColumnIndex(SubtitleColumn.TextOriginal) == -1)
                {
                    ShowOriginalTextColumn(string.Empty);
                }
                while (ColumnIndexTextOriginal >= Items[index].SubItems.Count)
                {
                    Items[index].SubItems.Add(string.Empty);
                }

                if (ColumnIndexTextOriginal >= 0)
                {
                    Items[index].SubItems[ColumnIndexTextOriginal].Text = text.Replace(Environment.NewLine, _lineSeparatorString);
                    Items[index].UseItemStyleForSubItems = false;
                    Items[index].SubItems[ColumnIndexTextOriginal].BackColor = BackColor;
                }
            }
        }

        public void SetDuration(int index, Paragraph paragraph, Paragraph next)
        {
            if (paragraph == null)
            {
                return;
            }

            if (IsValidIndex(index))
            {
                ListViewItem item = Items[index];
                if (ColumnIndexEnd >= 0)
                {
                    item.SubItems[ColumnIndexEnd].Text = GetDisplayTime(paragraph.EndTime);
                }

                if (ColumnIndexDuration >= 0)
                {
                    item.SubItems[ColumnIndexDuration].Text = GetDisplayDuration(paragraph);
                }

                if (ColumnIndexGap >= 0)
                {
                    item.SubItems[ColumnIndexGap].Text = GetGap(paragraph, next);
                }

                UpdateCpsAndWpm(item, paragraph);
            }
        }

        public void SetNumber(int index, string number)
        {
            if (IsValidIndex(index) && ColumnIndexNumber >= 0)
            {
                Items[index].SubItems[ColumnIndexNumber].Text = number;
            }
        }

        public void UpdateFrames(Subtitle subtitle)
        {
            if (Configuration.Settings?.General.UseTimeFormatHHMMSSFF == true || Configuration.Settings?.General.UseAbsoluteFrameNumbers == true)
            {
                BeginUpdate();
                for (int i = 0; i < subtitle.Paragraphs.Count; i++)
                {
                    if (IsValidIndex(i))
                    {
                        Paragraph p = subtitle.Paragraphs[i];
                        ListViewItem item = Items[i];
                        if (ColumnIndexStart >= 0)
                        {
                            item.SubItems[ColumnIndexStart].Text = GetDisplayTime(p.StartTime);
                        }

                        if (ColumnIndexEnd >= 0)
                        {
                            item.SubItems[ColumnIndexEnd].Text = GetDisplayTime(p.EndTime);
                        }

                        if (ColumnIndexDuration >= 0)
                        {
                            item.SubItems[ColumnIndexDuration].Text = GetDisplayDuration(p);
                        }
                    }
                }
                EndUpdate();
            }
        }

        public void SetStartTimeAndEndTimeSameDuration(int index, Paragraph paragraph)
        {
            if (paragraph == null)
            {
                return;
            }

            if (IsValidIndex(index))
            {
                ListViewItem item = Items[index];
                if (ColumnIndexStart >= 0)
                {
                    item.SubItems[ColumnIndexStart].Text = GetDisplayTime(paragraph.StartTime);
                }

                if (ColumnIndexEnd >= 0)
                {
                    item.SubItems[ColumnIndexEnd].Text = GetDisplayTime(paragraph.EndTime);
                }
            }
        }

        public void SetStartTimeAndDuration(int index, Paragraph paragraph, Paragraph next, Paragraph prev)
        {
            var sweep = new CutSweep();
            SetStartTimeAndDuration(index, paragraph, next, prev, ref sweep, true);
        }

        private void SetStartTimeAndDuration(int index, Paragraph paragraph, Paragraph next, Paragraph prev, ref CutSweep sweep, bool updatePrevious)
        {
            if (paragraph == null)
            {
                return;
            }

            if (IsValidIndex(index))
            {
                ListViewItem item = Items[index];
                if (ColumnIndexStart >= 0)
                {
                    item.SubItems[ColumnIndexStart].Text = GetDisplayTime(paragraph.StartTime);
                }

                if (ColumnIndexEnd >= 0)
                {
                    item.SubItems[ColumnIndexEnd].Text = GetDisplayTime(paragraph.EndTime);
                }

                if (ColumnIndexDuration >= 0)
                {
                    item.SubItems[ColumnIndexDuration].Text = GetDisplayDuration(paragraph);
                }

                UpdateCpsAndWpm(item, paragraph);
                UpdateShotCells(item, paragraph, ref sweep);
            }

            if (updatePrevious) SetGap(index - 1, prev, paragraph);
            SetGap(index, paragraph, next);
        }

        private int _hoverSelection = -1;

        private void SetHoverSelection(int index)
        {
            if (_hoverSelection == index) return;
            var old = _hoverSelection;
            _hoverSelection = index;
            if (IsValidIndex(old)) Invalidate(Items[old].Bounds);
            if (IsValidIndex(index)) Invalidate(Items[index].Bounds);
        }

        private void SetGap(int index, Paragraph paragraph, Paragraph next)
        {
            var item = IsValidIndex(index) ? Items[index] : null;
            var gap = item != null && ColumnIndexGap >= 0 ? item.SubItems[ColumnIndexGap] : null;
            if (gap != null)
            {
                var text = GetGap(paragraph, next);
                if (gap.Text != text) gap.Text = text;
            }

            if (!UseSyntaxColoring || _settings == null) return;
            if (gap != null)
            {
                var color = GetGapSyntaxColor(paragraph, next, true);
                if (gap.BackColor != color) gap.BackColor = color;
            }

            var end = item != null && ColumnIndexEnd >= 0 ? item.SubItems[ColumnIndexEnd] : null;
            var start = ColumnIndexStart >= 0 && IsValidIndex(index + 1) ? Items[index + 1].SubItems[ColumnIndexStart] : null;
            if (end == null && start == null) return;
            var boundary = GetGapSyntaxColor(paragraph, next, false);
            if (end != null && end.BackColor != boundary) end.BackColor = boundary;
            if (start != null && start.BackColor != boundary) start.BackColor = boundary;
        }

        private Color GetGapSyntaxColor(Paragraph paragraph, Paragraph next, bool isGapColumn)
        {
            if (paragraph == null || next == null || paragraph.EndTime.IsMaxTime || next.StartTime.IsMaxTime)
            {
                return BackColor;
            }

            var gap = next.StartTime.TotalMilliseconds - paragraph.EndTime.TotalMilliseconds;
            if (!isGapColumn && gap < 0)
            {
                return _settings.Tools.ListViewSyntaxColorOverlap ? _settings.Tools.ListViewSyntaxErrorColor : BackColor;
            }

            if (!isGapColumn && ColumnIndexGap >= 0)
            {
                return BackColor;
            }

            if (_settings.Tools.ListViewSyntaxColorGap && gap < _settings.General.MinimumMillisecondsBetweenLines)
            {
                return _settings.Tools.ListViewSyntaxErrorColor;
            }

            return ClassicSyntaxGap.Contains(gap) ? Color.Khaki : BackColor;
        }

        private static string GetGap(Paragraph paragraph, Paragraph next)
        {
            if (next == null || paragraph == null || next.StartTime.IsMaxTime || paragraph.EndTime.IsMaxTime)
            {
                return string.Empty;
            }

            return new TimeCode(next.StartTime.TotalMilliseconds - paragraph.EndTime.TotalMilliseconds).ToShortDisplayString();
        }

        public void SetBackgroundColor(int index, Color color, int columnNumber)
        {
            if (IsValidIndex(index))
            {
                ListViewItem item = Items[index];
                if (item.UseItemStyleForSubItems)
                {
                    item.UseItemStyleForSubItems = false;
                }

                if (columnNumber >= 0 && columnNumber < item.SubItems.Count)
                {
                    item.SubItems[columnNumber].BackColor = color;
                }
            }
        }

        public void SetBackgroundColor(int index, Color color)
        {
            UpdateItem(index, i => i.BackColor = color, si => si.BackColor = color);
        }

        public void SetForegroundColor(int index, Color color)
        {
            UpdateItem(index, i => i.ForeColor = color, si => si.ForeColor = color);
        }

        private void UpdateItem(int index, Action<ListViewItem> itemUpdater, Action<ListViewItem.ListViewSubItem> subItemUpdater)
        {
            if (!IsValidIndex(index))
            {
                return;
            }

            var item = Items[index];
            itemUpdater(item);

            if (ColumnIndexNumber >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexNumber]);
            }

            if (ColumnIndexStart >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexStart]);
            }

            if (ColumnIndexEnd >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexEnd]);
            }

            if (ColumnIndexDuration >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexDuration]);
            }

            if (ColumnIndexCps >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexCps]);
            }

            if (ColumnIndexWpm >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexWpm]);
            }

            if (ColumnIndexGap >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexGap]);
            }

            if (ColumnIndexText >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexText]);
            }

            if (ColumnIndexTextOriginal >= 0)
            {
                subItemUpdater(Items[index].SubItems[ColumnIndexTextOriginal]);
            }
        }

        public Color GetBackgroundColor(int index)
        {
            if (IsValidIndex(index))
            {
                ListViewItem item = Items[index];
                return item.BackColor;
            }

            return DefaultBackColor;
        }

        /// <summary>
        /// Removes all text and set background color
        /// </summary>
        /// <param name="index"></param>
        /// <param name="color"></param>
        public void ColorOut(int index, Color color)
        {
            if (IsValidIndex(index))
            {
                ListViewItem item = Items[index];
                item.Text = string.Empty;
                if (ColumnIndexStart >= 0)
                {
                    item.SubItems[ColumnIndexStart].Text = string.Empty;
                }

                if (ColumnIndexEnd >= 0)
                {
                    item.SubItems[ColumnIndexEnd].Text = string.Empty;
                }

                if (ColumnIndexDuration >= 0)
                {
                    item.SubItems[ColumnIndexDuration].Text = string.Empty;
                }

                if (ColumnIndexText >= 0)
                {
                    item.SubItems[ColumnIndexText].Text = string.Empty;
                }

                if (ColumnIndexGap >= 0)
                {
                    item.SubItems[ColumnIndexGap].Text = string.Empty;
                }

                SetBackgroundColor(index, color);
            }
        }

        public void HideNonVobSubColumns()
        {
            var numberIdx = GetColumnIndex(SubtitleColumn.Number);
            if (numberIdx >= 0)
            {
                Columns[numberIdx].Width = 0;
            }

            HideColumn(SubtitleColumn.End);
            HideColumn(SubtitleColumn.Duration);
            HideColumn(SubtitleColumn.CharactersPerSeconds);
            HideColumn(SubtitleColumn.WordsPerMinute);
        }

        public void SetCustomResize(EventHandler handler)
        {
            if (handler == null)
            {
                return;
            }

            Resize -= SubtitleListViewLastColumnFill;
            Resize += handler;
        }

        private bool IsValidIndex(int index)
        {
            return index >= 0 && index < Items.Count;
        }

        private FontStyle GetFontStyle() => SubtitleFontBold ? FontStyle.Bold : FontStyle.Regular;

        public void ShowState(int index, Paragraph paragraph)
        {
            if (paragraph == null)
            {
                return;
            }

            if (IsValidIndex(index))
            {
                Items[index].StateImageIndex = paragraph.Bookmark != null ? paragraph.BookmarkColor : -1;
            }
        }

        /// <summary>
        /// Get SelectedIndices as array for faster performance.
        /// </summary>
        /// <returns>SelectedIndices as int array</returns>
        public int[] GetSelectedIndices()
        {
            var selectedIndices = new int[SelectedIndices.Count];
            SelectedIndices.CopyTo(selectedIndices, 0);
            return selectedIndices;
        }

        public void SwapTextAndOriginalText(Subtitle subtitle, Subtitle subtitleOriginal)
        {
            if (ColumnIndexTextOriginal == -1 || ColumnIndexText == -1)
            {
                return;
            }

            (Columns[ColumnIndexTextOriginal].Text, Columns[ColumnIndexText].Text) = (Columns[ColumnIndexText].Text, Columns[ColumnIndexTextOriginal].Text);
            (SubtitleColumns[ColumnIndexTextOriginal], SubtitleColumns[ColumnIndexText]) = (SubtitleColumns[ColumnIndexText], SubtitleColumns[ColumnIndexTextOriginal]);
            UpdateColumnIndexes();
            BeginUpdate();
            var i = 0;
            foreach (ListViewItem item in Items)
            {
                var p = subtitle.GetParagraphOrDefault(i);
                if (p != null && ColumnIndexText < item.SubItems.Count)
                {
                    item.SubItems[ColumnIndexText].Text = p.Text.Replace(Environment.NewLine, _lineSeparatorString);
                }

                var original = OriginalCueResolver == null
                    ? Utilities.GetOriginalParagraph(i, p, subtitleOriginal.Paragraphs)
                    : OriginalCueResolver(i, p);
                if (original != null && ColumnIndexTextOriginal < item.SubItems.Count)
                {
                    item.SubItems[ColumnIndexTextOriginal].Text = original.Text.Replace(Environment.NewLine, _lineSeparatorString);
                }

                i++;
            }

            EndUpdate();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (disposing)
            {
                _setLastColumnWidthTimer?.Dispose();
                _syntaxColorLineTimer?.Dispose();
                _setStartAndDurationTimer?.Dispose();
                _syntaxCellToolTip?.Dispose();
            }
        }

        private void SetColumnWidthRetry(int columnIndex, int width)
        {
            width = Math.Max(columnIndex == ColumnIndexText || columnIndex == ColumnIndexTextOriginal ? 80 : 10, width);
            Columns[columnIndex].Width = width;
            Columns[columnIndex].Width = width;
        }
    }
}
