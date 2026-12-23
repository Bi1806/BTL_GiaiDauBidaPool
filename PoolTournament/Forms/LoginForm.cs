using PoolTournament.Forms;
using PoolTournament.Models;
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
        private static readonly Color BgFeltDark = Color.FromArgb(10, 28, 22);     // #0A1C16
        private static readonly Color BgCard = Color.FromArgb(15, 39, 31);         // #0F271F
        private static readonly Color BgInput = Color.FromArgb(8, 22, 17);         // #081611
        private static readonly Color BorderFelt = Color.FromArgb(46, 98, 78);     // #2E624E
        private static readonly Color AccentGold = Color.FromArgb(234, 179, 8);    // #EAB308
        private static readonly Color AccentGoldHover = Color.FromArgb(250, 204, 21);
        private static readonly Color AccentGoldPress = Color.FromArgb(202, 150, 6);
        private static readonly Color TextIvory = Color.FromArgb(241, 245, 242);   // #F1F5F2
        private static readonly Color TextMuted = Color.FromArgb(178, 204, 193);   // #B2CCC1 (sáng hơn, dễ đọc)

        private PictureBox? logo;
        private Button btnRegister = null!;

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
            this.BackColor = BgFeltDark;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.ClientSize = new Size(960, 680);
            this.MinimumSize = new Size(500, 580);

            LoadBackgroundImage();

            pnlLogin.SuspendLayout();
            pnlLogin.Controls.Clear();
            pnlLogin.BackColor = BgCard;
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
                BackColor = BgCard,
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
            userBox.Margin = new Padding(0, 0, 0, 14);
            AddRow(tlpCard, userBox);

            // 5. Mật khẩu
            ConfigureFieldLabel(lblPassword, "Mật khẩu");
            AddRow(tlpCard, lblPassword);

            Panel passBox = CreateInputBox(txtPassword, "🔒", "Nhập mật khẩu...", isPassword: true);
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
            btnLogin.BackColor = AccentGold;
            btnLogin.ForeColor = Color.FromArgb(14, 24, 20);
            btnLogin.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            btnLogin.FlatStyle = FlatStyle.Flat;
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.FlatAppearance.MouseOverBackColor = AccentGoldHover;
            btnLogin.FlatAppearance.MouseDownBackColor = AccentGoldPress;
            btnLogin.Cursor = Cursors.Hand;
            btnLogin.Dock = DockStyle.Fill;
            btnLogin.Height = 46;
            btnLogin.Margin = new Padding(0, 0, 0, 14);
            btnLogin.SizeChanged += (s, e) => ApplyRoundedRegion(btnLogin, 10);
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
            ApplyRoundedRegion(btnLogin, 10);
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
            using (var borderPen = new Pen(Color.FromArgb(115, 234, 179, 8), 1.4f))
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
                using var pen = new Pen(isFocused ? AccentGold : BorderFelt, isFocused ? 1.8f : 1.1f);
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
                btnToggle.FlatAppearance.MouseOverBackColor = BgCard;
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
                container.Invalidate();
            };
            textBox.Leave += (s, e) =>
            {
                isFocused = false;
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
        private async void btnLogin_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrWhiteSpace(username))
            {
                MessageBox.Show("Vui lòng nhập tên đăng nhập!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtUsername.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Vui lòng nhập mật khẩu!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }
            if (username.Length < 3)
            {
                MessageBox.Show("Tên đăng nhập phải có ít nhất 3 ký tự!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtUsername.Focus();
                return;
            }
            if (password.Length < 6)
            {
                MessageBox.Show("Mật khẩu phải có ít nhất 6 ký tự!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            btnLogin.Enabled = false;
            btnLogin.Text = "ĐANG XỬ LÝ...";

            try
            {
                await SupabaseClient.InitializeAsync();
                if (SupabaseClient.Instance == null)
                    throw new Exception("Supabase chưa được khởi tạo.");

                string hashedPassword = HashPassword(password);

                var response = await SupabaseClient.Instance
                    .From<User>()
                    .Where(x => x.Username == username && x.PasswordHash == hashedPassword)
                    .Get();

                var currentUser = response.Model;

                if (currentUser != null)
                {
                    MessageBox.Show(
                        $"Đăng nhập thành công!\nXin chào: {currentUser.FullName} ({currentUser.Role?.ToUpper()})",
                        "Thông báo",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );

                    MainForm mainForm = new MainForm(currentUser);
                    mainForm.Show();
                    this.Hide();
                }
                else
                {
                    MessageBox.Show("Tên đăng nhập hoặc mật khẩu không chính xác!", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    txtPassword.Clear();
                    txtPassword.Focus();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Đã xảy ra lỗi:\n{ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.Text = "ĐĂNG NHẬP";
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