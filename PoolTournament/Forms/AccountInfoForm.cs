using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public class AccountInfoForm : Form
    {
        private readonly User _user;

        public AccountInfoForm(User user)
        {
            _user = user ?? throw new ArgumentNullException(nameof(user));

            Text = "Thông tin tài khoản";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(450, 390);

            BuildUi();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(22, 18, 22, 16),
                BackColor = UiPaint.Bg
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

            // Header với Avatar tròn + Tên + Badge vai trò
            var header = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Card };
            header.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var border = new Pen(UiPaint.CardBorder);
                g.DrawRectangle(border, 0, 0, header.Width - 1, header.Height - 1);

                Color roleColor = AuthSession.GetRoleColor(_user.Role);
                var avatarRect = new RectangleF(16, 16, 56, 56);
                using (var bg = new SolidBrush(Color.FromArgb(45, roleColor)))
                    g.FillEllipse(bg, avatarRect);
                using (var pen = new Pen(roleColor, 2f))
                    g.DrawEllipse(pen, avatarRect);

                string initials = AuthSession.GetInitials(_user.FullName, _user.Username);
                using var fInit = new Font("Segoe UI", 16f, FontStyle.Bold);
                using var bInit = new SolidBrush(roleColor);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(initials, fInit, bInit, avatarRect, sf);

                using var fName = new Font("Segoe UI", 13f, FontStyle.Bold);
                TextRenderer.DrawText(g, _user.FullName, fName, new Rectangle(86, 18, header.Width - 100, 26), Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                string roleTxt = UserRole.Display(_user.Role).ToUpperInvariant();
                using var fBadge = new Font("Segoe UI Semibold", 8.2f, FontStyle.Bold);
                var sz = TextRenderer.MeasureText(roleTxt, fBadge);
                var badgeRect = new Rectangle(86, 48, sz.Width + 16, 22);
                using (var bFill = new SolidBrush(Color.FromArgb(45, roleColor)))
                using (var bPen = new Pen(roleColor, 1f))
                {
                    g.FillRectangle(bFill, badgeRect);
                    g.DrawRectangle(bPen, badgeRect);
                }
                TextRenderer.DrawText(g, roleTxt, fBadge, badgeRect, roleColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            var info = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 5,
                Padding = new Padding(6, 14, 6, 6),
                BackColor = UiPaint.Bg
            };
            info.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 5; i++)
                info.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

            AddRow(info, 0, "Tên đăng nhập:", _user.Username);
            AddRow(info, 1, "Email:", string.IsNullOrWhiteSpace(_user.Email) ? "(Chưa cập nhật)" : _user.Email);
            AddRow(info, 2, "Vai trò:", UserRole.Display(_user.Role));
            AddRow(info, 3, "Trạng thái:", UserStatus.Display(_user.Status));
            AddRow(info, 4, "Ngày tạo:", _user.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = UiPaint.Bg
            };

            var btnClose = new Button
            {
                Text = "ĐÓNG",
                Size = new Size(96, 36),
                BackColor = Color.FromArgb(26, 48, 96),
                ForeColor = UiPaint.TextMain,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Margin = new Padding(8, 4, 0, 0)
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (_, _) => Close();

            var btnChangePwd = new Button
            {
                Text = "🔑  ĐỔI MẬT KHẨU",
                Size = new Size(165, 36),
                BackColor = UiPaint.Gold,
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Margin = new Padding(8, 4, 0, 0)
            };
            btnChangePwd.FlatAppearance.BorderSize = 0;
            btnChangePwd.Click += (_, _) =>
            {
                using var dlg = new ChangePasswordForm(_user, isForced: false);
                dlg.ShowDialog(this);
            };

            buttons.Controls.Add(btnClose);
            buttons.Controls.Add(btnChangePwd);

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(info, 0, 1);
            root.Controls.Add(buttons, 0, 2);
            Controls.Add(root);
        }

        private static void AddRow(TableLayoutPanel grid, int row, string label, string value)
        {
            grid.Controls.Add(new Label
            {
                Text = label,
                ForeColor = UiPaint.TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, row);

            grid.Controls.Add(new Label
            {
                Text = value,
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            }, 1, row);
        }
    }
}