using PoolTournament.Models;
using PoolTournament.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PoolTournament.Forms
{
    public partial class ForgotPasswordForm : Form
    {
        // Bảng màu Midnight Navy (đồng bộ ChangePasswordForm / Trang chủ)
        private static readonly Color BgMain      = Color.FromArgb(9, 17, 38);
        private static readonly Color BgCard      = Color.FromArgb(15, 23, 42);
        private static readonly Color BgInput     = Color.FromArgb(22, 34, 56);
        private static readonly Color BgInputFocus= Color.FromArgb(28, 44, 72);
        private static readonly Color BgDisabled  = Color.FromArgb(30, 41, 66);
        private static readonly Color BorderInput = Color.FromArgb(45, 66, 99);
        private static readonly Color BorderCard  = Color.FromArgb(36, 59, 83);
        private static readonly Color AccentGold  = Color.FromArgb(245, 197, 24);
        private static readonly Color AccentGoldHover = Color.FromArgb(250, 204, 21);
        private static readonly Color AccentBlue  = Color.FromArgb(59, 130, 246);
        private static readonly Color AccentEmerald = Color.FromArgb(16, 185, 129);
        private static readonly Color TextIvory   = Color.FromArgb(241, 245, 249);
        private static readonly Color TextMuted   = Color.FromArgb(148, 163, 184);
        private static readonly Color TextDark    = Color.FromArgb(15, 23, 42);

        private static readonly Dictionary<string, (string Otp, DateTime ExpireTime)> otpStore
            = new Dictionary<string, (string, DateTime)>();

        private System.Windows.Forms.Timer otpTimer = null!;
        private int remainingSeconds = 300; // 5 phút
        private Button btnBack = null!;
        private string? _targetUserId;

        public ForgotPasswordForm()
        {
            InitializeComponent();
            this.DoubleBuffered = true;

            SetupForgotUI();
            InitState();
            InitTimer();

            this.Load += (s, e) => CenterForgotPanel();
            this.Resize += (s, e) => CenterForgotPanel();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (otpTimer != null)
            {
                otpTimer.Stop();
                otpTimer.Tick -= OtpTimer_Tick;
                otpTimer.Dispose();
            }
            if (this.BackgroundImage != null)
            {
                this.BackgroundImage.Dispose();
                this.BackgroundImage = null;
            }
            base.OnFormClosed(e);
        }

        private void CenterForgotPanel()
        {
            if (pnlForgotPassword == null) return;
            pnlForgotPassword.Left = Math.Max(16, (this.ClientSize.Width - pnlForgotPassword.Width) / 2);
            pnlForgotPassword.Top = Math.Max(16, (this.ClientSize.Height - pnlForgotPassword.Height) / 2);
        }

        private void SetupForgotUI()
        {
            this.Text = "Pool Club • Khôi phục mật khẩu";
            this.BackColor = BgMain;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.ClientSize = new Size(920, 720);
            this.MinimumSize = new Size(520, 680);

            LoadBackgroundImage();

            // Ẩn panel tiêu đề cũ trong Designer để gom gọn vào một thẻ duy nhất
            pnllblQuenMatKhau.Visible = false;

            pnlForgotPassword.SuspendLayout();
            pnlForgotPassword.Controls.Clear();
            pnlForgotPassword.BackColor = BgCard;
            pnlForgotPassword.BorderStyle = BorderStyle.None;
            pnlForgotPassword.AutoSize = true;
            pnlForgotPassword.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            pnlForgotPassword.MinimumSize = new Size(452, 0);
            pnlForgotPassword.Padding = new Padding(36, 28, 36, 22);
            pnlForgotPassword.Paint += PnlForgotPassword_Paint;
            pnlForgotPassword.SizeChanged += (s, e) =>
            {
                ApplyRoundedRegion(pnlForgotPassword, 16);
                CenterForgotPanel();
            };

            TableLayoutPanel tlpCard = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = BgCard,
                ColumnCount = 1,
                Location = new Point(36, 28),
                Margin = new Padding(0)
            };
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380F));

            // 1. Tiêu đề & phụ đề
            lblTitle.Text = "KHÔI PHỤC MẬT KHẨU";
            lblTitle.ForeColor = AccentGold;
            lblTitle.BackColor = BgCard;
            lblTitle.Font = new Font("Segoe UI", 17F, FontStyle.Bold);
            lblTitle.AutoSize = true;
            lblTitle.Dock = DockStyle.Fill;
            lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            lblTitle.Margin = new Padding(0, 0, 0, 4);
            AddRow(tlpCard, lblTitle);

            Label lblSub = new Label
            {
                Text = "Xác thực qua Email để đặt lại mật khẩu mới",
                ForeColor = TextMuted,
                BackColor = BgCard,
                Font = new Font("Segoe UI", 9.5F),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, 0, 0, 18)
            };
            AddRow(tlpCard, lblSub);

            // 2. Bước 1: Email + nút gửi OTP + bộ đếm ngược
            ConfigureFieldLabel(lblUsername, "1. Email đăng ký");
            AddRow(tlpCard, lblUsername);

            Panel emailBox = CreateInputBox(txtEmail, "✉", "Nhập email tài khoản của bạn...", isPassword: false);
            emailBox.Margin = new Padding(0, 0, 0, 10);
            AddRow(tlpCard, emailBox);

            TableLayoutPanel tlpSendRow = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = BgCard,
                ColumnCount = 2,
                RowCount = 1,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 14)
            };
            tlpSendRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165F));
            tlpSendRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpSendRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            ConfigureActionButton(btnSendOTP, "GỬI MÃ OTP", 36);
            btnSendOTP.Dock = DockStyle.Fill;
            btnSendOTP.Margin = new Padding(0);
            tlpSendRow.Controls.Add(btnSendOTP, 0, 0);

            lblTimer.AutoSize = true;
            lblTimer.Anchor = AnchorStyles.Right;
            lblTimer.BackColor = BgCard;
            lblTimer.ForeColor = AccentGold;
            lblTimer.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblTimer.Margin = new Padding(10, 0, 0, 0);
            tlpSendRow.Controls.Add(lblTimer, 1, 0);
            AddRow(tlpCard, tlpSendRow);

            // 3. Bước 2: Nhập OTP + Xác nhận
            ConfigureFieldLabel(lblOTP, "2. Mã xác thực OTP (6 chữ số)");
            AddRow(tlpCard, lblOTP);

            TableLayoutPanel tlpOtpRow = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = BgCard,
                ColumnCount = 2,
                RowCount = 1,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 16)
            };
            tlpOtpRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpOtpRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 136F));
            tlpOtpRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Panel otpBox = CreateInputBox(txtOTP, "🔑", "Nhập 6 số OTP...", isPassword: false);
            otpBox.Margin = new Padding(0, 0, 10, 0);
            tlpOtpRow.Controls.Add(otpBox, 0, 0);

            ConfigureActionButton(btnVerifyOTP, "XÁC NHẬN", otpBox.Height);
            btnVerifyOTP.Dock = DockStyle.Fill;
            btnVerifyOTP.Margin = new Padding(0);
            tlpOtpRow.Controls.Add(btnVerifyOTP, 1, 0);
            AddRow(tlpCard, tlpOtpRow);

            // Đường phân cách mảnh trước bước đặt mật khẩu
            Panel divider = new Panel
            {
                BackColor = BorderInput,
                Dock = DockStyle.Fill,
                Height = 1,
                Margin = new Padding(0, 0, 0, 14)
            };
            AddRow(tlpCard, divider);

            // 4. Bước 3: Mật khẩu mới & Xác nhận
            ConfigureFieldLabel(lblMatKhauMoi, "3. Mật khẩu mới");
            AddRow(tlpCard, lblMatKhauMoi);

            Panel newPassBox = CreateInputBox(txtNewPassword, "🔒", "Ít nhất 6 ký tự (gồm chữ & số)", isPassword: true);
            newPassBox.Margin = new Padding(0, 0, 0, 12);
            AddRow(tlpCard, newPassBox);

            ConfigureFieldLabel(label2, "Xác nhận mật khẩu mới");
            AddRow(tlpCard, label2);

            Panel confirmPassBox = CreateInputBox(txtConfirmPassword, "🔒", "Nhập lại mật khẩu mới...", isPassword: true);
            confirmPassBox.Margin = new Padding(0, 0, 0, 16);
            AddRow(tlpCard, confirmPassBox);

            ConfigureActionButton(btnResetPassword, "ĐỔI MẬT KHẨU", 42);
            btnResetPassword.Dock = DockStyle.Fill;
            btnResetPassword.Margin = new Padding(0, 0, 0, 10);
            AddRow(tlpCard, btnResetPassword);

            // 5. Nút quay lại đăng nhập
            btnBack = new Button
            {
                Text = "← Quay lại đăng nhập",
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
            btnBack.FlatAppearance.BorderSize = 0;
            btnBack.FlatAppearance.MouseOverBackColor = Color.Transparent;
            btnBack.FlatAppearance.MouseDownBackColor = Color.Transparent;
            btnBack.MouseEnter += (s, e) => btnBack.ForeColor = AccentGold;
            btnBack.MouseLeave += (s, e) => btnBack.ForeColor = TextMuted;
            btnBack.Click += (s, e) => this.Close();
            AddRow(tlpCard, btnBack);

            pnlForgotPassword.Controls.Add(tlpCard);
            pnlForgotPassword.ResumeLayout(true);
            pnlForgotPassword.PerformLayout();
            this.CancelButton = btnBack;
            ApplyRoundedRegion(pnlForgotPassword, 16);
            CenterForgotPanel();
        }

        private static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int diameter = radius * 2;
            if (rect.Width <= diameter || rect.Height <= diameter)
            {
                path.AddRectangle(rect);
                return path;
            }

            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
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

        private static void AddRow(TableLayoutPanel tlp, Control control)
        {
            int rowIndex = tlp.RowCount;
            tlp.RowCount = rowIndex + 1;
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlp.Controls.Add(control, 0, rowIndex);
        }

        private void PnlForgotPassword_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, pnlForgotPassword.Width - 1, pnlForgotPassword.Height - 1);
            using (var borderPath = CreateRoundedPath(rect, 16))
            using (var borderPen = new Pen(BorderCard, 1.4f))
            {
                e.Graphics.DrawPath(borderPen, borderPath);
            }
            using (var goldBrush = new SolidBrush(AccentGold))
            {
                e.Graphics.FillRectangle(goldBrush, 0, 0, pnlForgotPassword.Width, 2);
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

        private void ConfigureFieldLabel(Label lbl, string text)
        {
            lbl.Text = text;
            lbl.ForeColor = TextIvory;
            lbl.BackColor = BgCard;
            lbl.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lbl.AutoSize = true;
            lbl.Anchor = AnchorStyles.Left;
            lbl.Margin = new Padding(0, 0, 0, 5);
        }

        private void ConfigureActionButton(Button btn, string text, int height)
        {
            btn.Text = text;
            btn.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = AccentGoldHover;
            btn.FlatAppearance.MouseDownBackColor = AccentGold;
            btn.Cursor = Cursors.Hand;
            btn.Height = height;
            btn.SizeChanged += (s, e) => ApplyRoundedRegion(btn, 8);
            btn.UseVisualStyleBackColor = false;
        }

        private void SetButtonEnabled(Button btn, bool enabled, Color? activeBack = null, Color? activeFore = null)
        {
            btn.Enabled = enabled;
            if (enabled)
            {
                btn.BackColor = activeBack ?? AccentGold;
                btn.ForeColor = activeFore ?? TextDark;
            }
            else
            {
                btn.BackColor = BgDisabled;
                btn.ForeColor = TextMuted;
            }
        }

        private Panel CreateInputBox(TextBox textBox, string iconGlyph, string placeholder, bool isPassword)
        {
            // Tắt Multiline (Designer cũ để true) để PlaceholderText và căn giữa dọc hoạt động chuẩn
            textBox.Multiline = false;
            textBox.BackColor = BgInput;
            textBox.ForeColor = TextIvory;
            textBox.Font = new Font("Segoe UI", 10F);
            textBox.BorderStyle = BorderStyle.None;
            textBox.PlaceholderText = placeholder;
            textBox.UseSystemPasswordChar = isPassword;

            int boxHeight = Math.Max(38, textBox.PreferredHeight + 14);

            Panel borderPanel = new Panel
            {
                BackColor = BorderInput,
                Padding = new Padding(1),
                Dock = DockStyle.Fill,
                Height = boxHeight
            };

            Panel innerPanel = new Panel
            {
                BackColor = BgInput,
                Dock = DockStyle.Fill
            };
            borderPanel.Controls.Add(innerPanel);
            borderPanel.SizeChanged += (s, e) => ApplyRoundedRegion(borderPanel, 8);

            Label icon = new Label
            {
                Text = iconGlyph,
                Font = new Font("Segoe UI Emoji", 9.5F),
                ForeColor = AccentGold,
                BackColor = BgInput,
                Dock = DockStyle.Left,
                Width = 34,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.IBeam
            };
            icon.Click += (s, e) => { if (textBox.Enabled) textBox.Focus(); };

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
                    Width = 36,
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                btnToggle.FlatAppearance.BorderSize = 0;
                btnToggle.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 45, 74);
                btnToggle.Click += (s, e) =>
                {
                    if (!textBox.Enabled) return;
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

            textBox.Enter += (s, e) => { borderPanel.BackColor = AccentBlue; innerPanel.BackColor = BgInputFocus; textBox.BackColor = BgInputFocus; icon.BackColor = BgInputFocus; if (innerPanel.Controls.OfType<Button>().FirstOrDefault() is Button t) t.BackColor = BgInputFocus; };
            textBox.Leave += (s, e) => { borderPanel.BackColor = BorderInput; innerPanel.BackColor = BgInput; textBox.BackColor = BgInput; icon.BackColor = BgInput; if (innerPanel.Controls.OfType<Button>().FirstOrDefault() is Button t) t.BackColor = BgInput; };

            return borderPanel;
        }

        // Khởi tạo trạng thái ban đầu (không đăng ký lại KeyDown vì Designer đã gắn sẵn)
        private void InitState()
        {
            txtOTP.MaxLength = 6;
            txtEmail.MaxLength = 254;
            txtNewPassword.MaxLength = 64;
            txtConfirmPassword.MaxLength = 64;
            txtOTP.Enabled = false;
            txtNewPassword.Enabled = false;
            txtConfirmPassword.Enabled = false;

            SetButtonEnabled(btnSendOTP, true);
            SetButtonEnabled(btnVerifyOTP, false);
            SetButtonEnabled(btnResetPassword, false);

            if (lblTimer != null) lblTimer.Text = "";
        }

        private void InitTimer()
        {
            otpTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            otpTimer.Tick += OtpTimer_Tick;
        }

        private void OtpTimer_Tick(object? sender, EventArgs e)
        {
            if (remainingSeconds > 0)
            {
                remainingSeconds--;
                TimeSpan time = TimeSpan.FromSeconds(remainingSeconds);
                if (lblTimer != null)
                {
                    lblTimer.ForeColor = AccentGold;
                    lblTimer.Text = $"Gửi lại sau: {time.Minutes:D2}:{time.Seconds:D2}";
                }
            }
            else
            {
                otpTimer.Stop();
                SetButtonEnabled(btnSendOTP, true);
                btnSendOTP.Text = "GỬI LẠI OTP";
                if (lblTimer != null)
                {
                    lblTimer.ForeColor = Color.FromArgb(248, 113, 113);
                    lblTimer.Text = "Mã OTP đã hết hạn!";
                }
            }
        }

        // -------------------------------------------------------------
        // BƯỚC 1: GỬI MÃ OTP
        // -------------------------------------------------------------
        private async void btnSendOTP_Click(object sender, EventArgs e)
        {
            string email = txtEmail.Text.Trim();

            if (string.IsNullOrEmpty(email))
            {
                MessageBox.Show("Vui lòng nhập Email!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return;
            }

            if (!Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                MessageBox.Show("Định dạng Email không hợp lệ! Ví dụ: example@gmail.com", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return;
            }

            SetButtonEnabled(btnSendOTP, false);
            btnSendOTP.Text = "ĐANG GỬI...";

            try
            {
                var client = SupabaseClient.Instance;
                if (client == null)
                {
                    await SupabaseClient.InitializeAsync();
                    client = SupabaseClient.Instance;
                }
                if (client == null)
                    throw new InvalidOperationException("Không thể khởi tạo kết nối Supabase.");

                _targetUserId = null;
                var user = await AuthService.FindByEmailAsync(email);

                bool isBlocked = user != null &&
                    (user.Status == UserStatus.Locked || user.Status == UserStatus.Rejected);

                if (user == null || isBlocked)
                {
                    string message = user == null
                        ? "Email này chưa được đăng ký trong hệ thống!"
                        : "Tài khoản đã bị khóa hoặc bị từ chối, không thể đặt lại mật khẩu!";
                    MessageBox.Show(message, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    SetButtonEnabled(btnSendOTP, true);
                    btnSendOTP.Text = "GỬI MÃ OTP";
                    txtEmail.Focus();
                    txtEmail.SelectAll();
                    return;
                }

                _targetUserId = user.Id;

                string otp = Random.Shared.Next(100000, 999999).ToString();
                otpStore[email] = (otp, DateTime.Now.AddMinutes(5));

                // Tách tác vụ gửi SMTP khỏi UI Thread để tránh treo giao diện
                bool isSent = await Task.Run(() => EmailService.SendOTP(email, otp));

                if (isSent)
                {
                    MessageBox.Show("Mã OTP đã được gửi đến Email của bạn!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    txtEmail.ReadOnly = true;

                    txtOTP.Enabled = true;
                    SetButtonEnabled(btnVerifyOTP, true);

                    remainingSeconds = 300;
                    otpTimer.Start();

                    txtOTP.Focus();
                    txtOTP.SelectAll();
                }
                else
                {
                    MessageBox.Show("Gửi Email thất bại! Vui lòng kiểm tra lại kết nối mạng.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SetButtonEnabled(btnSendOTP, true);
                    btnSendOTP.Text = "GỬI MÃ OTP";
                    txtEmail.Focus();
                    txtEmail.SelectAll();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi kết nối CSDL: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetButtonEnabled(btnSendOTP, true);
                btnSendOTP.Text = "GỬI MÃ OTP";
                txtEmail.Focus();
                txtEmail.SelectAll();
            }
        }

        // -------------------------------------------------------------
        // BƯỚC 2: XÁC NHẬN MÃ OTP
        // -------------------------------------------------------------
        private void btnVerifyOTP_Click(object sender, EventArgs e)
        {
            string email = txtEmail.Text.Trim();
            string inputOtp = txtOTP.Text.Trim();

            if (string.IsNullOrEmpty(inputOtp))
            {
                MessageBox.Show("Vui lòng nhập mã OTP!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtOTP.Focus();
                return;
            }

            if (inputOtp.Length != 6 || !long.TryParse(inputOtp, out _))
            {
                MessageBox.Show("Mã OTP phải bao gồm đúng 6 chữ số!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtOTP.Focus();
                return;
            }

            if (!otpStore.ContainsKey(email))
            {
                MessageBox.Show("Chưa có mã OTP nào được gửi cho Email này!", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var otpData = otpStore[email];

            if (DateTime.Now > otpData.ExpireTime)
            {
                MessageBox.Show("Mã OTP đã hết hạn! Vui lòng bấm gửi lại mã mới.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (inputOtp == otpData.Otp)
            {
                otpTimer.Stop();
                if (lblTimer != null)
                {
                    lblTimer.ForeColor = AccentEmerald;
                    lblTimer.Text = "✓ Đã xác thực OTP";
                }

                MessageBox.Show("Xác nhận OTP thành công! Vui lòng nhập mật khẩu mới.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);

                txtOTP.Enabled = false;
                SetButtonEnabled(btnVerifyOTP, false);

                txtNewPassword.Enabled = true;
                txtConfirmPassword.Enabled = true;
                SetButtonEnabled(btnResetPassword, true, AccentEmerald, Color.White);

                txtNewPassword.Focus();
                txtNewPassword.SelectAll();
            }
            else
            {
                MessageBox.Show("Mã OTP không chính xác. Vui lòng kiểm tra lại!", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtOTP.Focus();
                txtOTP.SelectAll();
            }
        }

        // -------------------------------------------------------------
        // BƯỚC 3: ĐỔI MẬT KHẨU MỚI VÀO CSDL
        // -------------------------------------------------------------
        private async void btnResetPassword_Click(object sender, EventArgs e)
        {
            string email = txtEmail.Text.Trim();
            string newPass = txtNewPassword.Text;
            string confirmPass = txtConfirmPassword.Text;

            if (string.IsNullOrWhiteSpace(newPass) || newPass.Length < 6 || newPass.Length > 100)
            {
                MessageBox.Show("Mật khẩu phải từ 6 đến 100 ký tự!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtNewPassword.Focus();
                txtNewPassword.SelectAll();
                return;
            }

            if (!newPass.Any(char.IsLetter) || !newPass.Any(char.IsDigit))
            {
                MessageBox.Show("Mật khẩu phải chứa ít nhất một chữ cái và một chữ số!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtNewPassword.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(confirmPass) || newPass != confirmPass)
            {
                MessageBox.Show("Mật khẩu xác nhận không khớp!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtConfirmPassword.Clear();
                txtConfirmPassword.Focus();
                return;
            }

            SetButtonEnabled(btnResetPassword, false);
            btnResetPassword.Text = "ĐANG XỬ LÝ...";

            try
            {
                var client = SupabaseClient.Instance;
                if (client == null)
                {
                    await SupabaseClient.InitializeAsync();
                    client = SupabaseClient.Instance;
                }
                if (client == null)
                    throw new InvalidOperationException("Không thể khởi tạo kết nối Supabase.");

                await AuthService.ResetPasswordByOtpAsync(_targetUserId!, newPass);

                otpStore.Remove(email);

                MessageBox.Show("Đổi mật khẩu thành công! Bạn có thể đăng nhập lại.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể cập nhật mật khẩu mới!\n\nLỗi: " + ex.Message, "Lỗi cơ sở dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetButtonEnabled(btnResetPassword, true, AccentEmerald, Color.White);
                btnResetPassword.Text = "ĐỔI MẬT KHẨU";
            }
        }

        private void txtEmail_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (btnSendOTP.Enabled) btnSendOTP.PerformClick();
            }
        }

        private void txtOTP_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (btnVerifyOTP.Enabled) btnVerifyOTP.PerformClick();
            }
        }

        private void txtNewPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                string newPass = txtNewPassword.Text;

                if (string.IsNullOrWhiteSpace(newPass) || newPass.Length < 6 || !newPass.Any(char.IsLetter) || !newPass.Any(char.IsDigit))
                {
                    MessageBox.Show("Mật khẩu phải từ 6 ký tự trở lên, gồm cả chữ cái và chữ số!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtNewPassword.Focus();
                    txtNewPassword.SelectAll();
                    return;
                }

                txtConfirmPassword.Focus();
                txtConfirmPassword.SelectAll();
            }
        }

        private void txtConfirmPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (btnResetPassword.Enabled) btnResetPassword.PerformClick();
            }
        }
    }
}