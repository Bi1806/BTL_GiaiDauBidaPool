using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace PoolTournament
{
    // Banner đầu trang, cùng phong cách với banner chào mừng ở trang chủ
    [ToolboxItem(false), DesignerCategory("Code")]
    internal sealed class PageHero : BufferedPanel
    {
        private readonly string _title, _desc;
        private readonly IconKind _icon;

        public PageHero(string title, string desc, IconKind icon)
        {
            _title = title;
            _desc = desc;
            _icon = icon;
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(10, 26, 70);
        }

        // Trang Giải đấu: ba bi 8 - 9 - 10
        private void DrawBalls(Graphics g)
        {
            float d = Height * 0.52f, cx = Width - d * 2f - 40, cy = Height / 2f;
            DrawBall(g, cx - d * 0.82f, cy + d * 0.12f, d * 0.8f, Color.FromArgb(244, 196, 72), "9", true);
            DrawBall(g, cx + d * 0.82f, cy + d * 0.12f, d * 0.8f, Color.FromArgb(37, 99, 235), "10", true);
            DrawBall(g, cx, cy, d, Color.FromArgb(22, 22, 28), "8", false);
        }

        private static void DrawBall(Graphics g, float cx, float cy, float d, Color color, string number, bool stripe)
        {
            var r = new RectangleF(cx - d / 2f, cy - d / 2f, d, d);
            using (var shadow = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
                g.FillEllipse(shadow, r.X + 4, r.Bottom - d * 0.12f, d - 8, d * 0.2f);

            using var ball = new GraphicsPath();
            ball.AddEllipse(r);
            var state = g.Save();
            g.SetClip(ball, CombineMode.Intersect);
            using (var baseBrush = new SolidBrush(stripe ? Color.WhiteSmoke : color))
                g.FillRectangle(baseBrush, r);
            if (stripe)
            {
                using var band = new SolidBrush(color);
                g.FillRectangle(band, r.X, r.Y + d * 0.22f, d, d * 0.56f);
            }
            // bóng sáng góc trên trái
            using (var light = new GraphicsPath())
            {
                light.AddEllipse(r.X + d * 0.08f, r.Y + d * 0.04f, d * 0.6f, d * 0.45f);
                using var glow = new PathGradientBrush(light)
                {
                    CenterColor = Color.FromArgb(170, 255, 255, 255),
                    SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) }
                };
                g.FillPath(glow, light);
            }
            g.Restore(state);

            var spot = new RectangleF(cx - d * 0.22f, cy - d * 0.22f, d * 0.44f, d * 0.44f);
            g.FillEllipse(Brushes.White, spot);
            using var font = new Font("Segoe UI", d * 0.2f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(number, font, Brushes.Black, spot, center);
        }

        // Trang Lịch thi đấu: đồng hồ thi đấu
        private void DrawClock(Graphics g)
        {
            float d = Height - 36f;
            var r = new RectangleF(Width - d - 70, 18, d, d);
            float cx = r.X + d / 2f, cy = r.Y + d / 2f;

            using (var halo = new Pen(Color.FromArgb(50, UiPaint.Accent), 12)) g.DrawEllipse(halo, r);
            using (var face = new SolidBrush(Color.FromArgb(10, 24, 62))) g.FillEllipse(face, r);
            using (var rim = new Pen(UiPaint.Accent, 4)) g.DrawEllipse(rim, r);

            for (int i = 0; i < 12; i++)
            {
                double a = i * Math.PI / 6;
                float inner = d * (i % 3 == 0 ? 0.34f : 0.39f), outer = d * 0.43f;
                using var tick = new Pen(i % 3 == 0 ? UiPaint.Gold : UiPaint.TextMuted, i % 3 == 0 ? 3 : 1.5f);
                g.DrawLine(tick, cx + (float)Math.Sin(a) * inner, cy - (float)Math.Cos(a) * inner,
                    cx + (float)Math.Sin(a) * outer, cy - (float)Math.Cos(a) * outer);
            }

            using (var hour = new Pen(Color.White, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(hour, cx, cy, cx - d * 0.19f, cy - d * 0.11f);
            using (var minute = new Pen(UiPaint.Gold, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(minute, cx, cy, cx + d * 0.27f, cy - d * 0.16f);
            using var pin = new SolidBrush(UiPaint.Gold);
            g.FillEllipse(pin, cx - 5, cy - 5, 10, 10);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UiPaint.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using var path = UiPaint.Round(rect, 18);
            using (var bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(18, 44, 112), Color.FromArgb(6, 16, 46), 20f))
                g.FillPath(bg, path);

            var state = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            using (var accent = new SolidBrush(UiPaint.Accent))
                g.FillRectangle(accent, 0, 0, 5, Height);
            g.Restore(state);
            using (var border = new Pen(Color.FromArgb(36, 72, 150)))
                g.DrawPath(border, path);

            var box = new RectangleF(30, (Height - 72) / 2f, 72, 72);
            using (var halo = new GraphicsPath())
            {
                halo.AddEllipse(RectangleF.Inflate(box, 22, 22));
                using var glow = new PathGradientBrush(halo)
                {
                    CenterColor = Color.FromArgb(100, UiPaint.Gold),
                    SurroundColors = new[] { Color.FromArgb(0, UiPaint.Gold) }
                };
                g.FillPath(glow, halo);
            }
            UiPaint.DrawIcon(g, _icon, RectangleF.Inflate(box, -10, -10), UiPaint.Gold);

            // ảnh riêng của từng trang (nếu có trong Assets), không có thì vẽ hình minh họa
            var art = UiAssets.Get(_icon == IconKind.Schedule ? "hero_schedule.png" : "hero_tournament.png");
            if (Width >= 1000)
            {
                if (art != null)
                {
                    float h = Height - 24f, w = Math.Min(h * art.Width / art.Height, Width * 0.45f);
                    UiPaint.DrawImageCover(g, art, new RectangleF(Width - w - 24, 12, w, h), 0.5f);
                }
                else if (_icon == IconKind.Schedule) DrawClock(g);
                else DrawBalls(g);
            }

            using var small = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
            using var big = new Font("Segoe UI", 18f, FontStyle.Bold);
            using var normal = new Font("Segoe UI", 9.5f);
            int top = Math.Max(4, (Height - 140) / 2);
            TextRenderer.DrawText(g, "POOL TOURNAMENT  /  TRUNG TÂM ĐIỀU HÀNH", small, new Point(128, top), Color.FromArgb(140, 185, 255));
            TextRenderer.DrawText(g, _title, big, new Point(126, top + 20), Color.White);
            TextRenderer.DrawText(g, _desc, normal, new Point(128, top + 64), Color.FromArgb(176, 196, 232));
        }
    }
}