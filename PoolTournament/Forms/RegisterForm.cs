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
    public partial class RegisterForm : Form
    {
        // Bảng màu Modern Pool Club (Đồng bộ toàn app)
        // Bảng màu Midnight Navy (đồng bộ ChangePasswordForm / Trang chủ)
        private static readonly Color BgMain      = Color.FromArgb(9, 17, 38);
        private static readonly Color BgCard      = Color.FromArgb(235, 15, 23, 42);
        private static readonly Color BgInput     = Color.FromArgb(22, 34, 56);
        private static readonly Color BgInputFocus= Color.FromArgb(28, 44, 72);
        private static readonly Color BorderInput = Color.FromArgb(45, 66, 99);
        private static readonly Color BorderCard  = Color.FromArgb(36, 59, 83);
        private static readonly Color AccentGold  = Color.FromArgb(245, 197, 24);
        private static readonly Color AccentGoldHover = Color.FromArgb(250, 204, 21);
        private static readonly Color AccentGoldPress = Color.FromArgb(202, 160, 10);
        private static readonly Color AccentBlue  = Color.FromArgb(59, 130, 246);
        private static readonly Color TextIvory   = Color.FromArgb(241, 245, 249);
        private static readonly Color TextMuted   = Color.FromArgb(148, 163, 184);
        private static readonly Color TextDark    = Color.FromArgb(15, 23, 42);

        private Panel pnlRegister = null!;
        private TextBox txtFullName = null!;
        private TextBox txtUsername = null!;
        private TextBox txtEmail = null!;
        private TextBox txtPassword = null!;
        private TextBox txtConfirmPassword = null!;
        private Button btnRegister = null!;
        private Button btnBack = null!;
        private PictureBox? logo;

        public RegisterForm()
        {
            InitializeComponent();
            this.DoubleBuffered = true;

            SetupRegisterUI();

            this.Load += (s, e) => CenterRegisterPanel();
            this.Resize += (s, e) => CenterRegisterPanel();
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

        private void CenterRegisterPanel()
        {
            if (pnlRegister == null) return;
            pnlRegister.Left = Math.Max(16, (this.ClientSize.Width - pnlRegister.Width) / 2);
            pnlRegister.Top = Math.Max(16, (this.ClientSize.Height - pnlRegister.Height) / 2);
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

        private void SetupRegisterUI()
        {
            this.Text = "Pool Club • Đăng ký tài khoản";
            this.BackColor = BgMain;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.AutoScroll = true;
            this.ClientSize = new Size(960, 720);
            this.MinimumSize = new Size(520, 620);

            LoadBackgroundImage();

            pnlRegister = new Panel
            {
                BackColor = Color.FromArgb(15, 23, 42),
                BorderStyle = BorderStyle.None,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(444, 0),
                Padding = new Padding(38, 22, 38, 20)
            };
            pnlRegister.SuspendLayout();
            pnlRegister.Paint += PnlRegister_Paint;
            pnlRegister.SizeChanged += (s, e) =>
            {
                ApplyRoundedRegion(pnlRegister, 16);
                CenterRegisterPanel();
            };

            TableLayoutPanel tlpCard = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(15, 23, 42),
                ColumnCount = 1,
                Location = new Point(38, 22),
                Margin = new Padding(0)
            };
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 368F));

            // 1. Logo và tiêu đề
            if (TryCreateLogo(out var createdLogo) && createdLogo != null)
            {
                logo = createdLogo;
                AddRow(tlpCard, createdLogo);
            }

            Label lblTitle = new Label
            {
                Text = "TẠO TÀI KHOẢN",
                ForeColor = AccentGold,
                BackColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Segoe UI", 18.5F, FontStyle.Bold),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, 0, 0, 3)
            };
            AddRow(tlpCard, lblTitle);

            Label lblSubtitle = new Label
            {
                Text = "Đăng ký tài khoản để quản lý giải đấu",
                ForeColor = TextMuted,
                BackColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Segoe UI", 9.5F),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, 0, 0, 14)
            };
            AddRow(tlpCard, lblSubtitle);

            Label lblSection = new Label
            {
                Text = "THÔNG TIN TÀI KHOẢN",
                ForeColor = AccentGold,
                BackColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(2, 0, 0, 10)
            };
            AddRow(tlpCard, lblSection);

            // 2. Các nhóm ô nhập liệu
            txtFullName = AddInputGroup(tlpCard, "Họ và tên", "👤", "Nhập họ và tên...", isPassword: false, bottomMargin: 9);
            txtUsername = AddInputGroup(tlpCard, "Tên đăng nhập", "🆔", "Tên đăng nhập (> 1 ký tự)", isPassword: false, bottomMargin: 9);
            txtEmail = AddInputGroup(tlpCard, "Email", "✉", "example@gmail.com", isPassword: false, bottomMargin: 9);
            txtPassword = AddInputGroup(tlpCard, "Mật khẩu", "🔒", "Ít nhất 6 ký tự", isPassword: true, bottomMargin: 9);
            txtConfirmPassword = AddInputGroup(tlpCard, "Xác nhận mật khẩu", "🔒", "Nhập lại mật khẩu...", isPassword: true, bottomMargin: 15);

            txtFullName.MaxLength = 100;
            txtEmail.MaxLength = 254;
            txtUsername.MaxLength = 50;
            txtPassword.MaxLength = 64;
            txtConfirmPassword.MaxLength = 64;

            // Nhắc nhở ngay khi đạt giới hạn ký tự (kể cả chưa bấm nút)
            AttachMaxLengthHint(txtFullName, "Họ và tên");
            AttachMaxLengthHint(txtUsername, "Tên đăng nhập");
            AttachMaxLengthHint(txtPassword, "Mật khẩu");
            AttachMaxLengthHint(txtConfirmPassword, "Xác nhận mật khẩu");

            // 3. Nút Đăng ký (bo góc 10px + hover/click)
            btnRegister = new Button
            {
                Text = "ĐĂNG KÝ",
                BackColor = AccentGold,
                ForeColor = TextDark,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Fill,
                Height = 44,
                Margin = new Padding(0, 0, 0, 10),
                UseVisualStyleBackColor = false
            };
            btnRegister.FlatAppearance.BorderSize = 0;
            btnRegister.FlatAppearance.MouseOverBackColor = AccentGoldHover;
            btnRegister.FlatAppearance.MouseDownBackColor = AccentGoldPress;
            btnRegister.SizeChanged += (s, e) => ApplyRoundedRegion(btnRegister, 8);
            btnRegister.Click += btnRegister_Click;
            AddRow(tlpCard, btnRegister);

            // 4. Nút Quay lại (AutoSize để không bị cắt chữ theo DPI)
            btnBack = new Button
            {
                Text = "← Quay lại đăng nhập",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Anchor = AnchorStyles.None,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9.5F),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Padding = new Padding(6, 4, 6, 4),
                Margin = new Padding(0)
            };
            btnBack.FlatAppearance.BorderSize = 0;
            btnBack.FlatAppearance.MouseOverBackColor = Color.FromArgb(15, 23, 42);
            btnBack.FlatAppearance.MouseDownBackColor = BgCard;
            btnBack.MouseEnter += (s, e) => btnBack.ForeColor = AccentGold;
            btnBack.MouseLeave += (s, e) => btnBack.ForeColor = TextMuted;
            btnBack.Click += (s, e) => this.Close();
            AddRow(tlpCard, btnBack);

            pnlRegister.Controls.Add(tlpCard);
            pnlRegister.ResumeLayout(true);
            pnlRegister.PerformLayout();
            this.Controls.Add(pnlRegister);

            ApplyRoundedRegion(pnlRegister, 16);
            ApplyRoundedRegion(btnRegister, 8);

            this.AcceptButton = btnRegister;
            this.CancelButton = btnBack;
            CenterRegisterPanel();
        }

        private static void AddRow(TableLayoutPanel tlp, Control control)
        {
            int rowIndex = tlp.RowCount;
            tlp.RowCount = rowIndex + 1;
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlp.Controls.Add(control, 0, rowIndex);
        }

        private void PnlRegister_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, pnlRegister.Width - 1, pnlRegister.Height - 1);

            using (var borderPath = CreateRoundedPath(rect, 16))
            using (var borderPen = new Pen(BorderCard, 1.4f))
            {
                e.Graphics.DrawPath(borderPen, borderPath);
            }

            // Thanh vàng đồng nhấn ở giữa đỉnh thẻ
            using (var goldBrush = new SolidBrush(AccentGold))
            {
                int barW = Math.Min(120, pnlRegister.Width - 60);
                e.Graphics.FillRectangle(goldBrush, (pnlRegister.Width - barW) / 2, 0, barW, 3);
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
                    Size = new Size(68, 68),
                    Anchor = AnchorStyles.None,
                    BackColor = Color.FromArgb(15, 23, 42),
                    Margin = new Padding(0, 0, 0, 8)
                };
                using (Image temp = Image.FromFile(path))
                {
                    pic.Image = new Bitmap(temp);
                }
                return true;
            }
            return false;
        }

        private TextBox AddInputGroup(TableLayoutPanel tlp, string labelText, string iconGlyph, string placeholder, bool isPassword, int bottomMargin = 10)
        {
            Label lbl = new Label
            {
                Text = labelText,
                ForeColor = TextIvory,
                BackColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(2, 0, 0, 4)
            };
            AddRow(tlp, lbl);

            TextBox txt = new TextBox
            {
                BackColor = BgInput,
                ForeColor = TextIvory,
                Font = new Font("Segoe UI", 10F),
                BorderStyle = BorderStyle.None,
                PlaceholderText = placeholder,
                UseSystemPasswordChar = isPassword
            };

            int boxHeight = Math.Max(38, txt.PreferredHeight + 13);
            bool isFocused = false;

            Panel container = new Panel
            {
                BackColor = BgInput,
                Padding = new Padding(2),
                Dock = DockStyle.Fill,
                Height = boxHeight,
                Margin = new Padding(0, 0, 0, bottomMargin)
            };

            container.SizeChanged += (s, e) => ApplyRoundedRegion(container, 8);
            container.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, container.Width - 1, container.Height - 1);
                using var path = CreateRoundedPath(r, 8);
                using var pen = new Pen(isFocused ? AccentBlue : BorderInput, isFocused ? 1.8f : 1.1f);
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
                Font = new Font("Segoe UI Emoji", 9.5F),
                ForeColor = AccentGold,
                BackColor = BgInput,
                Dock = DockStyle.Left,
                Width = 34,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.IBeam
            };
            icon.Click += (s, e) => txt.Focus();

            Panel txtHost = new Panel
            {
                BackColor = BgInput,
                Dock = DockStyle.Fill
            };
            txtHost.Controls.Add(txt);

            void CenterTextBox()
            {
                txt.SetBounds(
                    4,
                    Math.Max(0, (txtHost.Height - txt.PreferredHeight) / 2),
                    Math.Max(20, txtHost.Width - 10),
                    txt.PreferredHeight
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
                    if (txt.UseSystemPasswordChar)
                    {
                        txt.UseSystemPasswordChar = false;
                        txt.PasswordChar = '\0';
                        btnToggle.Text = "🙈";
                    }
                    else
                    {
                        txt.UseSystemPasswordChar = true;
                        btnToggle.Text = "👁";
                    }
                    txt.Focus();
                    txt.SelectionStart = txt.Text.Length;
                };
                innerPanel.Controls.Add(btnToggle);
            }

            innerPanel.Controls.Add(icon);

            txt.Enter += (s, e) =>
            {
                isFocused = true;
                innerPanel.BackColor = BgInputFocus;
                txt.BackColor = BgInputFocus;
                icon.BackColor = BgInputFocus;
                foreach (Control c in innerPanel.Controls) if (c is Button b) b.BackColor = BgInputFocus;
                container.Invalidate();
            };
            txt.Leave += (s, e) =>
            {
                isFocused = false;
                innerPanel.BackColor = BgInput;
                txt.BackColor = BgInput;
                icon.BackColor = BgInput;
                foreach (Control c in innerPanel.Controls) if (c is Button b) b.BackColor = BgInput;
                container.Invalidate();
            };

            AddRow(tlp, container);
            return txt;
        }

        // ==========================================
        // XỬ LÝ ĐĂNG KÝ VỚI SUPABASE
        // ==========================================

        private void AttachMaxLengthHint(TextBox tb, string fieldName)
        {
            bool warned = false;
            void Warn()
            {
                if (warned) return;
                warned = true;
                MessageBox.Show($"{fieldName} chỉ được nhập tối đa {tb.MaxLength} ký tự.", "Giới hạn ký tự",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                // reset after a moment so future over-limit attempts can warn again
                var t = new System.Windows.Forms.Timer { Interval = 1500 };
                t.Tick += (_, _) => { warned = false; t.Stop(); t.Dispose(); };
                t.Start();
            }

            tb.TextChanged += (_, _) =>
            {
                // Khi paste vượt quá MaxLength, WinForms sẽ tự cắt - nhắc người dùng.
                if (tb.MaxLength > 0 && tb.TextLength == tb.MaxLength)
                {
                    // nhẹ nhàng: chỉ đổi nền để báo đã chạm giới hạn
                    tb.BackColor = BgInputFocus;
                }
            };

            tb.KeyPress += (_, e) =>
            {
                if (tb.MaxLength <= 0) return;
                if (char.IsControl(e.KeyChar)) return;
                if (tb.SelectionLength > 0) return; // cho phép gõ thay thế vùng chọn
                if (tb.TextLength >= tb.MaxLength)
                {
                    e.Handled = true;
                    Warn();
                }
            };
        }
        private async void btnRegister_Click(object sender, EventArgs e)
        {
            string fullName = txtFullName.Text.Trim();
            string username = txtUsername.Text.Trim();
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text;
            string confirm = txtConfirmPassword.Text;

            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Vui lòng nhập đầy đủ thông tin!", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (username.Trim().Length <= 1)
            {
                MessageBox.Show("Tên đăng nhập phải dài hơn 1 ký tự.", "Thông tin không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtUsername.Focus();
                return;
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                MessageBox.Show("Định dạng email không hợp lệ! Ví dụ: example@gmail.com", "Thông tin không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return;
            }

            if (password != confirm)
            {
                MessageBox.Show("Mật khẩu xác nhận không khớp!", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnRegister.Enabled = false;
            UseWaitCursor = true;
            try
            {
                var result = await AuthService.RegisterRefereeAsync(fullName, username, email, password);
                if (!result.Success)
                {
                    MessageBox.Show(result.Message, "Không thể đăng ký", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                MessageBox.Show(result.Message, "Đăng ký thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi đăng ký: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UseWaitCursor = false;
                btnRegister.Enabled = true;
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
    }
}
