using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Controls
{
    public sealed class UserProfileChip : Control
    {
        private bool _hover;
        private string _displayName = "Người dùng";
        private string _roleCode = UserRole.Player;
        private string _initials = "U";
        private int _pendingCount;

        public UserProfileChip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(215, 42);
            Cursor = Cursors.Hand;
            BackColor = UiPaint.Bg;
        }

        public void SetUser(User user, int pendingUsersCount = 0)
        {
            _displayName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName;
            _roleCode = UserRole.Normalize(user.Role);
            _initials = AuthSession.GetInitials(user.FullName, user.Username);
            _pendingCount = _roleCode == UserRole.Admin ? Math.Max(0, pendingUsersCount) : 0;
            Invalidate();
        }

        public void SetPendingCount(int count)
        {
            _pendingCount = _roleCode == UserRole.Admin ? Math.Max(0, count) : 0;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color parentBg = Parent?.BackColor ?? UiPaint.Bg;
            using (var clear = new SolidBrush(parentBg))
                g.FillRectangle(clear, ClientRectangle);

            Color roleColor = AuthSession.GetRoleColor(_roleCode);

            // Khung pill nền tối bo tròn
            var rect = new RectangleF(1, 1, Width - 3, Height - 3);
            using var path = UiPaint.Round(rect, 20f);
            using (var fill = new SolidBrush(_hover ? Color.FromArgb(20, 46, 102) : Color.FromArgb(13, 30, 72)))
                g.FillPath(fill, path);
            using (var border = new Pen(_hover ? roleColor : UiPaint.CardBorder, 1.2f))
                g.DrawPath(border, path);

            // Avatar tròn bên trái
            var avatarRect = new RectangleF(6, 5, 32, 32);
            using (var avBg = new SolidBrush(Color.FromArgb(42, roleColor)))
                g.FillEllipse(avBg, avatarRect);
            using (var avPen = new Pen(roleColor, 1.5f))
                g.DrawEllipse(avPen, avatarRect);

            using (var fInit = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (var bInit = new SolidBrush(roleColor))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(_initials, fInit, bInit, avatarRect, sf);

            // Chấm đỏ số lượng chờ duyệt cho Admin
            if (_pendingCount > 0)
            {
                var dotRect = new RectangleF(26, 2, 16, 16);
                using (var dotBg = new SolidBrush(Color.FromArgb(239, 68, 68)))
                    g.FillEllipse(dotBg, dotRect);
                using (var fDot = new Font("Segoe UI", 7.2f, FontStyle.Bold))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(_pendingCount > 9 ? "9+" : _pendingCount.ToString(), fDot, Brushes.White, dotRect, sf);
            }

            // Họ tên (dòng trên)
            int textX = 45;
            int textW = Width - textX - 24;
            using var fName = new Font("Segoe UI Semibold", 9f, FontStyle.Bold);
            TextRenderer.DrawText(g, _displayName, fName, new Rectangle(textX, 4, textW, 17), Color.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // Badge vai trò (dòng dưới)
            string roleText = UserRole.Display(_roleCode).ToUpperInvariant();
            using var fRole = new Font("Segoe UI Semibold", 7.2f, FontStyle.Bold);
            var roleSize = TextRenderer.MeasureText(roleText, fRole);
            var badgeRect = new RectangleF(textX, 22, Math.Min(textW, roleSize.Width + 10), 15);
            using (var bp = UiPaint.Round(badgeRect, 6f))
            using (var bf = new SolidBrush(Color.FromArgb(35, roleColor)))
                g.FillPath(bf, bp);
            TextRenderer.DrawText(g, roleText, fRole, Rectangle.Round(badgeRect), roleColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // Mũi tên dropdown mảnh bên phải
            float cx = Width - 14f;
            float cy = Height / 2f - 1.5f;
            using var chevPen = new Pen(_hover ? Color.White : UiPaint.TextMuted, 1.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLines(chevPen, new[]
            {
                new PointF(cx - 4f, cy),
                new PointF(cx, cy + 4f),
                new PointF(cx + 4f, cy)
            });
        }
    }
}