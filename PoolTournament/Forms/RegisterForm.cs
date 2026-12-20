using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using PoolTournament.Models;

namespace PoolTournament
{
    public partial class RegisterForm : Form
    {
        // Bảng màu Modern Pool Club (Đồng bộ toàn app)
        private static readonly Color BgFeltDark = Color.FromArgb(10, 28, 22);     // #0A1C16
        private static readonly Color BgCard = Color.FromArgb(17, 43, 34);         // #112B22
        private static readonly Color BgInput = Color.FromArgb(8, 22, 17);         // #081611
        private static readonly Color BorderFelt = Color.FromArgb(34, 76, 60);     // #224C3C
        private static readonly Color AccentGold = Color.FromArgb(234, 179, 8);    // #EAB308
        private static readonly Color AccentGoldHover = Color.FromArgb(250, 204, 21);
        private static readonly Color TextIvory = Color.FromArgb(241, 245, 242);   // #F1F5F2
        private static readonly Color TextMuted = Color.FromArgb(148, 179, 166);   // #94B3A6
        private static readonly Color TextDark = Color.FromArgb(14, 24, 20);

        private Panel pnlRegister = null!;
        private TextBox txtFullName = null!;
        private TextBox txtUsername = null!;
        private TextBox txtEmail = null!;
        private TextBox txtPassword = null!;
        private TextBox txtConfirmPassword = null!;
        private Button btnRegister = null!;
        private Button btnBack = null!;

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
            base.OnFormClosed(e);
        }

        private void CenterRegisterPanel()
        {
            if (pnlRegister == null) return;
            pnlRegister.Left = Math.Max(16, (this.ClientSize.Width - pnlRegister.Width) / 2);
            pnlRegister.Top = Math.Max(16, (this.ClientSize.Height - pnlRegister.Height) / 2);
        }

        private void SetupRegisterUI()
        {
            this.Text = "Pool Club • Đăng ký tài khoản";
            this.BackColor = BgFeltDark;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.AutoScroll = true;
            this.ClientSize = new Size(920, 720);
            this.MinimumSize = new Size(520, 620);

            LoadBackgroundImage();

            pnlRegister = new Panel
            {
                BackColor = BgCard,
                BorderStyle = BorderStyle.None,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(440, 0),
                Padding = new Padding(36, 26, 36, 22)
            };
            pnlRegister.SuspendLayout();
            pnlRegister.Paint += PnlRegister_Paint;
            pnlRegister.SizeChanged += (s, e) => CenterRegisterPanel();

            TableLayoutPanel tlpCard = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = BgCard,
                ColumnCount = 1,
                Location = new Point(36, 26),
                Margin = new Padding(0)
            };
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 368F));

            // 1. Tiêu đề & phụ đề
            Label lblTitle = new Label
            {
                Text = "TẠO TÀI KHOẢN",
                ForeColor = AccentGold,
                BackColor = BgCard,
                Font = new Font("Segoe UI", 17.5F, FontStyle.Bold),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, 0, 0, 4)
            };
            AddRow(tlpCard, lblTitle);

            Label lblSubtitle = new Label
            {
                Text = "Đăng ký tài khoản để quản lý giải đấu",
                ForeColor = TextMuted,
                BackColor = BgCard,
                Font = new Font("Segoe UI", 9.5F),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, 0, 0, 18)
            };
            AddRow(tlpCard, lblSubtitle);

            // 2. Các nhóm ô nhập liệu
            txtFullName = AddInputGroup(tlpCard, "Họ và tên", "👤", "Nhập họ và tên...", isPassword: false);
            txtUsername = AddInputGroup(tlpCard, "Tên đăng nhập", "🆔", "Ít nhất 4 ký tự (chữ, số, _)", isPassword: false);
            txtEmail = AddInputGroup(tlpCard, "Email", "✉", "example@gmail.com", isPassword: false);
            txtPassword = AddInputGroup(tlpCard, "Mật khẩu", "🔒", "Ít nhất 6 ký tự (gồm chữ & số)", isPassword: true);
            txtConfirmPassword = AddInputGroup(tlpCard, "Xác nhận mật khẩu", "🔒", "Nhập lại mật khẩu...", isPassword: true, bottomMargin: 18);

            // 3. Nút Đăng ký
            btnRegister = new Button
            {
                Text = "ĐĂNG KÝ",
                BackColor = AccentGold,
                ForeColor = TextDark,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Fill,
                Height = 42,
                Margin = new Padding(0, 0, 0, 12),
                UseVisualStyleBackColor = false
            };
            btnRegister.FlatAppearance.BorderSize = 0;
            btnRegister.FlatAppearance.MouseOverBackColor = AccentGoldHover;
            btnRegister.Click += BtnRegister_Click;
            AddRow(tlpCard, btnRegister);

            // 4. Nút Quay lại (AutoSize để không bị cắt chữ theo DPI)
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
            btnBack.FlatAppearance.MouseOverBackColor = BgCard;
            btnBack.FlatAppearance.MouseDownBackColor = BgCard;
            btnBack.MouseEnter += (s, e) => btnBack.ForeColor = AccentGold;
            btnBack.MouseLeave += (s, e) => btnBack.ForeColor = TextMuted;
            btnBack.Click += (s, e) => this.Close();
            AddRow(tlpCard, btnBack);

            pnlRegister.Controls.Add(tlpCard);
            pnlRegister.ResumeLayout(true);
            pnlRegister.PerformLayout();
            this.Controls.Add(pnlRegister);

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
            using (var borderPen = new Pen(BorderFelt, 1))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, pnlRegister.Width - 1, pnlRegister.Height - 1);
            }
            using (var goldBrush = new SolidBrush(AccentGold))
            {
                e.Graphics.FillRectangle(goldBrush, 0, 0, pnlRegister.Width, 3);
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

        private TextBox AddInputGroup(TableLayoutPanel tlp, string labelText, string iconGlyph, string placeholder, bool isPassword, int bottomMargin = 12)
        {
            Label lbl = new Label
            {
                Text = labelText,
                ForeColor = TextIvory,
                BackColor = BgCard,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 0, 5)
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

            int boxHeight = Math.Max(38, txt.PreferredHeight + 14);

            Panel borderPanel = new Panel
            {
                BackColor = BorderFelt,
                Padding = new Padding(1),
                Dock = DockStyle.Fill,
                Height = boxHeight,
                Margin = new Padding(0, 0, 0, bottomMargin)
            };

            Panel innerPanel = new Panel
            {
                BackColor = BgInput,
                Dock = DockStyle.Fill
            };
            borderPanel.Controls.Add(innerPanel);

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
                btnToggle.FlatAppearance.MouseOverBackColor = BgCard;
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

            txt.Enter += (s, e) => borderPanel.BackColor = AccentGold;
            txt.Leave += (s, e) => borderPanel.BackColor = BorderFelt;

            AddRow(tlp, borderPanel);
            return txt;
        }

        // ==========================================
        // XỬ LÝ ĐĂNG KÝ VỚI SUPABASE
        // ==========================================
        private async void BtnRegister_Click(object? sender, EventArgs e)
        {
            string fullName = txtFullName.Text.Trim();
            string username = txtUsername.Text.Trim();
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text;
            string confirmPassword = txtConfirmPassword.Text;

            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length < 2 || fullName.Length > 100)
            {
                MessageBox.Show("Họ và tên phải từ 2 đến 100 ký tự!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtFullName.Focus();
                return;
            }
            foreach (char c in fullName)
            {
                if (char.IsDigit(c))
                {
                    MessageBox.Show("Họ và tên không được chứa số!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtFullName.Focus();
                    return;
                }
            }

            if (string.IsNullOrWhiteSpace(username) || username.Length < 4 || username.Length > 50)
            {
                MessageBox.Show("Tên đăng nhập phải từ 4 đến 50 ký tự!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtUsername.Focus();
                return;
            }
            foreach (char c in username)
            {
                if (!char.IsLetterOrDigit(c) && c != '_')
                {
                    MessageBox.Show("Tên đăng nhập chỉ được chứa chữ cái, số và dấu gạch dưới (_)!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtUsername.Focus();
                    return;
                }
            }

            if (string.IsNullOrWhiteSpace(email) || email.Length > 100)
            {
                MessageBox.Show("Vui lòng nhập email hợp lệ!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return;
            }
            try
            {
                var mail = new System.Net.Mail.MailAddress(email);
                if (mail.Address != email) throw new Exception();
            }
            catch
            {
                MessageBox.Show("Email không đúng định dạng (ví dụ: example@gmail.com)!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(password) || password.Length < 6 || password.Length > 100)
            {
                MessageBox.Show("Mật khẩu phải từ 6 đến 100 ký tự!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }
            bool hasLetter = false, hasNumber = false;
            foreach (char c in password)
            {
                if (char.IsLetter(c)) hasLetter = true;
                if (char.IsDigit(c)) hasNumber = true;
            }
            if (!hasLetter || !hasNumber)
            {
                MessageBox.Show("Mật khẩu phải chứa ít nhất một chữ cái và một chữ số!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            if (password != confirmPassword)
            {
                MessageBox.Show("Mật khẩu xác nhận không khớp!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtConfirmPassword.Clear();
                txtConfirmPassword.Focus();
                return;
            }

            btnRegister.Enabled = false;
            btnRegister.Text = "ĐANG XỬ LÝ...";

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

                var checkUserResp = await client
                    .From<RegisterUser>()
                    .Where(x => x.Username == username)
                    .Get();

                if (checkUserResp.Models.Count > 0)
                {
                    MessageBox.Show("Tên đăng nhập đã tồn tại!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtUsername.Focus();
                    return;
                }

                var checkEmailResp = await client
                    .From<RegisterUser>()
                    .Where(x => x.Email == email)
                    .Get();

                if (checkEmailResp.Models.Count > 0)
                {
                    MessageBox.Show("Email này đã được sử dụng!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtEmail.Focus();
                    return;
                }

                var newUser = new RegisterUser
                {
                    Username = username,
                    PasswordHash = HashPassword(password),
                    FullName = fullName,
                    Email = email,
                    Role = "referee"
                };

                await client.From<RegisterUser>().Insert(newUser);

                MessageBox.Show("Đăng ký tài khoản thành công!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể tạo tài khoản trên Supabase!\n\nLỗi: " + ex.Message, "Lỗi cơ sở dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnRegister.Enabled = true;
                btnRegister.Text = "ĐĂNG KÝ";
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