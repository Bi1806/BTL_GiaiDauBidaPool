using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace PoolTournament
{
    internal enum IconKind
    {
        Home, Trophy, Players, Draw, Schedule, Bracket, Table, Stats, Logout, Bell
    }

    // =========================================================
    // NẠP ẢNH TỪ THƯ MỤC Assets (cạnh file .exe). Thiếu ảnh -> trả về null
    //   Assets/trophy.png  : cúp vàng (PNG nền trong suốt)
    //   Assets/banner.png  : ảnh nền bàn bida / bi số 8 cho banner
    // =========================================================
    internal static class UiAssets
    {
        private static readonly Dictionary<string, Image?> Cache = new Dictionary<string, Image?>();

        public static Image? Get(string fileName)
        {
            if (Cache.TryGetValue(fileName, out var cached)) return cached;

            Image? result = null;
            try
            {
                var path = Path.Combine(AppContext.BaseDirectory, "Assets", fileName);
                if (File.Exists(path))
                {
                    using var fs = File.OpenRead(path);
                    using var ms = new MemoryStream();
                    fs.CopyTo(ms);
                    ms.Position = 0;
                    using var tmp = Image.FromStream(ms);
                    result = new Bitmap(tmp);
                }
            }
            catch
            {
                result = null;
            }

            Cache[fileName] = result;
            return result;
        }
    }

    // =========================================================
    // BỘ VẼ DÙNG CHUNG
    // =========================================================
    internal static class UiPaint
    {
        public static readonly Color Bg = Color.FromArgb(6, 13, 36);
        public static readonly Color Card = Color.FromArgb(11, 26, 64);
        public static readonly Color CardHover = Color.FromArgb(16, 38, 92);
        public static readonly Color CardBorder = Color.FromArgb(28, 58, 120);
        public static readonly Color Accent = Color.FromArgb(64, 140, 255);
        public static readonly Color Gold = Color.FromArgb(244, 196, 72);
        public static readonly Color TextMain = Color.FromArgb(240, 246, 255);
        public static readonly Color TextMuted = Color.FromArgb(140, 162, 205);

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            float d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static void FillCard(Graphics g, GraphicsPath path, RectangleF rect, bool hover)
            => FillCard(g, path, rect, hover ? 1f : 0f);

        public static void FillCard(Graphics g, GraphicsPath path, RectangleF rect, float t)
        {
            using (var br = new LinearGradientBrush(rect,
                Lerp(Color.FromArgb(14, 34, 82), Color.FromArgb(22, 50, 118), t),
                Lerp(Color.FromArgb(9, 22, 56), Color.FromArgb(12, 30, 74), t), 90f))
                g.FillPath(br, path);

            using var hl = new Pen(Color.FromArgb(28, 255, 255, 255), 1f);
            g.DrawLine(hl, rect.X + 16, rect.Y + 1f, rect.Right - 16, rect.Y + 1f);
        }

        public static void DrawImageCover(Graphics g, Image img, RectangleF dest, float anchorX)
        {
            float scale = Math.Max(dest.Width / img.Width, dest.Height / img.Height);
            float w = img.Width * scale, h = img.Height * scale;
            float x = dest.X + (dest.Width - w) * anchorX;
            float y = dest.Y + (dest.Height - h) / 2f;

            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var st = g.Save();
            g.SetClip(dest, CombineMode.Intersect);
            g.DrawImage(img, x, y, w, h);
            g.Restore(st);
        }

        // ---------------------------------------------------------
        // ICON VECTOR
        // ---------------------------------------------------------
        public static void DrawIcon(Graphics g, IconKind kind, RectangleF r, Color c)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = r.Width;
            using var pen = new Pen(c, Math.Max(1.6f, s * 0.075f))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var brush = new SolidBrush(c);

            PointF P(float x, float y) => new PointF(r.X + x * s, r.Y + y * s);
            RectangleF R(float x, float y, float w, float h) => new RectangleF(r.X + x * s, r.Y + y * s, w * s, h * s);

            switch (kind)
            {
                case IconKind.Home:
                    g.DrawLines(pen, new[] { P(.10f, .50f), P(.50f, .14f), P(.90f, .50f) });
                    g.DrawLines(pen, new[] { P(.22f, .42f), P(.22f, .86f), P(.78f, .86f), P(.78f, .42f) });
                    g.DrawLines(pen, new[] { P(.42f, .86f), P(.42f, .62f), P(.58f, .62f), P(.58f, .86f) });
                    break;

                case IconKind.Bell:
                    g.DrawArc(pen, R(.24f, .16f, .52f, .52f), 180, 180);
                    g.DrawLines(pen, new[] { P(.24f, .42f), P(.18f, .72f), P(.82f, .72f), P(.76f, .42f) });
                    g.DrawArc(pen, R(.42f, .74f, .16f, .14f), 0, 180);
                    break;

                case IconKind.Trophy:
                    using (var cup = new GraphicsPath())
                    {
                        cup.AddLine(P(.28f, .14f), P(.72f, .14f));
                        cup.AddLine(P(.72f, .14f), P(.72f, .40f));
                        cup.AddArc(R(.28f, .24f, .44f, .32f), 0, 180);
                        cup.CloseFigure();
                        g.DrawPath(pen, cup);
                    }
                    g.DrawArc(pen, R(.08f, .18f, .22f, .22f), 90, 180);
                    g.DrawArc(pen, R(.70f, .18f, .22f, .22f), 270, 180);
                    g.DrawLine(pen, P(.5f, .56f), P(.5f, .74f));
                    g.FillRectangle(brush, R(.32f, .76f, .36f, .10f));
                    break;

                case IconKind.Players:
                    g.DrawEllipse(pen, R(.34f, .14f, .32f, .32f));
                    g.DrawArc(pen, R(.20f, .55f, .60f, .56f), 180, 180);
                    break;

                case IconKind.Draw:
                    g.DrawEllipse(pen, R(.12f, .12f, .76f, .76f));
                    g.FillEllipse(brush, R(.38f, .38f, .24f, .24f));
                    break;

                case IconKind.Schedule:
                    using (var cal = Round(R(.14f, .20f, .72f, .66f), s * .08f))
                        g.DrawPath(pen, cal);
                    g.DrawLine(pen, P(.14f, .38f), P(.86f, .38f));
                    g.DrawLine(pen, P(.32f, .10f), P(.32f, .28f));
                    g.DrawLine(pen, P(.68f, .10f), P(.68f, .28f));
                    foreach (var y in new[] { .52f, .68f })
                        foreach (var x in new[] { .26f, .45f, .64f })
                            g.FillRectangle(brush, R(x, y, .10f, .10f));
                    break;

                case IconKind.Bracket:
                    g.DrawLines(pen, new[] { P(.10f, .22f), P(.36f, .22f), P(.36f, .40f), P(.10f, .40f) });
                    g.DrawLines(pen, new[] { P(.10f, .60f), P(.36f, .60f), P(.36f, .78f), P(.10f, .78f) });
                    g.DrawLines(pen, new[] { P(.36f, .31f), P(.62f, .31f), P(.62f, .69f), P(.36f, .69f) });
                    g.DrawLine(pen, P(.62f, .50f), P(.90f, .50f));
                    break;

                case IconKind.Table:
                    using (var tbl = Round(R(.06f, .26f, .88f, .50f), s * .10f))
                    {
                        using (var fill = new SolidBrush(Color.FromArgb(55, c))) g.FillPath(fill, tbl);
                        g.DrawPath(pen, tbl);
                    }
                    foreach (var (x, y) in new[] { (.14f, .33f), (.78f, .33f), (.14f, .62f), (.78f, .62f) })
                        g.FillEllipse(brush, R(x, y, .08f, .08f));
                    g.FillEllipse(brush, R(.56f, .46f, .10f, .10f));
                    break;

                case IconKind.Stats:
                    g.FillRectangle(brush, R(.16f, .54f, .16f, .32f));
                    g.FillRectangle(brush, R(.42f, .34f, .16f, .52f));
                    g.FillRectangle(brush, R(.68f, .16f, .16f, .70f));
                    g.DrawLine(pen, P(.08f, .92f), P(.92f, .92f));
                    break;

                case IconKind.Logout:
                    g.DrawLines(pen, new[] { P(.42f, .14f), P(.18f, .14f), P(.18f, .86f), P(.42f, .86f) });
                    g.DrawLine(pen, P(.38f, .50f), P(.86f, .50f));
                    g.DrawLines(pen, new[] { P(.66f, .30f), P(.86f, .50f), P(.66f, .70f) });
                    break;
            }

            g.SmoothingMode = oldMode;
        }

        // ---------------------------------------------------------
        // BI BIDA (0 = bi cái, 1-8 bi đặc, 9-15 bi sọc)
        // ---------------------------------------------------------
        private static readonly Color[] BallPalette =
        {
            Color.FromArgb(244, 200, 40), Color.FromArgb(32, 84, 184),
            Color.FromArgb(212, 48, 44),  Color.FromArgb(104, 56, 146),
            Color.FromArgb(238, 118, 30), Color.FromArgb(24, 128, 76),
            Color.FromArgb(128, 34, 38),  Color.FromArgb(24, 24, 24)
        };

        public static void DrawBall(Graphics g, RectangleF r, int number)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                g.FillEllipse(shadow, r.X + r.Width * 0.08f, r.Y + r.Height * 0.12f, r.Width, r.Height);

            var white = Color.FromArgb(246, 246, 240);
            var baseColor = number == 0 ? white : BallPalette[(number - 1) % 8];
            bool stripe = number > 8;

            using var path = new GraphicsPath();
            path.AddEllipse(r);

            var state = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            using (var body = new SolidBrush(stripe || number == 0 ? white : baseColor))
                g.FillRectangle(body, r);
            if (stripe)
            {
                using var band = new SolidBrush(baseColor);
                g.FillRectangle(band, r.X, r.Y + r.Height * 0.24f, r.Width, r.Height * 0.52f);
            }
            g.Restore(state);

            if (number > 0)
            {
                float d = r.Width * 0.44f;
                var c = new RectangleF(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
                using (var wb = new SolidBrush(Color.FromArgb(250, 250, 246))) g.FillEllipse(wb, c);
                if (r.Width >= 18)
                {
                    using var f = new Font("Segoe UI", d * 0.62f, FontStyle.Bold, GraphicsUnit.Pixel);
                    using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    using var tb = new SolidBrush(Color.FromArgb(20, 20, 20));
                    g.DrawString(number.ToString(), f, tb, c, sf);
                }
            }

            using (var pg = new PathGradientBrush(path))
            {
                pg.CenterPoint = new PointF(r.X + r.Width * 0.38f, r.Y + r.Height * 0.32f);
                pg.CenterColor = Color.FromArgb(0, 0, 0, 0);
                pg.SurroundColors = new[] { Color.FromArgb(95, 0, 0, 0) };
                g.FillEllipse(pg, r);
            }
            using (var hb = new SolidBrush(Color.FromArgb(150, 255, 255, 255)))
                g.FillEllipse(hb, r.X + r.Width * 0.22f, r.Y + r.Height * 0.16f, r.Width * 0.22f, r.Height * 0.14f);

            g.SmoothingMode = oldMode;
        }

        // ---------------------------------------------------------
        // BÀN BIDA (nỉ xanh dương) + tam giác bi + gậy
        // ---------------------------------------------------------
        public static void DrawPoolTable(Graphics g, RectangleF t)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
            using (var sp = Round(new RectangleF(t.X + 4, t.Y + 8, t.Width, t.Height), 20))
                g.FillPath(sh, sp);

            using (var wp = Round(t, 20))
            using (var wood = new LinearGradientBrush(t, Color.FromArgb(120, 74, 42), Color.FromArgb(70, 42, 24), 90f))
                g.FillPath(wood, wp);

            var felt = RectangleF.Inflate(t, -16, -16);
            using (var fp = Round(felt, 8))
            {
                using (var fb = new LinearGradientBrush(felt, Color.FromArgb(40, 110, 220), Color.FromArgb(18, 66, 160), 60f))
                    g.FillPath(fb, fp);
                using var edge = new Pen(Color.FromArgb(90, 0, 0, 0), 2f);
                g.DrawPath(edge, fp);
            }

            using (var db = new SolidBrush(Color.FromArgb(225, 205, 170)))
            {
                for (int i = 1; i < 8; i++)
                {
                    if (i == 4) continue;
                    float x = t.X + t.Width * i / 8f;
                    g.FillEllipse(db, x - 2, t.Y + 6, 4, 4);
                    g.FillEllipse(db, x - 2, t.Bottom - 10, 4, 4);
                }
                for (int i = 1; i < 4; i++)
                {
                    float y = t.Y + t.Height * i / 4f;
                    g.FillEllipse(db, t.X + 6, y - 2, 4, 4);
                    g.FillEllipse(db, t.Right - 10, y - 2, 4, 4);
                }
            }

            const float pr = 10f;
            var pockets = new[]
            {
                new PointF(felt.Left + 2, felt.Top + 2),
                new PointF(felt.Left + felt.Width / 2, felt.Top - 1),
                new PointF(felt.Right - 2, felt.Top + 2),
                new PointF(felt.Left + 2, felt.Bottom - 2),
                new PointF(felt.Left + felt.Width / 2, felt.Bottom + 1),
                new PointF(felt.Right - 2, felt.Bottom - 2)
            };
            using (var pb = new SolidBrush(Color.FromArgb(10, 10, 14)))
                foreach (var p in pockets)
                    g.FillEllipse(pb, p.X - pr, p.Y - pr, pr * 2, pr * 2);

            float cy = felt.Top + felt.Height / 2;
            using (var hp = new Pen(Color.FromArgb(50, 255, 255, 255), 1f))
            {
                float x = felt.Left + felt.Width * 0.28f;
                g.DrawLine(hp, x, felt.Top + 8, x, felt.Bottom - 8);
            }

            float br = Math.Min(felt.Height / 18.5f, 10f);
            float ax = felt.Left + felt.Width * 0.64f;
            int[] order = { 1, 9, 2, 10, 8, 3, 11, 4, 13, 5, 6, 14, 7, 15, 12 };
            int k = 0;
            for (int row = 0; row < 5; row++)
            {
                for (int col = 0; col <= row; col++)
                {
                    float x = ax + row * br * 1.78f;
                    float y = cy + (col - row / 2f) * br * 2.04f;
                    DrawBall(g, new RectangleF(x - br, y - br, br * 2, br * 2), order[k++]);
                }
            }

            float cx = felt.Left + felt.Width * 0.20f;
            DrawBall(g, new RectangleF(cx - br, cy - br, br * 2, br * 2), 0);

            var start = new PointF(cx - br - 5, cy + 2);
            var end = new PointF(start.X - 112, start.Y + 30);
            float len = (float)Math.Sqrt(Math.Pow(end.X - start.X, 2) + Math.Pow(end.Y - start.Y, 2));
            float ux = (end.X - start.X) / len, uy = (end.Y - start.Y) / len;
            using (var shadowPen = new Pen(Color.FromArgb(70, 0, 0, 0), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(shadowPen, start.X + 2, start.Y + 4, end.X + 2, end.Y + 4);
            using (var shaft = new Pen(Color.FromArgb(226, 196, 140), 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(shaft, start, end);
            using (var chalk = new Pen(Color.FromArgb(70, 130, 230), 4.5f) { StartCap = LineCap.Flat, EndCap = LineCap.Round })
                g.DrawLine(chalk, start, new PointF(start.X + ux * 10, start.Y + uy * 10));

            g.SmoothingMode = oldMode;
        }
    }

    // =========================================================
    // PANEL CHỐNG GIẬT
    // =========================================================
    [ToolboxItem(false), DesignerCategory("Code")]
    internal class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.UserPaint
                     | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }

    // =========================================================
    // BANNER CHÀO MỪNG
    // =========================================================
    [ToolboxItem(false), DesignerCategory("Code")]
    internal sealed class DashHeroPanel : BufferedPanel
    {
        private string? _displayName;

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string? DisplayName
        {
            get => _displayName;
            set { _displayName = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using var path = UiPaint.Round(rect, 18);

            using (var bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(18, 44, 112), Color.FromArgb(6, 16, 46), 20f))
                g.FillPath(bg, path);

            var state = g.Save();
            g.SetClip(path, CombineMode.Intersect);

            var banner = UiAssets.Get("banner.png");
            bool hasBanner = banner != null && Width >= 800;
            if (hasBanner)
            {
                var region = new RectangleF(Width * 0.40f, 0, Width * 0.60f, Height);
                UiPaint.DrawImageCover(g, banner!, region, 1f);
                var fade = new RectangleF(region.X - 1, 0, region.Width * 0.55f, Height);
                using var fb = new LinearGradientBrush(fade, Color.FromArgb(255, 10, 26, 70), Color.FromArgb(0, 10, 26, 70), 0f);
                g.FillRectangle(fb, fade);
            }
            else
            {
                using var gp = new GraphicsPath();
                gp.AddEllipse(Width - 420, -80, 520, 380);
                using var glow = new PathGradientBrush(gp)
                {
                    CenterColor = Color.FromArgb(90, 50, 130, 255),
                    SurroundColors = new[] { Color.FromArgb(0, 50, 130, 255) }
                };
                g.FillPath(glow, gp);
            }

            using (var accent = new LinearGradientBrush(new Rectangle(0, 0, 5, Height), UiPaint.Accent, Color.FromArgb(40, 90, 200), 90f))
                g.FillRectangle(accent, 0, 0, 5, Height);
            g.Restore(state);

            using (var border = new Pen(Color.FromArgb(36, 72, 150)))
                g.DrawPath(border, path);

            // cúp bên trái
            float textX;
            var trophy = UiAssets.Get("trophy.png");
            if (trophy != null)
            {
                float th = Height - 36;
                float tw = th * trophy.Width / trophy.Height;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(trophy, 24, 18, tw, th);
                textX = 24 + tw + 26;
            }
            else
            {
                var tbox = new RectangleF(28, (Height - 116) / 2f, 116, 116);
                using (var gpath = new GraphicsPath())
                {
                    gpath.AddEllipse(RectangleF.Inflate(tbox, 18, 18));
                    using var gb = new PathGradientBrush(gpath)
                    {
                        CenterColor = Color.FromArgb(110, UiPaint.Gold),
                        SurroundColors = new[] { Color.FromArgb(0, UiPaint.Gold) }
                    };
                    g.FillPath(gb, gpath);
                }
                UiPaint.DrawIcon(g, IconKind.Trophy, RectangleF.Inflate(tbox, -14, -14), UiPaint.Gold);
                textX = 28 + 116 + 28;
            }

            // bàn bida vẽ tay khi chưa có banner.png
            const float tableW = 380f, tableH = 190f;
            bool showTable = !hasBanner && Width >= 1100;
            float tableX = Width - tableW - 36;
            if (showTable)
                UiPaint.DrawPoolTable(g, new RectangleF(tableX, (Height - tableH) / 2f, tableW, tableH));

            float textWidth = showTable ? tableX - textX - 24 : Width - textX - 30;
            if (textWidth < 120) textWidth = 120;

            using var noWrap = new StringFormat(StringFormat.GenericTypographic)
            {
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter
            };
            using var wrap = new StringFormat(StringFormat.GenericTypographic);

            float y = 24f;
            const string eyebrow = "POOL TOURNAMENT  /  TRUNG TÂM ĐIỀU HÀNH";
            using (var f = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold, GraphicsUnit.Point))
            using (var b = new SolidBrush(Color.FromArgb(140, 185, 255)))
            {
                float h = g.MeasureString(eyebrow, f, (int)textWidth, noWrap).Height;
                g.DrawString(eyebrow, f, b, new RectangleF(textX, y, textWidth, h + 4), noWrap);
                y += h + 8f;
            }

            string title = string.IsNullOrWhiteSpace(_displayName)
                ? "Chào mừng đến với Pool Tournament"
                : $"Chào mừng, {_displayName}";
            using (var f = new Font("Segoe UI", 22F, FontStyle.Bold, GraphicsUnit.Point))
            using (var b = new SolidBrush(Color.White))
            {
                float h = g.MeasureString(title, f, (int)textWidth, noWrap).Height;
                g.DrawString(title, f, b, new RectangleF(textX - 1, y, textWidth, h + 6), noWrap);
                y += h + 10f;
            }

            const string desc = "Quản lý giải đấu, cơ thủ, bốc thăm, lịch thi đấu và bàn bida trong một không gian làm việc duy nhất.";
            using (var f = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point))
            using (var b = new SolidBrush(Color.FromArgb(176, 196, 232)))
            {
                float availH = Math.Max(20f, Height - y - 54f);
                g.DrawString(desc, f, b, new RectangleF(textX, y, textWidth, availH), wrap);
            }

            using var pillFont = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
            using var pillBrush = new SolidBrush(Color.FromArgb(200, 222, 255));
            using var pillCenter = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };

            float pillH = Math.Max(28f, g.MeasureString("8-BALL", pillFont, PointF.Empty, pillCenter).Height + 12f);
            float px = textX, py = Height - pillH - 22f;
            foreach (var label in new[] { "8-BALL", "9-BALL", "10-BALL" })
            {
                var size = g.MeasureString(label, pillFont, PointF.Empty, pillCenter);
                var pill = new RectangleF(px, py, size.Width + 26f, pillH);
                using var pp = UiPaint.Round(pill, pillH / 2f);
                using (var fill = new SolidBrush(Color.FromArgb(150, 10, 26, 70))) g.FillPath(fill, pp);
                using (var pen = new Pen(Color.FromArgb(160, 64, 140, 255))) g.DrawPath(pen, pp);
                g.DrawString(label, pillFont, pillBrush, pill, pillCenter);
                px += pill.Width + 10f;
            }
        }
    }

    // =========================================================
    // THẺ THỐNG KÊ (số chạy từ 0 lên giá trị thật)
    // =========================================================
    [ToolboxItem(false), DesignerCategory("Code")]
    internal sealed class DashStatCard : BufferedPanel
    {
        private readonly IconKind _icon;
        private readonly Color _accent;
        private readonly string _caption;
        private readonly string _hint;
        private string _value = "0";

        private readonly System.Windows.Forms.Timer _countTimer = new System.Windows.Forms.Timer { Interval = 16 };
        private readonly Stopwatch _clock = new Stopwatch();
        private double _from, _to;
        private const int CountDurationMs = 800;

        public DashStatCard(IconKind icon, Color accent, string caption, string hint)
        {
            _icon = icon;
            _accent = accent;
            _caption = caption;
            _hint = hint;
            BackColor = UiPaint.Bg;
            _countTimer.Tick += CountTimer_Tick;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Value
        {
            get => _value;
            set { _value = value; Invalidate(); }
        }

        public void AnimateTo(int target)
        {
            _from = int.TryParse(_value.Replace(".", "").Replace(",", ""), out var cur) ? cur : 0;
            _to = target;
            _clock.Restart();
            _countTimer.Start();
        }

        private void CountTimer_Tick(object? sender, EventArgs e)
        {
            double p = Math.Min(1.0, _clock.ElapsedMilliseconds / (double)CountDurationMs);
            double eased = 1 - Math.Pow(1 - p, 3);
            double v = _from + (_to - _from) * eased;
            Value = ((int)Math.Round(v)).ToString("N0", new CultureInfo("vi-VN"));
            if (p >= 1.0)
            {
                _countTimer.Stop();
                _clock.Stop();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _countTimer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using var path = UiPaint.Round(rect, 14);
            UiPaint.FillCard(g, path, rect, 0f);
            using (var border = new Pen(UiPaint.CardBorder)) g.DrawPath(border, path);

            var iconBox = new RectangleF(20, (Height - 56) / 2f, 56, 56);
            using (var ib = new SolidBrush(Color.FromArgb(40, _accent))) g.FillEllipse(ib, iconBox);
            UiPaint.DrawIcon(g, _icon, RectangleF.Inflate(iconBox, -14, -14), _accent);

            float textX = 92f;
            float textW = Math.Max(40f, Width - textX - 14f);

            using var sf = new StringFormat(StringFormat.GenericTypographic)
            {
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter
            };
            using var fVal = new Font("Segoe UI", 20F, FontStyle.Bold, GraphicsUnit.Point);
            using var fCap = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
            using var fHint = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            using var bVal = new SolidBrush(Color.White);
            using var bCap = new SolidBrush(_accent);
            using var bHint = new SolidBrush(UiPaint.TextMuted);

            float hVal = g.MeasureString(_value, fVal, (int)textW, sf).Height;
            float hCap = g.MeasureString(_caption, fCap, (int)textW, sf).Height;
            float hHint = g.MeasureString(_hint, fHint, (int)textW, sf).Height;

            const float gap1 = 3f, gap2 = 2f;
            float totalH = hVal + gap1 + hCap + gap2 + hHint;
            float y = Math.Max(8f, (Height - totalH) / 2f);

            g.DrawString(_value, fVal, bVal, new RectangleF(textX, y, textW, hVal + 2f), sf);
            y += hVal + gap1;
            g.DrawString(_caption, fCap, bCap, new RectangleF(textX, y, textW, hCap + 2f), sf);
            y += hCap + gap2;
            g.DrawString(_hint, fHint, bHint, new RectangleF(textX, y, textW, hHint + 2f), sf);
        }
    }

    // =========================================================
    // THẺ CHỨC NĂNG (hover chuyển màu mượt, icon nâng nhẹ)
    // =========================================================
    [ToolboxItem(false), DesignerCategory("Code")]
    internal sealed class DashModuleCard : BufferedPanel
    {
        private readonly IconKind _icon;
        private readonly Color _accent;
        private readonly string _category;
        private readonly string _title;
        private readonly string _description;
        private readonly string _actionText;
        private readonly Action _onClick;

        private readonly System.Windows.Forms.Timer _anim = new System.Windows.Forms.Timer { Interval = 16 };
        private float _t;
        private bool _hoverTarget;

        public DashModuleCard(IconKind icon, Color accent, string category, string title,
                              string description, Action onClick, string actionText = "MỞ CHỨC NĂNG  →")
        {
            _icon = icon;
            _accent = accent;
            _category = category;
            _title = title;
            _description = description;
            _onClick = onClick;
            _actionText = actionText;
            BackColor = UiPaint.Bg;
            Cursor = Cursors.Hand;

            _anim.Tick += (_, _) =>
            {
                float target = _hoverTarget ? 1f : 0f;
                _t += (target - _t) * 0.3f;
                if (Math.Abs(target - _t) < 0.01f)
                {
                    _t = target;
                    _anim.Stop();
                }
                Invalidate();
            };
        }

        protected override void OnMouseEnter(EventArgs e) { _hoverTarget = true; _anim.Start(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hoverTarget = false; _anim.Start(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            _onClick();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _anim.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float t = _t;
            float lift = 2f * t;

            var rect = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
            using var path = UiPaint.Round(rect, 14);
            UiPaint.FillCard(g, path, rect, t);
            if (t > 0.01f)
            {
                using var glow = new Pen(Color.FromArgb((int)(55 * t), _accent), 4f);
                g.DrawPath(glow, path);
            }
            using (var border = new Pen(UiPaint.Lerp(UiPaint.CardBorder, _accent, t), 1f + 0.5f * t))
                g.DrawPath(border, path);

            var iconBox = new RectangleF(20, 20 - lift, 52, 52);
            using (var ip = UiPaint.Round(iconBox, 14))
            using (var ib = new SolidBrush(Color.FromArgb((int)(42 + 28 * t), _accent)))
                g.FillPath(ib, ip);
            UiPaint.DrawIcon(g, _icon, RectangleF.Inflate(iconBox, -13, -13), _accent);

            using var noWrap = new StringFormat(StringFormat.GenericTypographic)
            {
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter
            };
            using var wrap = new StringFormat(StringFormat.GenericTypographic)
            {
                Trimming = StringTrimming.EllipsisWord
            };

            float titleX = 84f;
            float titleW = Math.Max(40f, Width - titleX - 18f);
            float headerBottom;

            using (var fCat = new Font("Segoe UI Semibold", 8F, FontStyle.Bold, GraphicsUnit.Point))
            using (var fTitle = new Font("Segoe UI Semibold", 13F, FontStyle.Bold, GraphicsUnit.Point))
            using (var bCat = new SolidBrush(_accent))
            using (var bTitle = new SolidBrush(UiPaint.TextMain))
            {
                float hCat = g.MeasureString(_category, fCat, (int)titleW, noWrap).Height;
                float hTitle = g.MeasureString(_title, fTitle, (int)titleW, noWrap).Height;
                float headY = iconBox.Top + Math.Max(0f, (iconBox.Height - (hCat + 3f + hTitle)) / 2f);

                g.DrawString(_category, fCat, bCat, new RectangleF(titleX, headY, titleW, hCat + 2f), noWrap);
                g.DrawString(_title, fTitle, bTitle, new RectangleF(titleX, headY + hCat + 3f, titleW, hTitle + 2f), noWrap);
                headerBottom = Math.Max(iconBox.Bottom, headY + hCat + 3f + hTitle);
            }

            float actionY;
            using (var fAct = new Font("Segoe UI Semibold", 8F, FontStyle.Bold, GraphicsUnit.Point))
            using (var bAct = new SolidBrush(_accent))
            {
                float hAct = g.MeasureString(_actionText, fAct, Width - 40, noWrap).Height;
                actionY = Height - hAct - 14f;
                g.DrawString(_actionText, fAct, bAct, new RectangleF(20 + 5f * t, actionY, Width - 40, hAct + 2f), noWrap);
            }

            float descY = headerBottom + 12f;
            float descH = Math.Max(18f, actionY - descY - 8f);
            using (var fDesc = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point))
            using (var bDesc = new SolidBrush(Color.FromArgb(160, 182, 218)))
                g.DrawString(_description, fDesc, bDesc, new RectangleF(20, descY, Width - 40, descH), wrap);
        }
    }

    // =========================================================
    // QUY TRÌNH TỔ CHỨC GIẢI
    // =========================================================
    [ToolboxItem(false), DesignerCategory("Code")]
    internal sealed class DashProcessPanel : BufferedPanel
    {
        private static readonly (string Title, string Desc)[] Steps =
        {
            ("Tạo giải đấu",   "Thiết lập tên giải, thể thức và thời gian"),
            ("Đăng ký cơ thủ", "Nhập danh sách cơ thủ tham gia"),
            ("Bốc thăm",       "Phân cặp thi đấu ngẫu nhiên, công bằng"),
            ("Xếp lịch",       "Gán bàn đấu và giờ thi đấu cho từng trận"),
            ("Nhánh đấu",      "Cập nhật kết quả và theo dõi thống kê")
        };

        public DashProcessPanel() { BackColor = UiPaint.Bg; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using var path = UiPaint.Round(rect, 14);
            UiPaint.FillCard(g, path, rect, false);
            using (var border = new Pen(UiPaint.CardBorder)) g.DrawPath(border, path);

            using var typo = new StringFormat(StringFormat.GenericTypographic);
            using (var f = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold, GraphicsUnit.Point))
            using (var b = new SolidBrush(UiPaint.TextMain))
                g.DrawString("QUY TRÌNH TỔ CHỨC GIẢI ĐẤU", f, b, 24, 16, typo);

            float left = 24f;
            float stepW = (Width - 48f) / Steps.Length;
            float cy = 66f;
            float firstX = left + stepW / 2f;
            float lastX = left + stepW * (Steps.Length - 0.5f);

            using (var linePen = new Pen(Color.FromArgb(40, 80, 160), 2f))
                g.DrawLine(linePen, firstX, cy, lastX, cy);

            using var numFont = new Font("Segoe UI", 11F, FontStyle.Bold, GraphicsUnit.Point);
            using var titleFont = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold, GraphicsUnit.Point);
            using var descFont = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            using var center = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            using var centerTop = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisWord
            };
            using var whiteBrush = new SolidBrush(UiPaint.TextMain);
            using var mutedBrush = new SolidBrush(UiPaint.TextMuted);

            for (int i = 0; i < Steps.Length; i++)
            {
                float cx = left + stepW * (i + 0.5f);
                var circle = new RectangleF(cx - 18f, cy - 18f, 36f, 36f);
                using (var halo = new SolidBrush(Color.FromArgb(45, UiPaint.Accent)))
                    g.FillEllipse(halo, RectangleF.Inflate(circle, 6f, 6f));
                using (var fill = new LinearGradientBrush(circle, Color.FromArgb(110, 180, 255), Color.FromArgb(40, 110, 230), 90f))
                    g.FillEllipse(fill, circle);
                g.DrawString((i + 1).ToString(), numFont, Brushes.White, circle, center);

                float colX = left + stepW * i + 8f;
                float colW = Math.Max(40f, stepW - 16f);
                float titleY = cy + 28f;
                float titleH = g.MeasureString(Steps[i].Title, titleFont, (int)colW, centerTop).Height;

                g.DrawString(Steps[i].Title, titleFont, whiteBrush, new RectangleF(colX, titleY, colW, titleH + 2f), centerTop);

                float descY = titleY + titleH + 5f;
                float descH = Math.Max(22f, Height - descY - 10f);
                g.DrawString(Steps[i].Desc, descFont, mutedBrush, new RectangleF(colX, descY, colW, descH), centerTop);
            }
        }
    }

    // =========================================================
    // CHUÔNG THÔNG BÁO
    // =========================================================
    [ToolboxItem(false), DesignerCategory("Code")]
    internal sealed class DashBell : BufferedPanel
    {
        private bool _hover;
        private int _count;

        public DashBell()
        {
            Cursor = Cursors.Hand;
            Size = new Size(44, 44);
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Count
        {
            get => _count;
            set { _count = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var circle = new RectangleF(1, 1, Width - 3, Height - 3);
            using (var fill = new SolidBrush(_hover ? UiPaint.CardHover : Color.FromArgb(11, 26, 64)))
                g.FillEllipse(fill, circle);
            using (var pen = new Pen(_hover ? UiPaint.Accent : UiPaint.CardBorder))
                g.DrawEllipse(pen, circle);
            UiPaint.DrawIcon(g, IconKind.Bell, new RectangleF(11, 11, 22, 22), Color.White);

            if (_count > 0)
            {
                var badge = new RectangleF(Width - 19, 0, 18, 18);
                using (var bb = new SolidBrush(Color.FromArgb(232, 64, 64))) g.FillEllipse(bb, badge);
                using var f = new Font("Segoe UI", 7.5F, FontStyle.Bold, GraphicsUnit.Point);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(_count > 9 ? "9+" : _count.ToString(), f, Brushes.White, badge, sf);
            }
        }
    }

    // =========================================================
    // THẺ NGƯỜI DÙNG (avatar + tên + vai trò + mũi tên)
    // =========================================================
    [ToolboxItem(false), DesignerCategory("Code")]
    internal sealed class DashUserChip : BufferedPanel
    {
        private bool _hover;
        private string? _displayName;
        private string? _role;

        public DashUserChip()
        {
            Cursor = Cursors.Hand;
            Size = new Size(250, 48);
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string? DisplayName
        {
            get => _displayName;
            set { _displayName = value; Invalidate(); }
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string? Role
        {
            get => _role;
            set { _role = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = UiPaint.Round(rect, Height / 2f))
            {
                using (var fill = new SolidBrush(_hover ? UiPaint.CardHover : Color.FromArgb(11, 26, 64)))
                    g.FillPath(fill, path);
                using (var pen = new Pen(_hover ? UiPaint.Accent : UiPaint.CardBorder))
                    g.DrawPath(pen, path);
            }

            var avatar = new RectangleF(6, 6, Height - 12, Height - 12);
            using (var ab = new LinearGradientBrush(avatar, Color.FromArgb(70, 130, 255), Color.FromArgb(130, 80, 230), 45f))
                g.FillEllipse(ab, avatar);

            string initial = "?";
            var name = _displayName?.Trim();
            if (!string.IsNullOrEmpty(name))
            {
                var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                initial = char.ToUpper(parts[^1][0]).ToString();
            }
            using (var f = new Font("Segoe UI", 13F, FontStyle.Bold, GraphicsUnit.Point))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(initial, f, Brushes.White, avatar, sf);

            float textX = avatar.Right + 10f;
            float textW = Math.Max(40f, Width - textX - 34f);
            string displayName = string.IsNullOrWhiteSpace(_displayName) ? "Khách" : _displayName;
            string displayRole = string.IsNullOrWhiteSpace(_role) ? "Người dùng" : _role;

            using var trim = new StringFormat(StringFormat.GenericTypographic)
            {
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter
            };
            using var fName = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold, GraphicsUnit.Point);
            using var fRole = new Font("Segoe UI", 8F, FontStyle.Regular, GraphicsUnit.Point);
            using var bRole = new SolidBrush(UiPaint.TextMuted);

            float hName = g.MeasureString(displayName, fName, (int)textW, trim).Height;
            float hRole = g.MeasureString(displayRole, fRole, (int)textW, trim).Height;
            float y = Math.Max(4f, (Height - (hName + 2f + hRole)) / 2f);

            g.DrawString(displayName, fName, Brushes.White, new RectangleF(textX, y, textW, hName + 2f), trim);
            g.DrawString(displayRole, fRole, bRole, new RectangleF(textX, y + hName + 2f, textW, hRole + 2f), trim);

            // mũi tên xổ xuống
            using var cp = new Pen(Color.FromArgb(200, 215, 240), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float ax = Width - 22, ay = Height / 2f - 2;
            g.DrawLines(cp, new[] { new PointF(ax - 5, ay), new PointF(ax, ay + 5), new PointF(ax + 5, ay) });
        }
    }
}