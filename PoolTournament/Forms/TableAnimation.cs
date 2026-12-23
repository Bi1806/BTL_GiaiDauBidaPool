using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace PoolTournament.Forms
{
    // Hoạt họa bi 9: bi trắng đánh lần lượt từ bi 1 đến bi 9, xong thì xếp lại và phá tiếp.
    // Chỉ để trang trí, không liên quan tới tỷ số thật.
    internal class TableAnimation
    {
        public const float W = 1000, H = 500, R = 13;

        private const int SubSteps = 8;            // chia nhỏ mỗi khung hình để bi không xuyên qua nhau
        private const float Drag = 0.0031f;        // ma sát trên mỗi bước nhỏ
        private const float K = SubSteps * Drag;   // tốc độ mất đi trên mỗi đơn vị quãng đường
        private const float StopSpeed = 0.5f;
        private const float MaxSpeed = 60;
        private const float CaptureRadius = 28;
        private const int AimFrames = 24, SinkFrames = 8, PauseFrames = 60;

        private class Ball
        {
            public int Number;                     // 0 = bi trắng
            public float X, Y, Vx, Vy;
            public bool Active = true;
            public int Sink;                       // > 0: đang rớt xuống lỗ
            public PointF Hole;
        }

        private class Shot
        {
            public float Dx, Dy, Speed, Score;
        }

        private enum Phase { Aiming, Rolling, Cleared }

        // Vị trí 6 lỗ và điểm ngắm tương ứng (lùi vào trong một chút)
        private static readonly PointF[] Pockets =
        {
            new PointF(0, 0), new PointF(W / 2, 0), new PointF(W, 0),
            new PointF(0, H), new PointF(W / 2, H), new PointF(W, H)
        };
        private static readonly PointF[] AimPoints =
        {
            new PointF(8, 8), new PointF(W / 2, 4), new PointF(W - 8, 8),
            new PointF(8, H - 8), new PointF(W / 2, H - 4), new PointF(W - 8, H - 8)
        };

        private static readonly Color[] Colors =
        {
            Color.White, Color.Gold, Color.RoyalBlue, Color.Red, Color.Purple,
            Color.Orange, Color.Green, Color.Maroon, Color.Black, Color.Gold
        };

        private readonly Random rnd = new Random();
        private readonly Ball[] balls = new Ball[10];
        private Shot shot = new Shot();
        private Phase phase;
        private bool breaking;
        private int frame;

        public TableAnimation()
        {
            for (int i = 0; i < balls.Length; i++)
                balls[i] = new Ball { Number = i };
            Rack();
        }

        private Ball Cue => balls[0];

        // Bi số nhỏ nhất còn trên bàn
        private Ball? Target => balls.Skip(1).FirstOrDefault(b => b.Active && b.Sink == 0);

        // ----- Xếp bi và phá -----

        private void Rack()
        {
            foreach (var b in balls)
            {
                b.Active = true;
                b.Sink = 0;
                b.Vx = b.Vy = 0;
            }

            // Hình thoi 1-2-3-2-1: bi 1 ở đầu, bi 9 ở giữa, còn lại xáo ngẫu nhiên
            int[] others = Enumerable.Range(2, 7).OrderBy(_ => rnd.Next()).ToArray();
            int[] order = { 1, others[0], others[1], others[2], 9, others[3], others[4], others[5], others[6] };
            int[] rows = { 1, 2, 3, 2, 1 };
            float gap = 2 * R + 0.5f;
            int n = 0;
            for (int row = 0; row < rows.Length; row++)
                for (int k = 0; k < rows[row]; k++)
                {
                    Ball b = balls[order[n++]];
                    b.X = 700 + row * gap * 0.866f;
                    b.Y = H / 2 + (k - (rows[row] - 1) / 2f) * gap;
                }

            // Vị trí, góc và lực phá ngẫu nhiên nên mỗi ván bi văng ra một hình khác nhau
            Cue.X = Between(150, 260);
            Cue.Y = Between(H / 2 - 130, H / 2 + 130);
            float dx = balls[1].X - Cue.X;
            float dy = balls[1].Y + Between(-12, 12) - Cue.Y;
            float len = Length(dx, dy);
            shot = new Shot { Dx = dx / len, Dy = dy / len, Speed = Between(46, MaxSpeed) };

            breaking = true;
            phase = Phase.Aiming;
            frame = 0;
        }

        // ----- Tính đường đánh -----

        private void PlanShot()
        {
            Ball target = Target!;
            Shot? best = FindShot(target, Cue.X, Cue.Y);

            // Bị che hết đường: đặt lại bi trắng (bi trong tay) ở chỗ đánh được
            if (best == null)
            {
                float bestX = 0, bestY = 0;
                for (int i = 0; i < 300; i++)
                {
                    float x = Between(R, W - R), y = Between(R, H - R);
                    if (balls.Skip(1).Any(b => b.Active && Length(b.X - x, b.Y - y) < 2 * R + 2)) continue;

                    Shot? s = FindShot(target, x, y);
                    if (s != null && (best == null || s.Score > best.Score))
                    {
                        best = s;
                        bestX = x;
                        bestY = y;
                    }
                }
                if (best != null)
                {
                    Cue.X = bestX;
                    Cue.Y = bestY;
                }
            }

            // Vẫn không có đường vào lỗ: đánh mạnh vào bi mục tiêu cho bàn đổi thế
            if (best == null)
            {
                float dx = target.X - Cue.X + Between(-10, 10);
                float dy = target.Y - Cue.Y + Between(-10, 10);
                float len = Math.Max(1, Length(dx, dy));
                best = new Shot { Dx = dx / len, Dy = dy / len, Speed = Between(30, 45) };
            }

            shot = best;
            phase = Phase.Aiming;
            frame = 0;
        }

        private Shot? FindShot(Ball target, float cueX, float cueY)
        {
            Shot? best = null;
            foreach (PointF p in AimPoints)
            {
                float px = p.X - target.X, py = p.Y - target.Y;
                float toPocket = Length(px, py);
                if (toPocket < 1) continue;
                px /= toPocket; py /= toPocket;

                // Lỗ giữa không ăn được bi đi quá xiên
                if (p.X == W / 2 && Math.Abs(py) < 0.5f) continue;

                // "Bi ảo": vị trí bi trắng phải tới để đẩy bi mục tiêu đúng hướng lỗ
                float gx = target.X - px * 2 * R, gy = target.Y - py * 2 * R;
                if (gx < R || gx > W - R || gy < R || gy > H - R) continue;

                float cx = gx - cueX, cy = gy - cueY;
                float toGhost = Length(cx, cy);
                if (toGhost < 1) continue;
                cx /= toGhost; cy /= toGhost;

                float cut = cx * px + cy * py;     // cos của góc cắt
                if (cut < 0.35f) continue;

                if (!IsClear(target.X, target.Y, p.X, p.Y, target)) continue;
                if (!IsClear(cueX, cueY, gx, gy, target)) continue;

                float speed = (toPocket * K + 4) / cut + toGhost * K;
                if (speed > MaxSpeed) continue;

                float score = cut / (1 + (toPocket + toGhost) / 1000);
                if (best == null || score > best.Score)
                    best = new Shot { Dx = cx, Dy = cy, Speed = speed, Score = score };
            }
            return best;
        }

        // Đoạn đường (x1,y1)-(x2,y2) có bi nào khác chắn không
        private bool IsClear(float x1, float y1, float x2, float y2, Ball target)
        {
            float dx = x2 - x1, dy = y2 - y1;
            float len2 = dx * dx + dy * dy;
            foreach (var b in balls)
            {
                if (b == Cue || b == target || !b.Active) continue;
                float t = len2 > 0 ? ((b.X - x1) * dx + (b.Y - y1) * dy) / len2 : 0;
                t = Math.Max(0, Math.Min(1, t));
                if (Length(b.X - x1 - t * dx, b.Y - y1 - t * dy) < 2 * R + 0.5f) return false;
            }
            return true;
        }

        // ----- Chuyển động -----

        public void Step()
        {
            frame++;

            foreach (var b in balls)
                if (b.Sink > 0 && --b.Sink == 0)
                    b.Active = false;

            if (phase == Phase.Aiming)
            {
                if (frame < AimFrames) return;
                Cue.Vx = shot.Dx * shot.Speed;
                Cue.Vy = shot.Dy * shot.Speed;
                phase = Phase.Rolling;
                frame = 0;
            }
            else if (phase == Phase.Rolling)
            {
                for (int i = 0; i < SubSteps; i++)
                    Move();

                bool busy = balls.Any(b => b.Active && (b.Sink > 0 || b.Vx != 0 || b.Vy != 0));
                if (busy) return;

                breaking = false;
                if (Target == null)
                {
                    phase = Phase.Cleared;
                    frame = 0;
                }
                else PlanShot();
            }
            else if (frame >= PauseFrames)
            {
                Rack();
            }
        }

        private void Move()
        {
            const float dt = 1f / SubSteps;
            var live = balls.Where(b => b.Active && b.Sink == 0).ToList();

            foreach (var b in live)
            {
                b.X += b.Vx * dt; b.Y += b.Vy * dt;
                b.Vx *= 1 - Drag; b.Vy *= 1 - Drag;
                if (Length(b.Vx, b.Vy) < StopSpeed) b.Vx = b.Vy = 0;
            }

            for (int i = 0; i < live.Count; i++)
                for (int j = i + 1; j < live.Count; j++)
                    Collide(live[i], live[j], dt);

            // Chỉ bi đúng thứ tự mới được rớt lỗ (không tính cú phá)
            Ball? target = Target;
            if (!breaking && target != null)
                foreach (PointF p in Pockets)
                    if (Length(target.X - p.X, target.Y - p.Y) < CaptureRadius)
                    {
                        target.Sink = SinkFrames;
                        target.Hole = p;
                        target.Vx = target.Vy = 0;
                        live.Remove(target);
                        break;
                    }

            foreach (var b in live)
            {
                if (b.X < R) { b.X = R; b.Vx = Math.Abs(b.Vx); }
                if (b.X > W - R) { b.X = W - R; b.Vx = -Math.Abs(b.Vx); }
                if (b.Y < R) { b.Y = R; b.Vy = Math.Abs(b.Vy); }
                if (b.Y > H - R) { b.Y = H - R; b.Vy = -Math.Abs(b.Vy); }
            }
        }

        // Va chạm đàn hồi, lùi về đúng thời điểm chạm để hướng văng chính xác
        private static void Collide(Ball a, Ball b, float dt)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float d2 = dx * dx + dy * dy;
            if (d2 >= 4 * R * R || d2 <= 0) return;

            float ux = b.Vx - a.Vx, uy = b.Vy - a.Vy;
            float u2 = ux * ux + uy * uy;
            float du = dx * ux + dy * uy;

            if (du >= 0 || u2 <= 0)                // không lao vào nhau: chỉ tách ra
            {
                float d = (float)Math.Sqrt(d2);
                float push = (2 * R - d) / 2;
                a.X -= dx / d * push; a.Y -= dy / d * push;
                b.X += dx / d * push; b.Y += dy / d * push;
                return;
            }

            float back = (du + (float)Math.Sqrt(du * du - u2 * (d2 - 4 * R * R))) / u2;
            back = Math.Min(back, dt);
            a.X -= a.Vx * back; a.Y -= a.Vy * back;
            b.X -= b.Vx * back; b.Y -= b.Vy * back;

            float nx = b.X - a.X, ny = b.Y - a.Y;
            float n = Length(nx, ny);
            nx /= n; ny /= n;
            float p = (a.Vx - b.Vx) * nx + (a.Vy - b.Vy) * ny;
            if (p > 0)
            {
                a.Vx -= p * nx; a.Vy -= p * ny;
                b.Vx += p * nx; b.Vy += p * ny;
            }

            a.X += a.Vx * back; a.Y += a.Vy * back;
            b.X += b.Vx * back; b.Y += b.Vy * back;
        }

        // ----- Vẽ (theo tọa độ ảo 1000 x 500) -----

        public void Draw(Graphics g)
        {
            using (var font = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var center = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            })
            {
                foreach (var b in balls)
                    if (b.Active) DrawBall(g, b, font, center);
            }

            if (phase == Phase.Aiming) DrawCueStick(g);
        }

        private void DrawBall(Graphics g, Ball b, Font font, StringFormat center)
        {
            float x = b.X, y = b.Y, r = R;
            if (b.Sink > 0)                        // thu nhỏ dần vào tâm lỗ
            {
                float t = b.Sink / (float)SinkFrames;
                x = b.Hole.X + (x - b.Hole.X) * t;
                y = b.Hole.Y + (y - b.Hole.Y) * t;
                r *= t;
            }

            var rect = new RectangleF(x - r, y - r, 2 * r, 2 * r);
            using (var brush = new SolidBrush(b.Number == 9 ? Color.White : Colors[b.Number]))
                g.FillEllipse(brush, rect);

            if (b.Number == 9)                     // bi 9 là bi sọc
            {
                var state = g.Save();
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(rect);
                    g.SetClip(path, CombineMode.Intersect);
                    using (var stripe = new SolidBrush(Colors[9]))
                        g.FillRectangle(stripe, x - r, y - r * 0.6f, 2 * r, r * 1.2f);
                }
                g.Restore(state);
            }

            if (b.Sink > 0) return;
            if (b.Number > 0)
            {
                g.FillEllipse(Brushes.White, x - 7, y - 7, 14, 14);
                g.DrawString(b.Number.ToString(), font, Brushes.Black, new RectangleF(x - 10, y - 9, 20, 19), center);
            }
            g.FillEllipse(Brushes.WhiteSmoke, x - 8, y - 10, 5, 5); // điểm phản sáng
        }

        private void DrawCueStick(Graphics g)
        {
            // Kéo cơ ra sau rồi thọc tới
            float t = frame / (float)AimFrames;
            float pull = t < 0.75f ? 8 + 40 * (t / 0.75f) : 48 * (1 - t) / 0.25f;
            float tipX = Cue.X - shot.Dx * (R + pull), tipY = Cue.Y - shot.Dy * (R + pull);

            using (var guide = new Pen(Color.FromArgb(90, 255, 255, 255), 2) { DashStyle = DashStyle.Dash })
                g.DrawLine(guide, Cue.X + shot.Dx * R, Cue.Y + shot.Dy * R,
                           Cue.X + shot.Dx * 110, Cue.Y + shot.Dy * 110);

            using (var stick = new Pen(Color.BurlyWood, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(stick, tipX, tipY, tipX - shot.Dx * 260, tipY - shot.Dy * 260);
            using (var tip = new Pen(Color.SteelBlue, 7))
                g.DrawLine(tip, tipX, tipY, tipX - shot.Dx * 6, tipY - shot.Dy * 6);
        }

        private float Between(float min, float max) => min + (float)rnd.NextDouble() * (max - min);

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);
    }
}
