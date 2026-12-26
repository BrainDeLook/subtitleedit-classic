using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Controls
{
    public sealed class ClassicTrackTimeline : Control
    {
        private Subtitle _subtitle, _original;
        private sealed class CueEntry { public Paragraph Cue; public int Index; public int SelectionIndex; public bool Original; }
        private readonly List<CueEntry> _entries = new List<CueEntry>();
        private readonly Dictionary<int, Image> _thumbnails = new Dictionary<int, Image>();
        public bool ShowThumbnails { get; set; }
        public bool ShowCueRows { get; set; } = true;
        private bool _editOriginal;
        public bool EditOriginal { get => _editOriginal; set { if (_editOriginal == value) return; _editOriginal = value; Invalidate(); } }
        public bool OriginalReadOnly { get; set; }
        public bool ShowAllOriginal { get; set; } = true;
        public Action<int> SelectOriginalCue { get; set; }
        public Func<IReadOnlyDictionary<int, int>> OriginalSelectionMap { get; set; }
        public Action<int, double, double> CommitOriginalTime { get; set; }
        public Paragraph SelectedOriginalCue { get; private set; }
        public Subtitle OriginalSubtitle { get => _original; set { if (ReferenceEquals(_original, value)) return; _original = value; SelectedOriginalCue = null; _signature = int.MinValue; RefreshContent(); } }
        public bool HasThumbnail(int index) => _thumbnails.ContainsKey(index);
        public void SetThumbnail(int index, Image image) { if (_thumbnails.TryGetValue(index, out var old)) old.Dispose(); _thumbnails[index] = image; if (_thumbnails.Count > 24) { var first = _thumbnails.First(); _thumbnails.Remove(first.Key); first.Value.Dispose(); } Invalidate(); }
        public void ClearThumbnails() { foreach (var image in _thumbnails.Values) image.Dispose(); _thumbnails.Clear(); Invalidate(); }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearThumbnails();
                _cueFont?.Dispose();
            }
            base.Dispose(disposing);
        }
        private Color _barColor = Color.FromArgb(50, 73, 91);
        private Font _cueFont;
        private int _cueFontSize;

        public void SetAppearance(Color barColor, int cueFontSize)
        {
            if (_barColor == barColor && _cueFontSize == cueFontSize) return;
            _barColor = barColor;
            if (_cueFontSize != cueFontSize)
            {
                _cueFont?.Dispose();
                _cueFont = new Font(Font.FontFamily, cueFontSize, Font.Style);
                _cueFontSize = cueFontSize;
                UpdateScroll();
            }
            Invalidate();
        }
        private double _position, _secondsVisible = 45, _origin;
        private int _selectedIndex = -1, _signature;
        private string[] _tracks = new string[0];
        private int[] _cueTracks = new int[0];
        private readonly VScrollBar _scroll = new VScrollBar { Dock = DockStyle.Right, Visible = false, SmallChange = 1 };
        private const int LabelWidth = 150;
        private int RowHeight => Math.Max(28, (_cueFont ?? Font).Height + 8);
        private int HeaderHeight => ShowThumbnails ? 72 : 26;
        private int _drag = -1, _edge;
        private double _anchor, _start, _end;
        public Action<int> SelectCue { get; set; }
        public Action<int, double, double> CommitTime { get; set; }
        public Action<double> Seek { get; set; }
        public Subtitle Subtitle { get => _subtitle; set { if (ReferenceEquals(_subtitle, value)) return; _subtitle = value; _signature = int.MinValue; RefreshContent(); } }
        public double Position
        {
            get => _position;
            set
            {
                if (double.IsNaN(value) || double.IsInfinity(value)) return;
                value = Math.Max(0, value);
                if (Math.Abs(value - _position) < .00001) return;
                int oldHead = XAt(_position); _position = value;
                // Keep cue boxes and labels still while the playhead moves. Freeze the
                // viewport during a drag so playback cannot change mouse-to-time mapping.
                if (_drag < 0 && (value < _origin || value > _origin + SecondsVisible * .9))
                { _origin = Math.Max(0, value - SecondsVisible * .15); Invalidate(); }
                else { InvalidateHead(oldHead); InvalidateHead(XAt(value)); }
            }
        }
        public double SecondsVisible
        {
            get => _secondsVisible;
            set { if (double.IsNaN(value) || double.IsInfinity(value)) return; _secondsVisible = Math.Max(5, Math.Min(600, value)); _origin = Math.Max(0, _position - _secondsVisible / 3); Invalidate(); }
        }
        public int SelectedIndex
        {
            get => _selectedIndex;
            set { if (value == _selectedIndex) return; InvalidateCue(_selectedIndex); _selectedIndex = value; InvalidateCue(value); }
        }
        public double ViewStart => _origin;
        private int PlotWidth => Math.Max(1, Width - LabelWidth - (_scroll.Visible ? _scroll.Width : 0));
        private int XAt(double time) => LabelWidth + (int)Math.Round((time - _origin) / SecondsVisible * PlotWidth);
        private double TimeAt(int x) => Math.Max(0, _origin + (x - LabelWidth) * SecondsVisible / PlotWidth);
        private static string Track(Paragraph p) => "L" + p.Layer + " · " + (string.IsNullOrWhiteSpace(p.Actor) ? "—" : p.Actor);
        public ClassicTrackTimeline()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.FromArgb(24, 26, 29); ForeColor = Color.White; Height = 190; TabStop = true;
            Controls.Add(_scroll); _scroll.ValueChanged += (s,e) => Invalidate();
        }
        private void InvalidateHead(int x) { if (x >= LabelWidth - 2 && x <= LabelWidth + PlotWidth + 2) Invalidate(new Rectangle(x - 2, 20, 5, Math.Max(1, Height - 20))); }
        private Rectangle CueBounds(int index, double start, double end)
        {
            int x = XAt(start), right = XAt(end), y = HeaderHeight + 2 + (_cueTracks[index] - _scroll.Value) * RowHeight;
            return new Rectangle(Math.Max(LabelWidth, x), y, Math.Max(3, right - Math.Max(LabelWidth, x)), RowHeight - 4);
        }
        private void InvalidateCue(int index)
        {
            if (index < 0) return;
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.SelectionIndex != index || entry.Original != EditOriginal) continue;
                var bounds = CueBounds(i, entry.Cue.StartTime.TotalSeconds, entry.Cue.EndTime.TotalSeconds);
                bounds.Inflate(2, 2); Invalidate(bounds);
            }
        }
        public void RefreshContent()
        {
            unchecked
            {
                int signature = 17;
                foreach (var document in new[] { _subtitle, _original })
                    if (document != null) foreach (var p in document.Paragraphs)
                    { signature = signature * 31 + p.Layer; signature = signature * 31 + (p.Actor?.GetHashCode() ?? 0); signature = signature * 31 + (p.Text?.GetHashCode() ?? 0); signature = signature * 31 + p.StartTime.TotalMilliseconds.GetHashCode(); signature = signature * 31 + p.EndTime.TotalMilliseconds.GetHashCode(); }
                signature = signature * 31 + ShowAllOriginal.GetHashCode();
                if (signature == _signature) return;
                _signature = signature;
            }
            var names = new List<string>(); var rows = new Dictionary<string,int>();
            var originalSelections = OriginalSelectionMap?.Invoke();
            _entries.Clear();
            for (int source = 0; source < 2; source++)
            {
                var document = source == 0 ? _subtitle : _original;
                if (document == null) continue;
                for (int i = 0; i < document.Paragraphs.Count; i++)
                {
                    var cue = document.Paragraphs[i];
                    var selectionIndex = i;
                    if (source == 1)
                    {
                        selectionIndex = originalSelections != null ? (originalSelections.TryGetValue(i, out var pairedIndex) ? pairedIndex : -1) :
                            _subtitle == null ? -1 : _subtitle.Paragraphs.IndexOf(Utilities.GetOriginalParagraph(i, cue, _subtitle.Paragraphs));
                        if (!ShowAllOriginal && selectionIndex < 0) continue;
                    }
                    var name = (source == 1 ? ClassicTextTools.L("Оригинал · ", "Original · ") : _original?.Paragraphs.Count > 0 ? ClassicTextTools.L("Перевод · ", "Translation · ") : "") + Track(cue);
                    if (!rows.ContainsKey(name)) { rows[name] = names.Count; names.Add(name); }
                    _entries.Add(new CueEntry { Cue = cue, Index = i, SelectionIndex = selectionIndex, Original = source == 1 });
                }
            }
            _cueTracks = new int[_entries.Count];
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                var name = (entry.Original ? ClassicTextTools.L("Оригинал · ", "Original · ") : _original?.Paragraphs.Count > 0 ? ClassicTextTools.L("Перевод · ", "Translation · ") : "") + Track(entry.Cue);
                _cueTracks[i] = rows[name];
            }
            _tracks = names.ToArray(); UpdateScroll(); Invalidate();
        }
        private void UpdateScroll()
        {
            int visible = Math.Max(1, (Height - HeaderHeight) / RowHeight);
            _scroll.Visible = _tracks.Length > visible; _scroll.Maximum = Math.Max(0, _tracks.Length - 1); _scroll.LargeChange = visible;
            _scroll.Value = Math.Min(_scroll.Value, Math.Max(0, _tracks.Length - visible));
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (_scroll != null) UpdateScroll(); Invalidate(); }
        internal AudioVisualizer EmptyArtworkSource { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            EmptyArtworkSource?.DrawEmptyArtwork(e.Graphics, ClientSize, true);
            if (_subtitle == null) return;
            if (_cueTracks.Length != _entries.Count) RefreshContent();
            var g = e.Graphics;
            using (var grid = new Pen(Color.FromArgb(65,70,78))) using (var line = new Pen(Color.OrangeRed,2))
            {
                if (ShowCueRows)
                for (int r = _scroll.Value; r < _tracks.Length; r++) { int y = HeaderHeight + (r - _scroll.Value) * RowHeight; if (y >= Height) break; TextRenderer.DrawText(g,_tracks[r],Font,new Rectangle(3,y,LabelWidth-6,RowHeight),ForeColor,TextFormatFlags.EndEllipsis); g.DrawLine(grid,0,y,Width,y); }
                var minimumTickSeconds = SecondsVisible * (TextRenderer.MeasureText("00:00:00", Font).Width + 8) / PlotWidth;
                var tickSeconds = new[] { 1, 2, 5, 10, 15, 30, 60, 120, 300, 600 }.FirstOrDefault(step => step >= minimumTickSeconds);
                if (tickSeconds == 0) tickSeconds = 600;
                for (double t = Math.Ceiling(_origin / tickSeconds) * tickSeconds; t < _origin + SecondsVisible; t += tickSeconds) { int x = XAt(t); g.DrawLine(grid,x,HeaderHeight-6,x,Height); TextRenderer.DrawText(g,TimeSpan.FromSeconds(t).ToString(@"hh\:mm\:ss"),Font,new Point(x,1),ForeColor); }
                var saved = g.Save(); g.SetClip(new Rectangle(LabelWidth,HeaderHeight,PlotWidth,Math.Max(1,Height-HeaderHeight)),System.Drawing.Drawing2D.CombineMode.Intersect);
                using (var normal = new SolidBrush(_barColor)) using (var selected = new SolidBrush(Color.FromArgb(38,123,190)))
                if (ShowCueRows)
                for (int i = 0; i < _entries.Count; i++)
                {
                    var entry = _entries[i]; var cue = entry.Cue; double start = i == _drag ? _start : cue.StartTime.TotalSeconds, end = i == _drag ? _end : cue.EndTime.TotalSeconds;
                    if (end < _origin || start > _origin + SecondsVisible) continue;
                    var box = CueBounds(i,start,end); if (box.Bottom < HeaderHeight || box.Y >= Height || !box.IntersectsWith(e.ClipRectangle)) continue;
                    var isSelected = entry.SelectionIndex >= 0 && entry.SelectionIndex == _selectedIndex && entry.Original == EditOriginal;
                    var fill = isSelected || ReferenceEquals(entry.Cue, SelectedOriginalCue) ? selected : normal;
                    g.FillRectangle(fill, box);
                    var textColor = fill.Color.GetBrightness() > 0.60f ? Color.Black : Color.White;
                    TextRenderer.DrawText(g,HtmlUtil.RemoveHtmlTags(cue.Text,true),_cueFont ?? Font,box,textColor,TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping);
                }
                g.Restore(saved);
                if (ShowThumbnails)
                    foreach (var pair in _thumbnails)
                    {
                        var cue = _subtitle.GetParagraphOrDefault(pair.Key);
                        if (cue == null) continue;
                        int x = XAt(cue.StartTime.TotalSeconds);
                        if (x >= LabelWidth && x < LabelWidth + PlotWidth) g.DrawImage(pair.Value, new Rectangle(x, 22, 80, 45));
                    }
                int head = XAt(_position); if (head >= LabelWidth && head <= LabelWidth+PlotWidth) g.DrawLine(line,head,21,head,Height);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (!ShowCueRows) return; Focus(); if (_subtitle == null || e.X < LabelWidth || e.Button != MouseButtons.Left) return;
            double time = TimeAt(e.X); if (e.Y < HeaderHeight) { Seek?.Invoke(time); return; }
            int track = _scroll.Value + (e.Y - HeaderHeight) / RowHeight;
            SelectedOriginalCue = null;
            Invalidate();
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                var cue = entry.Cue;
                if (i >= _cueTracks.Length || _cueTracks[i] != track || time < cue.StartTime.TotalSeconds || time > cue.EndTime.TotalSeconds) continue;

                if (entry.Original)
                {
                    SelectedOriginalCue = cue;
                    SelectOriginalCue?.Invoke(entry.Index);
                    if (OriginalReadOnly) return;
                }
                else SelectCue?.Invoke(entry.Index);

                _drag = i;
                _start = cue.StartTime.TotalSeconds;
                _end = cue.EndTime.TotalSeconds;
                _anchor = time;
                var edge = SecondsVisible * 7 / PlotWidth;
                _edge = time - _start < edge ? -1 : _end - time < edge ? 1 : 0;
                Capture = true;
                break;
            }
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (_drag<0 || _subtitle==null || _drag>=_entries.Count) return;
            var cue=_entries[_drag].Cue; double delta=TimeAt(e.X)-_anchor;
            if(_edge==-1)_start=Math.Max(0,Math.Min(cue.EndTime.TotalSeconds-.01,cue.StartTime.TotalSeconds+delta));
            else if(_edge==1)_end=Math.Max(_start+.01,cue.EndTime.TotalSeconds+delta);
            else {_start=Math.Max(0,cue.StartTime.TotalSeconds+delta);_end=_start+cue.DurationTotalMilliseconds/1000;}
            Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if(!Capture && _drag>=0){_drag=-1;Invalidate();} }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if(_drag<0)return;int i=_drag;_drag=-1;Capture=false;var entry=_entries[i]; if(entry.Original)CommitOriginalTime?.Invoke(entry.Index,_start,_end);else CommitTime?.Invoke(entry.Index,_start,_end);RefreshContent();Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if(_drag>=0)return;if(_scroll.Visible && (ModifierKeys & Keys.Control)==0){_scroll.Value=Math.Max(0,Math.Min(Math.Max(0,_tracks.Length-_scroll.LargeChange),_scroll.Value+(e.Delta>0?-1:1)));return;}SecondsVisible*=e.Delta>0?.8:1.25; }
    }
}
