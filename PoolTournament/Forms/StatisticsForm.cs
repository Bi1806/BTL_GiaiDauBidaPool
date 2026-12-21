using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    // =========================================================================
    // TRANG THỐNG KÊ GIẢI ĐẤU & PHÂN TÍCH CƠ THỦ
    //   1. Thống kê chỉ số tổng quan giải đấu (quy mô, tiến độ, số ván, kịch tính)
    //   2. Đánh giá mức độ khắc nghiệt giải đấu dựa trên số cơ thủ tham gia & dữ liệu thực tế
    //   3. Đánh giá & xếp hạng Top 3 cơ thủ đang có phong độ cao nhất giải (icon vector GDI+)
    //   4. Bảng chỉ số toàn bộ cơ thủ + Phân tích chi tiết % chiến thắng của từng cơ thủ
    //   5. Chế độ Xem trước (Preview) văn bản chuẩn CHXHCN Việt Nam & Xuất PDF / Excel
    // =========================================================================
    public partial class StatisticsForm : Form
    {
        // Bảng màu Midnight Navy đồng bộ tuyệt đối với MainForm, PlayerForm & DrawForm
        private static readonly Color BgMain = UiPaint.Bg;
        private static readonly Color BgCard = UiPaint.Card;
        private static readonly Color BgSubCard = Color.FromArgb(14, 32, 74);
        private static readonly Color BgInput = Color.FromArgb(13, 27, 62);
        private static readonly Color BgInputFocus = Color.FromArgb(17, 36, 80);
        private static readonly Color BgGridHead = Color.FromArgb(18, 42, 98);
        private static readonly Color BorderCard = UiPaint.CardBorder;
        private static readonly Color BorderInput = Color.FromArgb(36, 68, 134);
        private static readonly Color AccentGold = UiPaint.Gold;
        private static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color AccentCyan = Color.FromArgb(56, 189, 248);
        private static readonly Color AccentGreen = Color.FromArgb(52, 211, 153);
        private static readonly Color AccentAmber = Color.FromArgb(251, 191, 36);
        private static readonly Color AccentOrange = Color.FromArgb(249, 115, 22);
        private static readonly Color AccentRed = Color.FromArgb(248, 113, 113);
        private static readonly Color AccentSilver = Color.FromArgb(203, 213, 225);
        private static readonly Color AccentBronze = Color.FromArgb(217, 146, 85);
        private static readonly Color TextMain = UiPaint.TextMain;
        private static readonly Color TextMuted = UiPaint.TextMuted;
        private static readonly Color RowAlt = Color.FromArgb(14, 31, 74);
        private static readonly Color RowSel = Color.FromArgb(37, 99, 235);
        private static readonly Color RowSelSoft = Color.FromArgb(26, 58, 126);

        private static readonly Font BoldGridFont = new("Segoe UI Semibold", 9F, FontStyle.Bold);
        private static readonly float DpiScale = ReadDpiScale();

        private static float ReadDpiScale()
        {
            try
            {
                using var g = Graphics.FromHwnd(IntPtr.Zero);
                return Math.Max(1f, g.DpiX / 96f);
            }
            catch
            {
                return 1f;
            }
        }

        private static int S(int px) => (int)Math.Round(px * DpiScale);

        private static Supabase.Client Db =>
            SupabaseClient.Instance
            ?? throw new InvalidOperationException("Supabase chưa được khởi tạo.");

        // =========================================================================
        // MODEL DỮ LIỆU THỐNG KÊ
        // =========================================================================
        private enum FormTier
        {
            Unplayed,
            Champion,
            Dominant,
            Stable,
            Good,
            FindingRhythm,
            NeedsWork
        }

        private sealed class TournamentChoice
        {
            public TournamentModel Model { get; }
            public TournamentChoice(TournamentModel m) { Model = m; }
            public override string ToString() => $"{Model.Title}  •  {StatusText(Model.Status)}";
        }

        private sealed class PlayerMatchRecord
        {
            public int MatchNumber { get; set; }
            public string RoundText { get; set; } = "";
            public bool IsKnockout { get; set; }
            public int KnockoutSize { get; set; }
            public string OpponentName { get; set; } = "";
            public int MyScore { get; set; }
            public int OppScore { get; set; }
            public bool IsBye { get; set; }
            public bool IsCompleted { get; set; }
            public bool IsOngoing { get; set; }
            public bool IsWon { get; set; }
            public string TableName { get; set; } = "—";
            public string StatusLabel { get; set; } = "";
        }

        private sealed class PlayerTournamentStats
        {
            public PlayerModel Player { get; set; } = null!;
            public int FormRank { get; set; }
            public string StageSummary { get; set; } = "Đã đăng ký";
            public string GroupRankText { get; set; } = "—";
            public int? GroupRank { get; set; }
            public int GroupPoints { get; set; }

            public int TotalAssignedMatches { get; set; }
            public int Played { get; set; }
            public int Won { get; set; }
            public int Lost { get; set; }
            public int Ongoing { get; set; }
            public int Pending { get; set; }
            public int ByeCount { get; set; }

            public int GroupPlayed { get; set; }
            public int GroupWon { get; set; }
            public int KoPlayed { get; set; }
            public int KoWon { get; set; }

            public int RacksWon { get; set; }
            public int RacksLost { get; set; }
            public int RackDiff => RacksWon - RacksLost;
            public double AvgRacksFor => Played > 0 ? (double)RacksWon / Played : 0;
            public double AvgRacksAgainst => Played > 0 ? (double)RacksLost / Played : 0;

            public double WinRate => Played > 0 ? (double)Won * 100.0 / Played : 0;
            public double RackWinRate => (RacksWon + RacksLost) > 0 ? (double)RacksWon * 100.0 / (RacksWon + RacksLost) : 0;
            public double GroupWinRate => GroupPlayed > 0 ? (double)GroupWon * 100.0 / GroupPlayed : 0;
            public double KoWinRate => KoPlayed > 0 ? (double)KoWon * 100.0 / KoPlayed : 0;

            public int CurrentWinStreak { get; set; }
            public int BestWinStreak { get; set; }
            public int HillHillPlayed { get; set; }
            public int HillHillWon { get; set; }
            public int DominantWins { get; set; }
            public bool IsChampion { get; set; }
            public bool IsRunnerUp { get; set; }

            public List<bool> RecentResults { get; set; } = new();
            public List<PlayerMatchRecord> MatchHistory { get; set; } = new();

            public double FormScore { get; set; } // 0..100
            public FormTier Tier { get; set; } = FormTier.Unplayed;
            public string FormBadge { get; set; } = "Chưa thi đấu";
            public string AnalysisComment { get; set; } = "";
        }

        private sealed class TournamentSeverityReport
        {
            public int ParticipantCount { get; set; }
            public int MaxParticipants { get; set; }
            public double FillRate { get; set; }
            public int TotalMatches { get; set; }
            public int CompletedMatches { get; set; }
            public int OngoingMatches { get; set; }
            public int PendingMatches { get; set; }
            public int TotalRacks { get; set; }
            public double AvgRacksPerMatch { get; set; }
            public int HillHillMatches { get; set; }
            public int DominantMatches { get; set; }
            public double ProRatio { get; set; }
            public int MinWinsToChampion { get; set; }
            public double BaseChampionChance { get; set; }
            public string FormatName { get; set; } = "Chưa bốc thăm";
            public string ChampionName { get; set; } = "";

            public int SeverityScore { get; set; } // 0..100
            public string SeverityLevel { get; set; } = "Chưa đủ dữ liệu";
            public Color SeverityColor { get; set; } = AccentCyan;
            public string SeverityDescription { get; set; } = "";
        }

        private sealed class ReportDocumentMeta
        {
            public string IssuingAuthority { get; set; } = "BAN TỔ CHỨC GIẢI ĐẤU BIDA POOL";
            public string SubUnit { get; set; } = "HỆ THỐNG QUẢN LÝ GIẢI ĐẤU BIDA POOL";
            public string DocumentNumber { get; set; } = $"01/BC-BTC-{DateTime.Now:yyyy}";
            public string Locality { get; set; } = "TP. Hồ Chí Minh";
            public DateTime ReportDate { get; set; } = DateTime.Now;
            public string PreparedBy { get; set; } = "Ban Tổ chức giải đấu";
            public string PreparedRole { get; set; } = "Đại diện Ban Tổ chức";
            public string DataSource { get; set; } = "Cơ sở dữ liệu Hệ thống Quản lý Giải đấu Bida Pool (Supabase Cloud)";
            public string SourceTables { get; set; } = "tournaments, tournament_participants, players, matches, groups, pool_tables";
            public string ExportTimestamp { get; set; } = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
        }

        // =========================================================================
        // CUSTOM CONTROLS GDI+ ĐỒNG BỘ TÔNG TỐI
        // =========================================================================
        private static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void EnableDoubleBuffer(Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(c, true, null);
        }

        // Vẽ biểu tượng vector GDI+ sắc nét cho từng mức phong độ (thay thế hoàn toàn emoji bị lỗi ô vuông)
        private static void DrawFormTierIcon(Graphics g, FormTier tier, RectangleF box, Color color)
        {
            float cx = box.X + box.Width / 2f;
            float cy = box.Y + box.Height / 2f;
            float r = Math.Min(box.Width, box.Height) / 2f;

            using var pen = new Pen(color, 1.55f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var brush = new SolidBrush(color);

            switch (tier)
            {
                case FormTier.Champion:
                    {
                        PointF[] crown =
                        {
                            new(box.X + box.Width * 0.12f, box.Bottom - box.Height * 0.22f),
                            new(box.X + box.Width * 0.16f, box.Y + box.Height * 0.30f),
                            new(cx - r * 0.35f, cy + r * 0.05f),
                            new(cx, box.Y + box.Height * 0.14f),
                            new(cx + r * 0.35f, cy + r * 0.05f),
                            new(box.Right - box.Width * 0.16f, box.Y + box.Height * 0.30f),
                            new(box.Right - box.Width * 0.12f, box.Bottom - box.Height * 0.22f)
                        };
                        g.FillPolygon(brush, crown);
                        break;
                    }
                case FormTier.Dominant:
                    {
                        using var path = new GraphicsPath();
                        path.AddBezier(
                            cx, box.Y + 0.5f,
                            box.Right + r * 0.15f, cy + r * 0.15f,
                            box.Right - r * 0.15f, box.Bottom,
                            cx, box.Bottom - 0.5f);
                        path.AddBezier(
                            cx, box.Bottom - 0.5f,
                            box.X + r * 0.15f, box.Bottom,
                            box.X - r * 0.15f, cy + r * 0.15f,
                            cx, box.Y + 0.5f);
                        g.FillPath(brush, path);

                        using var coreBrush = new SolidBrush(BgSubCard);
                        g.FillEllipse(coreBrush, cx - r * 0.24f, cy + r * 0.08f, r * 0.48f, r * 0.52f);
                        break;
                    }
                case FormTier.Stable:
                    {
                        PointF[] bolt =
                        {
                            new(cx + r * 0.15f, box.Y + 0.5f),
                            new(box.X + box.Width * 0.22f, cy + r * 0.08f),
                            new(cx + r * 0.04f, cy + r * 0.08f),
                            new(cx - r * 0.18f, box.Bottom - 0.5f),
                            new(box.Right - box.Width * 0.20f, cy - r * 0.08f),
                            new(cx - r * 0.04f, cy - r * 0.08f)
                        };
                        g.FillPolygon(brush, bolt);
                        break;
                    }
                case FormTier.Good:
                    {
                        g.DrawLines(pen, new[]
                        {
                            new PointF(box.X + 1f, box.Bottom - 2f),
                            new PointF(cx - r * 0.15f, cy + r * 0.12f),
                            new PointF(cx + r * 0.15f, cy + r * 0.35f),
                            new PointF(box.Right - 1.5f, box.Y + 2f)
                        });
                        g.DrawLines(pen, new[]
                        {
                            new PointF(box.Right - r * 0.65f, box.Y + 2f),
                            new PointF(box.Right - 1.5f, box.Y + 2f),
                            new PointF(box.Right - 1.5f, box.Y + r * 0.65f)
                        });
                        break;
                    }
                case FormTier.FindingRhythm:
                    {
                        g.DrawLine(pen, cx, box.Y + 1.5f, cx, box.Bottom - 1.5f);
                        g.DrawLine(pen, cx - r * 0.45f, box.Bottom - 1.5f, cx + r * 0.45f, box.Bottom - 1.5f);
                        g.DrawLine(pen, box.X + 1.5f, box.Y + r * 0.55f, box.Right - 1.5f, box.Y + r * 0.55f);
                        g.DrawLine(pen, box.X + 2.2f, box.Y + r * 0.55f, box.X + 2.2f, cy + r * 0.28f);
                        g.DrawLine(pen, box.Right - 2.2f, box.Y + r * 0.55f, box.Right - 2.2f, cy + r * 0.28f);
                        g.DrawArc(pen, box.X + 0.5f, cy + r * 0.02f, r * 0.65f, r * 0.48f, 0, 180);
                        g.DrawArc(pen, box.Right - r * 0.72f, cy + r * 0.02f, r * 0.65f, r * 0.48f, 0, 180);
                        break;
                    }
                case FormTier.NeedsWork:
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            double ang = k * Math.PI / 3.0;
                            float dx = (float)(Math.Cos(ang) * (r - 1f));
                            float dy = (float)(Math.Sin(ang) * (r - 1f));
                            g.DrawLine(pen, cx - dx, cy - dy, cx + dx, cy + dy);
                        }
                        g.FillEllipse(brush, cx - 1.8f, cy - 1.8f, 3.6f, 3.6f);
                        break;
                    }
                default:
                    {
                        g.DrawEllipse(pen, cx - r * 0.45f, cy - r * 0.45f, r * 0.9f, r * 0.9f);
                        break;
                    }
            }
        }

        private static Color GetFormTierColor(FormTier tier) => tier switch
        {
            FormTier.Champion => AccentGold,
            FormTier.Dominant => AccentOrange,
            FormTier.Stable => AccentCyan,
            FormTier.Good => AccentGreen,
            FormTier.FindingRhythm => AccentAmber,
            FormTier.NeedsWork => AccentRed,
            _ => TextMuted
        };

        private sealed class DarkComboBox : ComboBox
        {
            private const int WM_PAINT = 0x000F;
            private bool _hover;

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public string Placeholder { get; set; } = "Chọn giải đấu...";

            public DarkComboBox()
            {
                DropDownStyle = ComboBoxStyle.DropDownList;
                FlatStyle = FlatStyle.Flat;
                DrawMode = DrawMode.OwnerDrawFixed;
                BackColor = BgInput;
                ForeColor = TextMain;
                Font = new Font("Segoe UI", 9.5F);
                ItemHeight = S(26);
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool inList = (e.State & DrawItemState.ComboBoxEdit) == 0;
                bool selected = inList && (e.State & DrawItemState.Selected) != 0;

                using (var bg = new SolidBrush(selected ? AccentBlue : BgInput))
                    e.Graphics.FillRectangle(bg, e.Bounds);

                string text = GetItemText(Items[e.Index]) ?? "";
                var bounds = new Rectangle(e.Bounds.X + S(10), e.Bounds.Y, Math.Max(10, e.Bounds.Width - S(16)), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, Font, bounds, selected ? Color.White : TextMain,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == WM_PAINT)
                {
                    using var g = Graphics.FromHwnd(Handle);
                    g.SmoothingMode = SmoothingMode.AntiAlias;

                    Color parentBg = Parent?.BackColor ?? BgCard;
                    using (var clear = new SolidBrush(parentBg))
                        g.FillRectangle(clear, 0, 0, Width, Height);

                    bool active = Focused || DroppedDown;
                    var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                    using var path = RoundRect(rect, 7f);
                    using (var fill = new SolidBrush(active ? BgInputFocus : BgInput))
                        g.FillPath(fill, path);

                    Color border = active ? AccentCyan : (_hover ? Color.FromArgb(64, 140, 255) : BorderInput);
                    using (var pen = new Pen(border, 1f))
                        g.DrawPath(pen, path);

                    bool hasVal = SelectedIndex >= 0 && SelectedItem != null;
                    string text = hasVal ? (GetItemText(SelectedItem) ?? "") : Placeholder;
                    var textRect = new Rectangle(S(10), 0, Math.Max(10, Width - S(34)), Height);
                    TextRenderer.DrawText(g, text, Font, textRect, hasVal ? TextMain : TextMuted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

                    float ax = Width - S(15);
                    float ay = Height / 2f - 2f;
                    using var ap = new Pen(active || _hover ? TextMain : TextMuted, 1.6f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round
                    };
                    g.DrawLines(ap, new[]
                    {
                        new PointF(ax - 4f, ay),
                        new PointF(ax, ay + 4f),
                        new PointF(ax + 4f, ay)
                    });
                }
            }
        }

        private sealed class DarkSearchBox : Panel
        {
            private readonly TextBox _tb;
            private readonly bool _showIcon;
            private bool _focused;

            public DarkSearchBox(TextBox tb, bool showIcon = true)
            {
                _tb = tb;
                _showIcon = showIcon;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = BgCard;
                Cursor = Cursors.IBeam;

                _tb.BorderStyle = BorderStyle.None;
                _tb.BackColor = BgInput;
                _tb.ForeColor = TextMain;
                _tb.Font = new Font("Segoe UI", 9F);
                _tb.Enter += (_, _) => { _focused = true; _tb.BackColor = BgInputFocus; Invalidate(); };
                _tb.Leave += (_, _) => { _focused = false; _tb.BackColor = BgInput; Invalidate(); };

                Controls.Add(_tb);
                Click += (_, _) => _tb.Focus();
                Resize += (_, _) => PositionInner();
                Layout += (_, _) => PositionInner();
            }

            private void PositionInner()
            {
                int leftPad = _showIcon ? S(28) : S(10);
                int rightPad = S(10);
                int w = Math.Max(20, Width - leftPad - rightPad);
                int y = Math.Max(2, (Height - _tb.Height) / 2);
                _tb.SetBounds(leftPad, y, w, _tb.Height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var clear = new SolidBrush(Parent?.BackColor ?? BgCard))
                    g.FillRectangle(clear, ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using var path = RoundRect(rect, 6f);
                using (var fill = new SolidBrush(_focused ? BgInputFocus : BgInput))
                    g.FillPath(fill, path);
                using (var pen = new Pen(_focused ? AccentCyan : BorderInput, 1f))
                    g.DrawPath(pen, path);

                if (_showIcon)
                {
                    float cy = Height / 2f;
                    using var p = new Pen(_focused ? AccentCyan : TextMuted, 1.5f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    };
                    g.DrawEllipse(p, S(9), cy - 5.5f, 9f, 9f);
                    g.DrawLine(p, S(9) + 7.5f, cy + 2f, S(9) + 11.5f, cy + 6f);
                }
            }
        }

        private sealed class KpiCard : BufferedPanel
        {
            private readonly IconKind _icon;
            private Color _accent;
            private readonly string _caption;
            private string _value = "—";
            private string _sub = "";

            public KpiCard(IconKind icon, Color accent, string caption)
            {
                _icon = icon;
                _accent = accent;
                _caption = caption;
                BackColor = BgMain;
            }

            public void Set(string value, string sub, Color? accentOverride = null)
            {
                _value = value;
                _sub = sub;
                if (accentOverride.HasValue) _accent = accentOverride.Value;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                using (var clear = new SolidBrush(BgMain))
                    g.FillRectangle(clear, ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                if (rect.Width < 30 || rect.Height < 30) return;

                using var path = RoundRect(rect, 12f);
                UiPaint.FillCard(g, path, rect, 0f);
                using (var border = new Pen(BorderCard, 1f))
                    g.DrawPath(border, path);

                var state = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (var topBar = new SolidBrush(_accent))
                    g.FillRectangle(topBar, 0, 0, Width, 3f);
                g.Restore(state);

                float iconSize = S(44);
                var iconBox = new RectangleF(S(14), (Height - iconSize) / 2f + 1f, iconSize, iconSize);
                using (var ib = new SolidBrush(Color.FromArgb(36, _accent)))
                    g.FillEllipse(ib, iconBox);
                UiPaint.DrawIcon(g, _icon, RectangleF.Inflate(iconBox, -S(11), -S(11)), _accent);

                float tx = iconBox.Right + S(12);
                float tw = Math.Max(40f, Width - tx - S(10));

                using var sf = new StringFormat(StringFormat.GenericTypographic)
                {
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                };
                using var fCap = new Font("Segoe UI Semibold", 8F, FontStyle.Bold, GraphicsUnit.Point);
                using var fVal = new Font("Segoe UI", 14.5F, FontStyle.Bold, GraphicsUnit.Point);
                using var fSub = new Font("Segoe UI", 8.2F, FontStyle.Regular, GraphicsUnit.Point);
                using var bCap = new SolidBrush(_accent);
                using var bVal = new SolidBrush(Color.White);
                using var bSub = new SolidBrush(TextMuted);

                float hCap = g.MeasureString(_caption, fCap, (int)tw, sf).Height;
                float hVal = g.MeasureString(_value, fVal, (int)tw, sf).Height;
                float hSub = g.MeasureString(_sub.Length == 0 ? " " : _sub, fSub, (int)tw, sf).Height;
                float y = Math.Max(8f, (Height - (hCap + 2f + hVal + 2f + hSub)) / 2f + 1f);

                g.DrawString(_caption, fCap, bCap, new RectangleF(tx, y, tw, hCap + 2f), sf);
                y += hCap + 2f;
                g.DrawString(_value, fVal, bVal, new RectangleF(tx, y, tw, hVal + 2f), sf);
                y += hVal + 2f;
                g.DrawString(_sub, fSub, bSub, new RectangleF(tx, y, tw, hSub + 2f), sf);
            }
        }

        // Thẻ đánh giá Mức độ khắc nghiệt giải đấu dựa trên số cơ thủ tham gia
        private sealed class SeverityGaugePanel : BufferedPanel
        {
            private TournamentSeverityReport? _report;

            public SeverityGaugePanel()
            {
                BackColor = BgMain;
            }

            public void SetReport(TournamentSeverityReport? report)
            {
                _report = report;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                using (var clear = new SolidBrush(BgMain))
                    g.FillRectangle(clear, ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                if (rect.Width < 100 || rect.Height < 80) return;

                using var path = RoundRect(rect, 12f);
                using (var fill = new SolidBrush(BgCard)) g.FillPath(fill, path);
                using (var border = new Pen(BorderCard, 1f)) g.DrawPath(border, path);

                int pad = S(16);
                using var fHead = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold, GraphicsUnit.Point);
                using var fBig = new Font("Segoe UI", 13F, FontStyle.Bold, GraphicsUnit.Point);
                using var fNorm = new Font("Segoe UI", 8.8F, FontStyle.Regular, GraphicsUnit.Point);
                using var fSmall = new Font("Segoe UI Semibold", 8.2F, FontStyle.Bold, GraphicsUnit.Point);
                using var bGold = new SolidBrush(AccentGold);
                using var bWhite = new SolidBrush(Color.White);
                using var bMuted = new SolidBrush(TextMuted);

                g.DrawString("●  ĐÁNH GIÁ MỨC ĐỘ KHẮC NGHIỆT GIẢI ĐẤU (DỰA TRÊN SỐ CƠ THỦ THAM GIA)",
                    fHead, bGold, pad, S(12));

                using (var sep = new Pen(BorderCard, 1f))
                    g.DrawLine(sep, pad, S(38), Width - pad, S(38));

                if (_report == null)
                {
                    g.DrawString("Chọn một giải đấu để xem phân tích mức độ khắc nghiệt.", fNorm, bMuted, pad, S(54));
                    return;
                }

                float leftW = Math.Max(S(260), (Width - pad * 2) * 0.48f);
                float y = S(48);

                using (var bLevel = new SolidBrush(_report.SeverityColor))
                    g.DrawString($"{_report.SeverityLevel.ToUpperInvariant()}  ({_report.SeverityScore}/100 điểm)", fBig, bLevel, pad, y);

                y += S(28);
                var barRect = new RectangleF(pad, y, leftW - S(16), S(14));
                using (var barBg = RoundRect(barRect, 7f))
                using (var brBg = new SolidBrush(BgInput))
                    g.FillPath(brBg, barBg);

                float fillW = Math.Max(S(14), barRect.Width * Math.Clamp(_report.SeverityScore, 0, 100) / 100f);
                var fillRect = new RectangleF(barRect.X, barRect.Y, fillW, barRect.Height);
                using (var barFill = RoundRect(fillRect, 7f))
                using (var brGrad = new LinearGradientBrush(barRect, AccentGreen, _report.SeverityColor, 0f))
                    g.FillPath(brGrad, barFill);

                y += S(19);
                using var fTick = new Font("Segoe UI", 7.4F, FontStyle.Regular, GraphicsUnit.Point);
                string[] ticks = { "Nhẹ (<8)", "TB (8-15)", "Căng (16-23)", "Khắc nghiệt (24-31)", "Siêu (≥32)" };
                float tickW = barRect.Width / ticks.Length;
                for (int i = 0; i < ticks.Length; i++)
                {
                    using var sfT = new StringFormat
                    {
                        Alignment = i == 0 ? StringAlignment.Near : (i == ticks.Length - 1 ? StringAlignment.Far : StringAlignment.Center),
                        FormatFlags = StringFormatFlags.NoWrap
                    };
                    g.DrawString(ticks[i], fTick, bMuted, new RectangleF(barRect.X + i * tickW, y, tickW, S(16)), sfT);
                }

                y += S(20);
                g.DrawString(_report.SeverityDescription, fNorm, bWhite,
                    new RectangleF(pad, y, leftW - S(12), Height - y - S(10)));

                float rightX = pad + leftW + S(8);
                float rightW = Width - rightX - pad;
                if (rightW < S(180)) return;

                int cols = 2, rows = 2;
                float gap = S(8);
                float cellW = (rightW - gap) / cols;
                float cellH = (Height - S(50) - S(14) - gap) / rows;

                var metrics = new[]
                {
                    ("QUY MÔ THAM GIA", $"{_report.ParticipantCount}/{_report.MaxParticipants} cơ thủ", $"Lấp đầy {_report.FillRate:0.#}% • {_report.FormatName}", AccentCyan),
                    ("XÁC SUẤT VÔ ĐỊCH LÝ THUYẾT", _report.ParticipantCount > 0 ? $"{_report.BaseChampionChance:0.0}%" : "—", $"Tối thiểu ~{_report.MinWinsToChampion} trận thắng để đăng quang", AccentGold),
                    ("MẬT ĐỘ CƠ THỦ TRÌNH ĐỘ CAO", $"{_report.ProRatio:0.#}%", "Tỉ lệ cơ thủ Chuyên nghiệp / Hạng A-B", AccentOrange),
                    ("ĐỘ KỊCH TÍNH TRẬN ĐẤU", $"{_report.HillHillMatches} trận Hill-Hill", $"Áp đảo: {_report.DominantMatches} trận • TB {_report.AvgRacksPerMatch:0.0} ván/trận", AccentRed)
                };

                for (int i = 0; i < metrics.Length; i++)
                {
                    int r = i / cols, c = i % cols;
                    var box = new RectangleF(rightX + c * (cellW + gap), S(48) + r * (cellH + gap), cellW, cellH);
                    using var bp = RoundRect(box, 8f);
                    using (var bFill = new SolidBrush(BgSubCard)) g.FillPath(bFill, bp);
                    using (var bPen = new Pen(BorderInput, 1f)) g.DrawPath(bPen, bp);

                    var st = g.Save();
                    g.SetClip(bp, CombineMode.Intersect);
                    using (var bar = new SolidBrush(metrics[i].Item4))
                        g.FillRectangle(bar, box.X, box.Y, 3.5f, box.Height);
                    g.Restore(st);

                    using var sf = new StringFormat(StringFormat.GenericTypographic)
                    {
                        FormatFlags = StringFormatFlags.NoWrap,
                        Trimming = StringTrimming.EllipsisCharacter
                    };
                    float tx = box.X + S(10);
                    float tw = Math.Max(30f, box.Width - S(16));
                    using var bAcc = new SolidBrush(metrics[i].Item4);
                    g.DrawString(metrics[i].Item1, fTick, bMuted, new RectangleF(tx, box.Y + S(6), tw, S(14)), sf);
                    g.DrawString(metrics[i].Item2, fSmall, bWhite, new RectangleF(tx, box.Y + S(20), tw, S(18)), sf);
                    g.DrawString(metrics[i].Item3, fTick, bAcc, new RectangleF(tx, box.Y + S(38), tw, S(15)), sf);
                }
            }
        }

        // Thẻ Top 3 cơ thủ phong độ cao nhất giải (sử dụng icon vector GDI+, tuyệt đối không lỗi ký tự)
        private sealed class TopFormCard : BufferedPanel
        {
            private readonly int _rank;
            private readonly Color _medalColor;
            private PlayerTournamentStats? _stats;
            private bool _hover;

            public event Action<Guid>? PlayerClicked;

            public TopFormCard(int rank, Color medalColor)
            {
                _rank = rank;
                _medalColor = medalColor;
                BackColor = BgCard;
                Dock = DockStyle.Fill;
                Cursor = Cursors.Hand;

                MouseEnter += (_, _) => { _hover = true; Invalidate(); };
                MouseLeave += (_, _) => { _hover = false; Invalidate(); };
                Click += (_, _) =>
                {
                    if (_stats != null) PlayerClicked?.Invoke(_stats.Player.Id);
                };
            }

            public void SetStats(PlayerTournamentStats? stats)
            {
                _stats = stats;
                Cursor = stats != null ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                using (var clear = new SolidBrush(BgCard))
                    g.FillRectangle(clear, ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                if (rect.Width < 80 || rect.Height < 80) return;

                using var path = RoundRect(rect, 10f);
                using (var fill = new SolidBrush(_hover && _stats != null ? Color.FromArgb(20, 44, 100) : BgSubCard))
                    g.FillPath(fill, path);

                Color border = _hover && _stats != null ? _medalColor : Color.FromArgb(120, _medalColor);
                using (var pen = new Pen(border, _rank == 1 ? 1.6f : 1.1f))
                    g.DrawPath(pen, path);

                int pad = S(12);
                var badgeRect = new RectangleF(pad, pad, S(34), S(34));
                using (var bb = new SolidBrush(Color.FromArgb(42, _medalColor)))
                    g.FillEllipse(bb, badgeRect);
                using (var bp = new Pen(_medalColor, 1.5f))
                    g.DrawEllipse(bp, badgeRect);
                using var fRank = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point);
                using var bMedal = new SolidBrush(_medalColor);
                using var sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString($"#{_rank}", fRank, bMedal, badgeRect, sfC);

                using var fName = new Font("Segoe UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point);
                using var fSub = new Font("Segoe UI", 8.2F, FontStyle.Regular, GraphicsUnit.Point);
                using var fScore = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point);
                using var fStat = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
                using var bWhite = new SolidBrush(Color.White);
                using var bMuted = new SolidBrush(TextMuted);
                using var sfWrap = new StringFormat(StringFormat.GenericTypographic)
                {
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                };

                if (_stats == null)
                {
                    g.DrawString("Chưa có dữ liệu phong độ", fSub, bMuted, badgeRect.Right + S(10), pad + S(9));
                    return;
                }

                float nameX = badgeRect.Right + S(10);
                float scoreW = S(76);
                float nameW = Math.Max(40f, Width - nameX - scoreW - pad);

                g.DrawString(_stats.Player.FullName, fName, bWhite, new RectangleF(nameX, pad - 1f, nameW, S(20)), sfWrap);
                string subLine = $"{(string.IsNullOrWhiteSpace(_stats.Player.RankLevel) ? "Cơ thủ" : "Hạng " + _stats.Player.RankLevel)} • {_stats.GroupRankText}";
                g.DrawString(subLine, fSub, bMuted, new RectangleF(nameX, pad + S(19), nameW, S(16)), sfWrap);

                using var sfR = new StringFormat { Alignment = StringAlignment.Far };
                g.DrawString($"{_stats.FormScore:0.0}", fScore, bMedal, new RectangleF(Width - scoreW - pad, pad - 2f, scoreW, S(22)), sfR);
                using var fScoreLbl = new Font("Segoe UI", 6.8F, FontStyle.Bold, GraphicsUnit.Point);
                g.DrawString("ĐIỂM PHONG ĐỘ", fScoreLbl, bMuted,
                    new RectangleF(Width - scoreW - pad - S(16), pad + S(20), scoreW + S(16), S(14)), sfR);

                float y2 = badgeRect.Bottom + S(10);
                using (var sep = new Pen(BorderInput, 1f))
                    g.DrawLine(sep, pad, y2, Width - pad, y2);

                y2 += S(8);
                string diffStr = _stats.RackDiff > 0 ? $"+{_stats.RackDiff}" : _stats.RackDiff.ToString();
                string metrics = $"Thắng: {_stats.WinRate:0.#}% ({_stats.Won}T-{_stats.Lost}B)  •  HS ván: {diffStr}  •  Chuỗi: {_stats.CurrentWinStreak}W";
                g.DrawString(metrics, fStat, bWhite, new RectangleF(pad, y2, Width - pad * 2, S(18)), sfWrap);

                // Dãy chip W/L bên phải dưới
                float y3 = y2 + S(22);
                float chip = S(19);
                float chipGap = S(4);
                float bx = Width - pad;
                for (int i = _stats.RecentResults.Count - 1; i >= 0; i--)
                {
                    bool w = _stats.RecentResults[i];
                    bx -= chip;
                    var cr = new RectangleF(bx, y3, chip, chip);
                    using var cp = RoundRect(cr, 4f);
                    using (var cb = new SolidBrush(w ? Color.FromArgb(40, AccentGreen) : Color.FromArgb(45, AccentRed)))
                        g.FillPath(cb, cp);
                    using (var cpen = new Pen(w ? AccentGreen : AccentRed, 1f))
                        g.DrawPath(cpen, cp);
                    using var ct = new SolidBrush(w ? AccentGreen : AccentRed);
                    using var fc = new Font("Segoe UI", 7.2F, FontStyle.Bold);
                    g.DrawString(w ? "W" : "L", fc, ct, cr, sfC);
                    bx -= chipGap;
                }

                // Pill đánh giá phong độ có icon vector GDI+ sắc nét bên trái dưới
                Color tierColor = GetFormTierColor(_stats.Tier);
                float maxPillW = Math.Max(S(96), bx - pad - S(6));
                using var fBadge = new Font("Segoe UI Semibold", 8F, FontStyle.Bold, GraphicsUnit.Point);
                SizeF textSz = g.MeasureString(_stats.FormBadge, fBadge, (int)maxPillW, sfWrap);
                float pillH = S(21);
                float iconSize = S(13);
                float pillW = Math.Min(maxPillW, iconSize + textSz.Width + S(18));

                var pillRect = new RectangleF(pad, y3 - 1f, pillW, pillH);
                using (var pp = RoundRect(pillRect, 6f))
                using (var pb = new SolidBrush(Color.FromArgb(30, tierColor)))
                using (var ppen = new Pen(Color.FromArgb(120, tierColor), 1f))
                {
                    g.FillPath(pb, pp);
                    g.DrawPath(ppen, pp);
                }

                var iconRect = new RectangleF(pillRect.X + S(6), pillRect.Y + (pillH - iconSize) / 2f, iconSize, iconSize);
                DrawFormTierIcon(g, _stats.Tier, iconRect, tierColor);

                using var bTier = new SolidBrush(tierColor);
                using var sfMid = new StringFormat(StringFormat.GenericTypographic)
                {
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                };
                float txtX = iconRect.Right + S(5);
                g.DrawString(_stats.FormBadge, fBadge, bTier,
                    new RectangleF(txtX, pillRect.Y, Math.Max(20f, pillRect.Right - txtX - S(5)), pillH), sfMid);
            }
        }

        // Biểu đồ Donut + Thanh % chiến thắng của cơ thủ đang chọn
        private sealed class PlayerWinChartPanel : BufferedPanel
        {
            private PlayerTournamentStats? _stats;

            public PlayerWinChartPanel()
            {
                BackColor = BgCard;
                Dock = DockStyle.Fill;
            }

            public void SetStats(PlayerTournamentStats? stats)
            {
                _stats = stats;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                using (var clear = new SolidBrush(BgCard))
                    g.FillRectangle(clear, ClientRectangle);

                var outer = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (var op = RoundRect(outer, 9f))
                {
                    using (var fill = new SolidBrush(BgSubCard)) g.FillPath(fill, op);
                    using (var pen = new Pen(BorderInput, 1f)) g.DrawPath(pen, op);
                }

                if (_stats == null)
                {
                    using var sf0 = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    using var bM = new SolidBrush(TextMuted);
                    g.DrawString("Chọn một cơ thủ bên trái để xem phân tích % chiến thắng.", Font, bM, ClientRectangle, sf0);
                    return;
                }

                float dSize = Math.Min(Height - S(22), S(112));
                var donutRect = new RectangleF(S(16), (Height - dSize) / 2f, dSize, dSize);
                float thickness = S(13);

                using (var trackPen = new Pen(Color.FromArgb(26, 52, 108), thickness))
                    g.DrawEllipse(trackPen, donutRect);

                if (_stats.Played > 0)
                {
                    float winSweep = (float)(_stats.WinRate * 3.6);
                    float lossSweep = 360f - winSweep;

                    if (lossSweep > 0.5f)
                    {
                        using var lossPen = new Pen(Color.FromArgb(190, AccentRed), thickness) { StartCap = LineCap.Flat, EndCap = LineCap.Flat };
                        g.DrawArc(lossPen, donutRect, -90f + winSweep, lossSweep);
                    }
                    if (winSweep > 0.5f)
                    {
                        Color winColor = _stats.WinRate >= 65 ? AccentGreen : (_stats.WinRate >= 45 ? AccentAmber : AccentOrange);
                        using var winPen = new Pen(winColor, thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                        g.DrawArc(winPen, donutRect, -90f, Math.Min(359.5f, winSweep));
                    }
                }

                using var sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var fPct = new Font("Segoe UI", 13.5F, FontStyle.Bold, GraphicsUnit.Point);
                using var fSub = new Font("Segoe UI", 7.4F, FontStyle.Bold, GraphicsUnit.Point);
                using var bWhite = new SolidBrush(Color.White);
                using var bMuted = new SolidBrush(TextMuted);

                string pctText = _stats.Played > 0 ? $"{_stats.WinRate:0.#}%" : "—";
                g.DrawString(pctText, fPct, bWhite, new RectangleF(donutRect.X, donutRect.Y + dSize * 0.24f, dSize, dSize * 0.34f), sfC);
                g.DrawString("TỈ LỆ THẮNG", fSub, bMuted, new RectangleF(donutRect.X, donutRect.Y + dSize * 0.56f, dSize, dSize * 0.22f), sfC);

                float rx = donutRect.Right + S(18);
                float rw = Math.Max(S(110), Width - rx - S(16));

                DrawRateBar(g, rx, S(14), rw,
                    "Tỉ lệ thắng ván (Rack Win %)",
                    $"{_stats.RackWinRate:0.#}% ({_stats.RacksWon}-{_stats.RacksLost})",
                    _stats.RackWinRate, AccentCyan);

                DrawRateBar(g, rx, S(52), rw,
                    "Tỉ lệ thắng Vòng bảng",
                    _stats.GroupPlayed > 0 ? $"{_stats.GroupWinRate:0.#}% ({_stats.GroupWon}/{_stats.GroupPlayed})" : "Chưa có",
                    _stats.GroupWinRate, AccentGold);

                DrawRateBar(g, rx, S(90), rw,
                    "Tỉ lệ thắng Loại trực tiếp (KO)",
                    _stats.KoPlayed > 0 ? $"{_stats.KoWinRate:0.#}% ({_stats.KoWon}/{_stats.KoPlayed})" : "Chưa có",
                    _stats.KoWinRate, AccentGreen);
            }

            private static void DrawRateBar(Graphics g, float x, float y, float w, string label, string valText, double pct, Color color)
            {
                using var fL = new Font("Segoe UI", 8.2F, FontStyle.Regular, GraphicsUnit.Point);
                using var fV = new Font("Segoe UI Semibold", 8.2F, FontStyle.Bold, GraphicsUnit.Point);
                using var bM = new SolidBrush(TextMuted);
                using var bW = new SolidBrush(Color.White);
                using var sfL = new StringFormat(StringFormat.GenericTypographic)
                {
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                };
                using var sfR = new StringFormat(StringFormat.GenericTypographic)
                {
                    Alignment = StringAlignment.Far,
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                };

                g.DrawString(label, fL, bM, new RectangleF(x, y, w * 0.58f, S(16)), sfL);
                g.DrawString(valText, fV, bW, new RectangleF(x + w * 0.56f, y, w * 0.44f, S(16)), sfR);

                var track = new RectangleF(x, y + S(18), w, S(8));
                using (var tp = RoundRect(track, 4f))
                using (var tb = new SolidBrush(BgInput))
                    g.FillPath(tb, tp);

                if (pct > 0)
                {
                    float fw = Math.Max(S(8), (float)(track.Width * Math.Clamp(pct, 0, 100) / 100.0));
                    using var fp = RoundRect(new RectangleF(track.X, track.Y, fw, track.Height), 4f);
                    using var fb = new SolidBrush(color);
                    g.FillPath(fb, fp);
                }
            }
        }

     

        // =========================================================================
        // HỘP THOẠI XEM TRƯỚC VĂN BẢN CHUẨN CHXHCN VIỆT NAM / EXCEL & XUẤT PDF, EXCEL, CSV
        // (Thể thức hành chính theo Nghị định 30/2020/NĐ-CP)
        // =========================================================================
        private sealed class ReportPreviewDialog : Form
        {
            private readonly TournamentModel _tournament;
            private readonly TournamentSeverityReport _report;
            private readonly List<PlayerTournamentStats> _playerStats;
            private readonly ReportDocumentMeta _meta;

            private TextBox _txtAuthority = null!;
            private TextBox _txtDocNo = null!;
            private TextBox _txtLocality = null!;
            private TextBox _txtPreparedBy = null!;
            private TextBox _txtDataSource = null!;

            private Button _btnTabPaper = null!;
            private Button _btnTabExcel = null!;
        
            private Button _btnExcel = null!;
            private Button _btnPdf = null!;
            private Button _btnClose = null!;

            private Panel _pnlPaperHost = null!;
            private VietnamesePaperCanvas _paperCanvas = null!;
            private Panel _pnlExcelHost = null!;
            private ExcelPreviewCanvas _excelCanvas = null!;
            private Label _lblFooterInfo = null!;

            public ReportPreviewDialog(
                TournamentModel tournament,
                TournamentSeverityReport report,
                List<PlayerTournamentStats> playerStats,
                ReportDocumentMeta meta)
            {
                _tournament = tournament;
                _report = report;
                _playerStats = playerStats;
                _meta = meta;

                Text = $"Xem trước Báo cáo Thống kê chuẩn Văn bản Việt Nam — {tournament.Title}";
                Size = new Size(S(1160), S(800));
                MinimumSize = new Size(S(940), S(640));
                StartPosition = FormStartPosition.CenterParent;
                BackColor = BgMain;
                ForeColor = TextMain;
                Font = new Font("Segoe UI", 9F);
                ShowInTaskbar = false;
                EnableDoubleBuffer(this);

                BuildDialogUi();
                RefreshAllPreviews();
            }

            private void BuildDialogUi()
            {
                // 1. HEADER
                var pnlHeader = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = S(62),
                    BackColor = BgCard,
                    Padding = new Padding(S(18), S(8), S(18), S(8))
                };
                pnlHeader.Paint += (_, e) =>
                {
                    using var p = new Pen(Color.FromArgb(196, 154, 48), 1f);
                    e.Graphics.DrawLine(p, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
                };

                var lblTitle = new Label
                {
                    AutoSize = true,
                    Location = new Point(S(18), S(9)),
                    ForeColor = AccentGold,
                    Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                    UseMnemonic = false,
                    Text = "XEM TRƯỚC BÁO CÁO THỐNG KÊ — CHUẨN GIẤY TỜ CỘNG HÒA XHCN VIỆT NAM"
                };
                var lblSub = new Label
                {
                    AutoSize = true,
                    Location = new Point(S(18), S(35)),
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 8.5F),
                    UseMnemonic = false,
                    Text = "Kiểm tra thể thức văn bản hành chính (Nghị định 30/2020/NĐ-CP) và bảng dữ liệu trước khi xuất PDF, Excel"
                };

                _btnTabPaper = CreateStyledButton("Bản xem trước Giấy tờ VN", S(184), S(32), AccentBlue, Color.White, Color.Empty);
                _btnTabExcel = CreateStyledButton("Xem trước Bảng Excel", S(166), S(32), BgSubCard, TextMain, BorderInput);
                _btnTabPaper.Click += (_, _) => SwitchMode(true);
                _btnTabExcel.Click += (_, _) => SwitchMode(false);

                pnlHeader.Controls.AddRange(new Control[] { lblTitle, lblSub, _btnTabPaper, _btnTabExcel });
                pnlHeader.Resize += (_, _) =>
                {
                    int right = pnlHeader.Width - S(18);
                    int y = (pnlHeader.Height - S(32)) / 2;
                    _btnTabExcel.Location = new Point(right - _btnTabExcel.Width, y);
                    _btnTabPaper.Location = new Point(_btnTabExcel.Left - S(8) - _btnTabPaper.Width, y);
                };

                // 2. THANH CẤU HÌNH THÔNG TIN HÀNH CHÍNH & NGUỒN TƯ LIỆU
                var pnlMeta = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = S(104),
                    BackColor = Color.FromArgb(11, 24, 56),
                    Padding = new Padding(S(18), S(8), S(18), S(8))
                };
                pnlMeta.Paint += (_, e) =>
                {
                    using var p = new Pen(BorderCard, 1f);
                    e.Graphics.DrawLine(p, 0, pnlMeta.Height - 1, pnlMeta.Width, pnlMeta.Height - 1);
                };

                var tlpMeta = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 6,
                    RowCount = 2,
                    BackColor = Color.Transparent
                };
                tlpMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(112)));
                tlpMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
                tlpMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(96)));
                tlpMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
                tlpMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(78)));
                tlpMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
                tlpMeta.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
                tlpMeta.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

                _txtAuthority = new TextBox { Text = _meta.IssuingAuthority };
                _txtDocNo = new TextBox { Text = _meta.DocumentNumber };
                _txtLocality = new TextBox { Text = _meta.Locality };
                _txtPreparedBy = new TextBox { Text = _meta.PreparedBy };
                _txtDataSource = new TextBox { Text = _meta.DataSource };

                EventHandler onMetaChanged = (_, _) =>
                {
                    _meta.IssuingAuthority = _txtAuthority.Text.Trim();
                    _meta.DocumentNumber = _txtDocNo.Text.Trim();
                    _meta.Locality = _txtLocality.Text.Trim();
                    _meta.PreparedBy = _txtPreparedBy.Text.Trim();
                    _meta.DataSource = _txtDataSource.Text.Trim();
                    RefreshAllPreviews();
                };
                _txtAuthority.TextChanged += onMetaChanged;
                _txtDocNo.TextChanged += onMetaChanged;
                _txtLocality.TextChanged += onMetaChanged;
                _txtPreparedBy.TextChanged += onMetaChanged;
                _txtDataSource.TextChanged += onMetaChanged;

                tlpMeta.Controls.Add(MakeMetaLabel("Đơn vị ban hành:"), 0, 0);
                tlpMeta.Controls.Add(WrapMetaInput(_txtAuthority), 1, 0);
                tlpMeta.Controls.Add(MakeMetaLabel("Số, ký hiệu:"), 2, 0);
                tlpMeta.Controls.Add(WrapMetaInput(_txtDocNo), 3, 0);
                tlpMeta.Controls.Add(MakeMetaLabel("Địa danh:"), 4, 0);
                tlpMeta.Controls.Add(WrapMetaInput(_txtLocality), 5, 0);

                tlpMeta.Controls.Add(MakeMetaLabel("Nguồn tư liệu:"), 0, 1);
                var srcBox = WrapMetaInput(_txtDataSource);
                tlpMeta.Controls.Add(srcBox, 1, 1);
                tlpMeta.SetColumnSpan(srcBox, 3);
                tlpMeta.Controls.Add(MakeMetaLabel("Người lập:"), 4, 1);
                tlpMeta.Controls.Add(WrapMetaInput(_txtPreparedBy), 5, 1);

                pnlMeta.Controls.Add(tlpMeta);

                // 3. VÙNG PREVIEW TRUNG TÂM (GIẤY TỜ A4 CHUẨN VN + BẢNG EXCEL)
                var pnlBody = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(14, 23, 42)
                };

                _pnlPaperHost = new BufferedPanel
                {
                    Dock = DockStyle.Fill,
                    AutoScroll = true,
                    BackColor = Color.FromArgb(16, 26, 48)
                };
                _paperCanvas = new VietnamesePaperCanvas(_tournament, _report, _playerStats, _meta);
                _paperCanvas.Click += (_, _) => _pnlPaperHost.Focus();
                _pnlPaperHost.Controls.Add(_paperCanvas);
                _pnlPaperHost.Resize += (_, _) => CenterPaperSheet();

                _pnlExcelHost = new BufferedPanel
                {
                    Dock = DockStyle.Fill,
                    AutoScroll = true,
                    AutoScrollMargin = new Size(S(16), S(16)),
                    BackColor = Color.FromArgb(16, 26, 48),
                    Visible = false
                };
                _excelCanvas = new ExcelPreviewCanvas { Location = new Point(S(16), S(16)) };
                _excelCanvas.Click += (_, _) => _pnlExcelHost.Focus();
                _pnlExcelHost.Controls.Add(_excelCanvas);

                pnlBody.Controls.Add(_pnlExcelHost);
                pnlBody.Controls.Add(_pnlPaperHost);

                // 4. THANH HÀNH ĐỘNG PHÍA DƯỚI
                var pnlFooter = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = S(58),
                    BackColor = BgCard,
                    Padding = new Padding(S(18), S(10), S(18), S(10))
                };
                pnlFooter.Paint += (_, e) =>
                {
                    using var p = new Pen(BorderCard, 1f);
                    e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
                };

                _lblFooterInfo = new Label
                {
                    AutoSize = true,
                    Location = new Point(S(18), S(20)),
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 8.5F),
                    UseMnemonic = false,
                    Text = "Định dạng xuất: PDF, Excel (.xlsx)"
                };

                _btnPdf = CreateStyledButton("⇩  Xuất PDF", S(128), S(36), AccentBlue, Color.White, Color.Empty);
                _btnExcel = CreateStyledButton("⇩  Xuất Excel", S(132), S(36), Color.FromArgb(21, 128, 61), Color.White, Color.Empty);
                _btnClose = CreateStyledButton("Đóng", S(92), S(36), BgSubCard, TextMain, BorderInput);

                _btnPdf.Click += (_, _) => ExportTo("PDF", "pdf", "PDF (*.pdf)|*.pdf",
                    path => ExportPdf(path, _paperCanvas));
                _btnExcel.Click += (_, _) => ExportTo("Excel", "xlsx", "Excel (*.xlsx)|*.xlsx",
                    path => ExportXlsx(path, _tournament, _report, _playerStats, _meta));
                _btnClose.Click += (_, _) => Close();

                pnlFooter.Controls.AddRange(new Control[] { _lblFooterInfo, _btnPdf, _btnExcel, _btnClose });
                pnlFooter.Resize += (_, _) =>
                {
                    int right = pnlFooter.Width - S(18);
                    int y = (pnlFooter.Height - S(36)) / 2;
                    _btnClose.Location = new Point(right - _btnClose.Width, y);
                    _btnExcel.Location = new Point(_btnClose.Left - S(8) - _btnExcel.Width, y);
                    _btnPdf.Location = new Point(_btnExcel.Left - S(8) - _btnPdf.Width, y);
                };

                Controls.Add(pnlBody);
                Controls.Add(pnlFooter);
                Controls.Add(pnlMeta);
                Controls.Add(pnlHeader);
            }

            private static Label MakeMetaLabel(string text) => new()
            {
                Dock = DockStyle.Fill,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI Semibold", 8.2F, FontStyle.Bold),
                Text = text,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, S(6), 0),
                UseMnemonic = false
            };

            private static Control WrapMetaInput(TextBox tb) => new DarkSearchBox(tb, showIcon: false)
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, S(4), S(10), S(4))
            };

            private void SwitchMode(bool showPaper)
            {
                _pnlPaperHost.Visible = showPaper;
                _pnlExcelHost.Visible = !showPaper;

                _btnTabPaper.BackColor = showPaper ? AccentBlue : BgSubCard;
                _btnTabPaper.ForeColor = showPaper ? Color.White : TextMain;
                _btnTabExcel.BackColor = !showPaper ? AccentBlue : BgSubCard;
                _btnTabExcel.ForeColor = !showPaper ? Color.White : TextMain;
                _btnTabPaper.Invalidate();
                _btnTabExcel.Invalidate();

                if (showPaper) CenterPaperSheet();
                else _pnlExcelHost.Focus();
            }

            private void CenterPaperSheet()
            {
                if (_pnlPaperHost == null || _paperCanvas == null) return;
                int hostW = _pnlPaperHost.ClientSize.Width;
                int x = Math.Max(S(24), (hostW - _paperCanvas.Width) / 2);
                _paperCanvas.Location = new Point(x, S(18) - _pnlPaperHost.VerticalScroll.Value);
            }

            private void RefreshAllPreviews()
            {
                _paperCanvas.RecalculateLayout();
                CenterPaperSheet();
                _paperCanvas.Invalidate();

                var sheet = BuildExcelSheet(_tournament, _report, _playerStats, _meta);
                _excelCanvas.SetSheet(sheet);

                _lblFooterInfo.Text = $"Sẵn sàng xuất PDF, Excel (.xlsx)  •  {sheet.RowCount} dòng × {sheet.Widths.Length} cột";
            }

            private void ExportTo(string kind, string ext, string filter, Action<string> write)
            {
                using var sfd = new SaveFileDialog
                {
                    Title = $"Lưu Báo cáo Thống kê Giải đấu ({kind})",
                    Filter = filter,
                    FileName = $"BaoCaoThongKe_{SanitizeFileName(_tournament.Title)}_{DateTime.Now:yyyyMMdd}.{ext}"
                };

                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    UseWaitCursor = true;
                    write(sfd.FileName);
                    MessageBox.Show($"Đã xuất báo cáo {kind} thành công!\n\nĐường dẫn:\n{sfd.FileName}",
                        $"Xuất {kind} thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Không thể xuất file {kind}:\n{ex.Message}",
                        "Lỗi xuất file", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    UseWaitCursor = false;
                }
            }
        }

        // Bề mặt tờ giấy hành chính A4 chuẩn Cộng hòa XHCN Việt Nam (font Times New Roman, vẽ sắc nét GDI+)
        private sealed class VietnamesePaperCanvas : BufferedPanel
        {
            private readonly TournamentModel _tournament;
            private readonly TournamentSeverityReport _report;
            private readonly List<PlayerTournamentStats> _playerStats;
            private readonly ReportDocumentMeta _meta;

            private static readonly Color PaperBg = Color.White;
            private static readonly Color InkBlack = Color.FromArgb(18, 22, 28);
            private static readonly Color InkSub = Color.FromArgb(55, 65, 81);
            private static readonly Color TableHeadBg = Color.FromArgb(241, 245, 249);
            private static readonly Color TableAltBg = Color.FromArgb(249, 250, 251);
            private static readonly Color InfoBoxBg = Color.FromArgb(248, 250, 252);
            private static readonly Color GridLine = Color.FromArgb(51, 65, 85);

            // Các vị trí được phép ngắt trang khi in PDF, và vùng bảng cơ thủ (để lặp tiêu đề bảng)
            private readonly List<float> _breaks = new();
            private float _tableTop, _tableBottom;
            private Action<Graphics>? _repeatHeader;

            // Cỡ chữ theo đơn vị toạ độ (không theo DPI máy in) để co giãn đúng tỉ lệ với bảng
            private static Font PaperFont(float pt, FontStyle style) =>
                new("Times New Roman", pt * 96f / 72f * DpiScale, style, GraphicsUnit.World);

            private static float TableHeaderH => S(25);

            public List<(float Start, float End)> Paginate(Graphics g, float pageHeight)
            {
                float total = RenderDocument(g, Width, measureOnly: true);
                var pages = new List<(float, float)>();
                float start = 0;
                while (start < total - 1f)
                {
                    bool repeats = start >= _tableTop && start < _tableBottom;
                    float usable = Math.Max(S(100), pageHeight - (repeats ? TableHeaderH : 0));
                    float limit = start + usable;
                    float end;
                    if (total <= limit)
                    {
                        end = total;
                    }
                    else
                    {
                        var candidates = _breaks.Where(b => b > start + 1f && b <= limit).ToList();
                        end = candidates.Count > 0 ? candidates.Max() : limit;
                    }
                    pages.Add((start, end));
                    start = end;
                }
                return pages;
            }

            public void DrawPage(Graphics g, float start, float end)
            {
                var state = g.Save();
                float offset = 0;
                if (start >= _tableTop && start < _tableBottom && _repeatHeader != null)
                {
                    _repeatHeader(g);
                    offset = TableHeaderH;
                }
                g.SetClip(new RectangleF(0, offset, Width, end - start + 1), CombineMode.Intersect);
                g.TranslateTransform(0, offset - start);
                RenderDocument(g, Width, measureOnly: false);
                g.Restore(state);
            }

            public VietnamesePaperCanvas(
                TournamentModel tournament,
                TournamentSeverityReport report,
                List<PlayerTournamentStats> playerStats,
                ReportDocumentMeta meta)
            {
                _tournament = tournament;
                _report = report;
                _playerStats = playerStats;
                _meta = meta;
                BackColor = PaperBg;
                RecalculateLayout();
            }

            public void RecalculateLayout()
            {
                int paperW = S(860);
                int estimatedH = S(1040) + Math.Max(1, _playerStats.Count) * S(24) + S(260);
                Size = new Size(paperW, estimatedH);
                using var bmp = new Bitmap(1, 1);
                using var g = Graphics.FromImage(bmp);
                float needed = RenderDocument(g, paperW, measureOnly: true);
                Size = new Size(paperW, Math.Max(S(1160), (int)Math.Ceiling(needed + S(44))));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                using (var bg = new SolidBrush(PaperBg))
                    g.FillRectangle(bg, ClientRectangle);

                using (var border = new Pen(Color.FromArgb(180, 194, 214), 1f))
                    g.DrawRectangle(border, 0.5f, 0.5f, Width - 1f, Height - 1f);

                RenderDocument(g, Width, measureOnly: false);
            }

            private float RenderDocument(Graphics g, int width, bool measureOnly)
            {
                float padX = S(46);
                float cw = width - padX * 2f;
                float y = S(36);
                if (measureOnly) _breaks.Clear();

                using var fAgency = PaperFont(10f, FontStyle.Regular);
                using var fAgencyBold = PaperFont(10f, FontStyle.Bold);
                using var fQuocHieu = PaperFont(10.5f, FontStyle.Bold);
                using var fTieuNgu = PaperFont(11f, FontStyle.Bold);
                using var fItalic = PaperFont(10f, FontStyle.Italic);
                using var fTitle = PaperFont(13.5f, FontStyle.Bold);
                using var fSubTitle = PaperFont(10.5f, FontStyle.Italic);
                using var fSec = PaperFont(10.5f, FontStyle.Bold);
                using var fBody = PaperFont(9.5f, FontStyle.Regular);
                using var fBodyBold = PaperFont(9.5f, FontStyle.Bold);
                using var fTblHead = PaperFont(8.6f, FontStyle.Bold);
                using var fTbl = PaperFont(8.5f, FontStyle.Regular);
                using var fTblBold = PaperFont(8.5f, FontStyle.Bold);
                using var fNote = PaperFont(8.6f, FontStyle.Italic);

                using var bInk = new SolidBrush(InkBlack);
                using var bSub = new SolidBrush(InkSub);
                using var pLine = new Pen(InkBlack, 1.1f);
                using var pGrid = new Pen(GridLine, 0.8f);

                using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
                using var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                using var sfMidC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                using var sfWrap = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Near };

                // ===== 1. QUỐC HIỆU - TIÊU NGỮ & ĐƠN VỊ BAN HÀNH =====
                float leftW = cw * 0.44f;
                float rightX = padX + leftW + S(8);
                float rightW = cw - leftW - S(8);

                string authority = string.IsNullOrWhiteSpace(_meta.IssuingAuthority)
                    ? "BAN TỔ CHỨC GIẢI ĐẤU BIDA POOL" : _meta.IssuingAuthority.ToUpperInvariant();
                string subUnit = _meta.SubUnit.ToUpperInvariant();
                string docNo = string.IsNullOrWhiteSpace(_meta.DocumentNumber) ? "01/BC-BTC" : _meta.DocumentNumber;
                string locality = string.IsNullOrWhiteSpace(_meta.Locality) ? "TP. Hồ Chí Minh" : _meta.Locality;
                string dateLine = $"{locality}, ngày {_meta.ReportDate:dd} tháng {_meta.ReportDate:MM} năm {_meta.ReportDate:yyyy}";

                if (!measureOnly)
                {
                    g.DrawString(authority, fAgency, bInk, new RectangleF(padX, y, leftW, S(20)), sfCenter);
                    g.DrawString(subUnit, fAgencyBold, bInk, new RectangleF(padX, y + S(18), leftW, S(20)), sfCenter);
                    float u1 = leftW * 0.36f;
                    g.DrawLine(pLine, padX + (leftW - u1) / 2f, y + S(38), padX + (leftW + u1) / 2f, y + S(38));
                    g.DrawString($"Số: {docNo}", fAgency, bInk, new RectangleF(padX, y + S(44), leftW, S(20)), sfCenter);

                    g.DrawString("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM", fQuocHieu, bInk, new RectangleF(rightX, y, rightW, S(20)), sfCenter);
                    string motto = "Độc lập - Tự do - Hạnh phúc";
                    g.DrawString(motto, fTieuNgu, bInk, new RectangleF(rightX, y + S(18), rightW, S(22)), sfCenter);
                    float mottoW = g.MeasureString(motto, fTieuNgu).Width - S(4);
                    g.DrawLine(pLine, rightX + (rightW - mottoW) / 2f, y + S(39), rightX + (rightW + mottoW) / 2f, y + S(39));
                    g.DrawString(dateLine, fItalic, bInk, new RectangleF(rightX, y + S(45), rightW, S(20)), sfCenter);
                }
                y += S(82);

                // ===== 2. TÊN LOẠI & TRÍCH YẾU VĂN BẢN =====
                string mainTitle = "BÁO CÁO THỐNG KÊ TỔNG HỢP GIẢI ĐẤU & PHÂN TÍCH CƠ THỦ";
                string subTitle = $"V/v Tổng kết số liệu chuyên môn, mức độ khắc nghiệt và xếp hạng phong độ giải: {_tournament.Title}";
                float titleH = g.MeasureString(mainTitle, fTitle, (int)cw, sfCenter).Height;
                float subH = g.MeasureString(subTitle, fSubTitle, (int)(cw * 0.9f), sfCenter).Height;

                if (!measureOnly)
                {
                    g.DrawString(mainTitle, fTitle, bInk, new RectangleF(padX, y, cw, titleH + 4), sfCenter);
                    g.DrawString(subTitle, fSubTitle, bSub, new RectangleF(padX + cw * 0.05f, y + titleH + S(4), cw * 0.9f, subH + 4), sfCenter);
                    float sepW = S(160);
                    g.DrawLine(pLine, padX + (cw - sepW) / 2f, y + titleH + subH + S(12), padX + (cw + sepW) / 2f, y + titleH + subH + S(12));
                }
                y += titleH + subH + S(24);

                // ===== 3. KHỐI TƯ LIỆU & NGUỒN TRÍCH XUẤT =====
                string dataSource = string.IsNullOrWhiteSpace(_meta.DataSource)
                    ? "Cơ sở dữ liệu Hệ thống Quản lý Giải đấu Bida Pool (Supabase Cloud)" : _meta.DataSource;
                string preparedBy = string.IsNullOrWhiteSpace(_meta.PreparedBy) ? "Ban Tổ chức giải đấu" : _meta.PreparedBy;

                string[] metaLines =
                {
                    $"• Nguồn tư liệu: {dataSource}",
                    $"• Bảng dữ liệu truy xuất: {_meta.SourceTables}",
                    $"• Mã giải đấu (ID): {_tournament.Id}   |   Trạng thái: {StatusText(_tournament.Status)}",
                    $"• Thời điểm trích xuất: {_meta.ExportTimestamp}   |   Người lập báo cáo: {preparedBy} ({_meta.PreparedRole})"
                };

                float boxInnerH = S(22);
                foreach (var ln in metaLines)
                    boxInnerH += g.MeasureString(ln, fTbl, (int)(cw - S(22)), sfWrap).Height + S(3);
                boxInnerH += S(8);

                if (!measureOnly)
                {
                    var infoRect = new RectangleF(padX, y, cw, boxInnerH);
                    using (var fill = new SolidBrush(InfoBoxBg)) g.FillRectangle(fill, infoRect);
                    g.DrawRectangle(pGrid, infoRect.X, infoRect.Y, infoRect.Width, infoRect.Height);

                    float iy = y + S(6);
                    g.DrawString("THÔNG TIN NGUỒN TƯ LIỆU TRÍCH XUẤT", fTblBold, bInk, padX + S(10), iy);
                    iy += S(18);
                    foreach (var ln in metaLines)
                    {
                        float lh = g.MeasureString(ln, fTbl, (int)(cw - S(22)), sfWrap).Height;
                        g.DrawString(ln, fTbl, bInk, new RectangleF(padX + S(10), iy, cw - S(20), lh + 2), sfWrap);
                        iy += lh + S(3);
                    }
                }
                y += boxInnerH + S(16);

                if (measureOnly) _breaks.Add(y);

                // ===== 4. MỤC I: THÔNG TIN CHUNG & CHỈ SỐ TỔNG QUAN GIẢI ĐẤU =====
                if (!measureOnly)
                    g.DrawString("I. THÔNG TIN CHUNG & CHỈ SỐ TỔNG QUAN GIẢI ĐẤU", fSec, bInk, padX, y);
                y += S(22);

                double progress = _report.TotalMatches > 0 ? _report.CompletedMatches * 100.0 / _report.TotalMatches : 0;
                var infoRows = new (string K1, string V1, string K2, string V2)[]
                {
                    ("Tên giải đấu", _tournament.Title, "Thời gian tổ chức", $"{_tournament.StartDate:dd/MM/yyyy} - {_tournament.EndDate:dd/MM/yyyy}"),
                    ("Thể thức thi đấu", _report.FormatName, "Nhà vô địch", string.IsNullOrEmpty(_report.ChampionName) ? "Chưa xác định" : _report.ChampionName),
                    ("Quy mô cơ thủ", $"{_report.ParticipantCount} / {_report.MaxParticipants} cơ thủ (Lấp đầy {_report.FillRate:0.#}%)", "Tiến độ trận đấu", $"{_report.CompletedMatches} / {_report.TotalMatches} trận ({progress:0.#}% • Đang đấu: {_report.OngoingMatches})"),
                    ("Tổng số ván (racks)", $"{_report.TotalRacks} ván (TB {_report.AvgRacksPerMatch:0.0} ván/trận)", "Độ kịch tính", $"{_report.HillHillMatches} trận Hill-Hill • {_report.DominantMatches} trận áp đảo"),
                    ("Mức độ khắc nghiệt", $"{_report.SeverityLevel} ({_report.SeverityScore}/100 điểm)", "Xác suất VĐ lý thuyết", $"{_report.BaseChampionChance:0.0}% (Tối thiểu ~{_report.MinWinsToChampion} trận thắng • Pro: {_report.ProRatio:0.#}%)")
                };

                float[] iCols = { cw * 0.18f, cw * 0.32f, cw * 0.19f, cw * 0.31f };
                float rowH = S(24);
                foreach (var r in infoRows)
                {
                    float h1 = g.MeasureString(r.V1, fTbl, (int)(iCols[1] - S(8)), sfWrap).Height + S(8);
                    float h2 = g.MeasureString(r.V2, fTbl, (int)(iCols[3] - S(8)), sfWrap).Height + S(8);
                    float rh = Math.Max(rowH, Math.Max(h1, h2));

                    if (!measureOnly)
                    {
                        float cx = padX;
                        string[] cells = { r.K1, r.V1, r.K2, r.V2 };
                        for (int c = 0; c < 4; c++)
                        {
                            var cr = new RectangleF(cx, y, iCols[c], rh);
                            if (c == 0 || c == 2)
                            {
                                using var br = new SolidBrush(TableHeadBg);
                                g.FillRectangle(br, cr);
                            }
                            g.DrawRectangle(pGrid, cr.X, cr.Y, cr.Width, cr.Height);
                            var tr = new RectangleF(cr.X + S(5), cr.Y + S(3), cr.Width - S(10), cr.Height - S(6));
                            g.DrawString(cells[c], (c == 0 || c == 2) ? fTblBold : fTbl, bInk, tr, sfLeft);
                            cx += iCols[c];
                        }
                    }
                    y += rh;
                    if (measureOnly) _breaks.Add(y);
                }

                // Dòng nhận định khắc nghiệt nối liền bảng
                string descFull = $"Nhận định chuyên môn: {_report.SeverityDescription}";
                float descH = Math.Max(S(24), g.MeasureString(descFull, fNote, (int)(cw - S(12)), sfWrap).Height + S(10));
                if (!measureOnly)
                {
                    var dr = new RectangleF(padX, y, cw, descH);
                    using (var br = new SolidBrush(TableAltBg)) g.FillRectangle(br, dr);
                    g.DrawRectangle(pGrid, dr.X, dr.Y, dr.Width, dr.Height);
                    g.DrawString(descFull, fNote, bInk, new RectangleF(dr.X + S(6), dr.Y + S(5), dr.Width - S(12), dr.Height - S(8)), sfWrap);
                }
                y += descH + S(16);

                if (measureOnly) _breaks.Add(y);

                // ===== 5. MỤC II: TOP 3 CƠ THỦ PHONG ĐỘ CAO NHẤT GIẢI =====
                if (!measureOnly)
                    g.DrawString("II. XẾP HẠNG TOP 3 CƠ THỦ PHONG ĐỘ CAO NHẤT GIẢI", fSec, bInk, padX, y);
                y += S(22);

                var top3 = _playerStats.Where(x => x.Played > 0).Take(3).ToList();
                string[] t3Headers = { "Hạng", "Họ và tên cơ thủ", "Trình độ", "Bảng / Vòng", "T - B", "% Thắng", "HS ván", "Chuỗi", "Điểm PĐ", "Đánh giá" };
                float[] t3W = { 0.06f, 0.21f, 0.09f, 0.13f, 0.08f, 0.09f, 0.07f, 0.06f, 0.08f, 0.13f };
                bool[] t3C = { true, false, true, true, true, true, true, true, true, false };

                y = DrawPaperTableHeader(g, padX, y, cw, S(24), t3Headers, t3W, fTblHead, bInk, pGrid, measureOnly);
                if (top3.Count == 0)
                {
                    float eh = S(24);
                    if (!measureOnly)
                    {
                        g.DrawRectangle(pGrid, padX, y, cw, eh);
                        g.DrawString("Chưa có trận đấu hoàn thành để xếp hạng Top 3 phong độ.", fNote, bSub, new RectangleF(padX, y, cw, eh), sfMidC);
                    }
                    y += eh;
                }
                else
                {
                    for (int i = 0; i < top3.Count; i++)
                    {
                        var s = top3[i];
                        string diff = s.RackDiff > 0 ? $"+{s.RackDiff}" : s.RackDiff.ToString();
                        string[] vals =
                        {
                            $"#{i + 1}",
                            s.Player.FullName,
                            string.IsNullOrWhiteSpace(s.Player.RankLevel) ? "—" : s.Player.RankLevel,
                            s.GroupRankText,
                            $"{s.Won} - {s.Lost}",
                            $"{s.WinRate:0.#}%",
                            diff,
                            $"{s.CurrentWinStreak}W",
                            $"{s.FormScore:0.0}",
                            s.FormBadge
                        };
                        y = DrawPaperTableRow(g, padX, y, cw, S(22), vals, t3W, t3C, i % 2 == 1, fTbl, fTblBold, bInk, pGrid, measureOnly, boldCols: new[] { 0, 1, 8 });
                    }
                }

                string formulaNote = "Ghi chú: Điểm phong độ (0-100) = 40% Tỉ lệ thắng trận + 25% Tỉ lệ thắng ván + 15% Hiệu số ván + 20% Chuỗi phong độ gần nhất.";
                float fnH = g.MeasureString(formulaNote, fNote, (int)cw, sfWrap).Height;
                if (!measureOnly)
                    g.DrawString(formulaNote, fNote, bSub, new RectangleF(padX, y + S(4), cw, fnH + 2), sfWrap);
                y += fnH + S(16);

                if (measureOnly) _breaks.Add(y);

                // ===== 6. MỤC III: BẢNG THỐNG KÊ CHI TIẾT TOÀN BỘ CƠ THỦ TRONG GIẢI =====
                if (!measureOnly)
                    g.DrawString($"III. BẢNG THỐNG KÊ CHI TIẾT TOÀN BỘ CƠ THỦ THAM GIA GIẢI ({_playerStats.Count} CƠ THỦ)", fSec, bInk, padX, y);
                y += S(22);

                string[] pHeaders = { "STT", "Hạng", "Họ và tên cơ thủ", "Trình độ", "Bảng/Vòng", "Trận", "T - B", "% Thắng", "Ván (T-B)", "HS", "% Ván", "Hill-Hill", "Điểm PĐ", "Xếp loại" };
                float[] pW = { 0.045f, 0.055f, 0.175f, 0.075f, 0.105f, 0.045f, 0.065f, 0.070f, 0.075f, 0.045f, 0.065f, 0.060f, 0.060f, 0.065f };
                bool[] pC = { true, true, false, true, true, true, true, true, true, true, true, true, true, false };

                y = DrawPaperTableHeader(g, padX, y, cw, S(25), pHeaders, pW, fTblHead, bInk, pGrid, measureOnly);
                if (measureOnly)
                {
                    _tableTop = y;
                    _repeatHeader = target =>
                    {
                        using var font = PaperFont(8.6f, FontStyle.Bold);
                        using var ink = new SolidBrush(InkBlack);
                        using var pen = new Pen(GridLine, 0.8f);
                        DrawPaperTableHeader(target, padX, 0, cw, S(25), pHeaders, pW, font, ink, pen, false);
                    };
                }

                if (_playerStats.Count == 0)
                {
                    float eh = S(24);
                    if (!measureOnly)
                    {
                        g.DrawRectangle(pGrid, padX, y, cw, eh);
                        g.DrawString("Giải đấu chưa có cơ thủ tham gia.", fNote, bSub, new RectangleF(padX, y, cw, eh), sfMidC);
                    }
                    y += eh;
                }
                else
                {
                    for (int i = 0; i < _playerStats.Count; i++)
                    {
                        var s = _playerStats[i];
                        string diff = s.RackDiff > 0 ? $"+{s.RackDiff}" : s.RackDiff.ToString();
                        string[] vals =
                        {
                            (i + 1).ToString(),
                            s.Played > 0 ? $"#{s.FormRank}" : "—",
                            s.Player.FullName,
                            string.IsNullOrWhiteSpace(s.Player.RankLevel) ? "—" : s.Player.RankLevel,
                            s.GroupRankText,
                            s.Played.ToString(),
                            $"{s.Won} - {s.Lost}",
                            s.Played > 0 ? $"{s.WinRate:0.#}%" : "—",
                            $"{s.RacksWon} - {s.RacksLost}",
                            s.Played > 0 ? diff : "—",
                            s.Played > 0 ? $"{s.RackWinRate:0.#}%" : "—",
                            s.HillHillPlayed > 0 ? $"{s.HillHillWon}/{s.HillHillPlayed}" : "0",
                            s.Played > 0 ? $"{s.FormScore:0.0}" : "—",
                            ShortBadge(s.Tier)
                        };
                        y = DrawPaperTableRow(g, padX, y, cw, S(22), vals, pW, pC, i % 2 == 1, fTbl, fTblBold, bInk, pGrid, measureOnly, boldCols: new[] { 1, 12 });
                        if (measureOnly && i < _playerStats.Count - 1) _breaks.Add(y);
                    }

                    // Dòng tổng cộng cuối bảng
                    int sumPlayed = _playerStats.Sum(x => x.Played);
                    int sumWon = _playerStats.Sum(x => x.Won);
                    int sumLost = _playerStats.Sum(x => x.Lost);
                    int sumRacksW = _playerStats.Sum(x => x.RacksWon);
                    int sumRacksL = _playerStats.Sum(x => x.RacksLost);
                    double avgForm = _playerStats.Any(x => x.Played > 0) ? _playerStats.Where(x => x.Played > 0).Average(x => x.FormScore) : 0;

                    string[] totalRow =
                    {
                        "", "", $"TỔNG CỘNG ({_playerStats.Count} cơ thủ)", "", "",
                        sumPlayed.ToString(), $"{sumWon} - {sumLost}", "—",
                        $"{sumRacksW} - {sumRacksL}", "0", "—",
                        _report.HillHillMatches.ToString(), avgForm > 0 ? $"{avgForm:0.0}" : "—", "TB giải"
                    };
                    y = DrawPaperTableRow(g, padX, y, cw, S(24), totalRow, pW, pC, shaded: true, fTblBold, fTblBold, bInk, pGrid, measureOnly, boldCols: Array.Empty<int>(), customFill: TableHeadBg);
                }

                if (measureOnly)
                {
                    _tableBottom = y;
                    _breaks.Add(y);
                }
                y += S(22);

                // ===== 7. PHẦN NƠI NHẬN & CHỮ KÝ XÁC NHẬN =====
                float sigLeftW = cw * 0.46f;
                float sigRightX = padX + sigLeftW + S(16);
                float sigRightW = cw - sigLeftW - S(16);

                if (!measureOnly)
                {
                    using (var fRecip = PaperFont(9.5f, FontStyle.Bold | FontStyle.Italic))
                        g.DrawString("Nơi nhận:", fRecip, bInk, padX, y);
                    string[] recips =
                    {
                        "- Ban Tổ chức giải đấu;",
                        "- Tổ Trọng tài điều hành;",
                        "- Lưu: Văn thư, Hệ thống QL Bida Pool."
                    };
                    float ry = y + S(18);
                    foreach (var rc in recips)
                    {
                        g.DrawString(rc, fTbl, bInk, padX + S(6), ry);
                        ry += S(16);
                    }

                    g.DrawString(dateLine, fItalic, bInk, new RectangleF(sigRightX, y, sigRightW, S(18)), sfCenter);
                    g.DrawString("NGƯỜI LẬP BÁO CÁO", fAgencyBold, bInk, new RectangleF(sigRightX, y + S(18), sigRightW, S(18)), sfCenter);
                    g.DrawString("(Ký, ghi rõ họ tên)", fNote, bSub, new RectangleF(sigRightX, y + S(35), sigRightW, S(16)), sfCenter);
                    g.DrawString(preparedBy, fAgencyBold, bInk, new RectangleF(sigRightX, y + S(96), sigRightW, S(18)), sfCenter);
                    g.DrawString(_meta.PreparedRole, fNote, bSub, new RectangleF(sigRightX, y + S(114), sigRightW, S(16)), sfCenter);
                }

                return y + S(140);
            }

            private static float DrawPaperTableHeader(
                Graphics g, float x, float y, float totalW, float h,
                string[] headers, float[] weights, Font font, Brush brush, Pen gridPen, bool measureOnly)
            {
                if (!measureOnly)
                {
                    using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                    using var fill = new SolidBrush(TableHeadBg);
                    float cx = x;
                    for (int i = 0; i < headers.Length; i++)
                    {
                        float w = i == headers.Length - 1 ? (x + totalW - cx) : totalW * weights[i];
                        var r = new RectangleF(cx, y, w, h);
                        g.FillRectangle(fill, r);
                        g.DrawRectangle(gridPen, r.X, r.Y, r.Width, r.Height);
                        g.DrawString(headers[i], font, brush, RectangleF.Inflate(r, -2, -1), sf);
                        cx += w;
                    }
                }
                return y + h;
            }

            private static float DrawPaperTableRow(
                Graphics g, float x, float y, float totalW, float h,
                string[] values, float[] weights, bool[] centered, bool shaded,
                Font font, Font boldFont, Brush brush, Pen gridPen, bool measureOnly,
                int[] boldCols, Color? customFill = null)
            {
                if (!measureOnly)
                {
                    using var sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
                    using var sfL = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
                    Color bg = customFill ?? (shaded ? TableAltBg : PaperBg);
                    using var fill = new SolidBrush(bg);

                    float cx = x;
                    for (int i = 0; i < values.Length; i++)
                    {
                        float w = i == values.Length - 1 ? (x + totalW - cx) : totalW * weights[i];
                        var r = new RectangleF(cx, y, w, h);
                        g.FillRectangle(fill, r);
                        g.DrawRectangle(gridPen, r.X, r.Y, r.Width, r.Height);
                        var tr = new RectangleF(r.X + S(3), r.Y + 1, Math.Max(4, r.Width - S(6)), r.Height - 2);
                        Font f = Array.IndexOf(boldCols, i) >= 0 ? boldFont : font;
                        g.DrawString(values[i], f, brush, tr, centered[i] ? sfC : sfL);
                        cx += w;
                    }
                }
                return y + h;
            }

            private static string ShortBadge(FormTier tier) => tier switch
            {
                FormTier.Champion => "Vô địch",
                FormTier.Dominant => "Hủy diệt",
                FormTier.Stable => "Ổn định",
                FormTier.Good => "Khá",
                FormTier.FindingRhythm => "Tìm nhịp",
                FormTier.NeedsWork => "Cần cải thiện",
                _ => "Chưa đấu"
            };
        }

        // =========================================================================
        // DỮ LIỆU & CONTROLS TRANG THỐNG KÊ
        // =========================================================================
        private TournamentModel? _tournament;
        private List<TournamentModel> _allTournaments = new();
        private List<PlayerModel> _participants = new();
        private Dictionary<Guid, PlayerModel> _allPlayers = new();
        private List<MatchModel> _matches = new();
        private List<GroupStanding> _standings = new();
        private List<TableOverview> _tables = new();
        private List<PlayerTournamentStats> _playerStats = new();
        private TournamentSeverityReport? _severityReport;

        private bool _busy;
        private bool _binding;
        private bool _loadedOnce;
        private bool _suppressPlayerSel;
        private Guid? _selectedPlayerId;

        private Panel _pnlTop = null!;
        private DarkComboBox _cboTournament = null!;
        private Button _btnReload = null!;
        private Button _btnExportCsv = null!;
        private Label _lblTournamentMeta = null!;

        private BufferedPanel _scrollHost = null!;
        private BufferedPanel _canvas = null!;
        private bool _layouting;

        // Khu vực 1: Chỉ số giải đấu + Mức độ khắc nghiệt
        private Label _lblSecTournament = null!;
        private Label _lblSecTournamentSub = null!;
        private KpiCard[] _kpiCards = Array.Empty<KpiCard>();
        private SeverityGaugePanel _severityPanel = null!;

        // Khu vực 2: Top 3 cơ thủ phong độ cao
        private Panel _pnlTop3Card = null!;
        private TopFormCard[] _top3Cards = Array.Empty<TopFormCard>();
        private Label _lblTop3Hint = null!;

        // Khu vực 3: Thống kê chỉ số & phân tích % thắng cơ thủ trong giải
        private Label _lblSecPlayers = null!;
        private Label _lblSecPlayersSub = null!;
        private Panel _pnlPlayersGridCard = null!;
        private TextBox _txtPlayerSearch = null!;
        private DarkSearchBox _boxPlayerSearch = null!;
        private DataGridView _dgvPlayerStats = null!;
        private Label _lblPlayersEmpty = null!;

        private Panel _pnlPlayerDetailCard = null!;
        private Label _lblDetailName = null!;
        private Label _lblDetailMeta = null!;
        private PlayerWinChartPanel _winChart = null!;
        private Panel _pnlMetricTiles = null!;
        private Label[] _metricValues = Array.Empty<Label>();
        private Label[] _metricSubs = Array.Empty<Label>();
        private Label _lblAnalysisBox = null!;
        private DataGridView _dgvPlayerHistory = null!;
        private Label _lblHistoryEmpty = null!;

        public StatisticsForm()
        {
            InitializeComponent();
            EnableDoubleBuffer(this);
            BuildUi();

            Load += async (_, _) =>
            {
                await RunAsync(LoadAllTournamentsAsync);
                _loadedOnce = true;
            };

            VisibleChanged += async (_, _) =>
            {
                if (Visible && _loadedOnce)
                    await RunAsync(LoadAllTournamentsAsync);
            };
        }

        // =========================================================================
        // DỰNG GIAO DIỆN
        // =========================================================================
        private void BuildUi()
        {
            BackColor = BgMain;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.5F);

            _pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(74),
                BackColor = BgMain,
                Padding = new Padding(S(20), S(10), S(20), S(8))
            };
            EnableDoubleBuffer(_pnlTop);
            _pnlTop.Paint += TopHeader_Paint;

            var lblTitle = new Label
            {
                AutoSize = true,
                Location = new Point(S(56), S(10)),
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = AccentGold,
                UseMnemonic = false,
                Text = "THỐNG KÊ GIẢI ĐẤU & PHÂN TÍCH CƠ THỦ"
            };

            _lblTournamentMeta = new Label
            {
                AutoSize = true,
                Location = new Point(S(56), S(38)),
                Font = new Font("Segoe UI", 8.8F),
                ForeColor = TextMuted,
                UseMnemonic = false,
                Text = "PHÂN TÍCH CHỈ SỐ GIẢI ĐẤU • MỨC ĐỘ KHẮC NGHIỆT • PHONG ĐỘ & % CHIẾN THẮNG CƠ THỦ"
            };

            _cboTournament = new DarkComboBox { Width = S(340), Height = S(34) };
            _cboTournament.DropDownWidth = S(460);
            _cboTournament.SelectedIndexChanged += async (_, _) =>
            {
                if (_binding) return;
                _selectedPlayerId = null;
                await RunAsync(LoadSelectedTournamentStatsAsync);
            };

            _btnReload = CreateStyledButton("⟳  Tải lại", S(104), S(34), Color.FromArgb(24, 46, 94), TextMain, BorderInput);
            _btnReload.Click += async (_, _) => await RunAsync(LoadAllTournamentsAsync);

            _btnExportCsv = CreateStyledButton("⇩  Xem trước & Xuất file", S(178), S(34), AccentBlue, Color.White, Color.Empty);
            _btnExportCsv.Click += BtnExportCsv_Click;

            _pnlTop.Controls.AddRange(new Control[] { lblTitle, _lblTournamentMeta, _cboTournament, _btnReload, _btnExportCsv });
            _pnlTop.Resize += (_, _) => LayoutTopControls();

            _scrollHost = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = BgMain
            };

            _canvas = new BufferedPanel
            {
                Location = Point.Empty,
                Size = new Size(S(1180), S(1280)),
                BackColor = BgMain
            };
            _scrollHost.Controls.Add(_canvas);

            (_lblSecTournament, _lblSecTournamentSub) = CreateSectionTitle(
                "1. THỐNG KÊ CHỈ SỐ GIẢI ĐẤU",
                "Tổng quan quy mô, tiến độ thi đấu, độ kịch tính và mức độ khắc nghiệt theo số cơ thủ tham gia");

            _kpiCards = new[]
            {
                new KpiCard(IconKind.Players, AccentCyan, "QUY MÔ CƠ THỦ"),
                new KpiCard(IconKind.Schedule, AccentGreen, "TIẾN ĐỘ TRẬN ĐẤU"),
                new KpiCard(IconKind.Trophy, AccentGold, "TỔNG VÁN & KỊCH TÍNH"),
                new KpiCard(IconKind.Stats, AccentOrange, "MỨC ĐỘ KHẮC NGHIỆT")
            };
            foreach (var c in _kpiCards) _canvas.Controls.Add(c);

            _severityPanel = new SeverityGaugePanel();
            _canvas.Controls.Add(_severityPanel);

            BuildTop3Section();

            (_lblSecPlayers, _lblSecPlayersSub) = CreateSectionTitle(
                "3. CHỈ SỐ CƠ THỦ & PHÂN TÍCH % CHIẾN THẮNG TRONG GIẢI",
                "Chọn từng cơ thủ ở bảng bên trái để xem chi tiết tỉ lệ thắng trận, thắng ván, vòng bảng/KO và lịch sử đối đầu");

            BuildPlayersGridCard();
            BuildPlayerDetailCard();

            Controls.Add(_scrollHost);
            Controls.Add(_pnlTop);

            _scrollHost.Resize += (_, _) => LayoutCanvas();
            SizeChanged += (_, _) => { LayoutTopControls(); LayoutCanvas(); };
            LayoutTopControls();
            LayoutCanvas();
        }

        private void TopHeader_Paint(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            int left = S(20);
            int right = _pnlTop.Width - S(20);

            using (var line = new Pen(Color.FromArgb(196, 154, 48), 1f))
                g.DrawLine(line, left, _pnlTop.Height - 1, right, _pnlTop.Height - 1);

            var iconRect = new RectangleF(left, S(16), S(28), S(28));
            using (var halo = new SolidBrush(Color.FromArgb(38, AccentGold)))
                g.FillEllipse(halo, RectangleF.Inflate(iconRect, 4, 4));
            using (var bg = new SolidBrush(Color.FromArgb(24, 48, 102)))
                g.FillEllipse(bg, iconRect);
            using (var pen = new Pen(AccentGold, 1.4f))
                g.DrawEllipse(pen, iconRect);
            UiPaint.DrawIcon(g, IconKind.Stats, RectangleF.Inflate(iconRect, -S(6), -S(6)), AccentGold);
        }

        private void LayoutTopControls()
        {
            if (_pnlTop == null) return;
            int right = _pnlTop.Width - S(20);
            int y = (_pnlTop.Height - S(34)) / 2;

            _btnExportCsv.Location = new Point(right - _btnExportCsv.Width, y);
            _btnReload.Location = new Point(_btnExportCsv.Left - S(8) - _btnReload.Width, y);

            int maxCboW = Math.Max(S(190), Math.Min(S(340), _btnReload.Left - S(460)));
            _cboTournament.Width = maxCboW;
            _cboTournament.Location = new Point(_btnReload.Left - S(10) - _cboTournament.Width, y);
        }

        private (Label title, Label sub) CreateSectionTitle(string title, string sub)
        {
            var t = new Label
            {
                AutoSize = true,
                Text = title,
                ForeColor = AccentGold,
                BackColor = BgMain,
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 10.2F, FontStyle.Bold)
            };
            var s = new Label
            {
                AutoSize = true,
                Text = sub,
                ForeColor = TextMuted,
                BackColor = BgMain,
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.8F)
            };
            _canvas.Controls.Add(t);
            _canvas.Controls.Add(s);
            return (t, s);
        }

        private void BuildTop3Section()
        {
            _pnlTop3Card = CreateRoundedCardPanel();
            _pnlTop3Card.Padding = new Padding(S(16), S(12), S(16), S(14));

            var header = new Panel { Dock = DockStyle.Top, Height = S(30), BackColor = BgCard };
            var lbl = new Label
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                ForeColor = AccentGold,
                Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
                UseMnemonic = false,
                Text = "2. TOP 3 CƠ THỦ PHONG ĐỘ CAO NHẤT GIẢI",
                TextAlign = ContentAlignment.MiddleLeft
            };
            _lblTop3Hint = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.2F, FontStyle.Italic),
                UseMnemonic = false,
                Text = "Điểm phong độ = 40% Tỉ lệ thắng + 25% Thắng ván + 15% Hiệu số ván + 20% Chuỗi thắng gần đây (Bấm thẻ để xem chi tiết)",
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };
            header.Controls.Add(_lblTop3Hint);
            header.Controls.Add(lbl);

            var divider = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderCard };

            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = BgCard,
                Padding = new Padding(0, S(10), 0, 0)
            };
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.334f));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _top3Cards = new[]
            {
                new TopFormCard(1, AccentGold) { Margin = new Padding(0, 0, S(8), 0) },
                new TopFormCard(2, AccentSilver) { Margin = new Padding(S(4), 0, S(4), 0) },
                new TopFormCard(3, AccentBronze) { Margin = new Padding(S(8), 0, 0, 0) }
            };
            for (int i = 0; i < 3; i++)
            {
                _top3Cards[i].PlayerClicked += SelectPlayerInGrid;
                tlp.Controls.Add(_top3Cards[i], i, 0);
            }

            _pnlTop3Card.Controls.Add(tlp);
            _pnlTop3Card.Controls.Add(divider);
            _pnlTop3Card.Controls.Add(header);
            _canvas.Controls.Add(_pnlTop3Card);
        }

        private void BuildPlayersGridCard()
        {
            _pnlPlayersGridCard = CreateRoundedCardPanel();
            _pnlPlayersGridCard.Padding = new Padding(S(16), S(12), S(16), S(14));

            var header = new Panel { Dock = DockStyle.Top, Height = S(36), BackColor = BgCard, Padding = new Padding(0, 0, 0, S(6)) };
            var lbl = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = AccentGold,
                Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold),
                UseMnemonic = false,
                Text = "●  BẢNG CHỈ SỐ CƠ THỦ TRONG GIẢI",
                TextAlign = ContentAlignment.MiddleLeft
            };

            _txtPlayerSearch = new TextBox { PlaceholderText = "Tìm tên, hạng cơ thủ..." };
            _txtPlayerSearch.TextChanged += (_, _) => BindPlayerStatsGrid(_selectedPlayerId);
            _boxPlayerSearch = new DarkSearchBox(_txtPlayerSearch)
            {
                Dock = DockStyle.Right,
                Width = S(210),
                Height = S(30)
            };

            header.Controls.Add(lbl);
            header.Controls.Add(_boxPlayerSearch);

            var divider = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderCard };

            _dgvPlayerStats = new DataGridView { Dock = DockStyle.Fill };
            ConfigureGrid(_dgvPlayerStats, softSelection: false);
            _dgvPlayerStats.Columns.Add(MakeCol("Rank", "#", 36, true));
            _dgvPlayerStats.Columns.Add(MakeCol("PlayerName", "Cơ thủ", 150, false));
            _dgvPlayerStats.Columns.Add(MakeCol("Level", "Hạng", 78, true));
            _dgvPlayerStats.Columns.Add(MakeCol("GroupStage", "Bảng / Vòng", 96, true));
            _dgvPlayerStats.Columns.Add(MakeCol("Record", "T - B", 62, true));
            _dgvPlayerStats.Columns.Add(MakeCol("WinPct", "% Thắng", 74, true));
            _dgvPlayerStats.Columns.Add(MakeCol("RackDiff", "HS Ván", 64, true));
            _dgvPlayerStats.Columns.Add(MakeCol("RackPct", "% Ván", 68, true));
            _dgvPlayerStats.Columns.Add(MakeCol("FormScore", "Phong độ", 76, true));
            _dgvPlayerStats.SelectionChanged += DgvPlayerStats_SelectionChanged;
            _dgvPlayerStats.CellFormatting += DgvPlayerStats_CellFormatting;

            _lblPlayersEmpty = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = BgCard,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9.5F),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "Chưa có cơ thủ nào trong giải đấu này.",
                Visible = false
            };
            _dgvPlayerStats.Controls.Add(_lblPlayersEmpty);

            _pnlPlayersGridCard.Controls.Add(_dgvPlayerStats);
            _pnlPlayersGridCard.Controls.Add(divider);
            _pnlPlayersGridCard.Controls.Add(header);
            _canvas.Controls.Add(_pnlPlayersGridCard);
        }

        private void BuildPlayerDetailCard()
        {
            _pnlPlayerDetailCard = CreateRoundedCardPanel();
            _pnlPlayerDetailCard.Padding = new Padding(S(16), S(12), S(16), S(14));

            var header = new Panel { Dock = DockStyle.Top, Height = S(42), BackColor = BgCard };
            _lblDetailName = new Label
            {
                Dock = DockStyle.Top,
                Height = S(23),
                ForeColor = AccentGold,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                UseMnemonic = false,
                AutoEllipsis = true,
                Text = "●  PHÂN TÍCH CHI TIẾT CƠ THỦ"
            };
            _lblDetailMeta = new Label
            {
                Dock = DockStyle.Top,
                Height = S(18),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5F),
                UseMnemonic = false,
                AutoEllipsis = true,
                Text = "Chọn cơ thủ ở bảng bên trái để xem toàn bộ chỉ số"
            };
            header.Controls.Add(_lblDetailMeta);
            header.Controls.Add(_lblDetailName);

            var divider = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderCard };

            var chartWrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(148),
                BackColor = BgCard,
                Padding = new Padding(0, S(10), 0, S(8))
            };
            _winChart = new PlayerWinChartPanel();
            chartWrap.Controls.Add(_winChart);

            _pnlMetricTiles = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(128),
                BackColor = BgCard,
                Padding = new Padding(0, 0, 0, S(8))
            };
            var tlpMetrics = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 2,
                BackColor = BgCard
            };
            for (int c = 0; c < 3; c++) tlpMetrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
            for (int r = 0; r < 2; r++) tlpMetrics.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            string[] captions =
            {
                "TRẬN ĐẤU", "HIỆU SỐ VÁN", "TB VÁN / TRẬN",
                "CHUỖI THẮNG", "BẢN LĨNH HILL-HILL", "ĐIỂM PHONG ĐỘ"
            };
            Color[] colors = { AccentCyan, AccentGreen, AccentGold, AccentAmber, AccentOrange, AccentBlue };
            _metricValues = new Label[6];
            _metricSubs = new Label[6];

            for (int i = 0; i < 6; i++)
            {
                var tile = CreateMiniMetricTile(captions[i], colors[i], out _metricValues[i], out _metricSubs[i]);
                tile.Margin = new Padding(i % 3 == 0 ? 0 : S(4), i < 3 ? 0 : S(4), i % 3 == 2 ? 0 : S(4), i < 3 ? S(4) : 0);
                tlpMetrics.Controls.Add(tile, i % 3, i / 3);
            }
            _pnlMetricTiles.Controls.Add(tlpMetrics);

            var analysisWrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(52),
                BackColor = BgCard,
                Padding = new Padding(0, 0, 0, S(8))
            };
            _lblAnalysisBox = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(19, 43, 99),
                ForeColor = Color.FromArgb(191, 219, 254),
                Font = new Font("Segoe UI", 8.6F),
                Padding = new Padding(S(10), S(6), S(10), S(6)),
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                Text = "Nhận xét phân tích sẽ hiển thị khi chọn một cơ thủ."
            };
            analysisWrap.Controls.Add(_lblAnalysisBox);

            var histTitle = new Label
            {
                Dock = DockStyle.Top,
                Height = S(22),
                ForeColor = AccentGold,
                Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold),
                UseMnemonic = false,
                Text = "LỊCH SỬ TRẬN ĐẤU TẠI GIẢI",
                TextAlign = ContentAlignment.MiddleLeft
            };

            _dgvPlayerHistory = new DataGridView { Dock = DockStyle.Fill };
            ConfigureGrid(_dgvPlayerHistory, softSelection: true);
            _dgvPlayerHistory.ColumnHeadersHeight = S(30);
            _dgvPlayerHistory.RowTemplate.Height = S(29);
            _dgvPlayerHistory.Columns.Add(MakeCol("Round", "Vòng", 78, false));
            _dgvPlayerHistory.Columns.Add(MakeCol("Opponent", "Đối thủ", 150, false));
            _dgvPlayerHistory.Columns.Add(MakeCol("Score", "Tỉ số", 58, true));
            _dgvPlayerHistory.Columns.Add(MakeCol("Table", "Bàn", 62, true));
            _dgvPlayerHistory.Columns.Add(MakeCol("Result", "Kết quả", 74, true));
            _dgvPlayerHistory.SelectionChanged += (_, _) => _dgvPlayerHistory.ClearSelection();
            _dgvPlayerHistory.CellFormatting += DgvPlayerHistory_CellFormatting;

            _lblHistoryEmpty = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = BgCard,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9F),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "Chưa có trận đấu nào.",
                Visible = true
            };
            _dgvPlayerHistory.Controls.Add(_lblHistoryEmpty);

            _pnlPlayerDetailCard.Controls.Add(_dgvPlayerHistory);
            _pnlPlayerDetailCard.Controls.Add(histTitle);
            _pnlPlayerDetailCard.Controls.Add(analysisWrap);
            _pnlPlayerDetailCard.Controls.Add(_pnlMetricTiles);
            _pnlPlayerDetailCard.Controls.Add(chartWrap);
            _pnlPlayerDetailCard.Controls.Add(divider);
            _pnlPlayerDetailCard.Controls.Add(header);
            _canvas.Controls.Add(_pnlPlayerDetailCard);
        }

        private static Panel CreateMiniMetricTile(string caption, Color accent, out Label lblVal, out Label lblSub)
        {
            var p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgSubCard,
                Padding = new Padding(S(9), S(5), S(6), S(4))
            };
            EnableDoubleBuffer(p);
            p.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new RectangleF(0.5f, 0.5f, p.Width - 1f, p.Height - 1f);
                using var path = RoundRect(r, 7f);
                using (var br = new SolidBrush(BgSubCard)) g.FillPath(br, path);
                using (var pen = new Pen(BorderInput, 1f)) g.DrawPath(pen, path);

                var st = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (var bar = new SolidBrush(accent)) g.FillRectangle(bar, 0, 0, 3f, p.Height);
                g.Restore(st);
            };

            var lblCap = new Label
            {
                Dock = DockStyle.Top,
                Height = S(14),
                ForeColor = TextMuted,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI Semibold", 7.2F, FontStyle.Bold),
                Text = caption,
                UseMnemonic = false
            };
            lblVal = new Label
            {
                Dock = DockStyle.Top,
                Height = S(19),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.6F, FontStyle.Bold),
                Text = "—",
                AutoEllipsis = true,
                UseMnemonic = false
            };
            lblSub = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = accent,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 7.6F),
                Text = "",
                AutoEllipsis = true,
                UseMnemonic = false
            };

            p.Controls.Add(lblSub);
            p.Controls.Add(lblVal);
            p.Controls.Add(lblCap);
            return p;
        }

        private static Panel CreateRoundedCardPanel()
        {
            var p = new Panel { BackColor = BgCard };
            EnableDoubleBuffer(p);
            p.Resize += (_, _) => p.Invalidate();
            p.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var clear = new SolidBrush(BgMain))
                    g.FillRectangle(clear, p.ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, p.Width - 1f, p.Height - 1f);
                if (rect.Width < 24 || rect.Height < 24) return;
                using var path = RoundRect(rect, 12f);
                using (var fill = new SolidBrush(BgCard)) g.FillPath(fill, path);
                using (var pen = new Pen(BorderCard, 1f)) g.DrawPath(pen, path);
            };
            return p;
        }

        private static Button CreateStyledButton(string text, int w, int h, Color bg, Color fg, Color border)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderSize = 0;
            EnableDoubleBuffer(b);
            bool hover = false;
            b.MouseEnter += (_, _) => { hover = true; b.Invalidate(); };
            b.MouseLeave += (_, _) => { hover = false; b.Invalidate(); };
            b.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var clear = new SolidBrush(b.Parent?.BackColor ?? BgMain))
                    g.FillRectangle(clear, b.ClientRectangle);

                Color baseBg = b.BackColor;
                Color baseFg = b.ForeColor;
                Color fill = !b.Enabled ? Color.FromArgb(26, 42, 78)
                    : (hover ? ControlPaint.Light(baseBg, 0.14f) : baseBg);
                var rect = new RectangleF(0.5f, 0.5f, b.Width - 1f, b.Height - 1f);
                using var path = RoundRect(rect, 7f);
                using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                if (border != Color.Empty)
                {
                    using var pen = new Pen(hover && b.Enabled ? AccentCyan : border, 1f);
                    g.DrawPath(pen, path);
                }

                TextRenderer.DrawText(g, b.Text, b.Font, b.ClientRectangle,
                    b.Enabled ? baseFg : TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            return b;
        }

        private static void ConfigureGrid(DataGridView dgv, bool softSelection)
        {
            EnableDoubleBuffer(dgv);
            dgv.ReadOnly = true;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.MultiSelect = false;
            dgv.RowHeadersVisible = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.BackgroundColor = BgCard;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.GridColor = Color.FromArgb(22, 46, 100);
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersHeight = S(34);
            dgv.RowTemplate.Height = S(33);
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            dgv.ColumnHeadersDefaultCellStyle.BackColor = BgGridHead;
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = AccentGold;
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = BgGridHead;
            dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = AccentGold;
            dgv.ColumnHeadersDefaultCellStyle.Font = BoldGridFont;
            dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

            Color selBg = softSelection ? RowSelSoft : RowSel;
            dgv.DefaultCellStyle.BackColor = BgCard;
            dgv.DefaultCellStyle.ForeColor = TextMain;
            dgv.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            dgv.DefaultCellStyle.SelectionBackColor = selBg;
            dgv.DefaultCellStyle.SelectionForeColor = Color.White;
            dgv.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

            dgv.AlternatingRowsDefaultCellStyle.BackColor = RowAlt;
            dgv.AlternatingRowsDefaultCellStyle.ForeColor = TextMain;
            dgv.AlternatingRowsDefaultCellStyle.SelectionBackColor = selBg;
            dgv.AlternatingRowsDefaultCellStyle.SelectionForeColor = Color.White;
            dgv.AlternatingRowsDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
        }

        private static DataGridViewTextBoxColumn MakeCol(string name, string header, float weight, bool center)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (center)
            {
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            return col;
        }

        private void LayoutCanvas()
        {
            if (_layouting || _scrollHost == null || _canvas == null) return;
            _layouting = true;
            try
            {
                int pad = S(20);
                int gap = S(12);
                int scrollW = SystemInformation.VerticalScrollBarWidth + 4;
                int w = Math.Max(S(940), _scrollHost.ClientSize.Width - pad * 2 - scrollW);
                int y = S(14);

                _lblSecTournament.Location = new Point(pad, y);
                _lblSecTournamentSub.Location = new Point(pad, _lblSecTournament.Bottom + S(2));
                y = _lblSecTournamentSub.Bottom + S(10);

                int kpiH = S(92);
                for (int i = 0; i < 4; i++)
                {
                    int x0 = pad + (w + gap) * i / 4;
                    int x1 = pad + (w + gap) * (i + 1) / 4 - gap;
                    _kpiCards[i].SetBounds(x0, y, x1 - x0, kpiH);
                }
                y += kpiH + gap;

                int sevH = S(196);
                _severityPanel.SetBounds(pad, y, w, sevH);
                y += sevH + S(16);

                int top3H = S(192);
                _pnlTop3Card.SetBounds(pad, y, w, top3H);
                y += top3H + S(18);

                _lblSecPlayers.Location = new Point(pad, y);
                _lblSecPlayersSub.Location = new Point(pad, _lblSecPlayers.Bottom + S(2));
                y = _lblSecPlayersSub.Bottom + S(10);

                int leftW = (int)(w * 0.56);
                int rightW = w - leftW - gap;
                int detailH = S(600);

                _pnlPlayersGridCard.SetBounds(pad, y, leftW, detailH);
                _pnlPlayerDetailCard.SetBounds(pad + leftW + gap, y, rightW, detailH);
                y += detailH + S(24);

                _canvas.Size = new Size(w + pad * 2, y);
            }
            finally
            {
                _layouting = false;
            }
        }

        // =========================================================================
        // TẢI DỮ LIỆU TỪ SUPABASE & TÍNH TOÁN THỐNG KÊ
        // =========================================================================
        private async Task RunAsync(Func<Task> action)
        {
            if (_busy) return;
            _busy = true;
            UseWaitCursor = true;
            _btnReload.Enabled = false;
            _cboTournament.Enabled = false;

            try
            {
                if (SupabaseClient.Instance == null)
                    await SupabaseClient.InitializeAsync();
                await action();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không tải được dữ liệu thống kê:\n{ex.Message}",
                    "Lỗi thống kê", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                UseWaitCursor = false;
                _btnReload.Enabled = true;
                _cboTournament.Enabled = true;
            }
        }

        private async Task LoadAllTournamentsAsync()
        {
            var res = await Db.From<TournamentModel>().Get();
            _allTournaments = (res.Models ?? new List<TournamentModel>())
                .Where(t => !string.Equals(t.Status, TournamentStatus.Cancelled, StringComparison.OrdinalIgnoreCase))
                .OrderBy(t => t.Status == TournamentStatus.Ongoing ? 0
                            : t.Status == TournamentStatus.Completed ? 1 : 2)
                .ThenByDescending(t => t.StartDate)
                .ToList();

            Guid? keepId = (_cboTournament.SelectedItem as TournamentChoice)?.Model.Id;

            _binding = true;
            _cboTournament.Items.Clear();
            foreach (var t in _allTournaments)
                _cboTournament.Items.Add(new TournamentChoice(t));

            int idx = keepId.HasValue ? _allTournaments.FindIndex(t => t.Id == keepId.Value) : -1;
            if (idx < 0 && _allTournaments.Count > 0) idx = 0;
            _cboTournament.SelectedIndex = idx;
            _binding = false;

            await LoadSelectedTournamentStatsAsync();
        }

        private async Task LoadSelectedTournamentStatsAsync()
        {
            var choice = _cboTournament.SelectedItem as TournamentChoice;
            if (choice == null)
            {
                _tournament = null;
                _participants = new();
                _matches = new();
                _standings = new();
                _playerStats = new();
                _severityReport = null;
                RenderAll();
                return;
            }

            Guid id = choice.Model.Id;

            var tourTask = TournamentService.GetTournamentAsync(id);
            var partTask = TournamentService.GetParticipantsAsync(id);
            var matchTask = TournamentService.GetMatchesAsync(id);
            var standTask = TournamentService.GetStandingsAsync(id);
            var allPlayersTask = Db.From<PlayerModel>().Get();
            var tablesTask = TableService.GetTablesOverviewAsync();

            await Task.WhenAll(tourTask, partTask, matchTask, standTask, allPlayersTask, tablesTask);

            _tournament = tourTask.Result ?? choice.Model;
            _participants = (partTask.Result ?? new List<PlayerModel>())
                .OrderBy(p => p.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            _matches = matchTask.Result ?? new List<MatchModel>();
            _standings = standTask.Result ?? new List<GroupStanding>();
            _allPlayers = (allPlayersTask.Result.Models ?? new List<PlayerModel>())
                .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
            _tables = tablesTask.Result ?? new List<TableOverview>();

            ComputeStatistics();
            RenderAll();
        }

        private void ComputeStatistics()
        {
            if (_tournament == null) return;

            var groupNames = _standings.ToDictionary(s => s.Group.Id, s => s.Group.GroupName);
            var tableNames = _tables.ToDictionary(o => o.Table.Id, o => o.Table.TableName);

            var playerMap = new Dictionary<Guid, PlayerModel>();
            foreach (var p in _participants) playerMap[p.Id] = p;
            foreach (var m in _matches)
            {
                if (m.Player1Id.HasValue && !playerMap.ContainsKey(m.Player1Id.Value) && _allPlayers.TryGetValue(m.Player1Id.Value, out var p1))
                    playerMap[p1.Id] = p1;
                if (m.Player2Id.HasValue && !playerMap.ContainsKey(m.Player2Id.Value) && _allPlayers.TryGetValue(m.Player2Id.Value, out var p2))
                    playerMap[p2.Id] = p2;
            }

            var statsList = new List<PlayerTournamentStats>();
            int raceTo = Math.Max(1, TournamentService.RaceTo);

            foreach (var p in playerMap.Values)
            {
                var st = new PlayerTournamentStats { Player = p };

                foreach (var gs in _standings)
                {
                    var row = gs.Rows.FirstOrDefault(r => r.Player.Id == p.Id);
                    if (row != null)
                    {
                        st.GroupRank = row.Rank;
                        st.GroupPoints = row.Points;
                        st.GroupRankText = $"Bảng {gs.Group.GroupName} (#{row.Rank})";
                        break;
                    }
                }

                var myMatches = _matches
                    .Where(m => m.Player1Id == p.Id || m.Player2Id == p.Id)
                    .OrderBy(m => m.RoundName == RoundCode.Group ? 0 : 1)
                    .ThenByDescending(m => m.RoundName == RoundCode.Group ? 0 : RoundCode.KnockoutSize(m.RoundName))
                    .ThenBy(m => m.MatchNumber)
                    .ToList();

                st.TotalAssignedMatches = myMatches.Count;
                int runningStreak = 0;

                foreach (var m in myMatches)
                {
                    bool isP1 = m.Player1Id == p.Id;
                    Guid? oppId = isP1 ? m.Player2Id : m.Player1Id;
                    bool bothPlayers = m.Player1Id.HasValue && m.Player2Id.HasValue;
                    bool isKo = RoundCode.IsKnockout(m.RoundName);
                    int koSize = isKo ? RoundCode.KnockoutSize(m.RoundName) : 0;
                    int myScore = isP1 ? m.ScorePlayer1 : m.ScorePlayer2;
                    int oppScore = isP1 ? m.ScorePlayer2 : m.ScorePlayer1;
                    bool isBye = m.Status == MatchStatus.Completed && !bothPlayers;

                    string oppName = oppId.HasValue && _allPlayers.TryGetValue(oppId.Value, out var opp)
                        ? opp.FullName
                        : (isBye ? "BYE (Miễn đấu)" : "(chờ đối thủ)");

                    string tbl = m.TableId.HasValue && tableNames.TryGetValue(m.TableId.Value, out var tn) ? tn : "—";
                    string rText = m.RoundName == RoundCode.Group
                        ? (m.GroupId.HasValue && groupNames.TryGetValue(m.GroupId.Value, out var gn) ? $"Bảng {gn}" : "Vòng bảng")
                        : RoundCode.Display(m.RoundName);

                    string resLabel;
                    bool won = false;

                    if (m.Status == MatchStatus.Completed)
                    {
                        if (isBye)
                        {
                            st.ByeCount++;
                            resLabel = "Miễn đấu";
                        }
                        else
                        {
                            st.Played++;
                            st.RacksWon += myScore;
                            st.RacksLost += oppScore;
                            won = m.WinnerId == p.Id;

                            if (isKo)
                            {
                                st.KoPlayed++;
                                if (won) st.KoWon++;
                                if (koSize == 2)
                                {
                                    if (won) st.IsChampion = true;
                                    else st.IsRunnerUp = true;
                                }
                            }
                            else
                            {
                                st.GroupPlayed++;
                                if (won) st.GroupWon++;
                            }

                            int margin = Math.Abs(myScore - oppScore);
                            if (margin == 1)
                            {
                                st.HillHillPlayed++;
                                if (won) st.HillHillWon++;
                            }

                            if (won)
                            {
                                st.Won++;
                                if (oppScore == 0 || margin >= Math.Max(4, raceTo / 2))
                                    st.DominantWins++;
                                runningStreak++;
                                if (runningStreak > st.BestWinStreak) st.BestWinStreak = runningStreak;
                                resLabel = "Thắng";
                            }
                            else
                            {
                                st.Lost++;
                                runningStreak = 0;
                                resLabel = "Thua";
                            }

                            st.RecentResults.Add(won);
                        }
                    }
                    else if (m.Status == MatchStatus.Ongoing)
                    {
                        st.Ongoing++;
                        resLabel = "Đang đấu";
                    }
                    else
                    {
                        st.Pending++;
                        resLabel = (_tournament.Status == TournamentStatus.Ongoing && bothPlayers && !m.TableId.HasValue)
                            ? "Chờ bàn" : "Chờ đấu";
                    }

                    st.MatchHistory.Add(new PlayerMatchRecord
                    {
                        MatchNumber = m.MatchNumber,
                        RoundText = rText,
                        IsKnockout = isKo,
                        KnockoutSize = koSize,
                        OpponentName = oppName,
                        MyScore = myScore,
                        OppScore = oppScore,
                        IsBye = isBye,
                        IsCompleted = m.Status == MatchStatus.Completed,
                        IsOngoing = m.Status == MatchStatus.Ongoing,
                        IsWon = won,
                        TableName = tbl,
                        StatusLabel = resLabel
                    });
                }

                st.CurrentWinStreak = runningStreak;
                if (st.RecentResults.Count > 5)
                    st.RecentResults = st.RecentResults.Skip(st.RecentResults.Count - 5).ToList();

                var deepestKo = st.MatchHistory.Where(h => h.IsKnockout).OrderBy(h => h.KnockoutSize).FirstOrDefault();
                if (st.IsChampion)
                {
                    st.StageSummary = "Nhà vô địch";
                    if (st.GroupRankText == "—") st.GroupRankText = "Vô địch";
                }
                else if (st.IsRunnerUp)
                {
                    st.StageSummary = "Á quân";
                    if (st.GroupRankText == "—") st.GroupRankText = "Á quân";
                }
                else if (st.Ongoing > 0)
                {
                    var cur = st.MatchHistory.First(h => h.IsOngoing);
                    st.StageSummary = $"Đang đấu ({cur.RoundText})";
                }
                else if (deepestKo != null)
                {
                    st.StageSummary = deepestKo.RoundText;
                    if (st.GroupRankText == "—") st.GroupRankText = deepestKo.RoundText;
                }
                else if (st.Played > 0)
                {
                    st.StageSummary = st.Pending > 0 ? "Đang thi đấu" : "Xong vòng bảng";
                }
                else
                {
                    st.StageSummary = _matches.Count > 0 ? "Chờ ra sân" : "Chưa bốc thăm";
                }

                st.FormScore = CalculateFormScore(st, raceTo);
                st.Tier = GetFormTier(st);
                st.FormBadge = GetFormBadge(st.Tier);
                st.AnalysisComment = BuildPlayerAnalysisComment(st);

                statsList.Add(st);
            }

            _playerStats = statsList
                .OrderByDescending(x => x.Played > 0)
                .ThenByDescending(x => x.FormScore)
                .ThenByDescending(x => x.WinRate)
                .ThenByDescending(x => x.RackDiff)
                .ThenByDescending(x => x.Won)
                .ThenBy(x => x.Player.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (int i = 0; i < _playerStats.Count; i++)
                _playerStats[i].FormRank = i + 1;

            _severityReport = ComputeTournamentSeverity(playerMap.Values.ToList(), raceTo);
        }

        private static double CalculateFormScore(PlayerTournamentStats st, int raceTo)
        {
            if (st.Played == 0) return 0;

            double winComp = st.WinRate * 0.40;
            double rackComp = st.RackWinRate * 0.25;

            double avgDiff = (double)st.RackDiff / st.Played;
            double diffNorm = Math.Clamp((avgDiff + raceTo) / (2.0 * raceTo) * 100.0, 0.0, 100.0);
            double diffComp = diffNorm * 0.15;

            double recentWinPct = st.RecentResults.Count > 0
                ? st.RecentResults.Count(x => x) * 100.0 / st.RecentResults.Count
                : st.WinRate;
            double streakBonus = Math.Min(25.0, st.CurrentWinStreak * 8.0);
            double recentComp = Math.Min(100.0, recentWinPct * 0.75 + streakBonus) * 0.20;

            double raw = winComp + rackComp + diffComp + recentComp;

            double reliability = st.Played switch
            {
                1 => 0.86,
                2 => 0.94,
                _ => 1.00
            };

            double finalScore = raw * reliability + (st.IsChampion ? 3.5 : 0);
            return Math.Round(Math.Clamp(finalScore, 0.0, 100.0), 1);
        }

        private static FormTier GetFormTier(PlayerTournamentStats st)
        {
            if (st.Played == 0) return FormTier.Unplayed;
            if (st.IsChampion) return FormTier.Champion;
            if (st.FormScore >= 82) return FormTier.Dominant;
            if (st.FormScore >= 68) return FormTier.Stable;
            if (st.FormScore >= 52) return FormTier.Good;
            if (st.FormScore >= 38) return FormTier.FindingRhythm;
            return FormTier.NeedsWork;
        }

        private static string GetFormBadge(FormTier tier) => tier switch
        {
            FormTier.Champion => "Đỉnh cao vô địch",
            FormTier.Dominant => "Phong độ hủy diệt",
            FormTier.Stable => "Rất ổn định",
            FormTier.Good => "Phong độ khá",
            FormTier.FindingRhythm => "Đang tìm nhịp",
            FormTier.NeedsWork => "Cần cải thiện",
            _ => "Chưa thi đấu"
        };

        private static string BuildPlayerAnalysisComment(PlayerTournamentStats st)
        {
            if (st.Played == 0)
                return $"{st.Player.FullName} chưa hoàn thành trận đấu chính thức nào trong giải này. Số liệu % chiến thắng sẽ tự động cập nhật sau khi có kết quả từ Bốc thăm.";

            var sb = new StringBuilder();
            if (st.IsChampion)
                sb.Append($"Nhà vô địch: {st.Player.FullName} xuất sắc đăng quang với tỉ lệ thắng {st.WinRate:0.#}% ({st.Won}T-{st.Lost}B). ");
            else if (st.WinRate >= 75)
                sb.Append($"Phong độ áp đảo: {st.Player.FullName} đạt {st.WinRate:0.#}% thắng (TB {st.AvgRacksFor:0.0} ván/trận). ");
            else if (st.WinRate >= 50)
                sb.Append($"Thi đấu ổn định: {st.Player.FullName} đạt {st.WinRate:0.#}% chiến thắng và hiệu số {(st.RackDiff >= 0 ? "+" : "")}{st.RackDiff} ván. ");
            else
                sb.Append($"Đang gặp thử thách: {st.Player.FullName} đạt {st.WinRate:0.#}% thắng ({st.Won}T-{st.Lost}B). ");

            if (st.CurrentWinStreak >= 3)
                sb.Append($"Đang sở hữu chuỗi {st.CurrentWinStreak} trận thắng liên tiếp.");
            else if (st.HillHillPlayed > 0 && st.HillHillWon == st.HillHillPlayed)
                sb.Append($"Bản lĩnh tốt ở các trận căng Hill-Hill ({st.HillHillWon}/{st.HillHillPlayed} thắng).");
            else if (st.DominantWins >= 2)
                sb.Append($"Có {st.DominantWins} chiến thắng áp đảo cách biệt lớn.");
            else
                sb.Append($"Tỉ lệ thắng ván đạt {st.RackWinRate:0.#}% ({st.RacksWon} thắng / {st.RacksLost} thua).");

            return sb.ToString();
        }

        private TournamentSeverityReport ComputeTournamentSeverity(List<PlayerModel> players, int raceTo)
        {
            int n = players.Count;
            int maxP = Math.Max(n, _tournament?.MaxParticipants ?? 0);

            var realCompleted = _matches
                .Where(m => m.Status == MatchStatus.Completed && m.Player1Id.HasValue && m.Player2Id.HasValue)
                .ToList();

            int totalRacks = realCompleted.Sum(m => m.ScorePlayer1 + m.ScorePlayer2);
            int hillHill = realCompleted.Count(m => Math.Abs(m.ScorePlayer1 - m.ScorePlayer2) == 1);
            int dominant = realCompleted.Count(m => Math.Min(m.ScorePlayer1, m.ScorePlayer2) == 0
                || Math.Abs(m.ScorePlayer1 - m.ScorePlayer2) >= Math.Max(4, raceTo / 2));

            bool hasGroup = _matches.Any(m => m.RoundName == RoundCode.Group);
            bool hasKo = _matches.Any(m => RoundCode.IsKnockout(m.RoundName));
            string formatName = (!hasGroup && !hasKo) ? "Chưa bốc thăm"
                : (hasGroup && hasKo ? "Vòng bảng + KO" : (hasGroup ? $"Vòng bảng ({_standings.Count} bảng)" : "Loại trực tiếp"));

            int highSkill = players.Count(p =>
            {
                string r = (p.RankLevel ?? "").Trim().ToLowerInvariant();
                return r.Contains("chuyên") || r == "a" || r == "b" || r.Contains("pro");
            });
            double proRatio = n > 0 ? highSkill * 100.0 / n : 0;

            int koRounds = n > 1 ? (int)Math.Ceiling(Math.Log2(n)) : 0;
            int minWins = hasGroup && _standings.Count > 0
                ? Math.Max(1, (n / Math.Max(1, _standings.Count)) - 1) + (int)Math.Ceiling(Math.Log2(Math.Max(2, _standings.Count * 2)))
                : koRounds;

            int participantBase = n switch
            {
                <= 0 => 0,
                < 4 => 18,
                < 8 => 30 + (n - 4) * 3,
                < 16 => 44 + (n - 8) * 2,
                < 24 => 60 + (n - 16),
                < 32 => 68 + (n - 24) / 2,
                _ => Math.Min(78, 72 + (n - 32) / 4)
            };

            int proBonus = (int)Math.Round(proRatio * 0.14);
            double hillRatio = realCompleted.Count > 0 ? (double)hillHill / realCompleted.Count : 0;
            int dramaBonus = (int)Math.Round(Math.Min(10.0, hillRatio * 28.0));
            int score = n == 0 ? 0 : Math.Clamp(participantBase + proBonus + dramaBonus, 10, 100);

            string level;
            Color color;
            string desc;

            if (n < 2)
            {
                level = "Chưa đủ cơ thủ";
                color = TextMuted;
                desc = "Cần tối thiểu 2 cơ thủ đăng ký để bắt đầu đánh giá mức độ cạnh tranh của giải.";
            }
            else if (n < 8)
            {
                level = "Nhẹ nhàng";
                color = AccentGreen;
                desc = $"Quy mô {n} cơ thủ (xác suất vô địch ~{100.0 / n:0.#}%). Nhịp thi đấu vừa sức, phù hợp giải giao lưu nội bộ.";
            }
            else if (n < 16)
            {
                level = "Trung bình";
                color = AccentCyan;
                desc = $"Quy mô {n} cơ thủ cần thắng ít nhất ~{minWins} trận để lên ngôi. Đòi hỏi sự ổn định qua nhiều lượt đấu.";
            }
            else if (n < 24)
            {
                level = "Cao • Căng thẳng";
                color = AccentAmber;
                desc = $"Đấu trường {n} cơ thủ ({proRatio:0.#}% trình độ cao). Xác suất đăng quang chỉ ~{100.0 / n:0.#}%, sai lầm nhỏ dễ bị loại.";
            }
            else if (n < 32)
            {
                level = "Khắc nghiệt";
                color = AccentOrange;
                desc = $"Giải quy mô lớn {n} cơ thủ với chặng đường dài (~{minWins} trận thắng). Áp lực thể lực và tâm lý rất cao.";
            }
            else
            {
                level = "Siêu khắc nghiệt";
                color = AccentRed;
                desc = $"Đấu trường đỉnh cao {n} cơ thủ! Xác suất vô địch lý thuyết chỉ {100.0 / n:0.0}%, chỉ cơ thủ phong độ xuất sắc nhất mới trụ vững.";
            }

            string champ = "";
            var finalMatch = _matches.FirstOrDefault(m => m.RoundName == RoundCode.Knockout(2));
            if (finalMatch?.Status == MatchStatus.Completed && finalMatch.WinnerId.HasValue
                && _allPlayers.TryGetValue(finalMatch.WinnerId.Value, out var cp))
            {
                champ = cp.FullName;
            }

            return new TournamentSeverityReport
            {
                ParticipantCount = n,
                MaxParticipants = maxP,
                FillRate = maxP > 0 ? n * 100.0 / maxP : 0,
                TotalMatches = _matches.Count,
                CompletedMatches = _matches.Count(m => m.Status == MatchStatus.Completed),
                OngoingMatches = _matches.Count(m => m.Status == MatchStatus.Ongoing),
                PendingMatches = _matches.Count(m => m.Status == MatchStatus.Pending),
                TotalRacks = totalRacks,
                AvgRacksPerMatch = realCompleted.Count > 0 ? (double)totalRacks / realCompleted.Count : 0,
                HillHillMatches = hillHill,
                DominantMatches = dominant,
                ProRatio = proRatio,
                MinWinsToChampion = minWins,
                BaseChampionChance = n > 0 ? 100.0 / n : 0,
                FormatName = formatName,
                ChampionName = champ,
                SeverityScore = score,
                SeverityLevel = level,
                SeverityColor = color,
                SeverityDescription = desc
            };
        }

        // =========================================================================
        // HIỂN THỊ DỮ LIỆU RA GIAO DIỆN
        // =========================================================================
        private void RenderAll()
        {
            if (_tournament == null || _severityReport == null)
            {
                _lblTournamentMeta.Text = "Chưa có giải đấu nào trong hệ thống.";
                foreach (var k in _kpiCards) k.Set("—", "Chưa có dữ liệu");
                _severityPanel.SetReport(null);
                foreach (var c in _top3Cards) c.SetStats(null);
                _dgvPlayerStats.Rows.Clear();
                _lblPlayersEmpty.Visible = true;
                RenderSelectedPlayerDetail(null);
                return;
            }

            var r = _severityReport;
            string champNote = r.ChampionName.Length > 0 ? $"  •  Vô địch: {r.ChampionName}" : "";
            _lblTournamentMeta.Text =
                $"{_tournament.Title}  •  {_tournament.StartDate:dd/MM/yyyy} - {_tournament.EndDate:dd/MM/yyyy}  •  {StatusText(_tournament.Status)}{champNote}";

            _kpiCards[0].Set(
                $"{r.ParticipantCount} / {r.MaxParticipants}",
                $"Lấp đầy {r.FillRate:0.#}%  •  {r.FormatName}");

            double progress = r.TotalMatches > 0 ? r.CompletedMatches * 100.0 / r.TotalMatches : 0;
            _kpiCards[1].Set(
                r.TotalMatches > 0 ? $"{r.CompletedMatches} / {r.TotalMatches}" : "Chưa lập lịch",
                r.TotalMatches > 0 ? $"Hoàn thành {progress:0.#}% • {r.OngoingMatches} đang đấu" : "Chưa bốc thăm");

            _kpiCards[2].Set(
                $"{r.TotalRacks} ván",
                $"TB {r.AvgRacksPerMatch:0.0} ván/trận • {r.HillHillMatches} Hill-Hill");

            _kpiCards[3].Set(
                r.SeverityLevel,
                $"Chỉ số {r.SeverityScore}/100 • Cơ hội VĐ {r.BaseChampionChance:0.#}%",
                r.SeverityColor);

            _severityPanel.SetReport(r);

            var top3 = _playerStats.Where(x => x.Played > 0).Take(3).ToList();
            for (int i = 0; i < 3; i++)
                _top3Cards[i].SetStats(i < top3.Count ? top3[i] : null);

            BindPlayerStatsGrid(_selectedPlayerId);
        }

        private void BindPlayerStatsGrid(Guid? keepPlayerId)
        {
            string kw = _txtPlayerSearch?.Text?.Trim() ?? string.Empty;
            IEnumerable<PlayerTournamentStats> filtered = _playerStats;

            if (!string.IsNullOrEmpty(kw))
            {
                filtered = _playerStats.Where(s =>
                    s.Player.FullName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(s.Player.RankLevel) && s.Player.RankLevel.Contains(kw, StringComparison.OrdinalIgnoreCase)) ||
                    s.GroupRankText.Contains(kw, StringComparison.OrdinalIgnoreCase));
            }

            var list = filtered.ToList();

            _suppressPlayerSel = true;
            _dgvPlayerStats.SuspendLayout();
            _dgvPlayerStats.Rows.Clear();

            foreach (var s in list)
            {
                string diff = s.RackDiff > 0 ? $"+{s.RackDiff}" : s.RackDiff.ToString();
                int idx = _dgvPlayerStats.Rows.Add(
                    s.Played > 0 ? $"#{s.FormRank}" : "—",
                    s.Player.FullName,
                    string.IsNullOrWhiteSpace(s.Player.RankLevel) ? "—" : s.Player.RankLevel,
                    s.GroupRankText,
                    $"{s.Won} - {s.Lost}",
                    s.Played > 0 ? $"{s.WinRate:0.#}%" : "—",
                    s.Played > 0 ? diff : "—",
                    s.Played > 0 ? $"{s.RackWinRate:0.#}%" : "—",
                    s.Played > 0 ? $"{s.FormScore:0.0}" : "—");
                _dgvPlayerStats.Rows[idx].Tag = s.Player.Id;
            }

            _lblPlayersEmpty.Visible = list.Count == 0;
            if (list.Count == 0)
            {
                _lblPlayersEmpty.Text = _playerStats.Count == 0
                    ? "Giải đấu chưa có cơ thủ tham gia."
                    : "Không tìm thấy cơ thủ phù hợp với từ khóa.";
            }

            DataGridViewRow? target = null;
            if (keepPlayerId.HasValue)
            {
                target = _dgvPlayerStats.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(r => r.Tag is Guid id && id == keepPlayerId.Value);
            }
            target ??= _dgvPlayerStats.Rows.Count > 0 ? _dgvPlayerStats.Rows[0] : null;

            _dgvPlayerStats.ClearSelection();
            if (target != null)
            {
                target.Selected = true;
                _dgvPlayerStats.CurrentCell = target.Cells["PlayerName"];
                _selectedPlayerId = target.Tag is Guid id ? id : null;
            }
            else
            {
                _selectedPlayerId = null;
            }

            _dgvPlayerStats.ResumeLayout();
            _suppressPlayerSel = false;

            var selectedObj = _selectedPlayerId.HasValue
                ? _playerStats.FirstOrDefault(x => x.Player.Id == _selectedPlayerId.Value)
                : null;
            RenderSelectedPlayerDetail(selectedObj);
        }

        private void SelectPlayerInGrid(Guid playerId)
        {
            if (!string.IsNullOrEmpty(_txtPlayerSearch.Text))
                _txtPlayerSearch.Clear();

            foreach (DataGridViewRow row in _dgvPlayerStats.Rows)
            {
                if (row.Tag is Guid id && id == playerId)
                {
                    _dgvPlayerStats.ClearSelection();
                    row.Selected = true;
                    _dgvPlayerStats.CurrentCell = row.Cells["PlayerName"];
                    _dgvPlayerStats.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index);
                    return;
                }
            }
        }

        private void DgvPlayerStats_SelectionChanged(object? sender, EventArgs e)
        {
            if (_suppressPlayerSel) return;
            if (_dgvPlayerStats.SelectedRows.Count == 0) return;

            if (_dgvPlayerStats.SelectedRows[0].Tag is Guid id)
            {
                _selectedPlayerId = id;
                var st = _playerStats.FirstOrDefault(x => x.Player.Id == id);
                RenderSelectedPlayerDetail(st);
            }
        }

        private void RenderSelectedPlayerDetail(PlayerTournamentStats? st)
        {
            _winChart.SetStats(st);

            if (st == null)
            {
                _lblDetailName.Text = "●  PHÂN TÍCH CHI TIẾT CƠ THỦ";
                _lblDetailMeta.Text = "Chọn cơ thủ ở bảng bên trái để xem toàn bộ chỉ số";
                for (int i = 0; i < 6; i++)
                {
                    _metricValues[i].Text = "—";
                    _metricSubs[i].Text = "";
                }
                _lblAnalysisBox.Text = "Chưa có cơ thủ được chọn.";
                _dgvPlayerHistory.Rows.Clear();
                _lblHistoryEmpty.Visible = true;
                return;
            }

            _lblDetailName.Text = $"●  {st.Player.FullName.ToUpperInvariant()}";
            string rankStr = string.IsNullOrWhiteSpace(st.Player.RankLevel) ? "Chưa xếp hạng" : $"Hạng {st.Player.RankLevel}";
            _lblDetailMeta.Text = $"{rankStr}  •  {st.GroupRankText}  •  {st.StageSummary}";

            string diffStr = st.RackDiff > 0 ? $"+{st.RackDiff}" : st.RackDiff.ToString();

            _metricValues[0].Text = $"{st.Won} Thắng - {st.Lost} Thua";
            _metricSubs[0].Text = $"Đã đấu {st.Played} • Chờ {st.Pending} • Đang {st.Ongoing}";

            _metricValues[1].Text = st.Played > 0 ? diffStr : "—";
            _metricSubs[1].Text = $"{st.RacksWon} ván thắng / {st.RacksLost} ván thua";

            _metricValues[2].Text = st.Played > 0 ? $"{st.AvgRacksFor:0.0} - {st.AvgRacksAgainst:0.0}" : "—";
            _metricSubs[2].Text = "Ghi được / Bị ghi trung bình";

            _metricValues[3].Text = $"{st.CurrentWinStreak} trận hiện tại";
            _metricSubs[3].Text = $"Dài nhất: {st.BestWinStreak} • Áp đảo: {st.DominantWins}";

            _metricValues[4].Text = st.HillHillPlayed > 0 ? $"{st.HillHillWon} / {st.HillHillPlayed} thắng" : "0 trận";
            _metricSubs[4].Text = "Các trận cách biệt đúng 1 ván";

            _metricValues[5].Text = st.Played > 0 ? $"{st.FormScore:0.0} / 100" : "—";
            _metricSubs[5].Text = st.FormBadge;

            _lblAnalysisBox.Text = st.AnalysisComment;

            _dgvPlayerHistory.SuspendLayout();
            _dgvPlayerHistory.Rows.Clear();
            foreach (var h in st.MatchHistory)
            {
                string score = (h.IsCompleted && !h.IsBye) || h.IsOngoing ? $"{h.MyScore} - {h.OppScore}" : "—";
                _dgvPlayerHistory.Rows.Add(h.RoundText, h.OpponentName, score, h.TableName, h.StatusLabel);
            }
            _dgvPlayerHistory.ClearSelection();
            _dgvPlayerHistory.ResumeLayout();

            _lblHistoryEmpty.Visible = st.MatchHistory.Count == 0;
            if (st.MatchHistory.Count == 0)
                _lblHistoryEmpty.Text = "Cơ thủ chưa có lịch thi đấu trong giải này.";
        }

        // =========================================================================
        // TÔ MÀU BẢNG & XEM TRƯỚC / XUẤT BÁO CÁO CHUẨN VIỆT NAM
        // =========================================================================
        private void DgvPlayerStats_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string col = _dgvPlayerStats.Columns[e.ColumnIndex].Name;
            string val = e.Value?.ToString() ?? "";

            if (col == "Rank")
            {
                e.CellStyle.Font = BoldGridFont;
                e.CellStyle.ForeColor = val switch
                {
                    "#1" => AccentGold,
                    "#2" => AccentSilver,
                    "#3" => AccentBronze,
                    _ => TextMuted
                };
            }
            else if (col == "WinPct" && val.EndsWith("%") && double.TryParse(val.TrimEnd('%'), out double pct))
            {
                e.CellStyle.Font = BoldGridFont;
                e.CellStyle.ForeColor = pct >= 70 ? AccentGreen : (pct >= 45 ? AccentAmber : AccentRed);
            }
            else if (col == "RackDiff" && val != "—")
            {
                e.CellStyle.Font = BoldGridFont;
                e.CellStyle.ForeColor = val.StartsWith("+") ? AccentGreen : (val.StartsWith("-") ? AccentRed : TextMuted);
            }
            else if (col == "FormScore" && val != "—")
            {
                e.CellStyle.Font = BoldGridFont;
                e.CellStyle.ForeColor = AccentGold;
            }
        }

        private void DgvPlayerHistory_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string col = _dgvPlayerHistory.Columns[e.ColumnIndex].Name;
            string val = e.Value?.ToString() ?? "";

            if (col == "Table" && val != "—")
            {
                e.CellStyle.ForeColor = AccentGold;
                e.CellStyle.Font = BoldGridFont;
            }
            else if (col == "Result")
            {
                e.CellStyle.Font = BoldGridFont;
                e.CellStyle.ForeColor = val switch
                {
                    "Thắng" => AccentGreen,
                    "Miễn đấu" => AccentCyan,
                    "Thua" => AccentRed,
                    "Đang đấu" => AccentAmber,
                    "Chờ bàn" => AccentGold,
                    _ => TextMuted
                };
            }
        }

        private ReportDocumentMeta BuildDefaultReportMeta()
        {
            var meta = new ReportDocumentMeta
            {
                ReportDate = DateTime.Now,
                ExportTimestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
                DocumentNumber = $"{DateTime.Now:ddMM}/BC-BTC-{DateTime.Now:yyyy}"
            };

            try
            {
                string topTitle = TopLevelControl?.Text ?? FindForm()?.Text ?? "";
                const string marker = "Xin chào:";
                int idx = topTitle.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    string raw = topTitle[(idx + marker.Length)..].Trim();
                    int openP = raw.LastIndexOf('(');
                    int closeP = raw.LastIndexOf(')');
                    if (openP > 0 && closeP > openP)
                    {
                        meta.PreparedBy = raw[..openP].Trim();
                        string roleCode = raw[(openP + 1)..closeP].Trim().ToUpperInvariant();
                        meta.PreparedRole = roleCode switch
                        {
                            "ADMIN" => "Quản trị viên hệ thống",
                            "REFEREE" => "Trọng tài điều hành",
                            "ORGANIZER" => "Trưởng Ban Tổ chức",
                            _ => roleCode
                        };
                    }
                    else if (!string.IsNullOrWhiteSpace(raw))
                    {
                        meta.PreparedBy = raw;
                    }
                }
            }
            catch
            {
                // Giữ mặc định nếu không đọc được tiêu đề
            }

            return meta;
        }

        private void BtnExportCsv_Click(object? sender, EventArgs e)
        {
            if (_tournament == null || _severityReport == null)
            {
                MessageBox.Show("Chưa có dữ liệu giải đấu để xem trước và xuất báo cáo!",
                    "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var meta = BuildDefaultReportMeta();
            using var preview = new ReportPreviewDialog(_tournament, _severityReport, _playerStats, meta);
            preview.ShowDialog(FindForm() ?? this);
        }

        // Xây dựng nội dung CSV chuẩn văn bản hành chính CHXHCN Việt Nam
        private static List<string[]> BuildOfficialCsvRows(
            TournamentModel tour,
            TournamentSeverityReport r,
            List<PlayerTournamentStats> playerStats,
            ReportDocumentMeta meta)
        {
            string authority = string.IsNullOrWhiteSpace(meta.IssuingAuthority) ? "BAN TỔ CHỨC GIẢI ĐẤU BIDA POOL" : meta.IssuingAuthority.ToUpperInvariant();
            string subUnit = meta.SubUnit.ToUpperInvariant();
            string docNo = string.IsNullOrWhiteSpace(meta.DocumentNumber) ? "01/BC-BTC" : meta.DocumentNumber;
            string locality = string.IsNullOrWhiteSpace(meta.Locality) ? "TP. Hồ Chí Minh" : meta.Locality;
            string dateLine = $"{locality}, ngày {meta.ReportDate:dd} tháng {meta.ReportDate:MM} năm {meta.ReportDate:yyyy}";
            string preparedBy = string.IsNullOrWhiteSpace(meta.PreparedBy) ? "Ban Tổ chức giải đấu" : meta.PreparedBy;
            string dataSource = string.IsNullOrWhiteSpace(meta.DataSource)
                ? "Cơ sở dữ liệu Hệ thống Quản lý Giải đấu Bida Pool (Supabase Cloud)" : meta.DataSource;
            double progress = r.TotalMatches > 0 ? r.CompletedMatches * 100.0 / r.TotalMatches : 0;

            var rows = new List<string[]>
            {
                new[] { authority, "", "", "", "", "", "", "CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM" },
                new[] { subUnit, "", "", "", "", "", "", "Độc lập - Tự do - Hạnh phúc" },
                new[] { $"Số: {docNo}", "", "", "", "", "", "", "------------------------------------" },
                new[] { "", "", "", "", "", "", "", dateLine },
                Array.Empty<string>(),

                new[] { "", "", "", "BÁO CÁO THỐNG KÊ TỔNG HỢP GIẢI ĐẤU & PHÂN TÍCH CƠ THỦ" },
                new[] { "", "", "", $"V/v Tổng kết số liệu chuyên môn, mức độ khắc nghiệt và xếp hạng phong độ giải: {tour.Title}" },
                Array.Empty<string>(),

                new[] { "THÔNG TIN NGUỒN TƯ LIỆU TRÍCH XUẤT" },
                new[] { "Nguồn tư liệu", dataSource },
                new[] { "Bảng dữ liệu truy xuất", meta.SourceTables },
                new[] { "Mã giải đấu (ID)", tour.Id.ToString(), "", "Trạng thái giải", StatusText(tour.Status) },
                new[] { "Thời điểm trích xuất", meta.ExportTimestamp, "", "Người lập báo cáo", $"{preparedBy} ({meta.PreparedRole})" },
                Array.Empty<string>(),

                new[] { "I. THÔNG TIN CHUNG & CHỈ SỐ TỔNG QUAN GIẢI ĐẤU" },
                new[] { "Tên giải đấu", tour.Title, "", "Thời gian tổ chức", $"{tour.StartDate:dd/MM/yyyy} - {tour.EndDate:dd/MM/yyyy}" },
                new[] { "Thể thức thi đấu", r.FormatName, "", "Nhà vô địch", string.IsNullOrEmpty(r.ChampionName) ? "Chưa xác định" : r.ChampionName },
                new[] { "Quy mô cơ thủ", $"{r.ParticipantCount} / {r.MaxParticipants} cơ thủ (Lấp đầy {r.FillRate:0.#}%)", "", "Tiến độ trận đấu", $"{r.CompletedMatches} / {r.TotalMatches} trận (Hoàn thành {progress:0.#}%, đang đấu {r.OngoingMatches})" },
                new[] { "Tổng số ván (racks)", $"{r.TotalRacks} ván (TB {r.AvgRacksPerMatch:0.0} ván/trận)", "", "Độ kịch tính", $"{r.HillHillMatches} trận Hill-Hill; {r.DominantMatches} trận thắng áp đảo" },
                new[] { "Mức độ khắc nghiệt", $"{r.SeverityLevel} ({r.SeverityScore}/100 điểm)", "", "Xác suất VĐ lý thuyết", $"{r.BaseChampionChance:0.0}% (Tối thiểu ~{r.MinWinsToChampion} trận thắng; Trình độ cao: {r.ProRatio:0.#}%)" },
                new[] { "Nhận định chuyên môn", r.SeverityDescription },
                Array.Empty<string>(),

                new[] { "II. XẾP HẠNG TOP 3 CƠ THỦ PHONG ĐỘ CAO NHẤT GIẢI" },
                new[] { "Hạng", "Họ và tên cơ thủ", "Trình độ", "Bảng / Vòng", "Thắng - Thua", "% Thắng trận", "Hiệu số ván", "Chuỗi thắng", "Điểm phong độ", "Đánh giá" }
            };

            var top3 = playerStats.Where(x => x.Played > 0).Take(3).ToList();
            if (top3.Count == 0)
            {
                rows.Add(new[] { "—", "Chưa có trận đấu hoàn thành để xếp hạng Top 3 phong độ." });
            }
            else
            {
                for (int i = 0; i < top3.Count; i++)
                {
                    var s = top3[i];
                    string diff = s.RackDiff > 0 ? $"+{s.RackDiff}" : s.RackDiff.ToString();
                    rows.Add(new[]
                    {
                        $"#{i + 1}",
                        s.Player.FullName,
                        string.IsNullOrWhiteSpace(s.Player.RankLevel) ? "—" : s.Player.RankLevel,
                        s.GroupRankText,
                        $"{s.Won}T - {s.Lost}B",
                        $"{s.WinRate:0.0}%",
                        diff,
                        $"{s.CurrentWinStreak}W",
                        $"{s.FormScore:0.0}",
                        s.FormBadge
                    });
                }
            }
            rows.Add(new[] { "Ghi chú công thức", "Điểm phong độ (0-100) = 40% Tỉ lệ thắng trận + 25% Tỉ lệ thắng ván + 15% Hiệu số ván + 20% Chuỗi phong độ gần nhất." });
            rows.Add(Array.Empty<string>());

            rows.Add(new[] { $"III. BẢNG THỐNG KÊ CHI TIẾT TOÀN BỘ CƠ THỦ TRONG GIẢI ({playerStats.Count} CƠ THỦ)" });
            rows.Add(new[]
            {
                "STT", "Hạng PĐ", "Họ và tên cơ thủ", "Trình độ", "Bảng / Vòng",
                "Trận đã đấu", "Thắng", "Thua", "% Thắng trận",
                "Ván thắng", "Ván thua", "Hiệu số ván", "% Thắng ván",
                "Hill-Hill (T/Tổng)", "Chuỗi thắng", "Điểm phong độ", "Đánh giá phong độ"
            });

            for (int i = 0; i < playerStats.Count; i++)
            {
                var s = playerStats[i];
                string diff = s.RackDiff > 0 ? $"+{s.RackDiff}" : s.RackDiff.ToString();
                rows.Add(new[]
                {
                    (i + 1).ToString(),
                    s.Played > 0 ? $"#{s.FormRank}" : "—",
                    s.Player.FullName,
                    string.IsNullOrWhiteSpace(s.Player.RankLevel) ? "—" : s.Player.RankLevel,
                    s.GroupRankText,
                    s.Played.ToString(),
                    s.Won.ToString(),
                    s.Lost.ToString(),
                    s.Played > 0 ? $"{s.WinRate:0.0}%" : "—",
                    s.RacksWon.ToString(),
                    s.RacksLost.ToString(),
                    s.Played > 0 ? diff : "—",
                    s.Played > 0 ? $"{s.RackWinRate:0.0}%" : "—",
                    s.HillHillPlayed > 0 ? $"{s.HillHillWon} trên {s.HillHillPlayed}" : "0",
                    s.CurrentWinStreak.ToString(),
                    s.Played > 0 ? $"{s.FormScore:0.0}" : "—",
                    s.FormBadge
                });
            }

            if (playerStats.Count > 0)
            {
                double avgForm = playerStats.Any(x => x.Played > 0) ? playerStats.Where(x => x.Played > 0).Average(x => x.FormScore) : 0;
                rows.Add(new[]
                {
                    "", "", $"TỔNG CỘNG ({playerStats.Count} cơ thủ)", "", "",
                    playerStats.Sum(x => x.Played).ToString(),
                    playerStats.Sum(x => x.Won).ToString(),
                    playerStats.Sum(x => x.Lost).ToString(),
                    "—",
                    playerStats.Sum(x => x.RacksWon).ToString(),
                    playerStats.Sum(x => x.RacksLost).ToString(),
                    "0", "—", r.HillHillMatches.ToString(), "—",
                    avgForm > 0 ? $"{avgForm:0.0}" : "—", "Trung bình giải"
                });
            }

            rows.Add(Array.Empty<string>());
            rows.Add(new[] { "IV. XÁC NHẬN & LƯU TRỮ TƯ LIỆU" });
            rows.Add(new[] { "Nơi nhận:", "", "", "", "", "", "", dateLine });
            rows.Add(new[] { "• Ban Tổ chức giải đấu;", "", "", "", "", "", "", "NGƯỜI LẬP BÁO CÁO" });
            rows.Add(new[] { "• Tổ Trọng tài điều hành;", "", "", "", "", "", "", "(Ký, ghi rõ họ tên)" });
            rows.Add(new[] { "• Lưu: Văn thư, Hệ thống QL Bida Pool.", "", "", "", "", "", "", "" });
            rows.Add(Array.Empty<string>());
            rows.Add(new[] { "", "", "", "", "", "", "", preparedBy });
            rows.Add(new[] { "", "", "", "", "", "", "", meta.PreparedRole });

            return rows;
        }

        private static string FormatCsvCell(string? value)
        {
            string s = value ?? "";
            if (s.Length == 0) return "";
            if ("=+-@".IndexOf(s[0]) >= 0 && !double.TryParse(s.TrimEnd('%'), out _))
                s = " " + s;
            return $"\"{s.Replace("\"", "\"\"")}\"";
        }

        private static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
            return string.IsNullOrWhiteSpace(cleaned) ? "GiaiDau" : cleaned.Replace(' ', '_');
        }

        private static string StatusText(string? status) => status switch
        {
            TournamentStatus.Draft => "Sắp diễn ra",
            TournamentStatus.Ongoing => "Đang diễn ra",
            TournamentStatus.Completed => "Đã kết thúc",
            TournamentStatus.Cancelled => "Đã hủy",
            _ => status ?? ""
        };
    }
}