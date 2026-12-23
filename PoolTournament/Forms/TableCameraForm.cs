using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public class TableCameraForm : Form
    {
        private class Ball { public float X, Y, Vx, Vy; public Color Color; }

        private class Canvas : Panel
        {
            public Canvas() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        // Bàn được tính theo tọa độ ảo 1000 x 500, khi vẽ mới co giãn
        private const float W = 1000, H = 500, R = 13;

        private readonly Canvas canvas = new Canvas { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 18, 22) };
        private readonly System.Windows.Forms.Timer frameTimer = new System.Windows.Forms.Timer { Interval = 33 };
        private readonly System.Windows.Forms.Timer syncTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        private readonly Random rnd = new Random();
        private readonly Ball[] balls = new Ball[10];

        private TableOverview overview;
        private readonly string tableName;
        private readonly int raceTo;
        private string player1 = "", player2 = "";
        private int score1, score2;
        private bool loading, updating, ended;

        public TableCameraForm(TableOverview overview, int raceTo = 0)
        {
            this.overview = overview;
            this.raceTo = raceTo;
            tableName = overview.Table.TableName ?? "";
            Apply(overview);

            Text = "Camera - " + tableName;
            ClientSize = new Size(1000, 650);
            MinimumSize = new Size(800, 550);
            StartPosition = FormStartPosition.CenterParent;

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(4) };
            var btnScore = new Button { Text = "Cập nhật tỷ số", AutoSize = true };
            btnScore.Click += async (s, e) => await UpdateScoreAsync();
            bar.Controls.Add(btnScore);

            Controls.Add(canvas); // Fill phải được Add trước
            Controls.Add(bar);

            for (int i = 0; i < balls.Length; i++)
            {
                Color[] colors = { Color.White, Color.Gold, Color.RoyalBlue, Color.Red, Color.Purple,
                                   Color.Orange, Color.Green, Color.Maroon, Color.Black, Color.Khaki };
                balls[i] = new Ball { X = 100 + i * 85, Y = 100 + rnd.Next(300), Color = colors[i] };
                Kick(balls[i]);
            }

            canvas.Paint += (s, e) => Render(e.Graphics);
            frameTimer.Tick += (s, e) => { Step(); canvas.Invalidate(); };
            syncTimer.Tick += async (s, e) => await ReloadAsync();
            frameTimer.Start();
            syncTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            frameTimer.Dispose();
            syncTimer.Dispose();
            base.OnFormClosed(e);
        }

        private void Apply(TableOverview latest)
        {
            var match = latest.CurrentMatch;
            ended = match == null; // giữ lại tên và tỷ số cuối cùng
            if (match == null) return;
            overview = latest;
            player1 = match.Player1Name ?? "";
            player2 = match.Player2Name ?? "";
            score1 = match.Score1;
            score2 = match.Score2;
        }

        private async Task ReloadAsync()
        {
            if (loading || updating) return;
            loading = true;
            try
            {
                var all = await TableService.GetTablesOverviewAsync();
                var latest = all.FirstOrDefault(o => o.Table.TableName == tableName);
                if (latest != null && !IsDisposed) Apply(latest);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) Text = "Camera - " + tableName + " (mất đồng bộ: " + ex.Message + ")";
            }
            finally { loading = false; }
        }

        private async Task UpdateScoreAsync()
        {
            if (updating || ended || overview.CurrentMatch == null) return;
            updating = true;
            try
            {
                using var dlg = new UpdateScoreDialog(tableName, overview.CurrentMatch);
                dlg.ShowDialog(this);
                if (dlg.Changed)
                {
                    score1 = dlg.FinalScore1;
                    score2 = dlg.FinalScore2;
                    ended = dlg.Finished;
                }
            }
            finally { updating = false; }
            await ReloadAsync();
        }

        private void Kick(Ball b)
        {
            b.Vx = (float)(rnd.NextDouble() * 10 - 5);
            b.Vy = (float)(rnd.NextDouble() * 10 - 5);
        }

        private void Step()
        {
            bool moving = false;
            foreach (var b in balls)
            {
                b.X += b.Vx; b.Y += b.Vy;
                b.Vx *= 0.99f; b.Vy *= 0.99f;
                if (b.X < R) { b.X = R; b.Vx = Math.Abs(b.Vx); }
                if (b.X > W - R) { b.X = W - R; b.Vx = -Math.Abs(b.Vx); }
                if (b.Y < R) { b.Y = R; b.Vy = Math.Abs(b.Vy); }
                if (b.Y > H - R) { b.Y = H - R; b.Vy = -Math.Abs(b.Vy); }
                if (Math.Abs(b.Vx) + Math.Abs(b.Vy) > 0.2f) moving = true;
            }

            // Va chạm đàn hồi giữa các bi cùng khối lượng
            for (int i = 0; i < balls.Length; i++)
                for (int j = i + 1; j < balls.Length; j++)
                {
                    Ball a = balls[i], b = balls[j];
                    float dx = b.X - a.X, dy = b.Y - a.Y;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d <= 0 || d >= 2 * R) continue;
                    float nx = dx / d, ny = dy / d, push = (2 * R - d) / 2;
                    a.X -= nx * push; a.Y -= ny * push;
                    b.X += nx * push; b.Y += ny * push;
                    float p = (a.Vx - b.Vx) * nx + (a.Vy - b.Vy) * ny;
                    if (p <= 0) continue;
                    a.Vx -= p * nx; a.Vy -= p * ny;
                    b.Vx += p * nx; b.Vy += p * ny;
                }

            if (!moving) Kick(balls[0]); // các bi dừng thì đánh bi trắng tiếp
        }

        private void Render(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cw = canvas.Width, ch = canvas.Height;
            float scale = Math.Min((cw - 80) / W, (ch - 180) / H);
            if (scale <= 0) return;

            var state = g.Save();
            g.TranslateTransform((cw - W * scale) / 2, 50 + (ch - 150 - H * scale) / 2);
            g.ScaleTransform(scale, scale);

            using (var wood = new SolidBrush(Color.FromArgb(100, 60, 30)))
                g.FillRectangle(wood, -30, -30, W + 60, H + 60);
            using (var cloth = new LinearGradientBrush(new RectangleF(0, 0, W, H),
                       Color.FromArgb(20, 130, 90), Color.FromArgb(8, 80, 60), 45f))
                g.FillRectangle(cloth, 0, 0, W, H);

            foreach (float x in new[] { 0f, W / 2, W })
                foreach (float y in new[] { 0f, H })
                    g.FillEllipse(Brushes.Black, x - 22, y - 22, 44, 44);

            foreach (var b in balls)
            {
                using (var brush = new SolidBrush(b.Color))
                    g.FillEllipse(brush, b.X - R, b.Y - R, 2 * R, 2 * R);
                g.FillEllipse(Brushes.WhiteSmoke, b.X - 7, b.Y - 8, 6, 6); // điểm phản sáng
            }
            g.Restore(state);

            using (var big = new Font("Segoe UI", 22, FontStyle.Bold))
            using (var mid = new Font("Segoe UI", 12, FontStyle.Bold))
            using (var center = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                if (DateTime.Now.Millisecond < 600) g.FillEllipse(Brushes.Red, 16, 17, 12, 12);
                g.DrawString("LIVE  |  " + tableName, mid, Brushes.White, 34, 12);
                g.DrawString(DateTime.Now.ToString("HH:mm:ss"), mid, Brushes.White, cw - 100, 12);

                // Bảng điểm kiểu truyền hình
                float top = ch - 90, side = (cw - 200) / 2f;
                var left = new RectangleF(20, top, side - 20, 56);
                var score = new RectangleF(side, top, 200, 56);
                var right = new RectangleF(side + 200, top, side - 20, 56);

                using (var dark = new SolidBrush(Color.FromArgb(225, 15, 30, 60)))
                {
                    g.FillRectangle(dark, left);
                    g.FillRectangle(dark, right);
                }
                g.FillRectangle(Brushes.Gold, score);
                g.DrawString(player1, mid, Brushes.White, left, center);
                g.DrawString(player2, mid, Brushes.White, right, center);
                g.DrawString(score1 + " - " + score2, big, Brushes.Black, score, center);

                string status = ended ? "TRẬN ĐÃ KẾT THÚC"
                    : raceTo <= 0 ? "ĐANG THI ĐẤU"
                    : score1 >= raceTo ? player1 + " THẮNG"
                    : score2 >= raceTo ? player2 + " THẮNG"
                    : "RACE TO " + raceTo;
                g.DrawString(status, mid, Brushes.Gold, new RectangleF(0, top + 60, cw, 26), center);
            }
        }
    }
}