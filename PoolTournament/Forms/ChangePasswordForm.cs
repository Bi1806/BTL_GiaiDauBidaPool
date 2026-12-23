using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public class ChangePasswordForm : Form
    {
        private static readonly Color BgMain = Color.FromArgb(9, 17, 38);
        private static readonly Color BgCard = Color.FromArgb(14, 28, 58);
        private static readonly Color BgInput = Color.FromArgb(13, 27, 56);
        private static readonly Color BgInputFocus = Color.FromArgb(18, 37, 74);
        private static readonly Color BorderInput = Color.FromArgb(46, 78, 140);
        private static readonly Color AccentGold = Color.FromArgb(245, 194, 66);
        private static readonly Color AccentGoldHover = Color.FromArgb(250, 208, 92);
        private static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        private static readonly Color BtnCancelBg = Color.FromArgb(26, 48, 92);
        private static readonly Color BtnCancelHover = Color.FromArgb(37, 66, 122);
        private static readonly Color TextMain = Color.FromArgb(241, 245, 249);
        private static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

        private readonly User _user;
        private readonly bool _isForced;

        private TextBox _txtCurrent = null!;
        private TextBox _txtNew = null!;
        private TextBox _txtConfirm = null!;
        private CheckBox _chkShow = null!;
        private Label _lblError = null!;
        private ModernButton _btnSave = null!;
        private ModernButton _btnCancel = null!;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public ChangePasswordForm(User user, bool isForced = false)
        {
            _user = user ?? throw new ArgumentNullException(nameof(user));
            _isForced = isForced;

            Text = "Đổi mật khẩu";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = BgMain;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.5F);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            DoubleBuffered = true;

            HandleCreated += (_, _) => EnableDarkTitleBar();
            BuildUI();
        }

        private void EnableDarkTitleBar()
        {
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, 20, ref useDark, sizeof(int));
            }
            catch { }
        }

        private void BuildUI()
        {
            // Thanh vàng mảnh ở mép trên tạo điểm nhấn hiện đại
            var topAccent = new Panel
            {
                Dock = DockStyle.Top,
                Height = 3,
                BackColor = AccentGold
            };
            Controls.Add(topAccent);

            var root = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = BgMain,
                Padding = new Padding(28, 22, 28, 24),
                Location = new Point(0, 3),
                ColumnCount = 1
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 396F));

            // 1. Tiêu đề
            var lblTitle = new Label
            {
                Text = "ĐỔI MẬT KHẨU TÀI KHOẢN",
                Font = new Font("Segoe UI", 14.5F, FontStyle.Bold),
                ForeColor = AccentGold,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };
            AddRow(root, lblTitle);

            // 2. Tài khoản hiện tại
            var lblAccount = new Label
            {
                Text = $"Tài khoản: {_user.FullName} ({_user.Username})",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = TextMuted,
                AutoSize = true,
                MaximumSize = new Size(396, 0),
                Margin = new Padding(0, 0, 0, _isForced ? 12 : 18)
            };
            AddRow(root, lblAccount);

            // 3. Banner nhắc nếu bắt buộc đổi lần đầu
            if (_isForced)
            {
                var banner = new Panel
                {
                    Dock = DockStyle.Fill,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    BackColor = Color.FromArgb(36, 44, 24),
                    Padding = new Padding(12, 10, 12, 10),
                    Margin = new Padding(0, 0, 0, 16)
                };
                banner.Paint += (_, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    var r = new RectangleF(0.5f, 0.5f, banner.Width - 1f, banner.Height - 1f);
                    using var path = CreateRoundedPath(r, 8f);
                    using var fill = new SolidBrush(Color.FromArgb(40, 245, 158, 11));
                    using var pen = new Pen(Color.FromArgb(130, 245, 158, 11), 1f);
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(pen, path);
                };

                var lblNotice = new Label
                {
                    Text = "Vì lý do bảo mật, vui lòng thiết lập mật khẩu mới ở lần đăng nhập đầu tiên.",
                    ForeColor = Color.FromArgb(253, 224, 71),
                    BackColor = Color.Transparent,
                    Font = new Font("Segoe UI", 8.8F),
                    AutoSize = true,
                    MaximumSize = new Size(368, 0)
                };
                banner.Controls.Add(lblNotice);
                AddRow(root, banner);
            }

            // 4. Ô Mật khẩu hiện tại (ẩn khi bắt buộc đổi lần đầu)
            if (!_isForced)
            {
                AddRow(root, MakeFieldLabel("Mật khẩu hiện tại"));
                _txtCurrent = new TextBox { PlaceholderText = "Nhập mật khẩu hiện tại..." };
                AddRow(root, new DarkPasswordPanel(_txtCurrent) { Margin = new Padding(0, 0, 0, 14) });
            }

            // 5. Ô Mật khẩu mới
            AddRow(root, MakeFieldLabel("Mật khẩu mới (tối thiểu 6 ký tự)"));
            _txtNew = new TextBox { PlaceholderText = "Nhập mật khẩu mới..." };
            AddRow(root, new DarkPasswordPanel(_txtNew) { Margin = new Padding(0, 0, 0, 14) });

            // 6. Ô Xác nhận mật khẩu mới
            AddRow(root, MakeFieldLabel("Xác nhận mật khẩu mới"));
            _txtConfirm = new TextBox { PlaceholderText = "Nhập lại mật khẩu mới..." };
            AddRow(root, new DarkPasswordPanel(_txtConfirm) { Margin = new Padding(0, 0, 0, 12) });

            // 7. Checkbox hiển thị mật khẩu (AutoSize + Padding để không bao giờ bị cắt dấu tiếng Việt)
            _chkShow = new CheckBox
            {
                Text = "Hiển thị mật khẩu",
                AutoSize = true,
                ForeColor = TextMuted,
                BackColor = BgMain,
                Font = new Font("Segoe UI", 9.3F),
                Cursor = Cursors.Hand,
                Padding = new Padding(0, 3, 0, 3),
                Margin = new Padding(2, 0, 0, 10)
            };
            _chkShow.CheckedChanged += (_, _) =>
            {
                bool show = _chkShow.Checked;
                SetPasswordVisibility(_txtCurrent, show);
                SetPasswordVisibility(_txtNew, show);
                SetPasswordVisibility(_txtConfirm, show);
            };
            AddRow(root, _chkShow);

            // 8. Nhãn báo lỗi inline
            _lblError = new Label
            {
                Text = string.Empty,
                ForeColor = Color.FromArgb(248, 113, 113),
                BackColor = BgMain,
                Font = new Font("Segoe UI", 8.8F),
                AutoSize = true,
                MaximumSize = new Size(396, 0),
                Visible = false,
                Margin = new Padding(2, 0, 0, 12)
            };
            AddRow(root, _lblError);

            // 9. Hàng nút Hủy & Lưu mật khẩu
            var btnRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = BgMain,
                Margin = new Padding(0, 8, 0, 0)
            };

            _btnSave = new ModernButton("LƯU MẬT KHẨU", AccentGold, AccentGoldHover, Color.Empty, Color.FromArgb(15, 23, 42), 160, 42);
            _btnSave.Click += async (_, _) => await SavePasswordAsync();

            _btnCancel = new ModernButton("HỦY", BtnCancelBg, BtnCancelHover, BorderInput, TextMain, 108, 42)
            {
                Margin = new Padding(0, 0, 10, 0)
            };
            _btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            btnRow.Controls.Add(_btnSave);
            btnRow.Controls.Add(_btnCancel);
            AddRow(root, btnRow);

            Controls.Add(root);
            AcceptButton = _btnSave;
            CancelButton = _btnCancel;
        }

        private static void AddRow(TableLayoutPanel tlp, Control control)
        {
            int idx = tlp.RowCount;
            tlp.RowCount = idx + 1;
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlp.Controls.Add(control, 0, idx);
        }

        private static Label MakeFieldLabel(string text) => new()
        {
            Text = text,
            Font = new Font("Segoe UI Semibold", 9.3F),
            ForeColor = Color.FromArgb(203, 213, 225),
            BackColor = BgMain,
            AutoSize = true,
            Margin = new Padding(2, 0, 0, 6)
        };

        private static void SetPasswordVisibility(TextBox? tb, bool show)
        {
            if (tb == null) return;
            tb.UseSystemPasswordChar = !show;
            if (show) tb.PasswordChar = '\0';
        }

        private void ShowError(string message)
        {
            _lblError.Text = message;
            _lblError.Visible = true;
        }

        private async Task SavePasswordAsync()
        {
            _lblError.Visible = false;

            string? currentPwd = _isForced ? null : _txtCurrent.Text;
            string newPwd = _txtNew.Text;
            string confirmPwd = _txtConfirm.Text;

            if (!_isForced && string.IsNullOrEmpty(currentPwd))
            {
                ShowError("Vui lòng nhập mật khẩu hiện tại.");
                _txtCurrent.Focus();
                return;
            }

            string? strengthErr = PasswordHasher.ValidateStrength(newPwd);
            if (strengthErr != null)
            {
                ShowError(strengthErr);
                _txtNew.Focus();
                return;
            }

            if (!string.Equals(newPwd, confirmPwd, StringComparison.Ordinal))
            {
                ShowError("Mật khẩu xác nhận không khớp với mật khẩu mới.");
                _txtConfirm.Focus();
                _txtConfirm.SelectAll();
                return;
            }

            _btnSave.Enabled = false;
            _btnCancel.Enabled = false;
            UseWaitCursor = true;
            try
            {
                var res = await AuthService.ChangePasswordAsync(_user, currentPwd, newPwd, _isForced);
                if (!res.Success)
                {
                    ShowError(res.Message);
                    return;
                }

                MessageBox.Show("Đổi mật khẩu thành công!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                ShowError($"Lỗi cập nhật mật khẩu: {ex.Message}");
            }
            finally
            {
                UseWaitCursor = false;
                _btnSave.Enabled = true;
                _btnCancel.Enabled = true;
            }
        }

        private static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private sealed class DarkPasswordPanel : Panel
        {
            private readonly TextBox _tb;
            private bool _focused;

            public DarkPasswordPanel(TextBox tb)
            {
                _tb = tb;
                Dock = DockStyle.Fill;
                Height = 42;
                Cursor = Cursors.IBeam;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

                _tb.BorderStyle = BorderStyle.None;
                _tb.BackColor = BgInput;
                _tb.ForeColor = TextMain;
                _tb.Font = new Font("Segoe UI", 10F);
                _tb.UseSystemPasswordChar = true;
                _tb.Enter += (_, _) => { _focused = true; _tb.BackColor = BgInputFocus; Invalidate(); };
                _tb.Leave += (_, _) => { _focused = false; _tb.BackColor = BgInput; Invalidate(); };

                Controls.Add(_tb);
                Click += (_, _) => _tb.Focus();
                Resize += (_, _) => PositionInner();
                Layout += (_, _) => PositionInner();
            }

            private void PositionInner()
            {
                int y = Math.Max(2, (Height - _tb.PreferredHeight) / 2);
                _tb.SetBounds(12, y, Math.Max(20, Width - 24), _tb.PreferredHeight);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var clear = new SolidBrush(Parent?.BackColor ?? BgMain))
                    g.FillRectangle(clear, ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using var path = CreateRoundedPath(rect, 8f);
                using (var fill = new SolidBrush(_focused ? BgInputFocus : BgInput))
                    g.FillPath(fill, path);
                using (var pen = new Pen(_focused ? AccentBlue : BorderInput, _focused ? 1.5f : 1f))
                    g.DrawPath(pen, path);
            }
        }

        private sealed class ModernButton : Button
        {
            private readonly Color _normalBg;
            private readonly Color _hoverBg;
            private readonly Color _border;
            private readonly Color _textColor;
            private bool _hover;

            public ModernButton(string text, Color normalBg, Color hoverBg, Color border, Color textColor, int width, int height)
            {
                _normalBg = normalBg;
                _hoverBg = hoverBg;
                _border = border;
                _textColor = textColor;

                Text = text;
                UseMnemonic = false;
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                Cursor = Cursors.Hand;
                Size = new Size(width, height);

                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var clear = new SolidBrush(Parent?.BackColor ?? BgMain))
                    g.FillRectangle(clear, ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using var path = CreateRoundedPath(rect, 8f);

                Color bg = !Enabled ? Color.FromArgb(24, 38, 68) : (_hover ? _hoverBg : _normalBg);
                Color fg = !Enabled ? Color.FromArgb(130, 148, 178) : _textColor;

                using (var fill = new SolidBrush(bg))
                    g.FillPath(fill, path);

                if (_border != Color.Empty)
                {
                    using var pen = new Pen(_hover && Enabled ? AccentBlue : _border, 1f);
                    g.DrawPath(pen, path);
                }

                TextRenderer.DrawText(
                    g,
                    Text,
                    Font,
                    new Rectangle(0, 0, Width, Height),
                    fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}