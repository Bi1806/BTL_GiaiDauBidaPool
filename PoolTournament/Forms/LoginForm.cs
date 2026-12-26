using PoolTournament.Forms;
using PoolTournament.Models;
using PoolTournament.Services;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace PoolTournament
{
    public partial class LoginForm : Form
    {
        // Bảng màu Modern Pool Club (Đồng bộ với PlayerForm)
        // Bảng màu Midnight Navy (đồng bộ ChangePasswordForm / Trang chủ)
        private static readonly Color BgMain      = Color.FromArgb(9, 17, 38);      // #091126
        private static readonly Color BgCard      = Color.FromArgb(235, 15, 23, 42); // #0F172A (opacity ~0.92)
        private static readonly Color BgInput     = Color.FromArgb(22, 34, 56);      // #162238
        private static readonly Color BgInputFocus= Color.FromArgb(28, 44, 72);      // sáng hơn khi focus
        private static readonly Color BorderInput = Color.FromArgb(45, 66, 99);      // #2D4263
        private static readonly Color BorderCard  = Color.FromArgb(36, 59, 83);      // #243B53
        private static readonly Color AccentGold  = Color.FromArgb(245, 197, 24);    // #F5C518
        private static readonly Color AccentGoldHover = Color.FromArgb(250, 204, 21); // #FACC15
        private static readonly Color AccentGoldPress = Color.FromArgb(202, 160, 10);
        private static readonly Color AccentBlue  = Color.FromArgb(59, 130, 246);    // #3B82F6 (focus)
        private static readonly Color TextIvory   = Color.FromArgb(241, 245, 249);   // #F1F5F9
        private static readonly Color TextMuted   = Color.FromArgb(148, 163, 184);   // #94A3B8
        private static readonly Color TextDark    = Color.FromArgb(15, 23, 42);      // #0F172A (chữ trên nút vàng)
        private static readonly Color BorderDanger = Color.FromArgb(248, 113, 113);

        private PictureBox? logo;
        private Button btnRegister = null!;
        private Label lblCooldown = null!;
        private System.Windows.Forms.Timer? cooldownTimer;
        private static readonly Dictionary<string, LoginAttemptState> _attempts = new(StringComparer.OrdinalIgnoreCase);
        private string? _cooldownKey;

        private sealed class LoginAttemptState
        {
            public int FailCount;
            public DateTime? CooldownUntil;
            public bool Locked;
        }

        public LoginForm()
        {
            InitializeComponent();
            this.DoubleBuffered = true;

            SetupLoginUI();

            this.Load += (s, e) => CenterLoginPanel();
            this.Resize += (s, e) => CenterLoginPanel();
            this.AcceptButton = btnLogin;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (this.BackgroundImage != null)
            {
                this.BackgroundImage.Dispose();
                this.BackgroundImage = null;
            }
            if (logo?.Image != null)
            {
                logo.Image.Dispose();
                logo.Image = null;
            }
            base.OnFormClosed(e);
        }

        private void CenterLoginPanel()
        {
            if (pnlLogin == null) return;
            pnlLogin.Left = Math.Max(16, (this.ClientSize.Width - pnlLogin.Width) / 2);
            pnlLogin.Top = Math.Max(16, (this.ClientSize.Height - pnlLogin.Height) / 2);
        }

        private static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0 || rect.Width <= d || rect.Height <= d)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void ApplyRoundedRegion(Control control, int radius)
        {
            if (control.Width <= 0 || control.Height <= 0) return;
            using var path = CreateRoundedPath(new Rectangle(0, 0, control.Width, control.Height), radius);
            var oldRegion = control.Region;
            control.Region = new Region(path);
            oldRegion?.Dispose();
        }

        private void SetupLoginUI()
        {
            this.Text = "Pool Club • Đăng nhập";
            this.BackColor = BgMain;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.ClientSize = new Size(960, 680);
            this.MinimumSize = new Size(500, 580);

            LoadBackgroundImage();

            pnlLogin.SuspendLayout();
            pnlLogin.Controls.Clear();
            pnlLogin.BackColor = Color.FromArgb(15, 23, 42);
            pnlLogin.BorderStyle = BorderStyle.None;
            pnlLogin.AutoSize = true;
            pnlLogin.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            pnlLogin.MinimumSize = new Size(424, 0);
            pnlLogin.Padding = new Padding(38, 30, 38, 28);
            pnlLogin.Paint += PnlLogin_Paint;
            pnlLogin.SizeChanged += (s, e) =>
            {
                ApplyRoundedRegion(pnlLogin, 16);
                CenterLoginPanel();
            };

            TableLayoutPanel tlpCard = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(15, 23, 42),
                ColumnCount = 1,
                Location = new Point(38, 30),
                Margin = new Padding(0)
            };
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 348F));

            // 1. Logo (tự ẩn nếu không có file img/logo.png)
            if (TryCreateLogo(out var createdLogo) && createdLogo != null)
            {
                logo = createdLogo;
                AddRow(tlpCard, createdLogo);
            }

            // 2. Tiêu đề chính
            lblTitle.Text = "POOL TOURNAMENT";
            lblTitle.ForeColor = AccentGold;
            lblTitle.BackColor = BgCard;
            lblTitle.Font = new Font("Segoe UI", 18.5F, FontStyle.Bold);
            lblTitle.AutoSize = true;
            lblTitle.Dock = DockStyle.Fill;
            lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            lblTitle.Margin = new Padding(0, 0, 0, 4);
            AddRow(tlpCard, lblTitle);

            // 3. Phụ đề
            lblSubtitle.BorderStyle = BorderStyle.None;
            lblSubtitle.Text = "Chào mừng bạn quay trở lại hệ thống";
            lblSubtitle.ForeColor = TextMuted;
            lblSubtitle.BackColor = BgCard;
            lblSubtitle.Font = new Font("Segoe UI", 9.5F);
            lblSubtitle.AutoSize = true;
            lblSubtitle.Dock = DockStyle.Fill;
            lblSubtitle.TextAlign = ContentAlignment.MiddleCenter;
            lblSubtitle.Margin = new Padding(0, 0, 0, 22);
            AddRow(tlpCard, lblSubtitle);

            // 4. Tên đăng nhập
            ConfigureFieldLabel(lblUsername, "Tên đăng nhập");
            AddRow(tlpCard, lblUsername);

            Panel userBox = CreateInputBox(txtUsername, "👤", "Nhập tên đăng nhập...", isPassword: false);
            txtUsername.MaxLength = 100;
            userBox.Margin = new Padding(0, 0, 0, 14);
            AddRow(tlpCard, userBox);

            // 5. Mật khẩu
            ConfigureFieldLabel(lblPassword, "Mật khẩu");
            AddRow(tlpCard, lblPassword);

            Panel passBox = CreateInputBox(txtPassword, "🔒", "Nhập mật khẩu...", isPassword: true);
            txtPassword.MaxLength = 64;
            passBox.Margin = new Padding(0, 0, 0, 8);
            AddRow(tlpCard, passBox);

            // 6. Quên mật khẩu (AutoSize để không bao giờ bị cắt chữ theo DPI)
            btnForgotPassword.AutoSize = true;
            btnForgotPassword.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnForgotPassword.Anchor = AnchorStyles.Right;
            btnForgotPassword.BackColor = BgCard;
            btnForgotPassword.ForeColor = TextMuted;
            btnForgotPassword.Font = new Font("Segoe UI", 9.5F);
            btnForgotPassword.FlatStyle = FlatStyle.Flat;
            btnForgotPassword.FlatAppearance.BorderSize = 0;
            btnForgotPassword.FlatAppearance.MouseOverBackColor = BgCard;
            btnForgotPassword.FlatAppearance.MouseDownBackColor = BgCard;
            btnForgotPassword.Padding = new Padding(4, 2, 0, 2);
            btnForgotPassword.Margin = new Padding(0, 0, 0, 16);
            btnForgotPassword.Text = "Quên mật khẩu?";
            btnForgotPassword.Cursor = Cursors.Hand;
            btnForgotPassword.MouseEnter += (s, e) => btnForgotPassword.ForeColor = AccentGold;
            btnForgotPassword.MouseLeave += (s, e) => btnForgotPassword.ForeColor = TextMuted;
            AddRow(tlpCard, btnForgotPassword);

            // 7. Nút Đăng nhập (bo góc 10px + hiệu ứng hover/click)
            btnLogin.Text = "ĐĂNG NHẬP";
            // Thông báo / đếm ngược khi bị tạm chờ đăng nhập
            lblCooldown = new Label
            {
                Text = string.Empty,
                ForeColor = BorderDanger,
                BackColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Segoe UI", 9F, FontStyle.Italic),
                AutoSize = true,
                MaximumSize = new Size(380, 0),
                Visible = false,
                Margin = new Padding(0, 0, 0, 8)
            };
            AddRow(tlpCard, lblCooldown);

            btnLogin.BackColor = AccentGold;
            btnLogin.ForeColor = TextDark;
            btnLogin.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            btnLogin.FlatStyle = FlatStyle.Flat;
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.FlatAppearance.MouseOverBackColor = AccentGoldHover;
            btnLogin.FlatAppearance.MouseDownBackColor = AccentGoldPress;
            btnLogin.Cursor = Cursors.Hand;
            btnLogin.Dock = DockStyle.Fill;
            btnLogin.Height = 46;
            btnLogin.Margin = new Padding(0, 0, 0, 14);
            btnLogin.SizeChanged += (s, e) => ApplyRoundedRegion(btnLogin, 8);
            AddRow(tlpCard, btnLogin);

            // 8. Nút Đăng ký (AutoSize + căn giữa)
            btnRegister = new Button
            {
                Text = "Chưa có tài khoản? Đăng ký ngay",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Anchor = AnchorStyles.None,
                BackColor = BgCard,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9.5F),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Padding = new Padding(6, 4, 6, 4),
                Margin = new Padding(0)
            };
            btnRegister.FlatAppearance.BorderSize = 0;
            btnRegister.FlatAppearance.MouseOverBackColor = BgCard;
            btnRegister.FlatAppearance.MouseDownBackColor = BgCard;
            btnRegister.MouseEnter += (s, e) => btnRegister.ForeColor = AccentGold;
            btnRegister.MouseLeave += (s, e) => btnRegister.ForeColor = TextMuted;
            btnRegister.Click += BtnRegister_Click;
            AddRow(tlpCard, btnRegister);

            pnlLogin.Controls.Add(tlpCard);
            pnlLogin.ResumeLayout(true);
            ApplyRoundedRegion(pnlLogin, 16);
            ApplyRoundedRegion(btnLogin, 8);
            CenterLoginPanel();
        }

        private static void AddRow(TableLayoutPanel tlp, Control control)
        {
            int rowIndex = tlp.RowCount;
            tlp.RowCount = rowIndex + 1;
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlp.Controls.Add(control, 0, rowIndex);
        }

        private void PnlLogin_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, pnlLogin.Width - 1, pnlLogin.Height - 1);

            using (var borderPath = CreateRoundedPath(rect, 16))
            using (var borderPen = new Pen(BorderCard, 1.4f))
            {
                e.Graphics.DrawPath(borderPen, borderPath);
            }

            // Thanh vàng đồng nhấn ở giữa đỉnh thẻ
            using (var goldBrush = new SolidBrush(AccentGold))
            {
                int barW = Math.Min(120, pnlLogin.Width - 60);
                e.Graphics.FillRectangle(goldBrush, (pnlLogin.Width - barW) / 2, 0, barW, 3);
            }
        }

        private void LoadBackgroundImage()
        {
            string[] candidates =
            {
                Path.Combine(Application.StartupPath, "img", "background.png"),
                Path.GetFullPath(Path.Combine(Application.StartupPath, "..", "..", "..", "img", "background.png"))
            };

            foreach (string path in candidates)
            {
                if (!File.Exists(path)) continue;
                using (Image temp = Image.FromFile(path))
                {
                    this.BackgroundImage = new Bitmap(temp);
                }
                this.BackgroundImageLayout = ImageLayout.Stretch;
                break;
            }
        }

        private bool TryCreateLogo(out PictureBox? pic)
        {
            pic = null;
            string[] candidates =
            {
                Path.Combine(Application.StartupPath, "img", "logo.png"),
                Path.GetFullPath(Path.Combine(Application.StartupPath, "..", "..", "..", "img", "logo.png"))
            };

            foreach (string path in candidates)
            {
                if (!File.Exists(path)) continue;
                pic = new PictureBox
                {
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Size = new Size(76, 76),
                    Anchor = AnchorStyles.None,
                    BackColor = BgCard,
                    Margin = new Padding(0, 0, 0, 10)
                };
                using (Image temp = Image.FromFile(path))
                {
                    pic.Image = new Bitmap(temp);
                }
                return true;
            }
            return false;
        }

        private void ConfigureFieldLabel(Label lbl, string text)
        {
            lbl.Text = text;
            lbl.ForeColor = TextIvory;
            lbl.BackColor = BgCard;
            lbl.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lbl.AutoSize = true;
            lbl.Anchor = AnchorStyles.Left;
            lbl.Margin = new Padding(2, 0, 0, 6);
        }

        private Panel CreateInputBox(TextBox textBox, string iconGlyph, string placeholder, bool isPassword)
        {
            textBox.BackColor = BgInput;
            textBox.ForeColor = TextIvory;
            textBox.Font = new Font("Segoe UI", 10.5F);
            textBox.BorderStyle = BorderStyle.None;
            textBox.PlaceholderText = placeholder;
            textBox.UseSystemPasswordChar = isPassword;

            int boxHeight = Math.Max(42, textBox.PreferredHeight + 16);
            bool isFocused = false;

            Panel container = new Panel
            {
                BackColor = BgInput,
                Dock = DockStyle.Fill,
                Height = boxHeight,
                Padding = new Padding(2)
            };

            container.SizeChanged += (s, e) => ApplyRoundedRegion(container, 8);
            container.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, container.Width - 1, container.Height - 1);
                using var path = CreateRoundedPath(r, 8);
                using var pen = new Pen(isFocused ? AccentBlue : BorderInput, isFocused ? 1.8f : 1.1f);
                using (var fill = new SolidBrush(isFocused ? BgInputFocus : BgInput))
                {
                    e.Graphics.FillPath(fill, path);
                }
                e.Graphics.DrawPath(pen, path);
            };

            Panel innerPanel = new Panel
            {
                BackColor = BgInput,
                Dock = DockStyle.Fill
            };
            container.Controls.Add(innerPanel);

            Label icon = new Label
            {
                Text = iconGlyph,
                Font = new Font("Segoe UI Emoji", 10F),
                ForeColor = AccentGold,
                BackColor = BgInput,
                Dock = DockStyle.Left,
                Width = 36,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.IBeam
            };
            icon.Click += (s, e) => textBox.Focus();

            Panel txtHost = new Panel
            {
                BackColor = BgInput,
                Dock = DockStyle.Fill
            };
            txtHost.Controls.Add(textBox);

            void CenterTextBox()
            {
                textBox.SetBounds(
                    4,
                    Math.Max(0, (txtHost.Height - textBox.PreferredHeight) / 2),
                    Math.Max(20, txtHost.Width - 10),
                    textBox.PreferredHeight
                );
            }
            txtHost.Resize += (s, e) => CenterTextBox();
            txtHost.Layout += (s, e) => CenterTextBox();

            // Thứ tự Add cho Dock: Fill trước, Left/Right sau
            innerPanel.Controls.Add(txtHost);

            if (isPassword)
            {
                Button btnToggle = new Button
                {
                    Text = "👁",
                    Font = new Font("Segoe UI Emoji", 9.5F),
                    ForeColor = TextMuted,
                    BackColor = BgInput,
                    FlatStyle = FlatStyle.Flat,
                    Dock = DockStyle.Right,
                    Width = 38,
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                btnToggle.FlatAppearance.BorderSize = 0;
                btnToggle.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 45, 74);
                btnToggle.Click += (s, e) =>
                {
                    if (textBox.UseSystemPasswordChar)
                    {
                        textBox.UseSystemPasswordChar = false;
                        textBox.PasswordChar = '\0';
                        btnToggle.Text = "🙈";
                    }
                    else
                    {
                        textBox.UseSystemPasswordChar = true;
                        btnToggle.Text = "👁";
                    }
                    textBox.Focus();
                    textBox.SelectionStart = textBox.Text.Length;
                };
                innerPanel.Controls.Add(btnToggle);
            }

            innerPanel.Controls.Add(icon);

            textBox.Enter += (s, e) =>
            {
                isFocused = true;
                innerPanel.BackColor = BgInputFocus;
                textBox.BackColor = BgInputFocus;
                icon.BackColor = BgInputFocus;
                foreach (Control c in innerPanel.Controls) if (c is Button b) b.BackColor = BgInputFocus;
                container.Invalidate();
            };
            textBox.Leave += (s, e) =>
            {
                isFocused = false;
                innerPanel.BackColor = BgInput;
                textBox.BackColor = BgInput;
                icon.BackColor = BgInput;
                foreach (Control c in innerPanel.Controls) if (c is Button b) b.BackColor = BgInput;
                container.Invalidate();
            };

            return container;
        }

        private void BtnRegister_Click(object? sender, EventArgs e)
        {
            using (RegisterForm registerForm = new RegisterForm())
            {
                registerForm.ShowDialog();
            }
        }

        // ==========================================
        // XỬ LÝ ĐĂNG NHẬP VỚI SUPABASE
        // ==========================================
        // Đổi Placeholder / nhãn ô tài khoản thành: "Tên đăng nhập hoặc Gmail"
        private LoginAttemptState GetAttemptState(string key)
        {
            if (!_attempts.TryGetValue(key, out var st))
            {
                st = new LoginAttemptState();
                _attempts[key] = st;
            }
            return st;
        }

        private static string NormalizeLoginKey(string identifier)
            => (identifier ?? string.Empty).Trim().ToLowerInvariant();

                                private void StartCooldown(string key, TimeSpan duration, string reason)
        {
            var st = GetAttemptState(key);
            st.CooldownUntil = DateTime.Now.Add(duration);
            _cooldownKey = key;
            if (lblCooldown != null)
            {
                lblCooldown.Text = reason;
                lblCooldown.Visible = true;
            }
            SetLoginBlocked(true);

            cooldownTimer ??= new System.Windows.Forms.Timer { Interval = 1000 };
            cooldownTimer.Tick -= CooldownTimer_Tick;
            cooldownTimer.Tick += CooldownTimer_Tick;
            cooldownTimer.Start();
            UpdateCooldownLabel();
        }

        private void CooldownTimer_Tick(object? sender, EventArgs e)
        {
            if (IsDisposed || Disposing) { cooldownTimer?.Stop(); return; }
            UpdateCooldownLabel();
        }

        private void UpdateCooldownLabel()
        {
            if (IsDisposed || Disposing || lblCooldown == null || btnLogin == null) return;
            if (string.IsNullOrWhiteSpace(_cooldownKey) || !_attempts.TryGetValue(_cooldownKey, out var st))
            {
                EndCooldown();
                return;
            }

            if (st.Locked)
            {
                cooldownTimer?.Stop();
                if (lblCooldown != null)
                {
                    lblCooldown.Text = "Tài khoản đã bị khóa tạm thời do nhập sai quá nhiều lần. Vui lòng liên hệ Quản trị viên.";
                    lblCooldown.Visible = true;
                }
                SetLoginBlocked(true, locked: true);
                return;
            }

            if (!st.CooldownUntil.HasValue)
            {
                EndCooldown();
                return;
            }

            var remain = st.CooldownUntil.Value - DateTime.Now;
            if (remain <= TimeSpan.Zero)
            {
                st.CooldownUntil = null;
                EndCooldown();
                return;
            }

            if (lblCooldown != null)
            {
                if (lblCooldown != null)
            {
                lblCooldown.Text = $"Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau {FormatRemain(remain)}.";
                lblCooldown.Visible = true;
            }
            }
            SetLoginBlocked(true);
        }

        private void EndCooldown()
        {
            cooldownTimer?.Stop();
            if (lblCooldown != null)
            {
                lblCooldown.Visible = false;
                lblCooldown.Text = string.Empty;
            }
            if (btnLogin != null) SetLoginBlocked(false);
        }

        private static string FormatRemain(TimeSpan remain)
        {
            int totalSeconds = Math.Max(0, (int)Math.Ceiling(remain.TotalSeconds));
            var ts = TimeSpan.FromSeconds(totalSeconds);
            return ts.TotalHours >= 1 ? ts.ToString(@"hh\:mm\:ss") : ts.ToString(@"mm\:ss");
        }

        private void SetLoginBlocked(bool blocked, bool locked = false)
        {
            if (btnLogin == null || btnLogin.IsDisposed) return;
            btnLogin.Enabled = !blocked;
            if (blocked)
            {
                btnLogin.BackColor = BgMain;
                btnLogin.ForeColor = AccentGold;
                btnLogin.FlatAppearance.BorderSize = 2;
                btnLogin.FlatAppearance.BorderColor = AccentGold;
                btnLogin.Cursor = Cursors.Default;
                btnLogin.Text = locked ? "TÀI KHOẢN TẠM KHÓA" : "VUI LÒNG CHỜ...";
            }
            else
            {
                btnLogin.BackColor = AccentGold;
                btnLogin.ForeColor = TextDark;
                btnLogin.FlatAppearance.BorderSize = 0;
                btnLogin.FlatAppearance.BorderColor = AccentGold;
                btnLogin.Cursor = Cursors.Hand;
                btnLogin.Text = "ĐĂNG NHẬP";
            }
        }

        private void RestoreLoginButtonIfNotBlocked()
        {
            if (IsDisposed || Disposing || btnLogin == null || btnLogin.IsDisposed) return;
            if (!string.IsNullOrWhiteSpace(_cooldownKey) && _attempts.TryGetValue(_cooldownKey, out var st))
            {
                if (st.Locked) { SetLoginBlocked(true, locked: true); return; }
                if (st.CooldownUntil.HasValue && st.CooldownUntil.Value > DateTime.Now)
                {
                    SetLoginBlocked(true);
                    return;
                }
            }
            SetLoginBlocked(false);
        }

        private async Task ApplyFailedAttemptAsync(string key, User? matchedUser)
        {
            var st = GetAttemptState(key);
            st.FailCount++;

            // >=13 lần sai (sau mốc 10 lần + thêm 3 lần) => khóa tạm tài khoản
            if (st.FailCount >= 13)
            {
                st.Locked = true;
                st.CooldownUntil = null;
                if (matchedUser != null)
                {
                    try { await AuthService.LockUserTemporaryAsync(matchedUser.Id); } catch { /* best effort */ }
                }
                if (lblCooldown != null)
                {
                    lblCooldown.Text = "Tài khoản đã bị khóa tạm thời do nhập sai quá nhiều lần. Vui lòng liên hệ Quản trị viên.";
                    lblCooldown.Visible = true;
                }
                SetLoginBlocked(true, locked: true);
                return;
            }

            if (st.FailCount >= 10)
            {
                StartCooldown(key, TimeSpan.FromMinutes(30), "Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau 30:00.");
                return;
            }

            if (st.FailCount >= 5)
            {
                StartCooldown(key, TimeSpan.FromMinutes(5), "Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau 05:00.");
                return;
            }

            int remain = 5 - st.FailCount;
            if (lblCooldown != null)
            {
                lblCooldown.Text = remain > 0
                    ? $"Sai mật khẩu. Bạn còn {remain} lần thử trước khi phải chờ 5 phút."
                    : string.Empty;
                lblCooldown.Visible = remain > 0;
            }
        }

        private async void btnLogin_Click(object sender, EventArgs e)
        {
            string identifier = txtUsername.Text.Trim();
            string password = txtPassword.Text;
            string key = NormalizeLoginKey(identifier);

            if (identifier.Length <= 1)
            {
                MessageBox.Show("Tên đăng nhập phải dài hơn 1 ký tự.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtUsername.Focus();
                return;
            }
            if (string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Vui lòng nhập mật khẩu.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            _cooldownKey = key;
            if (_attempts.TryGetValue(key, out var current))
            {
                if (current.Locked)
                {
                    if (lblCooldown != null)
                    {
                        lblCooldown.Text = "Tài khoản đã bị khóa tạm thời do nhập sai quá nhiều lần. Vui lòng liên hệ Quản trị viên.";
                        lblCooldown.Visible = true;
                    }
                    SetLoginBlocked(true, locked: true);
                    return;
                }
                if (current.CooldownUntil.HasValue && current.CooldownUntil.Value > DateTime.Now)
                {
                    UpdateCooldownLabel();
                    return;
                }
            }

            btnLogin.Enabled = false;
            this.UseWaitCursor = true;
            try
            {
                var result = await AuthService.LoginAsync(identifier, password);
                if (!result.Success || result.User == null)
                {
                    bool isCredentialFail = result.Message.Contains("không đúng", StringComparison.OrdinalIgnoreCase);
                    if (isCredentialFail)
                    {
                        User? matched = null;
                        try { matched = await AuthService.FindByIdentifierAsync(identifier); } catch { }
                        await ApplyFailedAttemptAsync(key, matched);
                    }

                    if (_attempts.TryGetValue(key, out var stAfter) && (stAfter.Locked || (stAfter.CooldownUntil.HasValue && stAfter.CooldownUntil.Value > DateTime.Now)))
                    {
                        txtPassword.Clear();
                        txtPassword.Focus();
                        return;
                    }

                    MessageBox.Show(result.Message, "Đăng nhập thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtPassword.Clear();
                    txtPassword.Focus();
                    return;
                }

                if (_attempts.TryGetValue(key, out var okSt))
                {
                    okSt.FailCount = 0;
                    okSt.CooldownUntil = null;
                    okSt.Locked = false;
                }
                EndCooldown();

                if (result.User.MustChangePassword)
                {
                    using (var frmChange = new ChangePasswordForm(result.User, isForced: true))
                    {
                        var dr = frmChange.ShowDialog(this);
                        if (dr != DialogResult.OK)
                        {
                            MessageBox.Show(
                                "Bạn cần đổi mật khẩu mới để tiếp tục sử dụng tài khoản.",
                                "Yêu cầu đổi mật khẩu",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                            txtPassword.Clear();
                            txtPassword.Focus();
                            return;
                        }
                    }
                }

                AuthSession.Login(result.User);
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi kết nối đăng nhập: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                {
                    this.UseWaitCursor = false;
                    RestoreLoginButtonIfNotBlocked();
                }
            }
        }

        private string HashPassword(string rawData)
        {
            using (SHA256 sha256Hash = SHA256.Create())
            {
                byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(rawData));
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++)
                    builder.Append(bytes[i].ToString("x2"));
                return builder.ToString();
            }
        }

        private void btnForgotPassword_Click(object sender, EventArgs e)
        {
            using (ForgotPasswordForm forgotForm = new ForgotPasswordForm())
            {
                forgotForm.ShowDialog();
            }
        }
    }
}
