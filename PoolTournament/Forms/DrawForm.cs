using System.Drawing.Drawing2D;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    // ==========================================
    // TRANG BỐC THĂM & XẾP BÀN
    //   1. Chọn giải đấu (cơ thủ lấy từ danh sách đã đăng ký giải)
    //   2. Bốc thăm: chia bảng hoặc loại trực tiếp -> lưu vào Supabase
    //   3. Xếp bàn: đưa các trận đã đủ 2 cơ thủ lên các bàn đang trống
    //   4. Thi đấu: nhập tỉ số, trả bàn, tự đưa trận kế tiếp lên bàn
    //   5. Xem lịch thi đấu / bảng xếp hạng / sơ đồ nhánh đấu
    // ==========================================
    public partial class DrawForm : Form
    {
        private static readonly Color Panel2 = Color.FromArgb(14, 34, 82);
        private static readonly Color Ok = Color.FromArgb(76, 175, 80);
        private static readonly Color Warn = Color.FromArgb(255, 152, 0);
        private static readonly Color Danger = Color.FromArgb(170, 50, 50);
        private static readonly Font BoldFont = new("Segoe UI", 10f, FontStyle.Bold);
        private static readonly Color TabIdle = Color.FromArgb(22, 50, 118);

        // Quy đổi kích thước pixel theo DPI màn hình (font tự scale, pixel thì phải tự scale)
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

        // ==========================================
        // CÁC LỚP PHỤ
        // ==========================================
        private sealed class TournamentItem
        {
            public TournamentModel Model { get; }
            public TournamentItem(TournamentModel m) { Model = m; }
            public override string ToString() => $"{Model.Title}  ·  {StatusText(Model.Status)}";
        }

        private sealed class TableItem
        {
            public Guid Id { get; }
            public string Text { get; }
            public TableItem(Guid id, string text) { Id = id; Text = text; }
            public override string ToString() => Text;
        }

        private sealed class FilterItem
        {
            public string Value { get; }
            public string Text { get; }
            public FilterItem(string value, string text) { Value = value; Text = text; }
            public override string ToString() => Text;
        }

        // ---------- thẻ thống kê ----------
        private sealed class StatCard : BufferedPanel
        {
            private readonly IconKind _icon;
            private readonly Color _accent;
            private readonly string _caption;
            private string _value = "—";
            private string _hint = "";

            public StatCard(IconKind icon, Color accent, string caption)
            {
                _icon = icon;
                _accent = accent;
                _caption = caption;
                BackColor = UiPaint.Bg;
                Dock = DockStyle.Fill;
                Margin = new Padding(0, 0, S(12), 0);
            }

            public void Set(string value, string hint)
            {
                _value = value;
                _hint = hint;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
                using var path = UiPaint.Round(rect, 14);
                UiPaint.FillCard(g, path, rect, 0f);
                using (var border = new Pen(UiPaint.CardBorder)) g.DrawPath(border, path);

                float iconSize = S(48);
                var iconBox = new RectangleF(S(16), (Height - iconSize) / 2f, iconSize, iconSize);
                using (var ib = new SolidBrush(Color.FromArgb(40, _accent))) g.FillEllipse(ib, iconBox);
                UiPaint.DrawIcon(g, _icon, RectangleF.Inflate(iconBox, -S(12), -S(12)), _accent);

                float textX = S(76);
                float textW = Math.Max(40f, Width - textX - S(10));

                using var sf = new StringFormat(StringFormat.GenericTypographic)
                {
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                };
                using var fVal = new Font("Segoe UI", 17F, FontStyle.Bold, GraphicsUnit.Point);
                using var fCap = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
                using var fHint = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
                using var bVal = new SolidBrush(Color.White);
                using var bCap = new SolidBrush(_accent);
                using var bHint = new SolidBrush(UiPaint.TextMuted);

                float hVal = g.MeasureString(_value, fVal, (int)textW, sf).Height;
                float hCap = g.MeasureString(_caption, fCap, (int)textW, sf).Height;
                float hHint = g.MeasureString(_hint.Length == 0 ? " " : _hint, fHint, (int)textW, sf).Height;

                float totalH = hVal + 2f + hCap + 1f + hHint;
                float y = Math.Max(6f, (Height - totalH) / 2f);

                g.DrawString(_value, fVal, bVal, new RectangleF(textX, y, textW, hVal + 2f), sf);
                y += hVal + 2f;
                g.DrawString(_caption, fCap, bCap, new RectangleF(textX, y, textW, hCap + 2f), sf);
                y += hCap + 1f;
                g.DrawString(_hint, fHint, bHint, new RectangleF(textX, y, textW, hHint + 2f), sf);
            }
        }

        // ---------- sơ đồ nhánh đấu ----------
        private sealed class BracketPanel : Panel
        {
            private static readonly int BoxW = S(214), BoxH = S(58), GapX = S(64), GapY = S(22), Pad = S(24), HeadH = S(30);

            private static readonly Font NameFont = new("Segoe UI", 9.5f);
            private static readonly Font NameBold = new("Segoe UI", 9.5f, FontStyle.Bold);
            private static readonly Font TitleFont = new("Segoe UI", 10f, FontStyle.Bold);
            private static readonly Font SmallFont = new("Segoe UI", 8f);
            private static readonly Font BigFont = new("Segoe UI", 13f, FontStyle.Bold);

            private List<List<MatchModel>> _rounds = new();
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

                _rounds = knockout
                    .GroupBy(m => m.RoundName)
                    .OrderByDescending(g => RoundCode.KnockoutSize(g.Key))
                    .Select(g => g.OrderBy(m => m.MatchNumber).ToList())
                    .ToList();

                if (_rounds.Count == 0)
                {
                    AutoScrollMinSize = Size.Empty;
                }
                else
                {
                    int first = _rounds[0].Count;
                    AutoScrollMinSize = new Size(
                        Pad * 2 + _rounds.Count * (BoxW + GapX) + S(230),
                        Pad * 2 + HeadH + first * (BoxH + GapY));
                }

                Invalidate();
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
                        "Chưa có nhánh loại trực tiếp.\nGiải loại trực tiếp: bốc thăm để tạo nhánh.\nGiải có vòng bảng: xong vòng bảng thì tạo nhánh ở tab Bảng xếp hạng.",
                        NameFont, bm, ClientRectangle, sfc);
                    return;
                }

                g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);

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

                        if (done && both)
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
            }
        }

        // ---------- hiệu ứng bốc thăm ----------
        private sealed class DrawAnimationDialog : Form
        {
            private readonly List<string> _names;
            private readonly System.Windows.Forms.Timer _timer = new() { Interval = 70 };
            private readonly Random _rnd = new();
            private string _current = "";
            private int _ball = 1;
            private int _dots;

            public DrawAnimationDialog(List<string> names)
            {
                _names = names.Count > 0 ? names : new List<string> { "..." };
                _current = _names[0];

                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                ClientSize = new Size(S(520), S(270));
                BackColor = UiPaint.Bg;
                DoubleBuffered = true;

                _timer.Tick += (s, e) =>
                {
                    _current = _names[_rnd.Next(_names.Count)];
                    _ball = _ball % 15 + 1;
                    _dots = (_dots + 1) % 40;
                    Invalidate();
                };
                _timer.Start();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                var rect = new RectangleF(1, 1, Width - 3, Height - 3);
                using (var path = UiPaint.Round(rect, 18))
                {
                    UiPaint.FillCard(g, path, rect, 0.6f);
                    using var border = new Pen(UiPaint.Gold, 2f);
                    g.DrawPath(border, path);
                }

                UiPaint.DrawBall(g, new RectangleF(Width / 2f - S(40), S(26), S(80), S(80)), _ball);

                using var sf = new StringFormat { Alignment = StringAlignment.Center };
                using var fTitle = new Font("Segoe UI", 14f, FontStyle.Bold);
                using var fName = new Font("Segoe UI", 22f, FontStyle.Bold);
                using var fHint = new Font("Segoe UI", 10f);
                using var bGold = new SolidBrush(UiPaint.Gold);
                using var bWhite = new SolidBrush(Color.White);
                using var bMuted = new SolidBrush(UiPaint.TextMuted);

                string dots = new string('.', _dots / 10 + 1);
                g.DrawString("ĐANG BỐC THĂM" + dots, fTitle, bGold,
                    new RectangleF(0, S(122), Width, S(30)), sf);

                using var sfName = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap
                };
                g.DrawString(_current, fName, bWhite,
                    new RectangleF(S(20), S(160), Width - S(40), S(44)), sfName);

                g.DrawString("Hệ thống đang chia cơ thủ và lập lịch thi đấu", fHint, bMuted,
                    new RectangleF(0, S(222), Width, S(24)), sf);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _timer.Dispose();
                base.Dispose(disposing);
            }
        }

        // ==========================================
        // DỮ LIỆU & CONTROL
        // ==========================================
        private static Supabase.Client Db =>
            SupabaseClient.Instance
            ?? throw new InvalidOperationException("Supabase chưa được khởi tạo.");

        // ---------- dữ liệu ----------
        private TournamentModel? _tournament;
        private List<MatchModel> _matches = new();
        private List<GroupStanding> _standings = new();
        private List<PlayerModel> _participants = new();
        private Dictionary<Guid, PlayerModel> _players = new();
        private List<TableOverview> _tableOverviews = new();

        private bool _busy;
        private bool _binding;
        private bool _loadedOnce;
        private Guid? _lastTournamentId;
        private int _view;

        // ---------- controls chung ----------
        private TableLayoutPanel _root = null!;
        private StatCard _cardPlayers = null!;
        private StatCard _cardFormat = null!;
        private StatCard _cardMatches = null!;
        private StatCard _cardTables = null!;

        private ComboBox _cboTournament = null!;
        private Label _lblInfo = null!;
        private Label _lblMode = null!;
        private Label _lblDrawn = null!;
        private RadioButton _rdoGroups = null!;
        private RadioButton _rdoKnockout = null!;
        private NumericUpDown _nudGroups = null!;
        private Label _lblGroupUnit = null!;
        private CheckBox _chkAutoAssign = null!;
        private Button _btnDraw = null!;
        private Button _btnAuto = null!;
        private Button _btnReset = null!;
        private Button _btnReload = null!;

        private TreeView _tvLeft = null!;
        private Label _lblLeftTitle = null!;

        private readonly Button[] _tabButtons = new Button[3];
        private readonly Panel[] _views = new Panel[3];
        private ComboBox _cboFilter = null!;

        // tab 1: lịch thi đấu
        private DataGridView _gridMatches = null!;
        private Label _lblMatchEmpty = null!;
        private Label _lblSelected = null!;
        private ComboBox _cboTable = null!;
        private Button _btnAssign = null!;
        private Button _btnUnassign = null!;
        private NumericUpDown _nudS1 = null!;
        private NumericUpDown _nudS2 = null!;
        private Button _btnSave = null!;

        // tab 2: bảng xếp hạng
        private DataGridView _gridStandings = null!;
        private Label _lblStandEmpty = null!;
        private NumericUpDown _nudAdvance = null!;
        private Button _btnGenKo = null!;
        private Label _lblGenHint = null!;

        // tab 3: nhánh đấu
        private BracketPanel _bracket = null!;

        // bàn đấu
        private Label _lblTableSummary = null!;
        private DataGridView _gridTables = null!;
        private Label _lblFooter = null!;

        public DrawForm()
        {
            Text = "BỐC THĂM & XẾP BÀN - POOL TOURNAMENT";
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 9.5f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(1240), S(760));
            MinimumSize = new Size(S(1020), S(640));

            // Màn hình nhỏ: hiện thanh cuộn thay vì ép các khối đè lên nhau
            AutoScroll = true;
            AutoScrollMinSize = new Size(S(1100), S(740));

            BuildUi();

            Load += async (s, e) =>
            {
                await RunAsync(LoadAllAsync);
                _loadedOnce = true;
            };

            // Trang được giữ lại khi chuyển menu -> tải lại dữ liệu mỗi lần quay về
            VisibleChanged += async (s, e) =>
            {
                if (Visible && _loadedOnce) await RunAsync(LoadAllAsync);
            };
        }

        // ==========================================
        // DỰNG GIAO DIỆN
        // ==========================================
        private void BuildUi()
        {
            _root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = UiPaint.Bg,
                Padding = new Padding(S(20), S(12), S(20), S(8))
            };
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(64)));    // tiêu đề
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(100)));   // thẻ thống kê
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(150)));   // điều khiển
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));       // nội dung
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(26)));    // thanh trạng thái
            Controls.Add(_root);

            _root.Controls.Add(BuildHeader(), 0, 0);
            _root.Controls.Add(BuildStatRow(), 0, 1);
            _root.Controls.Add(BuildControlCard(), 0, 2);
            _root.Controls.Add(BuildBody(), 0, 3);
            _root.Controls.Add(BuildFooter(), 0, 4);

            ShowView(0);
        }

        private Control BuildHeader()
        {
            var pnl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = UiPaint.Bg,
                Margin = new Padding(0)
            };
            pnl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pnl.RowStyles.Add(new RowStyle(SizeType.Absolute, S(38)));
            pnl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var title = new Label
            {
                Text = "🎲  BỐC THĂM & XẾP BÀN",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                ForeColor = UiPaint.Gold,
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                Margin = new Padding(0)
            };
            var sub = new Label
            {
                Text = "Bốc thăm cơ thủ của giải, đưa các trận lên bàn trống, nhập tỉ số và theo dõi nhánh đấu",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.TopLeft,
                UseMnemonic = false,
                ForeColor = UiPaint.TextMuted,
                Font = new Font("Segoe UI", 10f),
                Padding = new Padding(S(4), S(2), 0, 0),
                Margin = new Padding(0)
            };

            pnl.Controls.Add(title, 0, 0);
            pnl.Controls.Add(sub, 0, 1);
            return pnl;
        }

        private Control BuildStatRow()
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = UiPaint.Bg,
                Margin = new Padding(0, 0, 0, S(12))
            };
            for (int i = 0; i < 4; i++)
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _cardPlayers = new StatCard(IconKind.Players, UiPaint.Accent, "CƠ THỦ ĐĂNG KÝ");
            _cardFormat = new StatCard(IconKind.Bracket, UiPaint.Gold, "THỂ THỨC");
            _cardMatches = new StatCard(IconKind.Schedule, Ok, "TRẬN ĐẤU");
            _cardTables = new StatCard(IconKind.Table, Warn, "BÀN ĐANG TRỐNG");

            _cardPlayers.Margin = new Padding(0, 0, S(8), 0);
            _cardFormat.Margin = new Padding(S(4), 0, S(4), 0);
            _cardMatches.Margin = new Padding(S(4), 0, S(4), 0);
            _cardTables.Margin = new Padding(S(8), 0, 0, 0);

            row.Controls.Add(_cardPlayers, 0, 0);
            row.Controls.Add(_cardFormat, 1, 0);
            row.Controls.Add(_cardMatches, 2, 0);
            row.Controls.Add(_cardTables, 3, 0);
            return row;
        }

        private Control BuildControlCard()
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiPaint.Card,
                Margin = new Padding(0, 0, 0, S(12)),
                Padding = new Padding(S(16), S(6), S(16), S(6))
            };

            var inner = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = UiPaint.Card,
                Margin = new Padding(0)
            };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));

            // ----- hàng 1: chọn giải -----
            var row1 = MakeFlow(UiPaint.Card);

            var lblT = MakeLabel("Giải đấu:", 10f, UiPaint.TextMuted);
            lblT.Margin = new Padding(0, S(10), S(8), 0);

            _cboTournament = MakeCombo(S(430));
            _cboTournament.DropDownWidth = S(560);
            _cboTournament.SelectedIndexChanged += async (s, e) =>
            {
                if (_binding) return;
                _view = 0;
                await RunAsync(ReloadSelectedAsync);
            };

            _lblInfo = MakeLabel("", 10f, UiPaint.TextMain);
            _lblInfo.Margin = new Padding(S(20), S(10), 0, 0);

            row1.Controls.AddRange(new Control[] { lblT, _cboTournament, _lblInfo });

            // ----- hàng 2: thể thức bốc thăm -----
            var row2 = MakeFlow(UiPaint.Card);

            _lblMode = MakeLabel("Thể thức:", 10f, UiPaint.TextMuted);
            _lblMode.Margin = new Padding(0, S(10), S(8), 0);

            _lblDrawn = MakeLabel("", 10f, UiPaint.Gold, true);
            _lblDrawn.Margin = new Padding(0, S(10), 0, 0);
            _lblDrawn.Visible = false;

            _rdoGroups = new RadioButton
            {
                Text = "Chia bảng, số bảng:",
                Checked = true,
                AutoSize = true,
                ForeColor = UiPaint.TextMain,
                Margin = new Padding(0, S(9), S(6), 0)
            };
            _rdoGroups.CheckedChanged += (s, e) =>
                _nudGroups.Enabled = _rdoGroups.Checked && _rdoGroups.Enabled;

            _nudGroups = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 16,
                Value = 2,
                Width = S(64),
                BackColor = Panel2,
                ForeColor = Color.White,
                TextAlign = HorizontalAlignment.Center,
                Margin = new Padding(0, S(7), S(4), 0)
            };

            _lblGroupUnit = MakeLabel("bảng", 10f, UiPaint.TextMuted);
            _lblGroupUnit.Margin = new Padding(0, S(10), S(26), 0);

            _rdoKnockout = new RadioButton
            {
                Text = "Loại trực tiếp (không chia bảng)",
                AutoSize = true,
                ForeColor = UiPaint.TextMain,
                Margin = new Padding(0, S(9), 0, 0)
            };

            row2.Controls.AddRange(new Control[]
            {
                _lblMode, _rdoGroups, _nudGroups, _lblGroupUnit, _rdoKnockout, _lblDrawn
            });

            // ----- hàng 3: nút thao tác + tự động xếp bàn -----
            var row3 = MakeFlow(UiPaint.Card);

            _btnDraw = MakeButton("🎲  BỐC THĂM", S(170), S(36), UiPaint.Gold, Color.Black);
            _btnDraw.Click += BtnDraw_Click;

            _btnAuto = MakeButton("🎱  XẾP BÀN TỰ ĐỘNG", S(210), S(36), UiPaint.Accent, Color.White);
            _btnAuto.Click += BtnAuto_Click;

            _btnReset = MakeButton("HỦY BỐC THĂM", S(170), S(36), Danger, Color.White);
            _btnReset.Click += BtnReset_Click;

            _btnReload = MakeButton("⟳  TẢI LẠI", S(130), S(36), TabIdle, UiPaint.Gold);
            _btnReload.Click += async (s, e) => await RunAsync(LoadAllAsync);

            _chkAutoAssign = new CheckBox
            {
                Text = "Tự động xếp bàn (sau khi bốc thăm và sau mỗi trận)",
                Checked = true,
                AutoSize = true,
                ForeColor = UiPaint.Gold,
                Margin = new Padding(S(14), S(11), 0, 0)
            };

            row3.Controls.AddRange(new Control[] { _btnDraw, _btnAuto, _btnReset, _btnReload, _chkAutoAssign });

            inner.Controls.Add(row1, 0, 0);
            inner.Controls.Add(row2, 0, 1);
            inner.Controls.Add(row3, 0, 2);
            card.Controls.Add(inner);
            return card;
        }

        private Control BuildBody()
        {
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = UiPaint.Bg,
                Margin = new Padding(0)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            body.Controls.Add(BuildLeftPanel(), 0, 0);
            body.Controls.Add(BuildCenterPanel(), 1, 0);
            body.Controls.Add(BuildRightPanel(), 2, 0);
            return body;
        }

        private Control BuildLeftPanel()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = UiPaint.Card,
                Padding = new Padding(S(12), S(8), S(12), S(10)),
                Margin = new Padding(0, 0, S(10), 0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(38)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _lblLeftTitle = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                ForeColor = UiPaint.Gold,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Text = "CƠ THỦ THAM GIA",
                Margin = new Padding(0)
            };

            _tvLeft = new TreeView
            {
                Dock = DockStyle.Fill,
                BackColor = UiPaint.Card,
                ForeColor = UiPaint.TextMain,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10f),
                ItemHeight = S(26),
                ShowLines = false,
                ShowPlusMinus = false,
                ShowRootLines = false,
                FullRowSelect = true,
                HideSelection = true,
                Margin = new Padding(0)
            };

            layout.Controls.Add(_lblLeftTitle, 0, 0);
            layout.Controls.Add(_tvLeft, 0, 1);
            return layout;
        }

        private Control BuildCenterPanel()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = UiPaint.Card,
                Margin = new Padding(0, 0, S(10), 0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(54)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // ----- thanh tab + bộ lọc -----
            var head = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(S(8), S(8), S(8), S(6)),
                BackColor = UiPaint.Card,
                Margin = new Padding(0)
            };
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.334f));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(150)));
            head.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            string[] titles = { "📋  LỊCH THI ĐẤU", "🏅  BẢNG XẾP HẠNG", "🥇  NHÁNH ĐẤU" };
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                int index = i;
                _tabButtons[i] = MakeButton(titles[i], S(10), S(36), TabIdle, UiPaint.Gold);
                _tabButtons[i].Dock = DockStyle.Fill;
                _tabButtons[i].Margin = new Padding(0, 0, S(6), 0);
                _tabButtons[i].Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                _tabButtons[i].Click += (s, e) => ShowView(index);
                head.Controls.Add(_tabButtons[i], i, 0);
            }

            _cboFilter = MakeCombo(S(100));
            _cboFilter.Dock = DockStyle.Fill;
            _cboFilter.Margin = new Padding(S(2), S(4), 0, 0);
            _cboFilter.Items.Add(new FilterItem("all", "Tất cả trận"));
            _cboFilter.Items.Add(new FilterItem("waiting", "Chờ bàn"));
            _cboFilter.Items.Add(new FilterItem("ongoing", "Đang đấu"));
            _cboFilter.Items.Add(new FilterItem("pending", "Chờ đấu"));
            _cboFilter.Items.Add(new FilterItem("done", "Hoàn thành"));
            _cboFilter.SelectedIndex = 0;
            _cboFilter.SelectedIndexChanged += (s, e) =>
            {
                if (_binding) return;
                _binding = true;
                try { BindMatches(); }
                finally { _binding = false; }
                UpdateActionBar();
            };
            head.Controls.Add(_cboFilter, 3, 0);

            // ----- khu vực nội dung các tab -----
            var host = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Card, Margin = new Padding(0) };

            _views[0] = BuildScheduleView();
            _views[1] = BuildStandingsView();
            _views[2] = BuildBracketView();
            foreach (var v in _views) host.Controls.Add(v);

            layout.Controls.Add(head, 0, 0);
            layout.Controls.Add(host, 0, 1);
            return layout;
        }

        private Panel BuildScheduleView()
        {
            var view = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Card };

            _gridMatches = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0) };
            StyleGrid(_gridMatches);
            _gridMatches.Columns.Add(Col("No", "#", 6, true));
            _gridMatches.Columns.Add(Col("Round", "Vòng", 15));
            _gridMatches.Columns.Add(Col("P1", "Cơ thủ 1", 24));
            _gridMatches.Columns.Add(Col("Score", "Tỉ số", 9, true));
            _gridMatches.Columns.Add(Col("P2", "Cơ thủ 2", 24));
            _gridMatches.Columns.Add(Col("Table", "Bàn", 12, true));
            _gridMatches.Columns.Add(Col("Status", "Trạng thái", 13, true));
            _gridMatches.SelectionChanged += (s, e) =>
            {
                if (!_binding) UpdateActionBar();
            };

            _lblMatchEmpty = MakeEmptyLabel();
            _gridMatches.Controls.Add(_lblMatchEmpty);

            // ----- thanh thao tác cho trận đang chọn -----
            var viewLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = UiPaint.Card,
                Margin = new Padding(0)
            };
            viewLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            viewLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            viewLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(130)));

            var bar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Panel2,
                Margin = new Padding(0),
                Padding = new Padding(S(14), S(6), S(14), S(6))
            };

            var barLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Panel2,
                Margin = new Padding(0)
            };
            barLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            barLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(32)));
            barLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));
            barLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));

            _lblSelected = new Label
            {
                Text = "Chọn một trận để thao tác.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false,
                ForeColor = UiPaint.Gold,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                Margin = new Padding(0)
            };

            var rowA = MakeFlow(Panel2);

            var lblTable = MakeLabel("Bàn:", 10f, UiPaint.TextMuted);
            lblTable.Margin = new Padding(0, S(10), S(6), 0);

            _cboTable = MakeCombo(S(230));
            _cboTable.Margin = new Padding(0, S(5), S(10), 0);
            _cboTable.SelectedIndexChanged += (s, e) =>
            {
                _btnAssign.Enabled = _cboTable.Enabled && _cboTable.SelectedItem is TableItem;
            };

            _btnAssign = MakeButton("GÁN BÀN", S(110), S(32), UiPaint.Gold, Color.Black);
            _btnAssign.Click += BtnAssign_Click;

            _btnUnassign = MakeButton("TRẢ BÀN", S(110), S(32), Danger, Color.White);
            _btnUnassign.Click += BtnUnassign_Click;

            rowA.Controls.AddRange(new Control[] { lblTable, _cboTable, _btnAssign, _btnUnassign });

            var rowB = MakeFlow(Panel2);

            var lblScore = MakeLabel($"Tỉ số (đua {TournamentService.RaceTo}):", 10f, UiPaint.TextMuted);
            lblScore.Margin = new Padding(0, S(10), S(6), 0);

            _nudS1 = MakeScoreBox();
            var dash = MakeLabel("-", 12f, Color.White, true);
            dash.Margin = new Padding(0, S(7), S(8), 0);
            _nudS2 = MakeScoreBox();

            _btnSave = MakeButton("LƯU KẾT QUẢ", S(150), S(32), Ok, Color.White);
            _btnSave.Click += BtnSave_Click;

            rowB.Controls.AddRange(new Control[] { lblScore, _nudS1, dash, _nudS2, _btnSave });

            barLayout.Controls.Add(_lblSelected, 0, 0);
            barLayout.Controls.Add(rowA, 0, 1);
            barLayout.Controls.Add(rowB, 0, 2);
            bar.Controls.Add(barLayout);

            viewLayout.Controls.Add(_gridMatches, 0, 0);
            viewLayout.Controls.Add(bar, 0, 1);
            view.Controls.Add(viewLayout);
            return view;
        }

        private Panel BuildStandingsView()
        {
            var view = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Card };

            _gridStandings = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0) };
            StyleGrid(_gridStandings);
            _gridStandings.Columns.Add(Col("Group", "Bảng", 8, true));
            _gridStandings.Columns.Add(Col("Rank", "Hạng", 8, true));
            _gridStandings.Columns.Add(Col("Player", "Cơ thủ", 34));
            _gridStandings.Columns.Add(Col("Played", "Trận", 9, true));
            _gridStandings.Columns.Add(Col("Won", "Thắng", 9, true));
            _gridStandings.Columns.Add(Col("Lost", "Thua", 9, true));
            _gridStandings.Columns.Add(Col("Diff", "Hiệu số", 11, true));
            _gridStandings.Columns.Add(Col("Points", "Điểm", 9, true));
            _gridStandings.SelectionChanged += (s, e) => _gridStandings.ClearSelection();

            _lblStandEmpty = MakeEmptyLabel();
            _gridStandings.Controls.Add(_lblStandEmpty);

            var viewLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = UiPaint.Card,
                Margin = new Padding(0)
            };
            viewLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            viewLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            viewLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(88)));

            var bar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Panel2,
                Margin = new Padding(0),
                Padding = new Padding(S(14), S(6), S(14), S(6))
            };

            var barLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Panel2,
                Margin = new Padding(0)
            };
            barLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            barLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));
            barLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var row = MakeFlow(Panel2);

            var lbl = MakeLabel("Đi tiếp mỗi bảng:", 10f, UiPaint.TextMuted);
            lbl.Margin = new Padding(0, S(10), S(6), 0);

            _nudAdvance = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 8,
                Value = 2,
                Width = S(64),
                BackColor = UiPaint.Card,
                ForeColor = Color.White,
                TextAlign = HorizontalAlignment.Center,
                Margin = new Padding(0, S(7), S(14), 0)
            };
            _nudAdvance.ValueChanged += (s, e) =>
            {
                if (!_binding) BindStandings();
            };

            _btnGenKo = MakeButton("TẠO NHÁNH LOẠI TRỰC TIẾP ▸", S(270), S(32), UiPaint.Gold, Color.Black);
            _btnGenKo.Click += BtnGenKo_Click;

            row.Controls.AddRange(new Control[] { lbl, _nudAdvance, _btnGenKo });

            _lblGenHint = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false,
                ForeColor = UiPaint.TextMuted,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0)
            };

            barLayout.Controls.Add(row, 0, 0);
            barLayout.Controls.Add(_lblGenHint, 0, 1);
            bar.Controls.Add(barLayout);

            viewLayout.Controls.Add(_gridStandings, 0, 0);
            viewLayout.Controls.Add(bar, 0, 1);
            view.Controls.Add(viewLayout);
            return view;
        }

        private Panel BuildBracketView()
        {
            var view = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Card };
            _bracket = new BracketPanel { Dock = DockStyle.Fill };
            view.Controls.Add(_bracket);
            return view;
        }

        private Control BuildRightPanel()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = UiPaint.Card,
                Padding = new Padding(S(12), S(8), S(12), S(10)),
                Margin = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(38)));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(30)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var title = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                ForeColor = UiPaint.Gold,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Text = "BÀN ĐẤU",
                Margin = new Padding(0)
            };

            _lblTableSummary = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                ForeColor = UiPaint.TextMuted,
                Text = "",
                AutoEllipsis = true,
                Margin = new Padding(0)
            };

            _gridTables = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0) };
            StyleGrid(_gridTables);
            _gridTables.Columns.Add(Col("Name", "Bàn", 24));
            _gridTables.Columns.Add(Col("Status", "Trạng thái", 22, true));
            _gridTables.Columns.Add(Col("Match", "Trận đang đấu", 54));
            _gridTables.SelectionChanged += (s, e) => _gridTables.ClearSelection();

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(_lblTableSummary, 0, 1);
            layout.Controls.Add(_gridTables, 0, 2);
            return layout;
        }

        private Control BuildFooter()
        {
            _lblFooter = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                AutoEllipsis = true,
                ForeColor = UiPaint.TextMuted,
                Margin = new Padding(0)
            };
            return _lblFooter;
        }

        private void ShowView(int index)
        {
            _view = index;
            for (int i = 0; i < _views.Length; i++)
            {
                if (_views[i] == null) continue;
                _views[i].Visible = i == index;
                _tabButtons[i].BackColor = i == index ? UiPaint.Gold : TabIdle;
                _tabButtons[i].ForeColor = i == index ? Color.Black : UiPaint.Gold;
            }

            if (_cboFilter != null) _cboFilter.Visible = index == 0;
        }

        // ---------- helper dựng control ----------
        // Lưu ý: FlowLayoutPanel mặc định cao 200px nếu AutoSize -> luôn Dock Fill trong ô của TableLayoutPanel
        private static FlowLayoutPanel MakeFlow(Color back) => new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = false,
            BackColor = back,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        private static Label MakeLabel(string text, float size, Color color, bool bold = false) => new()
        {
            Text = text,
            AutoSize = true,
            UseMnemonic = false,
            ForeColor = color,
            Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular)
        };

        // Nhãn thông báo "chưa có dữ liệu" đặt chồng lên lưới
        private static Label MakeEmptyLabel() => new()
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false,
            ForeColor = UiPaint.TextMuted,
            BackColor = UiPaint.Card,
            Font = new Font("Segoe UI", 10.5f),
            Visible = false
        };

        // ComboBox vẽ lại theo tông tối (mặc định danh sách thả xuống màu trắng rất lệch tông)
        private static ComboBox MakeCombo(int width)
        {
            var cb = new ComboBox
            {
                Width = width,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Panel2,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = S(24),
                Margin = new Padding(0, S(5), 0, 0)
            };

            cb.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;

                bool inList = (e.State & DrawItemState.ComboBoxEdit) == 0;
                bool hot = inList && (e.State & DrawItemState.Selected) != 0;

                using (var bg = new SolidBrush(hot ? Color.FromArgb(28, 70, 150) : Panel2))
                    e.Graphics.FillRectangle(bg, e.Bounds);

                string text = cb.Items[e.Index]?.ToString() ?? "";
                var bounds = new Rectangle(e.Bounds.X + S(6), e.Bounds.Y,
                    Math.Max(10, e.Bounds.Width - S(6)), e.Bounds.Height);

                TextRenderer.DrawText(e.Graphics, text, cb.Font, bounds, Color.White,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };

            return cb;
        }

        private static NumericUpDown MakeScoreBox() => new()
        {
            Minimum = 0,
            Maximum = TournamentService.RaceTo,
            Value = 0,
            Width = S(64),
            BackColor = UiPaint.Card,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10.5f),
            TextAlign = HorizontalAlignment.Center,
            Margin = new Padding(0, S(6), S(8), 0)
        };

        private static Button MakeButton(string text, int w, int h, Color back, Color fore)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Margin = new Padding(0, S(3), S(10), 0),
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.EnabledChanged += (s, e) =>
            {
                b.BackColor = b.Enabled ? back : Color.FromArgb(24, 40, 80);
                b.ForeColor = b.Enabled ? fore : Color.FromArgb(100, 120, 160);
            };
            return b;
        }

        private static void StyleGrid(DataGridView g)
        {
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.MultiSelect = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.RowHeadersVisible = false;
            g.BackgroundColor = UiPaint.Card;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = UiPaint.CardBorder;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = S(34);
            g.RowTemplate.Height = S(30);
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            var headerBack = Color.FromArgb(22, 50, 118);
            g.ColumnHeadersDefaultCellStyle.BackColor = headerBack;
            g.ColumnHeadersDefaultCellStyle.ForeColor = UiPaint.Gold;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = headerBack;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = UiPaint.Gold;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

            g.DefaultCellStyle.BackColor = UiPaint.Card;
            g.DefaultCellStyle.ForeColor = UiPaint.TextMain;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(28, 70, 150);
            g.DefaultCellStyle.SelectionForeColor = Color.White;
            g.DefaultCellStyle.Font = new Font("Segoe UI", 10f);

            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(13, 30, 72);
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(28, 70, 150);
            g.AlternatingRowsDefaultCellStyle.SelectionForeColor = Color.White;
        }

        private static DataGridViewTextBoxColumn Col(string name, string header, float weight, bool center = false)
        {
            var c = new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (center) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            return c;
        }

        // ==========================================
        // CHẠY TÁC VỤ + TẢI DỮ LIỆU
        // ==========================================
        private async Task RunAsync(Func<Task> action)
        {
            if (_busy) return;

            _busy = true;
            UseWaitCursor = true;
            _root.Enabled = false;

            try
            {
                await SupabaseClient.InitializeAsync();
                await action();
            }
            catch (Exception ex)
            {
                SetFooter("Lỗi: " + ex.Message, Danger);
                MessageBox.Show(ex.Message, "Không thực hiện được",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                UseWaitCursor = false;
                _root.Enabled = true;
            }
        }

        private async Task LoadAllAsync()
        {
            var res = await Db.From<TournamentModel>().Get();

            var list = res.Models
                .Where(t => t.Status != TournamentStatus.Cancelled)
                .OrderBy(t => t.Status == TournamentStatus.Ongoing ? 0
                            : t.Status == TournamentStatus.Draft ? 1 : 2)
                .ThenByDescending(t => t.StartDate)
                .ToList();

            Guid? keep = (_cboTournament.SelectedItem as TournamentItem)?.Model.Id;

            _binding = true;
            _cboTournament.Items.Clear();
            foreach (var t in list) _cboTournament.Items.Add(new TournamentItem(t));

            int idx = keep.HasValue ? list.FindIndex(t => t.Id == keep.Value) : -1;
            if (idx < 0 && list.Count > 0) idx = 0;
            _cboTournament.SelectedIndex = idx;
            _binding = false;

            await ReloadSelectedAsync();
        }

        private async Task ReloadSelectedAsync()
        {
            var selected = (_cboTournament.SelectedItem as TournamentItem)?.Model;

            if (selected == null)
            {
                _tournament = null;
                _matches = new();
                _standings = new();
                _participants = new();
            }
            else
            {
                Guid id = selected.Id;
                _tournament = await TournamentService.GetTournamentAsync(id);
                _matches = await TournamentService.GetMatchesAsync(id);
                _standings = await TournamentService.GetStandingsAsync(id);
                _participants = (await TournamentService.GetParticipantsAsync(id))
                    .OrderBy(p => p.FullName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            var players = await Db.From<PlayerModel>().Get();
            _players = players.Models.ToDictionary(p => p.Id);

            _tableOverviews = await TableService.GetTablesOverviewAsync();

            RefreshUi();
        }

        private void NotifyMainForm()
        {
            if (TopLevelControl is MainForm main)
                _ = main.RefreshDashboardDataAsync();
        }

        private void SetFooter(string text, Color? color = null)
        {
            _lblFooter.ForeColor = color ?? UiPaint.TextMuted;
            _lblFooter.Text = text;
        }

        // ==========================================
        // CẬP NHẬT GIAO DIỆN THEO DỮ LIỆU
        // ==========================================
        private static string StatusText(string? status) => status switch
        {
            TournamentStatus.Draft => "Sắp diễn ra",
            TournamentStatus.Ongoing => "Đang diễn ra",
            TournamentStatus.Completed => "Đã kết thúc",
            TournamentStatus.Cancelled => "Đã hủy",
            _ => status ?? ""
        };

        private bool HasDraw => _matches.Count > 0 || _standings.Count > 0;
        private bool HasGroupStage => _matches.Any(m => m.RoundName == RoundCode.Group);
        private bool HasKnockout => _matches.Any(m => RoundCode.IsKnockout(m.RoundName));

        private string ChampionName()
        {
            var final = _matches.FirstOrDefault(m => m.RoundName == RoundCode.Knockout(2));
            if (final?.WinnerId != null && _players.TryGetValue(final.WinnerId.Value, out var p))
                return p.FullName;
            return "";
        }

        private void RefreshUi()
        {
            _binding = true;
            try
            {
                UpdateControls();
                UpdateStatCards();
                BindLeft();
                BindMatches();
                BindStandings();
                BindBracket();
                BindTables();
                ShowView(_view);
            }
            finally
            {
                _binding = false;
            }

            UpdateActionBar();
        }

        private void UpdateControls()
        {
            var t = _tournament;
            bool open = t != null
                && t.Status != TournamentStatus.Completed
                && t.Status != TournamentStatus.Cancelled;
            bool enough = _participants.Count >= 2;
            bool hasDraw = HasDraw;

            // Số bảng tối đa: mỗi bảng cần ít nhất 2 cơ thủ
            int maxGroups = Math.Clamp(_participants.Count / 2, 1, 16);
            _nudGroups.Maximum = maxGroups;

            if (t != null && _lastTournamentId != t.Id)
            {
                _lastTournamentId = t.Id;
                _nudGroups.Value = Math.Clamp(_participants.Count / 4, 1, maxGroups);
            }

            bool canDraw = open && enough && !hasDraw;

            // Phần chọn thể thức chỉ hiện khi chưa bốc thăm
            foreach (Control c in new Control[] { _lblMode, _rdoGroups, _rdoKnockout, _lblGroupUnit, _nudGroups, _btnDraw })
                c.Visible = !hasDraw;

            // Sau khi bốc thăm: thay phần chọn thể thức bằng dòng tóm tắt kết quả
            _lblDrawn.Visible = hasDraw;
            if (hasDraw)
            {
                _lblDrawn.Text = HasGroupStage
                    ? $"✓ Đã bốc thăm: chia {_standings.Count} bảng  ·  {_participants.Count} cơ thủ  ·  {_matches.Count} trận"
                    : $"✓ Đã bốc thăm: loại trực tiếp  ·  {_participants.Count} cơ thủ  ·  {_matches.Count} trận";
            }

            _rdoGroups.Enabled = _rdoKnockout.Enabled = canDraw;
            _nudGroups.Enabled = canDraw && _rdoGroups.Checked;
            _btnDraw.Enabled = canDraw;
            _chkAutoAssign.Enabled = open;

            _btnReset.Visible = hasDraw;
            _btnReset.Enabled = hasDraw && t != null && t.Status != TournamentStatus.Cancelled;

            _btnAuto.Enabled = hasDraw && t != null && t.Status == TournamentStatus.Ongoing;

            if (t == null)
            {
                _lblInfo.ForeColor = UiPaint.TextMain;
                _lblInfo.Text = "Chưa có giải đấu nào. Hãy tạo giải ở trang Quản lý giải đấu.";
                return;
            }

            string champion = t.Status == TournamentStatus.Completed ? ChampionName() : "";

            if (champion.Length > 0)
            {
                _lblInfo.ForeColor = UiPaint.Gold;
                _lblInfo.Text = $"🏆 Nhà vô địch: {champion}";
                return;
            }

            _lblInfo.ForeColor = UiPaint.TextMain;
            string info = $"Trạng thái: {StatusText(t.Status)}";
            if (!hasDraw && !enough)
                info += "   ·   ⚠ Cần ít nhất 2 cơ thủ (thêm ở Quản lý giải đấu)";
            else if (!hasDraw)
                info += "   ·   Chưa bốc thăm";

            _lblInfo.Text = info;
        }

        private void UpdateStatCards()
        {
            var t = _tournament;

            // cơ thủ
            _cardPlayers.Set(
                t == null ? "—" : $"{_participants.Count}/{t.MaxParticipants}",
                "cơ thủ đã đăng ký giải");

            // thể thức
            if (!HasDraw)
                _cardFormat.Set("—", "chưa bốc thăm");
            else if (HasGroupStage)
                _cardFormat.Set($"{_standings.Count} bảng",
                    HasKnockout ? "vòng bảng + loại trực tiếp" : "đấu vòng tròn một lượt");
            else
                _cardFormat.Set("Knockout", "loại trực tiếp");

            // trận
            int done = _matches.Count(m => m.Status == MatchStatus.Completed);
            int playing = _matches.Count(m => m.Status == MatchStatus.Ongoing);
            _cardMatches.Set(
                _matches.Count == 0 ? "—" : $"{done}/{_matches.Count}",
                _matches.Count == 0 ? "chưa có lịch" : $"đã xong · {playing} đang đấu");

            // bàn
            int active = _tableOverviews.Count(o => o.Table.IsActive);
            int free = _tableOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.Available);
            _cardTables.Set(
                active == 0 ? "—" : $"{free}/{active}",
                active == 0 ? "chưa có bàn" : "bàn đang hoạt động");
        }

        private void BindLeft()
        {
            _tvLeft.BeginUpdate();
            _tvLeft.Nodes.Clear();

            if (_standings.Count > 0)
            {
                _lblLeftTitle.Text = "BẢNG ĐẤU";

                foreach (var gs in _standings)
                {
                    var node = new TreeNode($"BẢNG {gs.Group.GroupName}  ({gs.Rows.Count} cơ thủ)")
                    {
                        ForeColor = UiPaint.Gold,
                        NodeFont = BoldFont
                    };
                    foreach (var r in gs.Rows)
                    {
                        string pts = r.Played > 0 ? $"   ·   {r.Points}đ" : "";
                        node.Nodes.Add(new TreeNode("•  " + PlayerLabel(r.Player) + pts));
                    }
                    _tvLeft.Nodes.Add(node);
                }
            }
            else
            {
                _lblLeftTitle.Text = $"CƠ THỦ THAM GIA ({_participants.Count})";

                if (_participants.Count == 0)
                {
                    _tvLeft.Nodes.Add(new TreeNode("Giải chưa có cơ thủ đăng ký.")
                    {
                        ForeColor = UiPaint.TextMuted
                    });
                }

                int no = 1;
                foreach (var p in _participants)
                    _tvLeft.Nodes.Add(new TreeNode($"{no++}.  {PlayerLabel(p)}"));
            }

            _tvLeft.ExpandAll();
            _tvLeft.EndUpdate();
        }

        private static string PlayerLabel(PlayerModel p) =>
            string.IsNullOrWhiteSpace(p.RankLevel) ? p.FullName : $"{p.FullName}  ({p.RankLevel})";

        private Guid? SelectedMatchId =>
            _gridMatches.SelectedRows.Count > 0 && _gridMatches.SelectedRows[0].Tag is Guid g ? g : null;

        private MatchModel? SelectedMatch =>
            SelectedMatchId is Guid id ? _matches.FirstOrDefault(m => m.Id == id) : null;

        private void BindMatches()
        {
            Guid? keep = SelectedMatchId;

            var groupNames = _standings.ToDictionary(s => s.Group.Id, s => s.Group.GroupName);
            var tableNames = _tableOverviews.ToDictionary(o => o.Table.Id, o => o.Table.TableName);
            bool ongoing = _tournament?.Status == TournamentStatus.Ongoing;
            string filter = (_cboFilter.SelectedItem as FilterItem)?.Value ?? "all";

            _gridMatches.SuspendLayout();
            _gridMatches.Rows.Clear();

            foreach (var m in _matches)
            {
                bool ready = m.Player1Id.HasValue && m.Player2Id.HasValue;
                bool waitingTable = ongoing && ready
                    && m.Status == MatchStatus.Pending && !m.TableId.HasValue;

                bool pass = filter switch
                {
                    "waiting" => waitingTable,
                    "ongoing" => m.Status == MatchStatus.Ongoing,
                    "done" => m.Status == MatchStatus.Completed,
                    "pending" => m.Status == MatchStatus.Pending && !waitingTable,
                    _ => true
                };
                if (!pass) continue;

                string score = m.Status == MatchStatus.Completed && ready
                    ? $"{m.ScorePlayer1} - {m.ScorePlayer2}"
                    : "—";

                string table = m.TableId.HasValue && tableNames.TryGetValue(m.TableId.Value, out var tn) ? tn : "";

                string status = m.Status switch
                {
                    MatchStatus.Ongoing => "Đang đấu",
                    MatchStatus.Completed => "Hoàn thành",
                    _ => waitingTable ? "Chờ bàn" : "Chờ đấu"
                };

                int idx = _gridMatches.Rows.Add(
                    m.MatchNumber,
                    RoundText(m, groupNames),
                    PlayerName(m.Player1Id, m),
                    score,
                    PlayerName(m.Player2Id, m),
                    table,
                    status);

                var row = _gridMatches.Rows[idx];
                row.Tag = m.Id;

                row.Cells["Status"].Style.ForeColor = m.Status switch
                {
                    MatchStatus.Ongoing => Warn,
                    MatchStatus.Completed => Ok,
                    _ => waitingTable ? UiPaint.Gold : UiPaint.TextMuted
                };

                if (table.Length > 0)
                    row.Cells["Table"].Style.ForeColor = UiPaint.Gold;

                if (m.Status == MatchStatus.Completed && m.WinnerId.HasValue)
                {
                    var winnerCell = m.WinnerId == m.Player1Id ? row.Cells["P1"] : row.Cells["P2"];
                    winnerCell.Style.ForeColor = UiPaint.Gold;
                    winnerCell.Style.Font = BoldFont;
                }
            }

            _gridMatches.ResumeLayout();

            // Thông báo khi chưa có dữ liệu để hiển thị
            bool anyRow = _gridMatches.Rows.Count > 0;
            _lblMatchEmpty.Visible = !anyRow;
            if (!anyRow)
            {
                _lblMatchEmpty.Text =
                    _tournament == null ? "Chưa có giải đấu nào."
                    : !HasDraw ? "Giải này chưa bốc thăm.\nChọn thể thức ở phía trên rồi bấm BỐC THĂM để tạo lịch thi đấu."
                    : "Không có trận nào khớp với bộ lọc đang chọn.";
            }

            // Chọn lại trận đang chọn; nếu không có thì chọn trận kế tiếp cần đấu
            DataGridViewRow? target = null;
            if (keep.HasValue)
                target = _gridMatches.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(r => r.Tag is Guid g && g == keep.Value);

            target ??= _gridMatches.Rows.Cast<DataGridViewRow>().FirstOrDefault(r =>
            {
                var m = _matches.FirstOrDefault(x => r.Tag is Guid g && x.Id == g);
                return m != null && m.Status != MatchStatus.Completed
                    && m.Player1Id.HasValue && m.Player2Id.HasValue;
            });

            target ??= _gridMatches.Rows.Count > 0 ? _gridMatches.Rows[0] : null;

            _gridMatches.ClearSelection();
            if (target != null)
            {
                target.Selected = true;
                _gridMatches.CurrentCell = target.Cells["P1"];
            }
        }

        private static string RoundText(MatchModel m, Dictionary<Guid, string> groupNames)
        {
            if (m.RoundName == RoundCode.Group)
                return m.GroupId.HasValue && groupNames.TryGetValue(m.GroupId.Value, out var g)
                    ? $"Bảng {g}"
                    : "Vòng bảng";
            return RoundCode.Display(m.RoundName);
        }

        private string PlayerName(Guid? id, MatchModel m)
        {
            if (id.HasValue && _players.TryGetValue(id.Value, out var p)) return p.FullName;
            return m.Status == MatchStatus.Completed ? "BYE" : "(chờ kết quả)";
        }

        private void BindStandings()
        {
            // Số người đi tiếp không vượt quá số người của bảng nhỏ nhất
            int smallest = _standings.Count == 0 ? 1 : Math.Max(1, _standings.Min(s => s.Rows.Count));
            if (_nudAdvance.Maximum != smallest)
                _nudAdvance.Maximum = smallest;

            int advance = (int)_nudAdvance.Value;

            _gridStandings.Rows.Clear();
            foreach (var gs in _standings)
            {
                foreach (var r in gs.Rows)
                {
                    string diff = r.ScoreDiff > 0 ? $"+{r.ScoreDiff}" : r.ScoreDiff.ToString();
                    int idx = _gridStandings.Rows.Add(
                        gs.Group.GroupName, r.Rank, r.Player.FullName,
                        r.Played, r.Won, r.Lost, diff, r.Points);

                    // Dòng vàng = cơ thủ đi tiếp
                    if (r.Rank <= advance)
                        _gridStandings.Rows[idx].DefaultCellStyle.ForeColor = UiPaint.Gold;
                }
            }
            _gridStandings.ClearSelection();

            _lblStandEmpty.Visible = _gridStandings.Rows.Count == 0;
            if (_gridStandings.Rows.Count == 0)
            {
                _lblStandEmpty.Text =
                    _tournament == null ? "Chưa có giải đấu nào."
                    : !HasDraw ? "Chưa có bảng đấu.\nBảng xếp hạng xuất hiện sau khi bốc thăm chia bảng."
                    : "Giải loại trực tiếp không có bảng xếp hạng.\nXem sơ đồ thi đấu ở tab Nhánh đấu.";
            }

            // nút tạo nhánh loại trực tiếp
            var groupMatches = _matches.Where(m => m.RoundName == RoundCode.Group).ToList();
            int pending = groupMatches.Count(m => m.Status != MatchStatus.Completed);

            bool ok = groupMatches.Count > 0
                && pending == 0
                && !HasKnockout
                && _tournament?.Status == TournamentStatus.Ongoing;

            _btnGenKo.Enabled = ok;
            _nudAdvance.Enabled = groupMatches.Count > 0 && !HasKnockout;

            _lblGenHint.Text =
                groupMatches.Count == 0 ? "Giải này không có vòng bảng."
                : HasKnockout ? "Đã tạo nhánh loại trực tiếp, xem ở tab Nhánh đấu."
                : pending > 0 ? $"Còn {pending} trận vòng bảng chưa có kết quả."
                : "Vòng bảng đã xong. Dòng màu vàng là cơ thủ được đi tiếp.";
        }

        private void BindBracket()
        {
            var tableNames = _tableOverviews.ToDictionary(o => o.Table.Id, o => o.Table.TableName);
            _bracket.SetData(
                _matches.Where(m => RoundCode.IsKnockout(m.RoundName)).ToList(),
                _players, tableNames);
        }

        private void BindTables()
        {
            _gridTables.Rows.Clear();

            foreach (var ov in _tableOverviews)
            {
                var t = ov.Table;

                string status = !t.IsActive ? "Ngưng" : ov.StatusDisplay;
                string match = ov.CurrentMatch != null
                    ? $"{ov.CurrentMatch.Player1Name} vs {ov.CurrentMatch.Player2Name}"
                    : "";

                int idx = _gridTables.Rows.Add(t.TableName, status, match);

                _gridTables.Rows[idx].Cells["Status"].Style.ForeColor =
                    !t.IsActive ? UiPaint.TextMuted
                    : t.Status == TableStatus.Available ? Ok
                    : t.Status == TableStatus.InUse ? Warn
                    : UiPaint.TextMuted;
            }

            int free = _tableOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.Available);
            int inUse = _tableOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.InUse);
            _lblTableSummary.Text = _tableOverviews.Count == 0
                ? "Chưa có bàn nào. Thêm bàn ở trang Bàn đấu."
                : $"Trống: {free}   ·   Đang đấu: {inUse}   ·   Tổng: {_tableOverviews.Count}";

            _gridTables.ClearSelection();
        }

        // Thanh thao tác cho trận đang chọn: gán bàn, trả bàn, nhập tỉ số
        private void UpdateActionBar()
        {
            var m = SelectedMatch;
            bool canEdit = _tournament?.Status == TournamentStatus.Ongoing;

            _cboTable.Items.Clear();

            if (m == null)
            {
                _lblSelected.Text = "Chọn một trận để thao tác.";
                _cboTable.Enabled = _btnAssign.Enabled = _btnUnassign.Enabled = false;
                _nudS1.Enabled = _nudS2.Enabled = _btnSave.Enabled = false;
                _nudS1.Value = 0;
                _nudS2.Value = 0;
                return;
            }

            var groupNames = _standings.ToDictionary(s => s.Group.Id, s => s.Group.GroupName);
            bool ready = m.Player1Id.HasValue && m.Player2Id.HasValue;

            _lblSelected.Text =
                $"{RoundText(m, groupNames)} · Trận #{m.MatchNumber}:   " +
                $"{PlayerName(m.Player1Id, m)}   vs   {PlayerName(m.Player2Id, m)}";

            // Chỉ liệt kê bàn đang hoạt động và còn trống (hoặc bàn đang gán cho chính trận này)
            TableItem? current = null;
            foreach (var ov in _tableOverviews)
            {
                var t = ov.Table;
                bool isCurrent = m.TableId == t.Id;
                if (!t.IsActive) continue;
                if (t.Status != TableStatus.Available && !isCurrent) continue;

                var item = new TableItem(t.Id, isCurrent ? $"{t.TableName} (đang gán)" : t.TableName);
                _cboTable.Items.Add(item);
                if (isCurrent) current = item;
            }

            if (current != null) _cboTable.SelectedItem = current;
            else if (_cboTable.Items.Count > 0) _cboTable.SelectedIndex = 0;

            _cboTable.Enabled = canEdit && ready
                && m.Status != MatchStatus.Completed
                && _cboTable.Items.Count > 0;
            _btnAssign.Enabled = _cboTable.Enabled && _cboTable.SelectedItem is TableItem;
            _btnUnassign.Enabled = canEdit && m.TableId.HasValue && m.Status == MatchStatus.Ongoing;

            bool hasScore = m.Status == MatchStatus.Completed || m.Status == MatchStatus.Ongoing;
            _nudS1.Value = hasScore ? Math.Clamp(m.ScorePlayer1, 0, TournamentService.RaceTo) : 0;
            _nudS2.Value = hasScore ? Math.Clamp(m.ScorePlayer2, 0, TournamentService.RaceTo) : 0;
            _nudS1.Enabled = _nudS2.Enabled = _btnSave.Enabled = canEdit && ready;
        }

        // ==========================================
        // SỰ KIỆN NÚT
        // ==========================================
        private static string DescribeAssign(AutoAssignResult r)
        {
            if (r.Assigned == 0)
                return r.Waiting > 0
                    ? "Chưa xếp được trận nào (hết bàn trống hoặc cơ thủ đang bận)."
                    : "Không có trận nào cần xếp bàn.";

            return r.Waiting > 0
                ? $"Đã xếp {r.Assigned} trận lên bàn, còn {r.Waiting} trận đang chờ."
                : $"Đã xếp {r.Assigned} trận lên bàn.";
        }

        // Xếp bàn tự động nhưng không để lỗi làm hỏng thao tác chính
        private async Task<string> TryAutoAssignAsync(Guid tournamentId)
        {
            try
            {
                var r = await TournamentService.AutoAssignTablesAsync(tournamentId);
                return " " + DescribeAssign(r);
            }
            catch (Exception ex)
            {
                return " Chưa xếp được bàn: " + ex.Message;
            }
        }

        private async void BtnDraw_Click(object? sender, EventArgs e)
        {
            if (_tournament == null) return;

            Guid id = _tournament.Id;
            bool byGroups = _rdoGroups.Checked;
            int groupCount = (int)_nudGroups.Value;
            bool autoAssign = _chkAutoAssign.Checked;
            int count = _participants.Count;
            var names = _participants.Select(p => p.FullName).ToList();

            string msg = byGroups
                ? $"Bốc thăm chia {groupCount} bảng cho {count} cơ thủ?"
                : $"Bốc thăm đấu loại trực tiếp cho {count} cơ thủ (không chia bảng)?";
            msg += "\n\nSau khi bốc thăm sẽ không thể thêm hoặc xóa cơ thủ khỏi giải.";
            if (autoAssign)
                msg += "\nCác trận đầu tiên sẽ được xếp lên các bàn đang trống.";

            if (MessageBox.Show(msg, "Xác nhận bốc thăm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            await RunAsync(async () =>
            {
                // Hiệu ứng bốc thăm chạy song song với lúc lưu dữ liệu
                var owner = TopLevelControl as Form ?? this;
                using var anim = new DrawAnimationDialog(names);
                anim.Show(owner);

                try
                {
                    Task work = byGroups
                        ? TournamentService.DrawGroupStageAsync(id, groupCount)
                        : TournamentService.DrawKnockoutOnlyAsync(id);

                    await Task.WhenAll(work, Task.Delay(2200));
                }
                finally
                {
                    anim.Close();
                }

                string note = byGroups
                    ? "Đã bốc thăm và tạo lịch thi đấu vòng bảng."
                    : "Đã bốc thăm và lập nhánh đấu.";

                if (autoAssign)
                    note += await TryAutoAssignAsync(id);

                _view = byGroups ? 0 : 2;
                await ReloadSelectedAsync();
                SetFooter("✓ " + note, Ok);
                NotifyMainForm();
            });
        }

        private async void BtnAuto_Click(object? sender, EventArgs e)
        {
            if (_tournament == null) return;
            Guid id = _tournament.Id;

            await RunAsync(async () =>
            {
                var r = await TournamentService.AutoAssignTablesAsync(id);
                await ReloadSelectedAsync();
                SetFooter((r.Assigned > 0 ? "✓ " : "") + DescribeAssign(r),
                    r.Assigned > 0 ? Ok : UiPaint.TextMuted);
                NotifyMainForm();
            });
        }

        private async void BtnAssign_Click(object? sender, EventArgs e)
        {
            var m = SelectedMatch;
            if (m == null || _cboTable.SelectedItem is not TableItem t) return;

            Guid matchId = m.Id;
            Guid tableId = t.Id;

            await RunAsync(async () =>
            {
                await TournamentService.AssignTableAsync(matchId, tableId);
                await ReloadSelectedAsync();
                SetFooter("✓ Đã gán bàn, trận đấu chuyển sang trạng thái đang đấu.", Ok);
                NotifyMainForm();
            });
        }

        private async void BtnUnassign_Click(object? sender, EventArgs e)
        {
            var m = SelectedMatch;
            if (m == null || !m.TableId.HasValue) return;

            Guid tableId = m.TableId.Value;

            var confirm = MessageBox.Show(
                "Trả bàn và đưa trận này về trạng thái \"Chờ đấu\"?\n\n" +
                "Tỉ số chưa lưu sẽ không bị ảnh hưởng.",
                "Xác nhận trả bàn", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            await RunAsync(async () =>
            {
                await TableService.ForceReleaseTableAsync(tableId);
                await ReloadSelectedAsync();
                SetFooter("✓ Đã trả bàn, trận đấu quay về trạng thái chờ.", Ok);
                NotifyMainForm();
            });
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            var m = SelectedMatch;
            if (m == null || _tournament == null) return;

            int s1 = (int)_nudS1.Value;
            int s2 = (int)_nudS2.Value;

            int race = TournamentService.RaceTo;
            if (Math.Max(s1, s2) != race || Math.Min(s1, s2) >= race)
            {
                MessageBox.Show(
                    $"Trận đấu đua tới {race}: một cơ thủ phải đạt đúng {race} ván, người còn lại dưới {race}.",
                    "Tỉ số không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Guid matchId = m.Id;
            Guid tournamentId = _tournament.Id;
            bool autoAssign = _chkAutoAssign.Checked;
            bool wasCompleted = _tournament.Status == TournamentStatus.Completed;

            await RunAsync(async () =>
            {
                await TournamentService.UpdateMatchResultAsync(matchId, s1, s2);

                string note = "Đã lưu kết quả, người thắng được tính điểm và bàn đã được trả.";

                // Bàn vừa trống -> đưa trận kế tiếp lên
                if (autoAssign)
                    note += await TryAutoAssignAsync(tournamentId);

                await ReloadSelectedAsync();
                SetFooter("✓ " + note, Ok);
                NotifyMainForm();

                if (!wasCompleted && _tournament?.Status == TournamentStatus.Completed)
                {
                    _view = 2;
                    ShowView(2);

                    string champion = ChampionName();
                    MessageBox.Show(
                        champion.Length > 0
                            ? $"🏆 Giải đấu đã kết thúc!\n\nNhà vô địch: {champion}"
                            : "🏆 Giải đấu đã kết thúc!",
                        "Chúc mừng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            });
        }

        private async void BtnGenKo_Click(object? sender, EventArgs e)
        {
            if (_tournament == null) return;

            Guid id = _tournament.Id;
            int advance = (int)_nudAdvance.Value;
            bool autoAssign = _chkAutoAssign.Checked;

            var confirm = MessageBox.Show(
                $"Lấy top {advance} mỗi bảng vào vòng loại trực tiếp?",
                "Tạo nhánh loại trực tiếp", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            await RunAsync(async () =>
            {
                await TournamentService.GenerateKnockoutFromGroupsAsync(id, advance);

                string note = "Đã tạo nhánh loại trực tiếp.";
                if (autoAssign)
                    note += await TryAutoAssignAsync(id);

                _view = 2;
                await ReloadSelectedAsync();
                SetFooter("✓ " + note, Ok);
                NotifyMainForm();
            });
        }

        private async void BtnReset_Click(object? sender, EventArgs e)
        {
            if (_tournament == null) return;

            Guid id = _tournament.Id;
            bool hasResults = _matches.Any(m => m.Status == MatchStatus.Completed
                && m.Player1Id.HasValue && m.Player2Id.HasValue);

            var confirm = MessageBox.Show(
                "Hủy bốc thăm sẽ XÓA toàn bộ bảng đấu, lịch thi đấu" +
                (hasResults ? " và các kết quả đã nhập" : "") + ".\n" +
                "Các bàn đang gắn với trận của giải này sẽ được trả về trạng thái trống.\n\n" +
                "Giải sẽ quay về trạng thái \"Sắp diễn ra\". Bạn có chắc không?",
                "Xác nhận hủy bốc thăm", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;

            await RunAsync(async () =>
            {
                await TournamentService.ResetDrawAsync(id);
                _view = 0;
                await ReloadSelectedAsync();
                SetFooter("✓ Đã hủy bốc thăm.", Ok);
                NotifyMainForm();
            });
        }
    }
}