using PoolTournament.Forms;
using PoolTournament.Models;
using PoolTournament.Services;
using Postgrest.Attributes;
using static Postgrest.Constants;
using Postgrest.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PoolTournament
{
    public partial class MainForm : Form
    {
        private static readonly CultureInfo Vi = new CultureInfo("vi-VN");

        private User? _currentUser;
        private readonly Dictionary<Type, Form> _featurePages = new();
        private Button _activeNavButton = null!;

        // Trạng thái tải dữ liệu Dashboard từ Supabase
        private bool _isLoadingStats;
        private List<TournamentModel> _ongoingTournaments = new();

        // Thanh điều hướng
        private sealed class NavItem
        {
            public NavItem(string text, IconKind icon) { Text = text; Icon = icon; }
            public string Text { get; set; }
            public IconKind Icon { get; }
            public bool Hover { get; set; }
            public int Pad { get; set; } = 16;
        }

        private Button btnHome = null!;
        private Button[] _navButtons = Array.Empty<Button>();
        private Font _navFont = null!;
        private DashBell _bell = null!;
        private DashUserChip _userChip = null!;
        private ContextMenuStrip _userMenu = null!;

        // Tài khoản và phân quyền
        private Button _btnUsersNav = null!;
        private ToolStripMenuItem _miManageUsers = null!;
        private ToolStripSeparator _sepManageUsers = null!;
        private Button[] _allowedNavButtons = Array.Empty<Button>();
        private DashModuleCard[] _allowedModules = Array.Empty<DashModuleCard>();

        // Dashboard
        private BufferedPanel _dashboard = null!;
        private BufferedPanel _canvas = null!;
        private DashHeroPanel _hero = null!;
        private DashStatCard[] _stats = Array.Empty<DashStatCard>();
        private DashModuleCard[] _modules = Array.Empty<DashModuleCard>();
        private DashProcessPanel _process = null!;
        private Label _lblOverview = null!, _lblOverviewSub = null!;
        private Label _lblModules = null!, _lblModulesSub = null!;
        private Label _lblFooter = null!;
        private bool _layouting;

        // Constructor mặc định
        public MainForm()
        {
            InitializeComponent();

            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
                return;

            ConfigureModernInterface();
            this.Load += MainForm_Load;
        }

        // Constructor nhận User đăng nhập từ LoginForm
        public MainForm(User currentUser) : this()
        {
            _currentUser = currentUser;
            AuthSession.Login(currentUser);
            ApplyUserInfo();
            ApplyRolePermissions();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LayoutNav();
            LayoutDashboard();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            foreach (var page in _featurePages.Values)
            {
                if (!page.IsDisposed) page.Dispose();
            }
            _featurePages.Clear();
            _navFont?.Dispose();
            _userMenu?.Dispose();
            base.OnFormClosed(e);
        }

        // =====================================================
        // KẾT NỐI SUPABASE & TẢI SỐ LIỆU TỔNG QUAN
        // =====================================================
        private async void MainForm_Load(object? sender, EventArgs e)
        {
            await RefreshDashboardDataAsync();
        }

        public async Task RefreshDashboardDataAsync()
        {
            if (_isLoadingStats || IsDisposed) return;
            _isLoadingStats = true;

            try
            {
                if (SupabaseClient.Instance == null)
                    await SupabaseClient.InitializeAsync();

                if (SupabaseClient.Instance == null) return;

                // Tự cập nhật trạng thái giải theo ngày bắt đầu trước khi thống kê
                try { await TournamentService.SyncStatusByDateAsync(); }
                catch { /* không chặn dashboard */ }

                // Chạy song song 4 truy vấn để giảm tổng thời gian chờ mạng
                var tournamentsTask = LoadTournamentsSafeAsync();
                var playersCountTask = CountTableSafeAsync<PlayerModel>();
                var tablesCountTask = CountTableSafeAsync<DashboardTableCountModel>();
                var matchesCountTask = CountTableSafeAsync<DashboardMatchCountModel>();

                await Task.WhenAll(tournamentsTask, playersCountTask, tablesCountTask, matchesCountTask);

                if (IsDisposed || Disposing) return;

                var tournaments = tournamentsTask.Result;
                _ongoingTournaments = tournaments
                    .Where(t => string.Equals(t.Status, "ongoing", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(t => t.StartDate)
                    .ToList();

                SetDashboardStatistics(
                    tournaments.Count,
                    playersCountTask.Result,
                    tablesCountTask.Result,
                    matchesCountTask.Result
                );
                SetNotificationCount(_ongoingTournaments.Count);
                await RefreshPendingUsersBadgeAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    MessageBox.Show($"Không thể tải dữ liệu tổng quan từ Supabase:\n{ex.Message}",
                        "Lỗi kết nối DB", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _isLoadingStats = false;
            }
        }

        private static async Task<List<TournamentModel>> LoadTournamentsSafeAsync()
        {
            try
            {
                var res = await SupabaseClient.Instance.From<TournamentModel>().Get();
                return res.Models ?? new List<TournamentModel>();
            }
            catch
            {
                return new List<TournamentModel>();
            }
        }

        private static async Task<int> CountTableSafeAsync<T>() where T : BaseModel, new()
        {
            try
            {
                return await SupabaseClient.Instance.From<T>().Count(CountType.Exact);
            }
            catch
            {
                return 0;
            }
        }

        public void SetDashboardStatistics(int tournaments, int players, int tables, int matches)
        {
            if (_stats.Length < 4) return;
            _stats[0].Value = tournaments.ToString("N0", Vi);
            _stats[1].Value = players.ToString("N0", Vi);
            _stats[2].Value = tables.ToString("N0", Vi);
            _stats[3].Value = matches.ToString("N0", Vi);
        }

        public void SetNotificationCount(int count)
        {
            if (_bell != null) _bell.Count = count;
        }

        private void ApplyUserInfo()
        {
            if (_currentUser == null) return;

            Text = $"QUẢN LÝ GIẢI ĐẤU BIDA - Xin chào: {_currentUser.FullName}";
            lblUser.Text = $"Xin chào, {_currentUser.FullName}";

            _hero.DisplayName = _currentUser.FullName;
            _userChip.DisplayName = _currentUser.FullName;
        }

        // =====================================================
        // THANH ĐIỀU HƯỚNG
        // =====================================================
        private void ConfigureModernInterface()
        {
            BackColor = UiPaint.Bg;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            MinimumSize = new Size(1280, 720);

            SetDoubleBuffered(pnlMenu);
            SetDoubleBuffered(pnlContent);

            pnlHeader.Visible = false;
            pnlHeader.Height = 0;

            pnlMenu.Height = 72;
            pnlMenu.BackColor = Color.FromArgb(8, 19, 52);
            pnlMenu.Paint += (_, e) =>
            {
                var r = pnlMenu.ClientRectangle;
                if (r.Width <= 0 || r.Height <= 0) return;
                using var br = new LinearGradientBrush(r, Color.FromArgb(10, 24, 62), Color.FromArgb(6, 15, 42), 90f);
                e.Graphics.FillRectangle(br, r);
                using var line = new Pen(Color.FromArgb(28, 58, 120));
                e.Graphics.DrawLine(line, 0, r.Height - 1, r.Width, r.Height - 1);
            };
            pnlContent.BackColor = UiPaint.Bg;

            _navFont = new Font("Segoe UI Semibold", 9.75F, FontStyle.Bold, GraphicsUnit.Point);

            btnHome = new Button { Name = "btnHome" };
            pnlMenu.Controls.Add(btnHome);
            btnHome.Click += btnHome_Click;

            StyleNavButton(btnHome, "Trang chủ", IconKind.Home);
            StyleNavButton(btnTournament, "Giải đấu", IconKind.Trophy);
            StyleNavButton(btnPlayers, "Cơ thủ", IconKind.Players);
            StyleNavButton(btnDraw, "Bốc thăm", IconKind.Draw);
            StyleNavButton(btnBracket, "Bracket", IconKind.Bracket);
            StyleNavButton(btnSchedule, "Lịch thi đấu", IconKind.Schedule);
            StyleNavButton(btnTables, "Bàn đấu", IconKind.Table);
            StyleNavButton(btnStatistics, "Thống kê", IconKind.Stats);

            _btnUsersNav = new Button { Name = "btnUsers", Visible = false };
            pnlMenu.Controls.Add(_btnUsersNav);
            StyleNavButton(_btnUsersNav, "Người dùng", IconKind.Players);
            _btnUsersNav.Click += (_, _) => OpenUserManagement();

            _navButtons = new[]
            {
                btnHome, btnTournament, btnPlayers, btnDraw,
                btnBracket, btnSchedule, btnTables, btnStatistics, _btnUsersNav
            };
            // Chưa đăng nhập thì chỉ có Trang chủ
            _allowedNavButtons = new[] { btnHome };
            _activeNavButton = btnHome;

            btnLogout.Visible = false;

            btnSchedule.Click += btnSchedule_Click;
            btnBracket.Click += btnBracket_Click;
            btnStatistics.Click += btnStatistics_Click;

            _bell = new DashBell();
            _bell.Click += (_, _) =>
            {
                if (_ongoingTournaments.Count == 0)
                {
                    MessageBox.Show("Hiện chưa có giải đấu nào đang diễn ra.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string list = string.Join("\n", _ongoingTournaments.Select(t =>
                    $"• {t.Title} ({t.StartDate:dd/MM/yyyy} - {t.EndDate:dd/MM/yyyy})"));
                MessageBox.Show($"Các giải đấu đang diễn ra ({_ongoingTournaments.Count}):\n\n{list}",
                    "Thông báo giải đấu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            pnlMenu.Controls.Add(_bell);

            _userMenu = BuildUserMenu();
            _userChip = new DashUserChip();
            _userChip.Click += (_, _) => _userMenu.Show(_userChip, new Point(0, _userChip.Height + 6));
            pnlMenu.Controls.Add(_userChip);

            pnlMenu.Resize += (_, _) => LayoutNav();
            LayoutNav();

            BuildHomeDashboard();
        }

        private ContextMenuStrip BuildUserMenu()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new ToolStripProfessionalRenderer(new DarkColorTable()),
                ShowImageMargin = false,
                BackColor = Color.FromArgb(11, 26, 64),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point)
            };

            var info = new ToolStripMenuItem("Thông tin tài khoản");
            info.Click += (_, _) =>
            {
                if (AuthSession.CurrentUser == null) return;
                using var dlg = new AccountInfoForm(AuthSession.CurrentUser);
                dlg.ShowDialog(this);
            };

            var changePassword = new ToolStripMenuItem("Đổi mật khẩu");
            changePassword.Click += (_, _) =>
            {
                if (AuthSession.CurrentUser == null) return;
                using var dlg = new ChangePasswordForm(AuthSession.CurrentUser);
                dlg.ShowDialog(this);
            };

            _sepManageUsers = new ToolStripSeparator { Visible = false };
            _miManageUsers = new ToolStripMenuItem("Quản lý người dùng")
            {
                ForeColor = UiPaint.Gold,
                Visible = false
            };
            _miManageUsers.Click += (_, _) => OpenUserManagement();

            var logout = new ToolStripMenuItem("Đăng xuất")
            {
                ForeColor = Color.FromArgb(255, 150, 140)
            };
            logout.Click += (_, _) => btnLogout_Click(this, EventArgs.Empty);

            menu.Items.AddRange(new ToolStripItem[]
            {
                info, changePassword,
                _sepManageUsers, _miManageUsers,
                new ToolStripSeparator(), logout
            });
            return menu;
        }

        private void StyleNavButton(Button b, string text, IconKind icon)
        {
            b.Text = "";
            b.Tag = new NavItem(text, icon);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.Transparent;
            b.FlatAppearance.MouseDownBackColor = Color.Transparent;
            b.BackColor = Color.Transparent;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            b.TabStop = false;

            b.MouseEnter += (_, _) => { ((NavItem)b.Tag!).Hover = true; b.Invalidate(); };
            b.MouseLeave += (_, _) => { ((NavItem)b.Tag!).Hover = false; b.Invalidate(); };
            b.Paint += NavButton_Paint;
        }

        private void NavButton_Paint(object? sender, PaintEventArgs e)
        {
            if (sender is not Button b || b.Tag is not NavItem item) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool active = b == _activeNavButton;
            var rect = new RectangleF(1.5f, 1.5f, b.Width - 3f, b.Height - 3f);
            using var path = UiPaint.Round(rect, 14);

            if (active)
            {
                using (var glow = new Pen(Color.FromArgb(60, UiPaint.Accent), 4f)) g.DrawPath(glow, path);
                using (var fill = new LinearGradientBrush(rect, Color.FromArgb(24, 78, 190), Color.FromArgb(14, 42, 118), 90f))
                    g.FillPath(fill, path);
                using (var border = new Pen(Color.FromArgb(90, 160, 255), 1.5f)) g.DrawPath(border, path);
            }
            else
            {
                using (var fill = new SolidBrush(item.Hover ? Color.FromArgb(18, 42, 96) : Color.FromArgb(11, 26, 62)))
                    g.FillPath(fill, path);
                using (var border = new Pen(item.Hover ? Color.FromArgb(64, 140, 255) : Color.FromArgb(26, 52, 108)))
                    g.DrawPath(border, path);
            }

            const int iconSize = 20;
            UiPaint.DrawIcon(g, item.Icon,
                new RectangleF(item.Pad, (b.Height - iconSize) / 2f, iconSize, iconSize), Color.White);

            int textX = item.Pad + iconSize + 8;
            var textRect = new Rectangle(textX, 0, Math.Max(10, b.Width - textX - 4), b.Height);
            TextRenderer.DrawText(g, item.Text, _navFont, textRect, Color.White,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
        private void LayoutNav()
        {
            if (_navButtons.Length == 0 || _bell == null || _userChip == null) return;

            const int iconW = 20, gapIconText = 8, left = 16, h = 44;
            var visibleButtons = _allowedNavButtons;
            int n = visibleButtons.Length;
            if (n == 0) return;
            int top = (pnlMenu.ClientSize.Height - h) / 2;

            // Đo chiều rộng thực tế của cụm chuông + user thay vì gán cứng 348px
            int rightReserved = _userChip.Width + _bell.Width + 46;
            int available = Math.Max(300, pnlMenu.ClientSize.Width - left - rightReserved);

            var textW = visibleButtons
                .Select(b => TextRenderer.MeasureText(
                    ((NavItem)b.Tag!).Text,
                    _navFont,
                    Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 2)
                .ToArray();

            int gap = 8;
            int pad = 14;
            int contentSum = textW.Sum() + n * (iconW + gapIconText);

            if (contentSum + gap * (n - 1) + 2 * pad * n > available)
            {
                gap = 5;
                pad = Math.Max(6, (available - contentSum - gap * (n - 1)) / (2 * n));
            }

            int x = left;
            for (int i = 0; i < n; i++)
            {
                ((NavItem)visibleButtons[i].Tag!).Pad = pad;
                int w = textW[i] + iconW + gapIconText + 2 * pad;
                visibleButtons[i].SetBounds(x, top, w, h);
                x += w + gap;
            }

            _userChip.SetBounds(pnlMenu.ClientSize.Width - 18 - _userChip.Width,
                (pnlMenu.ClientSize.Height - _userChip.Height) / 2, _userChip.Width, _userChip.Height);
            _bell.SetBounds(_userChip.Left - 12 - _bell.Width,
                (pnlMenu.ClientSize.Height - _bell.Height) / 2, _bell.Width, _bell.Height);

            pnlMenu.Invalidate(true);
        }
        private static void SetDoubleBuffered(Control control)
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(control, true);
        }

        private void btnHome_Click(object? sender, EventArgs e)
        {
            _dashboard.AutoScrollPosition = Point.Empty;
            ShowPage(_dashboard, btnHome);
            _ = RefreshDashboardDataAsync();
        }

        // =====================================================
        // TRANG CHỦ (DASHBOARD)
        // =====================================================
        private void BuildHomeDashboard()
        {
            foreach (var old in pnlContent.Controls.Cast<Control>().ToList())
            {
                pnlContent.Controls.Remove(old);
                old.Dispose();
            }

            _dashboard = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = UiPaint.Bg
            };
            pnlContent.Controls.Add(_dashboard);

            _canvas = new BufferedPanel
            {
                Location = Point.Empty,
                Size = new Size(1000, 1100),
                BackColor = UiPaint.Bg
            };
            _dashboard.Controls.Add(_canvas);

            _hero = new DashHeroPanel { BackColor = UiPaint.Bg, DisplayName = _currentUser?.FullName };
            _canvas.Controls.Add(_hero);

            var gold = UiPaint.Gold;
            var green = Color.FromArgb(70, 205, 150);
            var orange = Color.FromArgb(246, 150, 70);
            var blue = Color.FromArgb(88, 160, 255);
            var purple = Color.FromArgb(170, 132, 255);
            var cyan = Color.FromArgb(64, 208, 232);
            var pink = Color.FromArgb(240, 112, 160);
            var red = Color.FromArgb(240, 124, 116);

            (_lblOverview, _lblOverviewSub) = CreateSection("TỔNG QUAN HỆ THỐNG", "Số liệu nhanh về giải đấu đang quản lý");
            _stats = new[]
            {
                new DashStatCard(IconKind.Trophy,  gold,   "GIẢI ĐẤU", "Tổng số giải đấu"),
                new DashStatCard(IconKind.Players, green,  "CƠ THỦ",   "Cơ thủ đã đăng ký"),
                new DashStatCard(IconKind.Table,   blue,   "BÀN ĐẤU",  "Bàn bida hiện có"),
                new DashStatCard(IconKind.Bracket, purple, "TRẬN ĐẤU", "Trận trong lịch thi đấu")
            };
            foreach (var card in _stats) _canvas.Controls.Add(card);

            (_lblModules, _lblModulesSub) = CreateSection("CHỨC NĂNG CHÍNH", "Bấm vào thẻ để mở nhanh từng nghiệp vụ");
            _modules = new[]
            {
                new DashModuleCard(IconKind.Trophy,   gold,   "TỔ CHỨC",   "Giải đấu",
                    "Tạo mới, chỉnh sửa và theo dõi thông tin các giải đấu bida.", () => btnTournament.PerformClick()),
                new DashModuleCard(IconKind.Players,  green,  "DANH SÁCH", "Cơ thủ",
                    "Quản lý hồ sơ, đăng ký và tra cứu thông tin cơ thủ tham gia.", () => btnPlayers.PerformClick()),
                new DashModuleCard(IconKind.Draw,     orange, "BỐC THĂM",  "Bốc thăm",
                    "Bốc thăm ngẫu nhiên, phân cặp thi đấu công bằng cho cơ thủ.", () => btnDraw.PerformClick()),
                new DashModuleCard(IconKind.Schedule, blue,   "LỊCH ĐẤU",  "Lịch thi đấu",
                    "Sắp xếp thời gian, bàn đấu và theo dõi các trận trong giải.", () => btnSchedule.PerformClick()),
                new DashModuleCard(IconKind.Bracket,  purple, "SƠ ĐỒ",     "Bracket",
                    "Xem sơ đồ nhánh đấu, kết quả và đường đi vào chung kết.", () => btnBracket.PerformClick()),
                new DashModuleCard(IconKind.Table,    cyan,   "VẬN HÀNH",  "Bàn đấu",
                    "Quản lý danh sách và trạng thái các bàn bida trong giải.", () => btnTables.PerformClick()),
                new DashModuleCard(IconKind.Stats,    pink,   "BÁO CÁO",   "Thống kê",
                    "Thống kê kết quả, thành tích cơ thủ và tổng quan giải đấu.", () => btnStatistics.PerformClick()),
                new DashModuleCard(IconKind.Logout,   red,    "TÀI KHOẢN", "Đăng xuất",
                    "Kết thúc phiên làm việc và quay về màn hình đăng nhập.", () => btnLogout_Click(this, EventArgs.Empty), "ĐĂNG XUẤT  →")
            };
            foreach (var card in _modules)
            {
                card.Visible = false;
                _canvas.Controls.Add(card);
            }

            _process = new DashProcessPanel();
            _canvas.Controls.Add(_process);

            _lblFooter = new Label
            {
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(96, 116, 160),
                BackColor = UiPaint.Bg,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point),
                Text = "© 2026 Pool Tournament Management   •   Hệ thống quản lý giải đấu bida   •   Phiên bản 1.0"
            };
            _canvas.Controls.Add(_lblFooter);

            _dashboard.Resize += (_, _) => LayoutDashboard();
            LayoutDashboard();
        }

        private (Label title, Label subtitle) CreateSection(string title, string subtitle)
        {
            var t = new Label
            {
                AutoSize = true,
                Text = title,
                ForeColor = Color.White,
                BackColor = UiPaint.Bg,
                Font = new Font("Segoe UI Semibold", 10.5F, FontStyle.Bold, GraphicsUnit.Point)
            };
            var s = new Label
            {
                AutoSize = true,
                Text = subtitle,
                ForeColor = UiPaint.TextMuted,
                BackColor = UiPaint.Bg,
                Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point)
            };
            _canvas.Controls.Add(t);
            _canvas.Controls.Add(s);
            return (t, s);
        }

        private static Rectangle Cell(int pad, int contentWidth, int gap, int cols, int col, int y, int height)
        {
            int x0 = pad + (contentWidth + gap) * col / cols;
            int x1 = pad + (contentWidth + gap) * (col + 1) / cols - gap;
            return new Rectangle(x0, y, x1 - x0, height);
        }

        private void LayoutDashboard()
        {
            if (_layouting || _dashboard == null || _canvas == null) return;
            _layouting = true;
            try
            {
                const int pad = 30, gap = 16, cardH = 170;
                int w = Math.Max(720, _dashboard.ClientSize.Width - pad * 2);
                int y = 26;

                _hero.SetBounds(pad, y, w, 220);
                y += 220 + 28;

                _lblOverview.Location = new Point(pad + 2, y);
                _lblOverviewSub.Location = new Point(pad + 2, _lblOverview.Bottom + 4);
                y = _lblOverviewSub.Bottom + 14;
                for (int i = 0; i < _stats.Length; i++)
                    _stats[i].Bounds = Cell(pad, w, gap, 4, i, y, 110);
                y += 110 + 30;

                _lblModules.Location = new Point(pad + 2, y);
                _lblModulesSub.Location = new Point(pad + 2, _lblModules.Bottom + 4);
                y = _lblModulesSub.Bottom + 14;
                var visibleModules = _allowedModules;
                for (int i = 0; i < visibleModules.Length; i++)
                {
                    int row = i / 4, col = i % 4;
                    visibleModules[i].Bounds = Cell(pad, w, gap, 4, col, y + row * (cardH + gap), cardH);
                }
                int moduleRows = (visibleModules.Length + 3) / 4;
                y += moduleRows * (cardH + gap) + 30;

                _process.SetBounds(pad, y, w, 184);
                y += 184 + 22;

                int footerH = Math.Max(28, _lblFooter.PreferredHeight + 6);
                _lblFooter.SetBounds(pad, y, w, footerH);
                y += footerH + 28;

                _canvas.Size = new Size(w + pad * 2, y);
            }
            finally
            {
                _layouting = false;
            }
        }

        // =====================================================
        // HIỂN THỊ CÁC TRANG TÍNH NĂNG TRONG VÙNG NỘI DUNG
        // =====================================================
        private void ShowPage(Control page, Button navButton)
        {
            foreach (Control content in pnlContent.Controls)
            {
                if (content != page)
                    content.Hide();
            }

            if (page is Form form)
            {
                if (!form.Visible)
                    form.Show();
            }
            else
            {
                page.Show();
            }

            page.BringToFront();
            _activeNavButton.Invalidate();
            _activeNavButton = navButton;
            _activeNavButton.Invalidate();
        }

        private void ShowFeaturePage<T>(Button navButton, Action<T>? prepare = null) where T : Form, new()
        {
            // Chặn quyền tại một chỗ, áp dụng cho cả menu, thẻ Dashboard và các hàm Open...
            if (!GuardFeature(typeof(T))) return;

            if (!_featurePages.TryGetValue(typeof(T), out var page) || page.IsDisposed)
            {
                page = new T
                {
                    TopLevel = false,
                    FormBorderStyle = FormBorderStyle.None,
                    Dock = DockStyle.Fill,
                    Margin = Padding.Empty,
                    BackColor = UiPaint.Bg,
                    ForeColor = UiPaint.TextMain,
                    Font = Font
                };
                pnlContent.Controls.Add(page);
                _featurePages[typeof(T)] = page;
            }

            prepare?.Invoke((T)page);
            ShowPage(page, navButton);
        }

        // ---------- chuyển trang kèm giải đang chọn ----------
        public void OpenBracket(Guid tournamentId) =>
            ShowFeaturePage<BracketForm>(btnBracket, p => p.RequestTournament(tournamentId));

        public void OpenDraw(Guid tournamentId) =>
            ShowFeaturePage<DrawForm>(btnDraw, p => p.RequestTournament(tournamentId));

        public void OpenSchedule(Guid tournamentId) =>
            ShowFeaturePage<ScheduleForm>(btnSchedule, p => p.RequestTournament(tournamentId));

        private void btnTournament_Click(object sender, EventArgs e) => ShowFeaturePage<TournamentForm>(btnTournament);

        private void btnPlayers_Click(object sender, EventArgs e) => ShowFeaturePage<PlayerForm>(btnPlayers);

        private void btnDraw_Click(object sender, EventArgs e) => ShowFeaturePage<DrawForm>(btnDraw);

        private void btnTables_Click(object sender, EventArgs e) => ShowFeaturePage<TableForm>(btnTables);

        private void btnSchedule_Click(object? sender, EventArgs e) => ShowFeaturePage<ScheduleForm>(btnSchedule);

        private void btnBracket_Click(object? sender, EventArgs e) => ShowFeaturePage<BracketForm>(btnBracket);

        private void btnStatistics_Click(object? sender, EventArgs e) => ShowFeaturePage<StatisticsForm>(btnStatistics);

                public bool LoggedOut { get; private set; }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show(this, "Bạn có chắc muốn đăng xuất?", "Đăng xuất",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            AuthSession.Logout();
            LoggedOut = true;
            Close();
        }

        // =====================================================
        // PHÂN QUYỀN & QUẢN LÝ NGƯỜI DÙNG
        // =====================================================
        private void ApplyRolePermissions()
        {
            var navRules = new (Button Button, bool Allowed)[]
            {
                (btnHome, true),
                (btnTournament, AuthSession.CanManageTournaments),
                (btnPlayers, AuthSession.CanManagePlayers),
                (btnDraw, AuthSession.CanManageDraw),
                (btnBracket, AuthSession.CanViewBracket),
                (btnSchedule, AuthSession.CanViewSchedule),
                (btnTables, AuthSession.CanViewTables),
                (btnStatistics, AuthSession.CanViewStatistics),
                (_btnUsersNav, AuthSession.CanManageUsers)
            };
            foreach (var rule in navRules) rule.Button.Visible = rule.Allowed;
            _allowedNavButtons = navRules.Where(r => r.Allowed).Select(r => r.Button).ToArray();

            // Thứ tự khớp với mảng _modules trong BuildHomeDashboard
            bool[] moduleRules =
            {
                AuthSession.CanManageTournaments,
                AuthSession.CanManagePlayers,
                AuthSession.CanManageDraw,
                AuthSession.CanViewSchedule,
                AuthSession.CanViewBracket,
                AuthSession.CanViewTables,
                AuthSession.CanViewStatistics,
                true // Đăng xuất
            };
            for (int i = 0; i < _modules.Length; i++) _modules[i].Visible = moduleRules[i];
            _allowedModules = _modules.Where((_, i) => moduleRules[i]).ToArray();

            _miManageUsers.Visible = AuthSession.CanManageUsers;
            _sepManageUsers.Visible = AuthSession.CanManageUsers;

            LayoutNav();
            LayoutDashboard();
        }

        private static bool GuardFeature(Type page)
        {
            if (page == typeof(TournamentForm))
                return AuthSession.EnsurePermission(AuthSession.CanManageTournaments, "quản lý giải đấu");
            if (page == typeof(PlayerForm))
                return AuthSession.EnsurePermission(AuthSession.CanManagePlayers, "quản lý cơ thủ");
            if (page == typeof(DrawForm))
                return AuthSession.EnsurePermission(AuthSession.CanManageDraw, "bốc thăm");
            if (page == typeof(BracketForm))
                return AuthSession.EnsurePermission(AuthSession.CanViewBracket, "xem bracket");
            if (page == typeof(ScheduleForm))
                return AuthSession.EnsurePermission(AuthSession.CanViewSchedule, "xem lịch thi đấu");
            if (page == typeof(TableForm))
                return AuthSession.EnsurePermission(AuthSession.CanViewTables, "xem bàn đấu");
            if (page == typeof(StatisticsForm))
                return AuthSession.EnsurePermission(AuthSession.CanViewStatistics, "xem thống kê");
            if (page == typeof(UserManagementForm))
                return AuthSession.EnsurePermission(AuthSession.CanManageUsers, "quản lý người dùng");
            return AuthSession.IsAuthenticated;
        }

        private void OpenUserManagement() => ShowFeaturePage<UserManagementForm>(_btnUsersNav);

        public async Task RefreshPendingUsersBadgeAsync()
        {
            if (!AuthSession.IsAdmin || IsDisposed) return;
            try
            {
                int pending = await AuthService.GetPendingUsersCountAsync();
                if (IsDisposed) return;

                _miManageUsers.Text = pending > 0
                    ? $"Quản lý người dùng ({pending} chờ duyệt)"
                    : "Quản lý người dùng";
                ((NavItem)_btnUsersNav.Tag!).Text = pending > 0 ? $"Người dùng ({pending})" : "Người dùng";
                LayoutNav();
            }
            catch (Exception ex)
            {
                // Số chờ duyệt chỉ là thông tin phụ, không chặn Dashboard
                System.Diagnostics.Debug.WriteLine($"Không đếm được tài khoản chờ duyệt: {ex.Message}");
            }
        }
    }

    // Model nhẹ chỉ dùng để đếm dòng (HEAD Count) cho Bàn đấu & Trận đấu.
    // Đổi tên trong [Table("...")] nếu bảng trên Supabase của bạn đặt tên khác (ví dụ: pool_tables, billiard_tables).
    [Table("tables")]
    internal sealed class DashboardTableCountModel : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; }
    }

    [Table("matches")]
    internal sealed class DashboardMatchCountModel : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; }
    }

    internal sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Color.FromArgb(11, 26, 64);
        public override Color ImageMarginGradientBegin => Color.FromArgb(11, 26, 64);
        public override Color ImageMarginGradientMiddle => Color.FromArgb(11, 26, 64);
        public override Color ImageMarginGradientEnd => Color.FromArgb(11, 26, 64);
        public override Color MenuBorder => Color.FromArgb(28, 58, 120);
        public override Color MenuItemBorder => Color.FromArgb(64, 140, 255);
        public override Color MenuItemSelected => Color.FromArgb(22, 52, 120);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(22, 52, 120);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(22, 52, 120);
        public override Color SeparatorDark => Color.FromArgb(28, 58, 120);
        public override Color SeparatorLight => Color.FromArgb(28, 58, 120);
    }
}