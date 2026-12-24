using System.Drawing.Drawing2D;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    // ==========================================
    // TRANG BỐC THĂM & XẾP BÀN
    //   1. Chọn giải đấu (cơ thủ lấy từ danh sách đã đăng ký giải)
    //   2. Bốc thăm đấu loại trực tiếp -> lưu vào Supabase
    //   3. Xếp bàn: đưa các trận đã đủ 2 cơ thủ lên các bàn đang trống
    //   4. Thi đấu: nhập tỉ số, trả bàn, tự đưa trận kế tiếp lên bàn
    //   5. Xem lịch thi đấu / sơ đồ nhánh đấu (chi tiết ở trang Bracket)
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

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string appName, string? idList);

        // Đổi thanh cuộn trắng sang tông tối (Windows 10 trở lên)
        private static void DarkScroll(Control c)
        {
            void Apply(Control x) => x.HandleCreated += (s, e) => SetWindowTheme(x.Handle, "DarkMode_Explorer", null);
            Apply(c);
            foreach (var bar in c.Controls.OfType<ScrollBar>()) Apply(bar);
        }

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

        private sealed class PlayerPerformance
        {
            public PlayerModel Player { get; }
            public int Played { get; set; }
            public int Won { get; set; }
            public int RacksWon { get; set; }
            public int RacksLost { get; set; }
            public int Lost => Played - Won;
            public int RackDifference => RacksWon - RacksLost;
            public double WinRate => Played > 0 ? Won * 100d / Played : 0;
            public double RackWinRate => RacksWon + RacksLost > 0
                ? RacksWon * 100d / (RacksWon + RacksLost) : 0;

            public PlayerPerformance(PlayerModel player) => Player = player;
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

                g.DrawString("Hệ thống đang xếp cơ thủ vào nhánh đấu", fHint, bMuted,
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
        private Label _lblDrawn = null!;
        private CheckBox _chkAutoAssign = null!;
        private Button _btnDraw = null!;
        private Button _btnAuto = null!;
        private Button _btnReset = null!;
        private Button _btnReload = null!;
        private Button _btnBracket = null!;
        private Guid? _requestedId;

        private TreeView _tvLeft = null!;
        private Label _lblLeftTitle = null!;

        private readonly Button[] _tabButtons = new Button[2];
        private readonly Panel[] _views = new Panel[2];
        private ComboBox _cboFilter = null!;
        private TableLayoutPanel _tabHead = null!;

        // tab 1: lịch thi đấu
        private DataGridView _gridMatches = null!;
        private Label _lblMatchEmpty = null!;
        private Label _lblSelected = null!;
        private ComboBox _cboTable = null!;
        private Button _btnAssign = null!;
        private Button _btnUnassign = null!;
        private NumericUpDown _nudS1 = null!;
        private Label _lblScore = null!;
        private NumericUpDown _nudS2 = null!;
        private Button _btnSave = null!;

        // tab 2: hiệu suất cơ thủ
        private DataGridView _gridPerformance = null!;
        private Label _lblPerformanceEmpty = null!;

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
            AutoScrollMinSize = new Size(S(1100), S(620));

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

        // Trang khác gọi để mở sẵn đúng giải (gọi trước khi trang được hiển thị)
        public void RequestTournament(Guid id) => _requestedId = id;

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
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(56)));    // tiêu đề
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(86)));    // thẻ thống kê
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(108)));   // điều khiển
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));       // nội dung
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(26)));    // thanh trạng thái
            Controls.Add(_root);

            _root.Controls.Add(BuildHeader(), 0, 0);
            _root.Controls.Add(BuildStatRow(), 0, 1);
            _root.Controls.Add(BuildControlCard(), 0, 2);
            _root.Controls.Add(BuildBody(), 0, 3);
            _root.Controls.Add(BuildFooter(), 0, 4);

            foreach (var c in new Control[] { this, _tvLeft, _gridMatches, _gridTables, _gridPerformance })
                DarkScroll(c);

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
                Text = "Bốc thăm cơ thủ, xếp bàn thi đấu, cập nhật kết quả và theo dõi hiệu suất cơ thủ",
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
                Margin = new Padding(0, 0, 0, S(10))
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
                RowCount = 2,
                BackColor = UiPaint.Card,
                Margin = new Padding(0)
            };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, S(40)));
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));

            // ----- hàng 1: chọn giải -----
            var row1 = MakeFlow(UiPaint.Card);

            var lblT = MakeLabel("Giải đấu:", 10f, UiPaint.TextMuted);
            lblT.Margin = new Padding(0, S(10), S(8), 0);

            _cboTournament = MakeCombo(S(390));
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

            // Tóm tắt thể thức nằm cùng hàng với ô chọn giải
            _lblDrawn = MakeLabel("", 10f, UiPaint.Gold, true);
            _lblDrawn.Margin = new Padding(S(20), S(10), 0, 0);
            row1.Controls.Add(_lblDrawn);

            // ----- hàng 2: nút thao tác + tự động xếp bàn -----
            var row3 = MakeFlow(UiPaint.Card);

            _btnDraw = MakeButton("🎲  BỐC THĂM", S(170), S(36), UiPaint.Gold, Color.Black);
            _btnDraw.Click += BtnDraw_Click;

            _btnAuto = MakeButton("🎱  XẾP BÀN TỰ ĐỘNG", S(210), S(36), UiPaint.Accent, Color.White);
            _btnAuto.Click += BtnAuto_Click;

            _btnReset = MakeButton("HỦY BỐC THĂM", S(170), S(36), Danger, Color.White);
            _btnReset.Click += BtnReset_Click;

            _btnReload = MakeButton("⟳  TẢI LẠI", S(130), S(36), TabIdle, UiPaint.Gold);
            _btnReload.Click += async (s, e) => await RunAsync(LoadAllAsync);

            _btnBracket = MakeButton("🥇  MỞ BRACKET", S(170), S(36), TabIdle, UiPaint.Gold);
            _btnBracket.Click += (s, e) =>
            {
                if (_tournament != null && TopLevelControl is MainForm main)
                    main.OpenBracket(_tournament.Id);
            };

            _chkAutoAssign = new CheckBox
            {
                Text = "Tự động xếp bàn (sau khi bốc thăm và sau mỗi trận)",
                Checked = true,
                AutoSize = true,
                ForeColor = UiPaint.Gold,
                Margin = new Padding(S(14), S(11), 0, 0)
            };

            row3.Controls.AddRange(new Control[] { _btnDraw, _btnAuto, _btnReset, _btnReload, _btnBracket, _chkAutoAssign });

            inner.Controls.Add(row1, 0, 0);
            inner.Controls.Add(row3, 0, 1);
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
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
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
                ShowNodeToolTips = true,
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
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(S(8), S(8), S(8), S(6)),
                BackColor = UiPaint.Card,
                Margin = new Padding(0)
            };
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(150)));
            head.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            string[] titles = { "📋  LỊCH THI ĐẤU", "📊  HIỆU SUẤT CƠ THỦ" };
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
            head.Controls.Add(_cboFilter, 2, 0);
            _tabHead = head;

            // ----- khu vực nội dung các tab -----
            var host = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Card, Margin = new Padding(0) };

            _views[0] = BuildScheduleView();
            _views[1] = BuildPerformanceView();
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

            _lblScore = MakeLabel("Tỉ số:", 10f, UiPaint.TextMuted);
            _lblScore.Margin = new Padding(0, S(10), S(6), 0);

            _nudS1 = MakeScoreBox();
            var dash = MakeLabel("-", 12f, Color.White, true);
            dash.Margin = new Padding(0, S(7), S(8), 0);
            _nudS2 = MakeScoreBox();

            _btnSave = MakeButton("LƯU KẾT QUẢ", S(150), S(32), Ok, Color.White);
            _btnSave.Click += BtnSave_Click;

            rowB.Controls.AddRange(new Control[] { _lblScore, _nudS1, dash, _nudS2, _btnSave });

            barLayout.Controls.Add(_lblSelected, 0, 0);
            barLayout.Controls.Add(rowA, 0, 1);
            barLayout.Controls.Add(rowB, 0, 2);
            bar.Controls.Add(barLayout);

            viewLayout.Controls.Add(_gridMatches, 0, 0);
            viewLayout.Controls.Add(bar, 0, 1);
            view.Controls.Add(viewLayout);
            return view;
        }

        private Panel BuildPerformanceView()
        {
            var view = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Card };
            _gridPerformance = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0) };
            StyleGrid(_gridPerformance);
            _gridPerformance.ColumnHeadersHeight = S(40);
            _gridPerformance.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _gridPerformance.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            _gridPerformance.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            _gridPerformance.ColumnHeadersDefaultCellStyle.Padding = new Padding(S(1), 0, S(1), 0);
            _gridPerformance.DefaultCellStyle.Padding = new Padding(S(3), 0, S(3), 0);
            _gridPerformance.Columns.Add(Col("Rank", "#", 5, true));
            _gridPerformance.Columns.Add(Col("Player", "Cơ thủ", 22));
            _gridPerformance.Columns.Add(Col("Played", "Trận", 8, true));
            _gridPerformance.Columns.Add(Col("Won", "Thắng", 8, true));
            _gridPerformance.Columns.Add(Col("Lost", "Thua", 8, true));
            _gridPerformance.Columns.Add(Col("WinRate", "Tỉ lệ thắng", 10, true));
            _gridPerformance.Columns.Add(Col("Racks", "Ván thắng/thua", 14, true));
            _gridPerformance.Columns.Add(Col("RackDiff", "Hiệu số", 10, true));
            _gridPerformance.Columns.Add(Col("RackRate", "Tỉ lệ ván thắng", 15, true));

            int[] minimumWidths = { 32, 132, 48, 52, 52, 68, 96, 62, 84 };
            for (int i = 0; i < minimumWidths.Length; i++)
                _gridPerformance.Columns[i].MinimumWidth = S(minimumWidths[i]);

            _gridPerformance.Columns[6].ToolTipText = "Số ván thắng - số ván thua";
            _gridPerformance.Columns[7].ToolTipText = "Chênh lệch số ván thắng và thua";
            _gridPerformance.Columns[8].ToolTipText = "Tỉ lệ ván thắng trên tổng số ván";

            _lblPerformanceEmpty = MakeEmptyLabel();
            _gridPerformance.Controls.Add(_lblPerformanceEmpty);
            view.Controls.Add(_gridPerformance);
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
            _gridTables.Columns.Add(Col("Name", "Bàn", 22));
            _gridTables.Columns.Add(Col("Status", "Trạng thái", 28, true));
            _gridTables.Columns.Add(Col("Match", "Trận đang đấu", 50));
            _gridTables.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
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
            if (_tabHead != null) _tabHead.ColumnStyles[2].Width = index == 0 ? S(150) : 0;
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

        // Race theo loại bi của giải đang chọn: 8 bi = 8, 9 bi = 9, 10 bi = 10
        private int CurrentRace => TournamentService.RaceFor(_tournament);

        private void ApplyRaceToScoreInputs()
        {
            if (_nudS1 == null || _nudS2 == null || _lblScore == null) return;

            int race = CurrentRace;
            _nudS1.Maximum = race;
            _nudS2.Maximum = race;
            _lblScore.Text = $"Tỉ số (đua tới {race}):";
        }

        private static NumericUpDown MakeScoreBox() => new()
        {
            Minimum = 0,
            Maximum = 10, // race lớn nhất (10 bi); giới hạn thật theo loại bi của giải được đặt ở ApplyRaceToScoreInputs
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
                ShowView(_view); // bật lại control làm nút bị trả về màu gốc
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

            Guid? keep = _requestedId ?? (_cboTournament.SelectedItem as TournamentItem)?.Model.Id;
            _requestedId = null;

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
                _participants = new();
            }
            else
            {
                Guid id = selected.Id;
                _tournament = await TournamentService.GetTournamentAsync(id);
                _matches = await TournamentService.GetMatchesAsync(id);
                _participants = (await TournamentService.GetParticipantsAsync(id))
                    .OrderBy(p => p.FullName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            var players = await Db.From<PlayerModel>().Get();
            _players = players.Models.ToDictionary(p => p.Id);

            _tableOverviews = await TableService.GetTablesOverviewAsync();

            ApplyRaceToScoreInputs();   // đặt race theo loại bi của giải vừa chọn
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

        private bool HasDraw => _matches.Count > 0;
        private bool HasGroupStage => _matches.Any(m => m.RoundName == RoundCode.Group);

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
                BindPerformance();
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

            bool canDraw = open && enough && !hasDraw;

            _btnDraw.Visible = !hasDraw;

            int size = BracketSize(_participants.Count);
            if (HasGroupStage)
                _lblDrawn.Text = "⚠ Giải này được bốc thăm theo thể thức cũ. Bấm HỦY BỐC THĂM để bốc lại.";
            else if (hasDraw)
                _lblDrawn.Text = $"✓ Đã bốc thăm: loại trực tiếp  ·  {_participants.Count} cơ thủ  ·  {RealMatchCount} trận";
            else
                _lblDrawn.Text = !enough
                    ? "Loại trực tiếp (thua là bị loại)"
                    : $"Loại trực tiếp  ·  nhánh {size} suất  ·  {size - _participants.Count} suất miễn đấu (BYE)";

            _btnDraw.Enabled = canDraw;
            _btnBracket.Enabled = hasDraw;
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
            _cardFormat.Set("Knockout", HasDraw ? "loại trực tiếp" : "chưa bốc thăm");

            // trận
            int done = _matches.Count(m => m.Status == MatchStatus.Completed && !TournamentService.IsBye(m));
            int playing = _matches.Count(m => m.Status == MatchStatus.Ongoing);
            _cardMatches.Set(
                _matches.Count == 0 ? "—" : $"{done}/{RealMatchCount}",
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
                _tvLeft.Nodes.Add(new TreeNode($"{no++}.  {p.FullName}") { ToolTipText = p.RankLevel ?? "" });

            _tvLeft.ExpandAll();
            _tvLeft.EndUpdate();
        }

        private Guid? SelectedMatchId =>
            _gridMatches.SelectedRows.Count > 0 && _gridMatches.SelectedRows[0].Tag is Guid g ? g : null;

        private MatchModel? SelectedMatch =>
            SelectedMatchId is Guid id ? _matches.FirstOrDefault(m => m.Id == id) : null;

        private void BindMatches()
        {
            Guid? keep = SelectedMatchId;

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
                    RoundText(m),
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
                    : !HasDraw ? "Giải này chưa bốc thăm.\nBấm BỐC THĂM ở phía trên để lập nhánh đấu."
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

        private static string RoundText(MatchModel m) => RoundCode.Display(m.RoundName);

        private int RealMatchCount => _matches.Count(m => !TournamentService.IsBye(m));

        private static int BracketSize(int players)
        {
            int size = 2;
            while (size < players) size *= 2;
            return size;
        }

        private string PlayerName(Guid? id, MatchModel m)
        {
            if (id.HasValue && _players.TryGetValue(id.Value, out var p)) return p.FullName;
            return m.Status == MatchStatus.Completed ? "BYE" : "(chờ kết quả)";
        }

        private void BindPerformance()
        {
            _gridPerformance.Rows.Clear();

            var performance = _participants
                .Where(player => player != null)
                .GroupBy(player => player.Id)
                .Select(group => new PlayerPerformance(group.First()))
                .ToDictionary(item => item.Player.Id);

            foreach (var match in _matches.Where(match =>
                         match.Status == MatchStatus.Completed && !TournamentService.IsBye(match)))
            {
                AddPerformanceResult(match.Player1Id, match.ScorePlayer1, match.ScorePlayer2, match.WinnerId, performance);
                AddPerformanceResult(match.Player2Id, match.ScorePlayer2, match.ScorePlayer1, match.WinnerId, performance);
            }

            var ranked = performance.Values
                .OrderByDescending(item => item.Played > 0)
                .ThenByDescending(item => item.WinRate)
                .ThenByDescending(item => item.Won)
                .ThenByDescending(item => item.RackDifference)
                .ThenBy(item => item.Player.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (int i = 0; i < ranked.Count; i++)
            {
                var item = ranked[i];
                int rowIndex = _gridPerformance.Rows.Add(
                    i + 1,
                    item.Player.FullName,
                    item.Played,
                    item.Won,
                    item.Lost,
                    item.Played > 0 ? $"{item.WinRate:0.0}%" : "—",
                    $"{item.RacksWon} - {item.RacksLost}",
                    item.RackDifference > 0 ? $"+{item.RackDifference}" : item.RackDifference.ToString(),
                    item.Played > 0 ? $"{item.RackWinRate:0.0}%" : "—");

                if (item.Played > 0)
                {
                    _gridPerformance.Rows[rowIndex].Cells["WinRate"].Style.ForeColor = UiPaint.Gold;
                    _gridPerformance.Rows[rowIndex].Cells["WinRate"].Style.Font = BoldFont;
                    _gridPerformance.Rows[rowIndex].Cells["RackRate"].Style.ForeColor = UiPaint.Accent;
                }
            }

            _lblPerformanceEmpty.Visible = ranked.Count == 0;
            if (ranked.Count == 0)
            {
                _lblPerformanceEmpty.Text = _tournament == null
                    ? "Chưa có giải đấu nào."
                    : "Chưa có cơ thủ đăng ký trong giải này.";
            }
        }

        private static void AddPerformanceResult(
            Guid? playerId,
            int racksWon,
            int racksLost,
            Guid? winnerId,
            Dictionary<Guid, PlayerPerformance> performance)
        {
            if (!playerId.HasValue || !performance.TryGetValue(playerId.Value, out var item)) return;

            item.Played++;
            item.RacksWon += racksWon;
            item.RacksLost += racksLost;
            if (winnerId == playerId) item.Won++;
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

            bool ready = m.Player1Id.HasValue && m.Player2Id.HasValue;

            _lblSelected.Text =
                $"{RoundText(m)} · Trận #{m.MatchNumber}:   " +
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
            _nudS1.Value = hasScore ? Math.Clamp(m.ScorePlayer1, 0, CurrentRace) : 0;
            _nudS2.Value = hasScore ? Math.Clamp(m.ScorePlayer2, 0, CurrentRace) : 0;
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
            bool autoAssign = _chkAutoAssign.Checked;
            int count = _participants.Count;
            var names = _participants.Select(p => p.FullName).ToList();

            string msg = $"Bốc thăm đấu loại trực tiếp cho {count} cơ thủ?";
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
                    Task work = TournamentService.DrawKnockoutOnlyAsync(id);

                    await Task.WhenAll(work, Task.Delay(2200));
                }
                finally
                {
                    anim.Close();
                }

                string note = "Đã bốc thăm và lập nhánh đấu.";

                if (autoAssign)
                    note += await TryAutoAssignAsync(id);

                _view = 1;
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

            int race = CurrentRace;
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
                    _view = 1;
                    ShowView(1);

                    string champion = ChampionName();
                    MessageBox.Show(
                        champion.Length > 0
                            ? $"🏆 Giải đấu đã kết thúc!\n\nNhà vô địch: {champion}"
                            : "🏆 Giải đấu đã kết thúc!",
                        "Chúc mừng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            });
        }

        private async void BtnReset_Click(object? sender, EventArgs e)
        {
            if (_tournament == null) return;

            Guid id = _tournament.Id;
            bool hasResults = _matches.Any(m => m.Status == MatchStatus.Completed
                && m.Player1Id.HasValue && m.Player2Id.HasValue);

            var confirm = MessageBox.Show(
                "Hủy bốc thăm sẽ XÓA toàn bộ nhánh đấu, lịch thi đấu" +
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