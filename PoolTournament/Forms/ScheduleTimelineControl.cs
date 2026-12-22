using PoolTournament.Models;
using PoolTournament.Services;
using System.ComponentModel;

namespace PoolTournament.Forms
{
    internal sealed record TimelineMoveRequest(Guid MatchId, Guid? TableId, DateTime StartLocal);
    internal sealed record TimelineDragPayload(Guid MatchId, bool FromUnscheduled);

    /// <summary>
    /// Timeline theo bàn trong một ngày: hiển thị các trận đã xếp lịch, hỗ trợ kéo-thả
    /// sang bàn/khung giờ khác hoặc kéo trận chưa xếp từ danh sách bên trái vào timeline.
    /// </summary>
    internal sealed class ScheduleTimelineControl : Control
    {
        private const int GutterWidth = 66;
        private const int HeaderHeight = 36;
        private const int HourHeight = 52;
        private const int SnapMinutes = 15;

        private readonly List<ScheduleRow> _rows = new();
        private readonly List<TimelineTable> _tables = new();
        private readonly List<Rectangle> _blockRects = new();
        private readonly List<Guid> _blockIds = new();

        private DateTime _day = DateTime.Today;
        private TimeSpan _dayOpen = new(8, 0, 0);
        private TimeSpan _dayClose = new(22, 0, 0);
        private int _defaultDuration = TournamentService.DefaultMatchMinutes;
        private bool _readOnly;
        private Rectangle? _dropPreview;
        private Guid? _downMatchId;
        private Point _downPoint;
        private bool _dragStarted;

        public event EventHandler<TimelineMoveRequest>? MatchMoved;
        public event EventHandler<Guid>? MatchClicked;

        [DefaultValue("")]
        public bool ReadOnly
        {
            get => _readOnly;
            set { _readOnly = value; AllowDrop = !value; Invalidate(); }
        }

        public ScheduleTimelineControl()
        {
            DoubleBuffered = true;
            AllowDrop = true;
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 8.5f);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        public void UpdateData(
            IEnumerable<ScheduleRow> rows,
            IEnumerable<TimelineTable> tables,
            DateTime day,
            ScheduleConfig? config,
            int defaultDuration)
        {
            _rows.Clear();
            _rows.AddRange(rows);
            _tables.Clear();
            _tables.AddRange(tables);
            _day = day.Date;
            if (config != null)
            {
                _dayOpen = config.DayOpen;
                _dayClose = config.DayClose;
            }
            _defaultDuration = defaultDuration > 0 ? defaultDuration : TournamentService.DefaultMatchMinutes;
            _dropPreview = null;
            Invalidate();
        }

        private int TotalHours => Math.Max(1, (int)Math.Ceiling((_dayClose - _dayOpen).TotalHours));
        private int CanvasHeight => HeaderHeight + TotalHours * HourHeight;
        private int ColumnWidth => Math.Max(80, (Width - GutterWidth) / Math.Max(1, _tables.Count));

        private DateTime DayOpenLocal => _day.Add(_dayOpen);
        private DateTime DayCloseLocal => _day.Add(_dayClose);

        private Rectangle BlockRect(ScheduleRow row, int col)
        {
            var start = row.StartLocal!.Value;
            var end = row.EndLocal ?? start.AddMinutes(row.Match.EstimatedMinutes > 0
                ? row.Match.EstimatedMinutes : _defaultDuration);
            double y1 = (start - DayOpenLocal).TotalMinutes / 60.0 * HourHeight;
            double y2 = (end - DayOpenLocal).TotalMinutes / 60.0 * HourHeight;
            int top = HeaderHeight + (int)Math.Round(y1);
            int height = Math.Max(22, (int)Math.Round(y2 - y1) - 2);
            int x = GutterWidth + col * ColumnWidth + 3;
            return new Rectangle(x, top, ColumnWidth - 6, height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using var headerBrush = new SolidBrush(Color.FromArgb(32, 32, 36));
            using var gutterBrush = new SolidBrush(Color.FromArgb(24, 24, 28));
            using var linePen = new Pen(Color.FromArgb(50, 50, 56));
            using var halfPen = new Pen(Color.FromArgb(34, 34, 40));
            using var colPen = new Pen(Color.FromArgb(60, 60, 66));
            using var nowPen = new Pen(Color.FromArgb(255, 193, 7), 2);
            using var titleFont = new Font("Segoe UI", 9f, FontStyle.Bold);
            using var hourFont = new Font("Segoe UI", 8.5f);
            using var blockFont = new Font("Segoe UI", 8f, FontStyle.Bold);
            using var subFont = new Font("Segoe UI", 7.5f);
            StringFormat fmt = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            int canvasW = Math.Max(Width, GutterWidth + _tables.Count * ColumnWidth);
            g.FillRectangle(headerBrush, 0, 0, canvasW, HeaderHeight);
            g.FillRectangle(gutterBrush, 0, HeaderHeight, GutterWidth, CanvasHeight - HeaderHeight);

            for (int c = 0; c < _tables.Count; c++)
            {
                int x = GutterWidth + c * ColumnWidth;
                g.DrawLine(colPen, x, 0, x, CanvasHeight);
                g.DrawString(_tables[c].Name, titleFont, Brushes.White,
                    new RectangleF(x + 2, 0, ColumnWidth - 4, HeaderHeight), fmt);
            }
            int endX = GutterWidth + _tables.Count * ColumnWidth;
            g.DrawLine(colPen, endX, 0, endX, CanvasHeight);
            g.DrawString("Giờ", titleFont, Brushes.LightGray, new RectangleF(0, 0, GutterWidth, HeaderHeight), fmt);
            g.DrawLine(linePen, 0, HeaderHeight, canvasW, HeaderHeight);

            for (int h = 0; h < TotalHours; h++)
            {
                int y = HeaderHeight + h * HourHeight;
                g.DrawLine(linePen, 0, y, canvasW, y);
                g.DrawString($"{(_dayOpen.Hours + h) % 24:00}:00", hourFont, Brushes.LightGray,
                    new RectangleF(0, y, GutterWidth - 4, 20), new StringFormat { Alignment = StringAlignment.Far });
                if (y + HourHeight / 2 < CanvasHeight)
                    g.DrawLine(halfPen, GutterWidth, y + HourHeight / 2, canvasW, y + HourHeight / 2);
            }
            g.DrawLine(linePen, 0, CanvasHeight, canvasW, CanvasHeight);

            if (_day == DateTime.Today)
            {
                double nowMinutes = (DateTime.Now - DayOpenLocal).TotalMinutes;
                if (nowMinutes >= 0 && nowMinutes <= (_dayClose - _dayOpen).TotalMinutes)
                {
                    int ny = HeaderHeight + (int)(nowMinutes / 60.0 * HourHeight);
                    g.DrawLine(nowPen, GutterWidth, ny, canvasW, ny);
                }
            }

            _blockRects.Clear();
            _blockIds.Clear();
            var tableIndex = _tables.Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i);

            foreach (var row in _rows.Where(r => r.StartLocal.HasValue && r.StartLocal.Value.Date == _day))
            {
                if (!row.Match.TableId.HasValue || !tableIndex.TryGetValue(row.Match.TableId.Value, out int col)) continue;
                var rect = BlockRect(row, col);
                if (rect.Bottom < HeaderHeight || rect.Top > CanvasHeight) continue;

                Color fill = row.Match.Status switch
                {
                    MatchStatus.Ongoing => Color.FromArgb(40, 120, 70),
                    MatchStatus.Completed => Color.FromArgb(60, 60, 66),
                    _ => row.Match.RoundName == RoundCode.Group
                        ? Color.FromArgb(30, 78, 120)
                        : Color.FromArgb(120, 86, 20)
                };
                Color border = row.Match.Status == MatchStatus.Ongoing ? UiTheme.Ok : UiTheme.Gold;
                using var brush = new SolidBrush(fill);
                using var pen = new Pen(border);
                using var path = RoundedRect(rect, 5);
                g.FillPath(brush, path);
                g.DrawPath(pen, path);

                string line1 = $"#{row.Match.MatchNumber} {row.RoundDisplay}";
                string line2 = $"{Short(row.Player1Name)} - {Short(row.Player2Name)}";
                string line3 = $"{row.StartLocal!.Value:HH:mm}-{row.EndLocal?.ToLocalTime() ?? row.StartLocal.Value.AddMinutes(_defaultDuration):HH:mm}";
                var textRect = new RectangleF(rect.X + 4, rect.Y + 2, rect.Width - 8, rect.Height - 4);
                g.DrawString(line1, blockFont, Brushes.White, textRect);
                if (rect.Height >= 38) g.DrawString(line2, subFont, Brushes.Gainsboro, textRect with { Y = textRect.Y + 14 });
                if (rect.Height >= 52) g.DrawString(line3, subFont, Brushes.LightYellow, textRect with { Y = textRect.Y + 28 });

                _blockRects.Add(rect);
                _blockIds.Add(row.Match.Id);
            }

            if (_dropPreview.HasValue)
            {
                using var previewPen = new Pen(UiTheme.Gold, 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                using var previewBrush = new SolidBrush(Color.FromArgb(70, 255, 193, 7));
                g.FillRectangle(previewBrush, _dropPreview.Value);
                g.DrawRectangle(previewPen, _dropPreview.Value);
            }
        }

        private static string Short(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length <= 1) return name;
            return parts[0] + " " + parts[^1][..1] + ".";
        }

        private static System.Drawing.Drawing2D.GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            p.AddArc(r.X, r.Y, radius * 2, radius * 2, 180, 90);
            p.AddArc(r.Right - radius * 2, r.Y, radius * 2, radius * 2, 270, 90);
            p.AddArc(r.Right - radius * 2, r.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
            p.AddArc(r.X, r.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        private int HitBlock(Point pt)
        {
            for (int i = 0; i < _blockRects.Count; i++)
                if (_blockRects[i].Contains(pt)) return i;
            return -1;
        }

        private bool TryResolveDrop(Point pt, out Guid? tableId, out DateTime start, out Rectangle preview)
        {
            tableId = null;
            start = DayOpenLocal;
            preview = Rectangle.Empty;
            if (_tables.Count == 0 || pt.X < GutterWidth || pt.Y < HeaderHeight) return false;

            int col = Math.Clamp((pt.X - GutterWidth) / ColumnWidth, 0, _tables.Count - 1);
            int duration = (int)Math.Round((_dayClose - _dayOpen).TotalMinutes) > 0 ? _defaultDuration : TournamentService.DefaultMatchMinutes;
            double maxMinutes = (_dayClose - _dayOpen).TotalMinutes - duration;
            if (maxMinutes < 0) maxMinutes = 0;

            double rawMinutes = (pt.Y - HeaderHeight) / (double)HourHeight * 60.0;
            double snapped = Math.Floor(Math.Clamp(rawMinutes, 0, maxMinutes) / SnapMinutes) * SnapMinutes;
            start = DayOpenLocal.AddMinutes(snapped);
            tableId = _tables[col].Id;
            int top = HeaderHeight + (int)Math.Round(snapped / 60.0 * HourHeight);
            int height = Math.Max(22, (int)Math.Round(duration / 60.0 * HourHeight) - 2);
            preview = new Rectangle(GutterWidth + col * ColumnWidth + 3, top, ColumnWidth - 6, height);
            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _downMatchId = null;
            _dragStarted = false;
            if (e.Button != MouseButtons.Left) return;
            int idx = HitBlock(e.Location);
            if (idx < 0) return;
            var row = _rows.FirstOrDefault(r => r.Match.Id == _blockIds[idx]);
            if (row == null) return;
            _downMatchId = row.Match.Id;
            _downPoint = e.Location;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_downMatchId == null || _dragStarted) return;
            if (e.Button != MouseButtons.Left) { _downMatchId = null; return; }
            if (Math.Abs(e.X - _downPoint.X) < 5 && Math.Abs(e.Y - _downPoint.Y) < 5) return;
            _dragStarted = true;
            var id = _downMatchId.Value;
            _downMatchId = null;
            if (_readOnly) return;
            var row = _rows.FirstOrDefault(r => r.Match.Id == id);
            if (row == null || row.Match.Status == MatchStatus.Ongoing || row.Match.Status == MatchStatus.Completed) return;
            DoDragDrop(new TimelineDragPayload(id, false), DragDropEffects.Move);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_downMatchId.HasValue && !_dragStarted)
                MatchClicked?.Invoke(this, _downMatchId.Value);
            _downMatchId = null;
            _dragStarted = false;
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            if (_readOnly || e.Data == null || !e.Data.GetDataPresent(typeof(TimelineDragPayload)))
            {
                e.Effect = DragDropEffects.None;
                _dropPreview = null;
                Invalidate();
                return;
            }
            Point pt = PointToClient(new Point(e.X, e.Y));
            if (TryResolveDrop(pt, out _, out _, out var preview))
            {
                e.Effect = DragDropEffects.Move;
                _dropPreview = preview;
            }
            else
            {
                e.Effect = DragDropEffects.None;
                _dropPreview = null;
            }
            Invalidate();
        }

        protected override void OnDragLeave(EventArgs e)
        {
            base.OnDragLeave(e);
            _dropPreview = null;
            Invalidate();
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            _dropPreview = null;
            Invalidate();
            if (_readOnly || e.Data == null || !e.Data.GetDataPresent(typeof(TimelineDragPayload))) return;
            if (e.Data?.GetData(typeof(TimelineDragPayload)) is not TimelineDragPayload payload) return;
            Point pt = PointToClient(new Point(e.X, e.Y));
            if (!TryResolveDrop(pt, out var tableId, out var start, out _)) return;
            MatchMoved?.Invoke(this, new TimelineMoveRequest(payload.MatchId, tableId, start));
        }
    }

    internal sealed record TimelineTable(Guid Id, string Name);
}
