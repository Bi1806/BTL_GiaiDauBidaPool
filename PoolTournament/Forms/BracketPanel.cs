using System.Drawing.Drawing2D;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    // ==========================================
    // SƠ ĐỒ NHÁNH ĐẤU (trang Bracket)
    // ==========================================
    internal sealed class BracketPanel : Panel
    {
        // Bấm vào một ô trận trên sơ đồ
        public event Action<MatchModel>? MatchClicked;

        private readonly List<(RectangleF Rect, MatchModel Match)> _hits = new();

        private static readonly Color Panel2 = Color.FromArgb(14, 34, 82);
        private static readonly Color Warn = Color.FromArgb(255, 152, 0);
        private static readonly float DpiScale = ReadDpiScale();

        private static float ReadDpiScale()
        {
            try
            {
                using var g = Graphics.FromHwnd(IntPtr.Zero);
                return Math.Max(1f, g.DpiX / 96f);
            }
            catch
            {
                return 1f;
            }
        }

        private static int S(int px) => (int)Math.Round(px * DpiScale);

        private static readonly int BoxW = S(214), BoxH = S(58), GapX = S(64), GapY = S(22), Pad = S(24), HeadH = S(30);

        private static readonly Font NameFont = new("Segoe UI", 9.5f);
        private static readonly Font NameBold = new("Segoe UI", 9.5f, FontStyle.Bold);
        private static readonly Font TitleFont = new("Segoe UI", 10f, FontStyle.Bold);
        private static readonly Font SmallFont = new("Segoe UI", 8f);
        private static readonly Font BigFont = new("Segoe UI", 13f, FontStyle.Bold);

        private List<List<MatchModel>> _all = new();      // mọi vòng của giải
        private List<List<MatchModel>> _rounds = new();   // các vòng đang hiển thị

        // ---------- phân trang theo khung nhìn ----------
        private const float MinScale = 0.55f;
        private static readonly int ToolH = S(36);
        private bool _fit = true;
        private int? _from;                               // null = tự chọn vòng bắt đầu
        private int _displayFrom;
        private int _pageIndex;
        private int _pageSize = 1;
        private int _pageCount = 1;
        private float _scale = 1f, _offsetX;
        private RectangleF _btnFit, _btnRound, _btnPrevPage, _btnNextPage, _pageLabel;
        private Guid? _tournamentId;
        private Dictionary<Guid, PlayerModel> _players = new();
        private Dictionary<Guid, string> _tables = new();

        public BracketPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            AutoScroll = true;
            BackColor = UiPaint.Card;
        }

        public void SetData(
            List<MatchModel> knockout,
            Dictionary<Guid, PlayerModel> players,
            Dictionary<Guid, string> tables)
        {
            _players = players;
            _tables = tables;

            _all = knockout
            .GroupBy(m => m.RoundName)
            .OrderByDescending(g => RoundCode.KnockoutSize(g.Key))
            .Select(g => g.OrderBy(m => m.MatchNumber).ToList())
            .ToList();

            // đổi sang giải khác thì quay về tự chọn vòng
            var id = knockout.Count > 0 ? knockout[0].TournamentId : (Guid?)null;
            if (id != _tournamentId)
            {
                _tournamentId = id;
                _from = null;
                _pageIndex = 0;
            }

            UpdateView();
        }

        private int CalculatePageSize()
        {
            int availableHeight = Math.Max(BoxH, Height - ToolH - Pad * 2 - HeadH - S(12));
            int rowsPerPage = Math.Max(1, availableHeight / (BoxH + GapY));
            int pageSize = 1;
            while (pageSize <= rowsPerPage / 2) pageSize *= 2;
            return pageSize;
        }

        private int PageCount(int from) =>
            Math.Max(1, (int)Math.Ceiling((double)_all[from].Count / _pageSize));

        private List<List<MatchModel>> GetVisibleRounds(int from)
        {
            var rounds = new List<List<MatchModel>>();
            int firstMatchIndex = _pageIndex * _pageSize;

            for (int roundIndex = 0; roundIndex < _all.Count - from; roundIndex++)
            {
                int matchesPerPage = Math.Max(1, _pageSize >> roundIndex);
                int firstIndex = firstMatchIndex >> roundIndex;
                rounds.Add(_all[from + roundIndex].Skip(firstIndex).Take(matchesPerPage).ToList());
            }

            return rounds;
        }

        private SizeF ContentSize(int from)
        {
            int rounds = _all.Count - from;
            return new SizeF(
                Pad * 2 + rounds * (BoxW + GapX) + S(150),
                Pad * 2 + HeadH + _pageSize * (BoxH + GapY));
        }

        private float FitScale(int from)
        {
            var size = ContentSize(from);
            float w = Math.Max(1, Width - 4), h = Math.Max(1, Height - ToolH - 4);
            return Math.Min(1f, Math.Min(w / size.Width, h / size.Height));
        }

        // Chọn vòng bắt đầu và tỉ lệ thu phóng theo kích thước khung hiện tại
        private void UpdateView()
        {
            if (_all.Count == 0)
            {
                _rounds = _all;
                AutoScrollMinSize = Size.Empty;
                Invalidate();
                return;
            }

            int from = _from.HasValue
                ? Math.Clamp(_from.Value, 0, _all.Count - 1)
                : 0;
            _pageSize = CalculatePageSize();
            if (!_from.HasValue && _fit)
            {
                while (from < _all.Count - 1 && FitScale(from) < MinScale) from++;
            }
            _displayFrom = from;
            _pageCount = PageCount(from);
            _pageIndex = Math.Clamp(_pageIndex, 0, _pageCount - 1);
            _rounds = GetVisibleRounds(from);
            var size = ContentSize(from);

            if (_fit)
            {
                _scale = Math.Max(0.1f, FitScale(from));
                _offsetX = Math.Max(0, (Width - size.Width * _scale) / 2f);
                AutoScrollMinSize = Size.Empty;
            }
            else
            {
                _scale = 1f;
                _offsetX = 0;
                AutoScrollMinSize = new Size((int)size.Width, (int)size.Height + ToolH);
            }

            Invalidate();
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateView();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Invalidate(); // vẽ lại để thanh công cụ đứng yên khi cuộn
        }

        // Thanh công cụ vẽ cố định ở mép trên
        private void DrawToolbar(Graphics g)
        {
            g.ResetTransform();
            using var back = new SolidBrush(BackColor);
            g.FillRectangle(back, 0, 0, Width, ToolH);

            _btnFit = new RectangleF(S(10), S(5), S(150), S(26));
            _btnRound = new RectangleF(S(168), S(5), S(230), S(26));

            string from = _rounds.Count > 0 ? RoundCode.Display(_rounds[0][0].RoundName) : "";
            Chip(g, _btnFit, _fit ? "✓ Vừa khung hình" : "Vừa khung hình", _fit);
            Chip(g, _btnRound, $"Xem từ: {from}  ▾", false);

            int hiddenRounds = _displayFrom;
            if (hiddenRounds > 0)
                TextRenderer.DrawText(g, $"Ẩn {hiddenRounds} vòng đầu", SmallFont,
                    new Point((int)_btnRound.Right + S(10), S(11)), UiPaint.TextMuted);

            if (_pageCount > 1)
            {
                float right = Width - S(10);
                _btnNextPage = new RectangleF(right - S(32), S(5), S(32), S(26));
                _pageLabel = new RectangleF(_btnNextPage.X - S(76), S(5), S(70), S(26));
                _btnPrevPage = new RectangleF(_pageLabel.X - S(38), S(5), S(32), S(26));
                Chip(g, _btnPrevPage, "‹", _pageIndex > 0);
                Chip(g, _btnNextPage, "›", _pageIndex < _pageCount - 1);
                TextRenderer.DrawText(g, $"{_pageIndex + 1} / {_pageCount}", SmallFont,
                    Rectangle.Round(_pageLabel), UiPaint.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private static void Chip(Graphics g, RectangleF r, string text, bool on)
        {
            using var path = UiPaint.Round(r, 6);
            using var fill = new SolidBrush(on ? UiPaint.Gold : Panel2);
            g.FillPath(fill, path);
            TextRenderer.DrawText(g, text, NameFont, Rectangle.Round(r), on ? Color.Black : UiPaint.Gold,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void ShowRoundMenu()
        {
            var menu = new ContextMenuStrip();
            void Add(string text, int? from)
            {
                var item = new ToolStripMenuItem(text) { Checked = _from == from };
                item.Click += (s, e) =>
                {
                    _from = from;
                    _pageIndex = 0;
                    AutoScrollPosition = Point.Empty;
                    UpdateView();
                };
                menu.Items.Add(item);
            }

            Add("Tự động (vừa khung)", null);
            for (int i = 0; i < _all.Count; i++)
                Add("Từ " + RoundCode.Display(_all[i][0].RoundName), i);

            menu.Show(this, new Point((int)_btnRound.X, (int)_btnRound.Bottom));
        }

        private List<List<float>> ComputeCenters()
        {
            var centers = new List<List<float>>();

            for (int r = 0; r < _rounds.Count; r++)
            {
                var list = new List<float>();
                for (int i = 0; i < _rounds[r].Count; i++)
                {
                    if (r == 0)
                    {
                        list.Add(Pad + HeadH + i * (BoxH + GapY) + BoxH / 2f);
                    }
                    else
                    {
                        var prev = centers[r - 1];
                        int a = 2 * i, b = 2 * i + 1;
                        if (b < prev.Count) list.Add((prev[a] + prev[b]) / 2f);
                        else if (a < prev.Count) list.Add(prev[a]);
                        else list.Add(Pad + HeadH + i * (BoxH + GapY) + BoxH / 2f);
                    }
                }
                centers.Add(list);
            }

            return centers;
        }

        private string NameOf(Guid? id, MatchModel m)
        {
            if (id.HasValue && _players.TryGetValue(id.Value, out var p)) return p.FullName;
            return m.Status == MatchStatus.Completed ? "BYE" : "(chờ kết quả)";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            _hits.Clear();

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            if (_rounds.Count == 0)
            {
                using var sfc = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                using var bm = new SolidBrush(UiPaint.TextMuted);
                g.DrawString(
                    "Chưa có nhánh đấu.\nVào trang Bốc thăm để tạo nhánh loại trực tiếp.",
                    NameFont, bm, ClientRectangle, sfc);
                return;
            }

            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(AutoScrollPosition.X + _offsetX, AutoScrollPosition.Y + ToolH);
            g.ScaleTransform(_scale, _scale);

            var centers = ComputeCenters();

            using var linePen = new Pen(Color.FromArgb(60, 100, 170), 1.6f);
            using var sepPen = new Pen(Color.FromArgb(40, 80, 150), 1f);
            using var boxBrush = new SolidBrush(Panel2);
            using var txtBrush = new SolidBrush(UiPaint.TextMain);
            using var mutedBrush = new SolidBrush(UiPaint.TextMuted);
            using var goldBrush = new SolidBrush(UiPaint.Gold);
            using var warnBrush = new SolidBrush(Warn);
            using var sfName = new StringFormat
            {
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };
            using var sfScore = new StringFormat
            {
                Alignment = StringAlignment.Far,
                LineAlignment = StringAlignment.Center
            };
            using var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
            using var sfRight = new StringFormat { Alignment = StringAlignment.Far };

            for (int r = 0; r < _rounds.Count; r++)
            {
                float x = Pad + r * (BoxW + GapX);

                g.DrawString(RoundCode.Display(_rounds[r][0].RoundName), TitleFont, goldBrush,
                    new RectangleF(x, Pad - S(4), BoxW, S(22)), sfCenter);

                for (int i = 0; i < _rounds[r].Count; i++)
                {
                    var m = _rounds[r][i];
                    float cy = centers[r][i];
                    var rect = new RectangleF(x, cy - BoxH / 2f, BoxW, BoxH);

                    // đường nối sang vòng sau
                    if (r < _rounds.Count - 1)
                    {
                        int ni = i / 2;
                        if (ni < centers[r + 1].Count)
                        {
                            float ncy = centers[r + 1][ni];
                            float midX = x + BoxW + GapX / 2f;
                            g.DrawLines(linePen, new[]
                            {
                                    new PointF(x + BoxW, cy),
                                    new PointF(midX, cy),
                                    new PointF(midX, ncy),
                                    new PointF(x + BoxW + GapX, ncy)
                                });
                        }
                    }

                    _hits.Add((rect, m));

                    using var path = UiPaint.Round(rect, 8);
                    g.FillPath(boxBrush, path);

                    Color border = m.Status == MatchStatus.Ongoing ? Warn
                        : m.Status == MatchStatus.Completed ? Color.FromArgb(48, 110, 200)
                        : UiPaint.CardBorder;
                    using (var pen = new Pen(border, m.Status == MatchStatus.Ongoing ? 2f : 1.2f))
                        g.DrawPath(pen, path);

                    g.DrawLine(sepPen, rect.X + 8, cy, rect.Right - 8, cy);

                    bool done = m.Status == MatchStatus.Completed;
                    bool w1 = done && m.WinnerId.HasValue && m.WinnerId == m.Player1Id;
                    bool w2 = done && m.WinnerId.HasValue && m.WinnerId == m.Player2Id;
                    bool both = m.Player1Id.HasValue && m.Player2Id.HasValue;

                    var r1 = new RectangleF(rect.X + S(10), rect.Y + 2, BoxW - S(52), BoxH / 2f - 2);
                    var r2 = new RectangleF(rect.X + S(10), cy, BoxW - S(52), BoxH / 2f - 2);
                    var s1 = new RectangleF(rect.Right - S(40), rect.Y + 2, S(30), BoxH / 2f - 2);
                    var s2 = new RectangleF(rect.Right - S(40), cy, S(30), BoxH / 2f - 2);

                    g.DrawString(NameOf(m.Player1Id, m), w1 ? NameBold : NameFont,
                        w1 ? goldBrush : (m.Player1Id.HasValue ? txtBrush : mutedBrush), r1, sfName);
                    g.DrawString(NameOf(m.Player2Id, m), w2 ? NameBold : NameFont,
                        w2 ? goldBrush : (m.Player2Id.HasValue ? txtBrush : mutedBrush), r2, sfName);

                    // hiện cả tỉ số trực tiếp của trận đang đấu
                    if (both && (done || m.Status == MatchStatus.Ongoing))
                    {
                        g.DrawString(m.ScorePlayer1.ToString(), w1 ? NameBold : NameFont,
                            w1 ? goldBrush : txtBrush, s1, sfScore);
                        g.DrawString(m.ScorePlayer2.ToString(), w2 ? NameBold : NameFont,
                            w2 ? goldBrush : txtBrush, s2, sfScore);
                    }

                    // tên bàn đang đấu
                    if (m.TableId.HasValue && _tables.TryGetValue(m.TableId.Value, out var tn))
                    {
                        g.DrawString(tn, SmallFont, warnBrush,
                            new RectangleF(rect.X, rect.Y - S(15), BoxW, S(14)), sfRight);
                    }
                }
            }

            // nhà vô địch
            var last = _rounds[_rounds.Count - 1];
            if (last.Count == 1 && RoundCode.KnockoutSize(last[0].RoundName) == 2
                && last[0].Status == MatchStatus.Completed && last[0].WinnerId.HasValue)
            {
                float fx = Pad + (_rounds.Count - 1) * (BoxW + GapX) + BoxW;
                float fcy = centers[_rounds.Count - 1][0];

                g.DrawLine(linePen, fx, fcy, fx + S(22), fcy);
                UiPaint.DrawIcon(g, IconKind.Trophy,
                    new RectangleF(fx + S(26), fcy - S(24), S(48), S(48)), UiPaint.Gold);

                string champion = _players.TryGetValue(last[0].WinnerId!.Value, out var cp)
                    ? cp.FullName : "";

                g.DrawString("NHÀ VÔ ĐỊCH", SmallFont, mutedBrush, fx + S(80), fcy - S(20));
                g.DrawString(champion, BigFont, goldBrush, fx + S(80), fcy - S(4));
            }

            DrawToolbar(g);
        }

        // Đổi toạ độ chuột sang toạ độ sơ đồ (đã trừ phần cuộn)
        private MatchModel? HitTest(Point p)
        {
            if (p.Y < ToolH) return null;
            float x = (p.X - AutoScrollPosition.X - _offsetX) / _scale;
            float y = (p.Y - AutoScrollPosition.Y - ToolH) / _scale;
            return _hits.FirstOrDefault(h => h.Rect.Contains(x, y)).Match;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool onButton = _all.Count > 0 && (_btnFit.Contains(e.Location) || _btnRound.Contains(e.Location)
                || (_pageCount > 1 && (_btnPrevPage.Contains(e.Location) || _btnNextPage.Contains(e.Location))));
            Cursor = onButton || HitTest(e.Location) != null ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            if (_all.Count > 0 && _btnFit.Contains(e.Location))
            {
                _fit = !_fit;
                AutoScrollPosition = Point.Empty;
                UpdateView();
            }
            else if (_all.Count > 0 && _btnRound.Contains(e.Location))
                ShowRoundMenu();
            else if (_pageCount > 1 && _btnPrevPage.Contains(e.Location) && _pageIndex > 0)
            {
                _pageIndex--;
                AutoScrollPosition = Point.Empty;
                UpdateView();
            }
            else if (_pageCount > 1 && _btnNextPage.Contains(e.Location) && _pageIndex < _pageCount - 1)
            {
                _pageIndex++;
                AutoScrollPosition = Point.Empty;
                UpdateView();
            }
            else if (HitTest(e.Location) is { } m)
                MatchClicked?.Invoke(m);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
        }
    }
}