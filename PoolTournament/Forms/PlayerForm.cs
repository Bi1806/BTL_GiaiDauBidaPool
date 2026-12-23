using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;
using System.ComponentModel;

namespace PoolTournament
{
    public partial class PlayerForm : Form
    {
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static readonly ConcurrentDictionary<string, byte[]> _avatarCache = new ConcurrentDictionary<string, byte[]>();
        private static readonly Font BoldGridFont = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);

        // Regex chuẩn: SĐT bắt đầu bằng 0 và đúng 10 chữ số
        private static readonly Regex PhoneRegex = new Regex(@"^0\d{9}$", RegexOptions.Compiled);
        // Regex chuẩn: Chỉ nhận @gmail.com, không có 2 dấu chấm liên tiếp, không chấm đầu/cuối phần tên
        private static readonly Regex GmailRegex = new Regex(@"^[a-zA-Z0-9]+(\.[a-zA-Z0-9]+)*@gmail\.com$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private List<PlayerModel> _allPlayersCache = new List<PlayerModel>();
        private List<TournamentModel> _allTournamentsCache = new List<TournamentModel>();
        private CancellationTokenSource? _selectionCts;
        private CancellationTokenSource? _tourDetailCts;
        private Guid? _selectedPlayerId = null;
        private Guid? _selectedTournamentId = null;
        private string? _selectedLocalImagePath;
        private bool _suppressSelectionChanged = false;
        private bool _suppressTourSelectionChanged = false;
        private bool _loadedOnce = false;
        private bool _actionsBusy = false;

        private enum BtnIconKind { None, Plus, Edit, Trash, Refresh }

        // =========================================================
        // CUSTOM CONTROLS ĐỒNG BỘ TÔNG TỐI (KHÔNG VIỀN TRẮNG WINDOWS)
        // =========================================================
        private sealed class DarkInputPanel : Panel
        {
            private readonly TextBox _tb;
            private readonly bool _isSearch;
            private bool _focused;

            public DarkInputPanel(TextBox tb, bool isSearch)
            {
                _tb = tb;
                _isSearch = isSearch;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = BgCard;
                Cursor = Cursors.IBeam;

                _tb.BorderStyle = BorderStyle.None;
                _tb.BackColor = BgInput;
                _tb.ForeColor = TextMain;
                _tb.Font = new Font("Segoe UI", 9.5F);
                _tb.Enter += (_, _) => { _focused = true; _tb.BackColor = BgInputFocus; Invalidate(); };
                _tb.Leave += (_, _) => { _focused = false; _tb.BackColor = BgInput; Invalidate(); };

                Controls.Add(_tb);
                Click += (_, _) => _tb.Focus();
                Resize += (_, _) => PositionInner();
                Layout += (_, _) => PositionInner();
            }

            private void PositionInner()
            {
                int leftPad = _isSearch ? 28 : 10;
                int rightPad = 10;
                int w = Math.Max(20, Width - leftPad - rightPad);
                int y = Math.Max(2, (Height - _tb.Height) / 2);
                _tb.SetBounds(leftPad, y, w, _tb.Height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color parentBg = Parent?.BackColor ?? BgCard;
                using (var clear = new SolidBrush(parentBg))
                    g.FillRectangle(clear, ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using var path = CreateRoundedPath(rect, 6f);
                using (var fill = new SolidBrush(_focused ? BgInputFocus : BgInput))
                    g.FillPath(fill, path);
                using (var pen = new Pen(_focused ? AccentFocus : BorderInput, 1f))
                    g.DrawPath(pen, path);

                if (_isSearch)
                {
                    float cy = Height / 2f;
                    using var p = new Pen(_focused ? AccentFocus : TextMuted, 1.5f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    };
                    g.DrawEllipse(p, 9f, cy - 5.5f, 9f, 9f);
                    g.DrawLine(p, 16.5f, cy + 2f, 20.5f, cy + 6f);
                }
            }
        }

        private sealed class DarkComboBox : ComboBox
        {
            private const int WM_PAINT = 0x000F;
            private bool _hover;

            [DefaultValue("")]
            public string Placeholder { get; set; } = string.Empty;

            public DarkComboBox()
            {
                DropDownStyle = ComboBoxStyle.DropDownList;
                FlatStyle = FlatStyle.Flat;
                DrawMode = DrawMode.OwnerDrawFixed;
                BackColor = BgInput;
                ForeColor = TextMain;
                Font = new Font("Segoe UI", 9.5F);
                ItemHeight = 24;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            protected override void OnDropDown(EventArgs e) { Invalidate(); base.OnDropDown(e); }
            protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }
            protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0) return;

                bool inList = (e.State & DrawItemState.ComboBoxEdit) == 0;
                bool selected = inList && (e.State & DrawItemState.Selected) != 0;

                using (var bg = new SolidBrush(selected ? AccentBlue : BgInput))
                    e.Graphics.FillRectangle(bg, e.Bounds);

                string text = GetItemText(Items[e.Index]);
                var bounds = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 12), e.Bounds.Height);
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
                    using var path = CreateRoundedPath(rect, 6f);
                    using (var fill = new SolidBrush(active ? BgInputFocus : BgInput))
                        g.FillPath(fill, path);

                    Color border = active ? AccentFocus : (_hover ? Color.FromArgb(56, 106, 194) : BorderInput);
                    using (var pen = new Pen(border, 1f))
                        g.DrawPath(pen, path);

                    bool hasVal = SelectedIndex >= 0 && SelectedItem != null;
                    string text = hasVal ? GetItemText(SelectedItem) : Placeholder;
                    var textRect = new Rectangle(10, 0, Math.Max(10, Width - 32), Height);
                    TextRenderer.DrawText(g, text, Font, textRect, hasVal ? TextMain : TextMuted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

                    // Mũi tên chevron mảnh bên phải
                    float ax = Width - 15f;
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

        private sealed class RoundedAvatarBox : PictureBox
        {
            public RoundedAvatarBox()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs pe)
            {
                var g = pe.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color parentBg = Parent?.BackColor ?? BgCard;
                using (var clear = new SolidBrush(parentBg))
                    g.FillRectangle(clear, ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using var path = CreateRoundedPath(rect, 10f);

                using (var fill = new SolidBrush(BgInput))
                    g.FillPath(fill, path);

                if (Image != null)
                {
                    var state = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                    float scale = Math.Max(rect.Width / Image.Width, rect.Height / Image.Height);
                    float w = Image.Width * scale;
                    float h = Image.Height * scale;
                    float x = rect.X + (rect.Width - w) / 2f;
                    float y = rect.Y + (rect.Height - h) * 0.25f;
                    g.DrawImage(Image, x, y, w, h);
                    g.Restore(state);
                }
                else
                {
                    var iconRect = new RectangleF((Width - 44) / 2f, (Height - 44) / 2f, 44, 44);
                    UiPaint.DrawIcon(g, IconKind.Players, iconRect, Color.FromArgb(72, 102, 158));
                }

                using var pen = new Pen(Color.FromArgb(46, 86, 160), 1.2f);
                g.DrawPath(pen, path);
            }
        }

        private sealed class DetailStatBox : Panel
        {
            private readonly string _label;
            private readonly Color _accent;
            private string _value = "—";
            private string _sub = "";

            public DetailStatBox(string label, Color accent)
            {
                _label = label;
                _accent = accent;
                Dock = DockStyle.Fill;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = BgCard;
            }

            public void SetValue(string value, string sub)
            {
                _value = value;
                _sub = sub;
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
                if (rect.Width < 20 || rect.Height < 20) return;

                using var path = CreateRoundedPath(rect, 8f);
                using (var fill = new SolidBrush(BgInput))
                    g.FillPath(fill, path);
                using (var pen = new Pen(BorderInput, 1f))
                    g.DrawPath(pen, path);

                // Vệt màu nhỏ bên trái
                var state = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (var bar = new SolidBrush(_accent))
                    g.FillRectangle(bar, 0, 0, 3.5f, Height);
                g.Restore(state);

                float x = 11f;
                float w = Math.Max(20f, Width - x - 8f);
                using var sf = new StringFormat(StringFormat.GenericTypographic)
                {
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                };
                using var fLbl = new Font("Segoe UI Semibold", 7.2F, FontStyle.Bold, GraphicsUnit.Point);
                using var fVal = new Font("Segoe UI", 9.8F, FontStyle.Bold, GraphicsUnit.Point);
                using var fSub = new Font("Segoe UI", 7.8F, FontStyle.Regular, GraphicsUnit.Point);
                using var bLbl = new SolidBrush(TextMuted);
                using var bVal = new SolidBrush(TextMain);
                using var bSub = new SolidBrush(_accent);

                float hLbl = g.MeasureString(_label, fLbl, (int)w, sf).Height;
                float hVal = g.MeasureString(_value, fVal, (int)w, sf).Height;
                float hSub = g.MeasureString(_sub.Length == 0 ? " " : _sub, fSub, (int)w, sf).Height;
                float y = Math.Max(4f, (Height - (hLbl + 2f + hVal + 1f + hSub)) / 2f);

                g.DrawString(_label, fLbl, bLbl, new RectangleF(x, y, w, hLbl + 2f), sf);
                y += hLbl + 2f;
                g.DrawString(_value, fVal, bVal, new RectangleF(x, y, w, hVal + 2f), sf);
                y += hVal + 1f;
                g.DrawString(_sub, fSub, bSub, new RectangleF(x, y, w, hSub + 2f), sf);
            }
        }

        public PlayerForm()
        {
            InitializeComponent();
            EnableDoubleBuffer(this);
            EnableDoubleBuffer(dgvPlayers);
            EnableDoubleBuffer(dgvTournaments);
            EnableDoubleBuffer(dgvPlayerMatches);
            ApplyModernTheme();

            // Cho phép chọn nhiều cơ thủ để xóa (Ctrl + click, Shift + click, Ctrl + A)
            dgvPlayers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvPlayers.MultiSelect = true;
            dgvPlayers.SelectionChanged += (_, _) => UpdateActionButtons();

            // Chặn nhập chữ cái trực tiếp ở ô Số điện thoại
            txtPhone.KeyPress += TxtPhone_KeyPress;

            this.Load += PlayerForm_Load;
            this.VisibleChanged += PlayerForm_VisibleChanged;
            this.Resize += (s, e) => ApplySplitterRatio();
        }

        private static void EnableDoubleBuffer(Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(c, true, null);
        }

        #region Giao diện hiện đại (Bo góc, Icon Vector, Tô màu trạng thái)

        private void ApplyModernTheme()
        {
            /// Vẽ biểu tượng bi số 8 vàng sắc nét bằng vector (tự giãn theo DPI, không bao giờ tràn số)
            EnableDoubleBuffer(pnlHeader);
            pnlHeaderAccent.Visible = false;
            pnlHeader.Resize += (_, _) => pnlHeader.Invalidate();
            lblHeaderTitle.SizeChanged += (_, _) => pnlHeader.Invalidate();
            lblHeaderSub.SizeChanged += (_, _) => pnlHeader.Invalidate();

            pnlHeader.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                int leftEdge = pnlContent.Padding.Left;
                int rightEdge = pnlHeader.Width - pnlContent.Padding.Right;

                // Đường kẻ mảnh vàng liền mép với 2 cột thẻ bên dưới
                using (var linePen = new Pen(Color.FromArgb(196, 154, 48), 1f))
                    g.DrawLine(linePen, leftEdge, pnlHeader.Height - 1, rightEdge, pnlHeader.Height - 1);

                // Tính kích thước & vị trí bi động theo chữ thực tế (tránh lỗi lệch DPI)
                float textTop = lblHeaderTitle.Top;
                float textBottom = lblHeaderSub.Bottom;
                float textH = Math.Max(28f, textBottom - textTop);
                float maxW = Math.Max(28f, lblHeaderTitle.Left - leftEdge - 10f);
                float ballSize = Math.Clamp(Math.Min(textH * 0.88f, maxW), 28f, 44f);
                float ballX = leftEdge;
                float ballY = Math.Clamp(
                    textTop + (textH - ballSize) / 2f,
                    4f,
                    Math.Max(4f, pnlHeader.Height - ballSize - 5f));

                var ballRect = new RectangleF(ballX, ballY, ballSize, ballSize);

                // 1. Quầng sáng nhẹ
                var haloRect = RectangleF.Inflate(ballRect, ballSize * 0.12f, ballSize * 0.12f);
                using (var halo = new SolidBrush(Color.FromArgb(32, AccentGold)))
                    g.FillEllipse(halo, haloRect);

                // 2. Thân bi vàng đổ bóng khối (TileFlipXY để không lộ vạch nối gradient)
                using (var br = new LinearGradientBrush(
                    ballRect,
                    Color.FromArgb(255, 226, 122),
                    Color.FromArgb(204, 138, 18),
                    45f))
                {
                    br.WrapMode = WrapMode.TileFlipXY;
                    g.FillEllipse(br, ballRect);
                }

                // 3. Điểm bắt sáng góc trái trên
                var shineRect = new RectangleF(
                    ballRect.X + ballSize * 0.18f,
                    ballRect.Y + ballSize * 0.10f,
                    ballSize * 0.36f,
                    ballSize * 0.22f);
                using (var shine = new SolidBrush(Color.FromArgb(95, 255, 255, 255)))
                    g.FillEllipse(shine, shineRect);

                // 4. Lỗ tròn nền tối rộng thoáng (58% đường kính bi)
                float innerSize = ballSize * 0.58f;
                var inner = new RectangleF(
                    ballRect.X + (ballSize - innerSize) / 2f,
                    ballRect.Y + (ballSize - innerSize) / 2f,
                    innerSize,
                    innerSize);
                using (var wb = new SolidBrush(BgHeader))
                    g.FillEllipse(wb, inner);

                // 5. Vẽ số "8" bằng vector GraphicsPath -> căn giữa chuẩn theo hình dáng thực, không thể tràn
                using var gp = new GraphicsPath();
                gp.AddString(
                    "8",
                    lblHeaderTitle.Font.FontFamily,
                    (int)FontStyle.Bold,
                    100f,
                    PointF.Empty,
                    StringFormat.GenericTypographic);

                var b = gp.GetBounds();
                if (b.Width > 0 && b.Height > 0)
                {
                    float scale = Math.Min((inner.Width * 0.56f) / b.Width, (inner.Height * 0.64f) / b.Height);
                    using var m = new Matrix();
                    m.Translate(-(b.X + b.Width / 2f), -(b.Y + b.Height / 2f), MatrixOrder.Append);
                    m.Scale(scale, scale, MatrixOrder.Append);
                    m.Translate(inner.X + inner.Width / 2f, inner.Y + inner.Height / 2f, MatrixOrder.Append);
                    gp.Transform(m);
                }

                using (var tb = new SolidBrush(AccentGold))
                    g.FillPath(tb, gp);
            };

            // Bo góc cho hộp tổng số giải màu xanh
            EnableDoubleBuffer(lblTotalTournaments);
            lblTotalTournaments.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var clear = new SolidBrush(BgCard))
                    g.FillRectangle(clear, lblTotalTournaments.ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, lblTotalTournaments.Width - 1f, lblTotalTournaments.Height - 1f);
                using var path = CreateRoundedPath(rect, 6f);
                using (var fill = new SolidBrush(BgSummaryBar))
                    g.FillPath(fill, path);
                using (var pen = new Pen(Color.FromArgb(36, 72, 148), 1f))
                    g.DrawPath(pen, path);

                var textRect = new Rectangle(12, 0, lblTotalTournaments.Width - 24, lblTotalTournaments.Height);
                TextRenderer.DrawText(g, lblTotalTournaments.Text, lblTotalTournaments.Font, textRect, TextInfoBlue,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };

            // Bo góc và viền sắc nét cho 4 thẻ chính
            StyleRoundedCard(gbPlayerInfo, 12);
            StyleRoundedCard(pnlPlayersCard, 12);
            StyleRoundedCard(gbTournaments, 12);
            StyleRoundedCard(gbTourDetail, 12);

            // Bo góc + icon vector + hover mượt cho các nút bấm
            StyleRoundedButton(btnAdd, AccentBlue, Color.FromArgb(59, 130, 246), Color.Empty, 6, BtnIconKind.Plus);
            StyleRoundedButton(btnUpdate, AccentAmber, Color.FromArgb(245, 158, 11), Color.Empty, 6, BtnIconKind.Edit);
            StyleRoundedButton(btnDelete, AccentRed, Color.FromArgb(239, 68, 68), Color.Empty, 6, BtnIconKind.Trash);
            StyleRoundedButton(btnClear, BtnSecondary, Color.FromArgb(36, 66, 128), BorderInput, 6, BtnIconKind.Refresh);
            StyleRoundedButton(btnChooseAvatar, BtnSecondary, Color.FromArgb(36, 66, 128), BorderInput, 6, BtnIconKind.None);

            // Tô màu cột trạng thái & kết quả trên 3 bảng
            dgvPlayers.CellFormatting += DgvPlayers_CellFormatting;
            dgvTournaments.CellFormatting += DgvTournaments_CellFormatting;
            dgvPlayerMatches.CellFormatting += DgvPlayerMatches_CellFormatting;
        }

        private static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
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

        private static void StyleRoundedCard(Panel card, float radius)
        {
            EnableDoubleBuffer(card);
            card.Resize += (_, _) => card.Invalidate();
            card.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var bgBrush = new SolidBrush(BgMain))
                    g.FillRectangle(bgBrush, card.ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, card.Width - 1f, card.Height - 1f);
                if (rect.Width <= radius * 2 || rect.Height <= radius * 2) return;

                using var path = CreateRoundedPath(rect, radius);
                using (var fill = new SolidBrush(BgCard))
                    g.FillPath(fill, path);
                using (var pen = new Pen(BorderCard, 1f))
                    g.DrawPath(pen, path);
            };
        }

        private static void StyleRoundedButton(Button btn, Color normalBg, Color hoverBg, Color borderColor, float radius, BtnIconKind icon)
        {
            EnableDoubleBuffer(btn);
            bool isHover = false;

            btn.MouseEnter += (_, _) => { isHover = true; btn.Invalidate(); };
            btn.MouseLeave += (_, _) => { isHover = false; btn.Invalidate(); };

            btn.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color parentBg = btn.Parent?.BackColor ?? BgCard;
                using (var clearBrush = new SolidBrush(parentBg))
                    g.FillRectangle(clearBrush, btn.ClientRectangle);

                Color fillColor = !btn.Enabled
                    ? Color.FromArgb(26, 42, 78)
                    : (isHover ? hoverBg : normalBg);
                Color textColor = btn.Enabled ? btn.ForeColor : TextMuted;

                var rect = new RectangleF(0.5f, 0.5f, btn.Width - 1f, btn.Height - 1f);
                using var path = CreateRoundedPath(rect, radius);
                using (var fill = new SolidBrush(fillColor))
                    g.FillPath(fill, path);

                if (borderColor != Color.Empty)
                {
                    using var pen = new Pen(isHover && btn.Enabled ? AccentFocus : borderColor, 1f);
                    g.DrawPath(pen, path);
                }

                var textSize = TextRenderer.MeasureText(g, btn.Text, btn.Font, Size.Empty, TextFormatFlags.NoPadding);
                int iconW = icon == BtnIconKind.None ? 0 : 14;
                int gap = icon == BtnIconKind.None ? 0 : 6;
                int totalW = iconW + gap + textSize.Width;
                int startX = Math.Max(6, (btn.Width - totalW) / 2);

                if (icon != BtnIconKind.None)
                {
                    DrawButtonVectorIcon(g, icon, startX, (btn.Height - 12) / 2f, 12f, textColor);
                }

                var textRect = new Rectangle(startX + iconW + gap, 0, btn.Width - (startX + iconW + gap), btn.Height);
                TextRenderer.DrawText(
                    g,
                    btn.Text,
                    btn.Font,
                    textRect,
                    textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
        }

        private static void DrawButtonVectorIcon(Graphics g, BtnIconKind kind, float x, float y, float s, Color c)
        {
            using var pen = new Pen(c, 1.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };

            switch (kind)
            {
                case BtnIconKind.Plus:
                    g.DrawLine(pen, x + s / 2f, y + 1.5f, x + s / 2f, y + s - 1.5f);
                    g.DrawLine(pen, x + 1.5f, y + s / 2f, x + s - 1.5f, y + s / 2f);
                    break;

                case BtnIconKind.Edit:
                    g.DrawLine(pen, x + 2f, y + s - 2f, x + s - 2.5f, y + 2.5f);
                    g.DrawLine(pen, x + s - 4.5f, y + 1.5f, x + s - 1.5f, y + 4.5f);
                    g.DrawLine(pen, x + 1.5f, y + s - 1.5f, x + 4.5f, y + s - 1.5f);
                    break;

                case BtnIconKind.Trash:
                    g.DrawLine(pen, x + 1.5f, y + 3f, x + s - 1.5f, y + 3f);
                    g.DrawLine(pen, x + 4.2f, y + 1.2f, x + s - 4.2f, y + 1.2f);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(x + 2.8f, y + 3f),
                        new PointF(x + 3.5f, y + s - 1.2f),
                        new PointF(x + s - 3.5f, y + s - 1.2f),
                        new PointF(x + s - 2.8f, y + 3f)
                    });
                    break;

                case BtnIconKind.Refresh:
                    g.DrawArc(pen, x + 1.5f, y + 1.5f, s - 3f, s - 3f, -55, 290);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(x + s - 4.2f, y + 1.2f),
                        new PointF(x + s - 1.6f, y + 3.2f),
                        new PointF(x + s - 4.5f, y + 4.8f)
                    });
                    break;
            }
        }

        private void DgvPlayers_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvPlayers.Columns[e.ColumnIndex].Name != "Status") return;

            string status = e.Value?.ToString()?.ToLowerInvariant() ?? string.Empty;
            e.CellStyle.ForeColor = status switch
            {
                "active" => Color.FromArgb(96, 165, 250),
                "suspended" => Color.FromArgb(251, 191, 36),
                "inactive" => Color.FromArgb(148, 163, 184),
                _ => TextMain
            };
            e.CellStyle.Font = BoldGridFont;
        }

        private void DgvTournaments_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvTournaments.Columns[e.ColumnIndex].Name != "StatusText") return;

            string status = e.Value?.ToString() ?? string.Empty;
            Color color = status switch
            {
                "Đang diễn ra" => Color.FromArgb(52, 211, 153),
                "Đã kết thúc" => Color.FromArgb(216, 132, 178),
                "Sắp diễn ra" => Color.FromArgb(251, 191, 36),
                "Đã hủy" => Color.FromArgb(248, 113, 113),
                _ => TextMain
            };
            e.CellStyle.ForeColor = color;
            e.CellStyle.SelectionForeColor = color;
            e.CellStyle.Font = BoldGridFont;
        }

        private void DgvPlayerMatches_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string colName = dgvPlayerMatches.Columns[e.ColumnIndex].Name;
            string val = e.Value?.ToString() ?? string.Empty;

            if (colName == "Table" && val != "—")
            {
                e.CellStyle.ForeColor = AccentGold;
                e.CellStyle.Font = BoldGridFont;
            }
            else if (colName == "Result")
            {
                e.CellStyle.ForeColor = val switch
                {
                    "Thắng" => Color.FromArgb(52, 211, 153),
                    "Miễn đấu" => Color.FromArgb(96, 165, 250),
                    "Thua" => Color.FromArgb(248, 113, 113),
                    "Đang đấu" => Color.FromArgb(251, 191, 36),
                    "Chờ bàn" => AccentGold,
                    _ => TextMuted
                };
                e.CellStyle.Font = BoldGridFont;
            }
        }

        private void NotifyDashboardChanged()
        {
            if (!IsDisposed && this.FindForm() is MainForm mainForm)
                _ = mainForm.RefreshDashboardDataAsync();
        }

        #endregion

        private void ApplySplitterRatio()
        {
            if (splitContainer == null || splitContainer.Width < 920) return;

            const int min1 = 520;
            const int min2 = 380;
            int max = splitContainer.Width - min2 - splitContainer.SplitterWidth;
            if (max < min1) return;

            splitContainer.Panel1MinSize = min1;
            splitContainer.Panel2MinSize = min2;

            int want = (int)(splitContainer.Width * 0.56);
            splitContainer.SplitterDistance = Math.Clamp(want, min1, max);
        }

        private async void PlayerForm_Load(object? sender, EventArgs e)
        {
            if (AuthSession.IsAdmin)
                await AuthService.SyncMissingPlayerAccountsAsync();
            ApplySplitterRatio();
            bool canManage = AuthSession.CanManagePlayers;
            gbPlayerInfo.Enabled = canManage;
            btnAdd.Visible = btnUpdate.Visible = btnDelete.Visible = btnClear.Visible = btnChooseAvatar.Visible = canManage;

            try
            {
                if (SupabaseClient.Instance == null)
                    await SupabaseClient.InitializeAsync();

                var playersTask = LoadPlayerDataAsync();
                var toursTask = LoadAllTournamentsCacheAsync();
                await Task.WhenAll(playersTask, toursTask);
                _loadedOnce = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Khởi tạo kết nối Supabase thất bại: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Tự động đồng bộ lại dữ liệu bốc thăm & tỉ số mới nhất mỗi khi chuyển từ DrawForm quay lại PlayerForm
        // Tự động đồng bộ lại danh sách cơ thủ (trạng thái active/inactive) và dữ liệu giải mỗi khi quay lại PlayerForm
        private async void PlayerForm_VisibleChanged(object? sender, EventArgs e)
        {
            if (!Visible || !_loadedOnce || SupabaseClient.Instance == null) return;
            try
            {
                Guid? keepPlayerId = _selectedPlayerId;
                Guid? keepTourId = _selectedTournamentId;

                await Task.WhenAll(
                    LoadPlayerDataAsync(keepPlayerId),
                    LoadAllTournamentsCacheAsync());

                if (keepPlayerId.HasValue)
                {
                    var refreshed = _allPlayersCache.FirstOrDefault(p => p.Id == keepPlayerId.Value);
                    if (refreshed != null)
                        cbStatus.SelectedItem = refreshed.Status ?? "active";

                    _selectionCts?.Cancel();
                    _selectionCts?.Dispose();
                    _selectionCts = new CancellationTokenSource();
                    await LoadPlayerTournamentsAsync(keepPlayerId.Value, _selectionCts.Token, keepTourId);
                }
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _selectionCts?.Cancel();
            _selectionCts?.Dispose();
            _tourDetailCts?.Cancel();
            _tourDetailCts?.Dispose();
            picAvatar.Image?.Dispose();
            picAvatar.Image = null;
            base.OnFormClosed(e);
        }

        #region Chọn Ảnh & Upload Supabase Storage

        private void BtnChooseAvatar_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*";
                openFileDialog.Title = "Chọn ảnh đại diện cho Cơ thủ";

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    _selectedLocalImagePath = openFileDialog.FileName;
                    txtAvatarUrl.Text = Path.GetFileName(_selectedLocalImagePath);

                    byte[] imageBytes = File.ReadAllBytes(_selectedLocalImagePath);
                    SetAvatarImage(imageBytes);
                }
            }
        }

        private void SetAvatarImage(byte[]? imageBytes)
        {
            var oldImg = picAvatar.Image;
            if (imageBytes == null || imageBytes.Length == 0)
            {
                picAvatar.Image = null;
                oldImg?.Dispose();
                picAvatar.Invalidate();
                return;
            }

            using (var ms = new MemoryStream(imageBytes))
            {
                picAvatar.Image = new Bitmap(ms);
            }
            oldImg?.Dispose();
            picAvatar.Invalidate();
        }

        private async Task<string> UploadAvatarToSupabaseAsync(string? localFilePath)
        {
            if (string.IsNullOrEmpty(localFilePath) || !File.Exists(localFilePath))
                return txtAvatarUrl.Text.Trim();

            try
            {
                byte[] fileBytes = await File.ReadAllBytesAsync(localFilePath);
                string extension = Path.GetExtension(localFilePath);
                string fileName = $"avatar_{Guid.NewGuid()}{extension}";

                await SupabaseClient.Instance.Storage
                    .From("Avatar")
                    .Upload(fileBytes, fileName, new Supabase.Storage.FileOptions { Upsert = true });

                string publicUrl = SupabaseClient.Instance.Storage
                    .From("Avatar")
                    .GetPublicUrl(fileName);

                _avatarCache[publicUrl] = fileBytes;
                return publicUrl;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi Upload ảnh lên Storage: {ex.Message}", "Cảnh báo Storage", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return txtAvatarUrl.Text.Trim();
            }
        }

        private async Task LoadImageFromUrlAsync(string url, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                SetAvatarImage(null);
                return;
            }

            if (_avatarCache.TryGetValue(url, out byte[]? cachedBytes) && cachedBytes != null)
            {
                SetAvatarImage(cachedBytes);
                return;
            }

            try
            {
                byte[] imageBytes = await _httpClient.GetByteArrayAsync(url, token);
                if (token.IsCancellationRequested) return;

                _avatarCache[url] = imageBytes;
                SetAvatarImage(imageBytes);
            }
            catch (OperationCanceledException) { }
            catch
            {
                if (!token.IsCancellationRequested) SetAvatarImage(null);
            }
        }

        #endregion

        #region CRUD & Tìm kiếm dữ liệu Supabase

        private async Task LoadAllTournamentsCacheAsync()
        {
            if (SupabaseClient.Instance == null) return;
            var tourRes = await SupabaseClient.Instance.From<TournamentModel>().Get();
            _allTournamentsCache = tourRes.Models ?? new List<TournamentModel>();
        }

        private async Task LoadPlayerDataAsync(Guid? selectPlayerId = null)
        {
            try
            {
                if (SupabaseClient.Instance == null) return;

                var response = await SupabaseClient.Instance.From<PlayerModel>().Get();
                _allPlayersCache = response.Models ?? new List<PlayerModel>();

                ApplyPlayerFilter(selectPlayerId);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi tải danh sách cơ thủ: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void TxtSearch_TextChanged(object sender, EventArgs e)
        {
            ApplyPlayerFilter(_selectedPlayerId);
        }

        private void ApplyPlayerFilter(Guid? selectPlayerId = null)
        {
            string keyword = txtSearch?.Text?.Trim() ?? string.Empty;
            IEnumerable<PlayerModel> filtered = _allPlayersCache;

            if (!string.IsNullOrEmpty(keyword))
            {
                filtered = _allPlayersCache.Where(p =>
                    (!string.IsNullOrEmpty(p.FullName) && p.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(p.Phone) && p.Phone.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(p.Email) && p.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
            }

            var displayList = filtered.Select(p => new
            {
                p.Id,
                p.FullName,
                p.Phone,
                p.Email,
                p.RankLevel,
                p.Status,
                p.AvatarUrl
            }).ToList();

            _suppressSelectionChanged = true;
            dgvPlayers.SuspendLayout();
            dgvPlayers.DataSource = displayList;

            var idColumn = dgvPlayers.Columns["Id"];
            if (idColumn != null) idColumn.Visible = false;
            var avatarColumn = dgvPlayers.Columns["AvatarUrl"];
            if (avatarColumn != null) avatarColumn.Visible = false;
            var nameColumn = dgvPlayers.Columns["FullName"];
            if (nameColumn != null) { nameColumn.HeaderText = "Họ và Tên"; nameColumn.FillWeight = 125; }
            var phoneColumn = dgvPlayers.Columns["Phone"];
            if (phoneColumn != null) { phoneColumn.HeaderText = "Số điện thoại"; phoneColumn.FillWeight = 100; }
            var emailColumn = dgvPlayers.Columns["Email"];
            if (emailColumn != null) { emailColumn.HeaderText = "Email"; emailColumn.FillWeight = 155; }
            var rankColumn = dgvPlayers.Columns["RankLevel"];
            if (rankColumn != null) { rankColumn.HeaderText = "Hạng"; rankColumn.FillWeight = 100; }
            var statusColumn = dgvPlayers.Columns["Status"];
            if (statusColumn != null) { statusColumn.HeaderText = "Trạng thái"; statusColumn.FillWeight = 70; }

            dgvPlayers.ClearSelection();
            dgvPlayers.ResumeLayout();
            _suppressSelectionChanged = false;

            if (selectPlayerId.HasValue)
            {
                foreach (DataGridViewRow row in dgvPlayers.Rows)
                {
                    if (row.Cells["Id"].Value is Guid id && id == selectPlayerId.Value)
                    {
                        row.Selected = true;
                        dgvPlayers.CurrentCell = row.Cells["FullName"];
                        return;
                    }
                }
            }
        }

        private async Task LoadPlayerTournamentsAsync(Guid playerId, CancellationToken token, Guid? keepTournamentId = null)
        {
            try
            {
                if (SupabaseClient.Instance == null) return;

                if (_allTournamentsCache.Count == 0)
                    await LoadAllTournamentsCacheAsync();

                var partRes = await SupabaseClient.Instance
                    .From<TournamentParticipantModel>()
                    .Where(x => x.PlayerId == playerId)
                    .Get();

                if (token.IsCancellationRequested) return;

                var participantRecords = partRes.Models;
                if (participantRecords == null || participantRecords.Count == 0)
                {
                    _suppressTourSelectionChanged = true;
                    dgvTournaments.DataSource = null;
                    _suppressTourSelectionChanged = false;
                    _selectedTournamentId = null;
                    lblTotalTournaments.Text = "Tổng số giải đã tham gia: 0";
                    lblTotalTournaments.Invalidate();
                    ResetTournamentDetail("Cơ thủ này chưa tham gia giải đấu nào.");
                    return;
                }

                var tournamentIds = new HashSet<Guid>(participantRecords.Select(x => x.TournamentId));

                var matchingTournaments = _allTournamentsCache
                    .Where(t => tournamentIds.Contains(t.Id))
                    .OrderByDescending(t => t.Status == "ongoing")
                    .ThenByDescending(t => t.StartDate)
                    .ToList();

                _suppressTourSelectionChanged = true;
                dgvTournaments.SuspendLayout();
                dgvTournaments.DataSource = matchingTournaments.Select(t => new
                {
                    t.Id,
                    t.Title,
                    StartDate = t.StartDate.ToString("dd/MM/yyyy"),
                    EndDate = t.EndDate.ToString("dd/MM/yyyy"),
                    StatusText = GetStatusDisplay(t.Status)
                }).ToList();

                var idCol = dgvTournaments.Columns["Id"];
                if (idCol != null) idCol.Visible = false;
                var titleColumn = dgvTournaments.Columns["Title"];
                if (titleColumn != null) { titleColumn.HeaderText = "Tên giải đấu"; titleColumn.FillWeight = 220; }
                var startDateColumn = dgvTournaments.Columns["StartDate"];
                if (startDateColumn != null) { startDateColumn.HeaderText = "Bắt đầu"; startDateColumn.FillWeight = 92; }
                var endDateColumn = dgvTournaments.Columns["EndDate"];
                if (endDateColumn != null) { endDateColumn.HeaderText = "Kết thúc"; endDateColumn.FillWeight = 92; }
                var statusTextColumn = dgvTournaments.Columns["StatusText"];
                if (statusTextColumn != null) { statusTextColumn.HeaderText = "Trạng thái"; statusTextColumn.FillWeight = 108; }

                int ongoingCount = matchingTournaments.Count(t => t.Status == "ongoing");
                int completedCount = matchingTournaments.Count(t => t.Status == "completed");
                lblTotalTournaments.Text = $"Tổng số giải: {matchingTournaments.Count} (Đang đánh: {ongoingCount} | Đã xong: {completedCount})";
                lblTotalTournaments.Invalidate();

                // Tự chọn giải đang xem trước đó hoặc giải đầu tiên để hiển thị ngay chi tiết bốc thăm
                DataGridViewRow? targetRow = null;
                if (keepTournamentId.HasValue)
                {
                    foreach (DataGridViewRow r in dgvTournaments.Rows)
                    {
                        if (r.Cells["Id"].Value is Guid gid && gid == keepTournamentId.Value)
                        {
                            targetRow = r;
                            break;
                        }
                    }
                }
                targetRow ??= dgvTournaments.Rows.Count > 0 ? dgvTournaments.Rows[0] : null;

                dgvTournaments.ClearSelection();
                if (targetRow != null)
                {
                    targetRow.Selected = true;
                    dgvTournaments.CurrentCell = targetRow.Cells["Title"];
                }

                dgvTournaments.ResumeLayout();
                _suppressTourSelectionChanged = false;

                if (targetRow?.Cells["Id"].Value is Guid tourId)
                {
                    _selectedTournamentId = tourId;
                    await LoadPlayerTournamentDetailAsync(playerId, tourId, token);
                }
                else
                {
                    _selectedTournamentId = null;
                    ResetTournamentDetail("Chọn một giải đấu để xem chi tiết thi đấu.");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    MessageBox.Show($"Lỗi tải danh sách giải đấu: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Lấy trực tiếp dữ liệu Bốc thăm (Bảng xếp hạng, Lịch đấu, Tỉ số, Bàn đấu) cho cơ thủ đang xem
        private async Task LoadPlayerTournamentDetailAsync(Guid playerId, Guid tournamentId, CancellationToken token)
        {
            var tour = _allTournamentsCache.FirstOrDefault(t => t.Id == tournamentId);
            lblDetailTourName.Text = tour?.Title ?? "Đang tải...";

            try
            {
                var matchesTask = TournamentService.GetMatchesAsync(tournamentId);
                var standingsTask = TournamentService.GetStandingsAsync(tournamentId);
                var tablesTask = TableService.GetTablesOverviewAsync();

                await Task.WhenAll(matchesTask, standingsTask, tablesTask);
                if (token.IsCancellationRequested) return;

                var matches = matchesTask.Result ?? new List<MatchModel>();
                var standings = standingsTask.Result ?? new List<GroupStanding>();
                var tables = tablesTask.Result ?? new List<TableOverview>();

                var playerNames = _allPlayersCache.ToDictionary(p => p.Id, p => p.FullName);
                var groupNames = standings.ToDictionary(s => s.Group.Id, s => s.Group.GroupName);
                var tableNames = tables.ToDictionary(o => o.Table.Id, o => o.Table.TableName);

                var myMatches = matches
                    .Where(m => m.Player1Id == playerId || m.Player2Id == playerId)
                    .OrderBy(m => m.RoundName == RoundCode.Group ? 0 : 1)
                    .ThenByDescending(m => m.RoundName == RoundCode.Group ? 0 : RoundCode.KnockoutSize(m.RoundName))
                    .ThenBy(m => m.MatchNumber)
                    .ToList();

                // 1. Bảng đấu & thứ hạng (từ vòng bảng)
                string? myGroupName = null;
                int? myRank = null;
                int myPoints = 0;
                int myDiff = 0;

                foreach (var gs in standings)
                {
                    var found = gs.Rows.FirstOrDefault(r => r.Player.Id == playerId);
                    if (found != null)
                    {
                        myGroupName = gs.Group.GroupName;
                        myRank = found.Rank;
                        myPoints = found.Points;
                        myDiff = found.ScoreDiff;
                        break;
                    }
                }

                bool hasDraw = matches.Count > 0 || standings.Count > 0;
                if (myGroupName != null && myRank.HasValue)
                {
                    string diffTxt = myDiff > 0 ? $"+{myDiff}" : myDiff.ToString();
                    statGroupRank.SetValue($"Bảng {myGroupName} · Hạng #{myRank}", $"{myPoints} điểm · Hiệu số {diffTxt}");
                }
                else if (matches.Any(m => RoundCode.IsKnockout(m.RoundName)))
                {
                    statGroupRank.SetValue("Loại trực tiếp", "Không chia bảng");
                }
                else
                {
                    statGroupRank.SetValue("Chưa bốc thăm", "Chờ chia bảng / lập lịch");
                }

                // 2. Thành tích Thắng / Thua
                int played = myMatches.Count(m => m.Status == MatchStatus.Completed && m.Player1Id.HasValue && m.Player2Id.HasValue);
                int won = myMatches.Count(m => m.Status == MatchStatus.Completed && m.WinnerId == playerId && m.Player1Id.HasValue && m.Player2Id.HasValue);
                int lost = Math.Max(0, played - won);

                if (!hasDraw)
                    statRecord.SetValue("—", "Chưa có trận đấu");
                else
                    statRecord.SetValue($"{won} Thắng - {lost} Thua", $"Đã xong {played}/{myMatches.Count} trận");

                // 3. Trạng thái / Vòng cao nhất
                var ongoingMatch = myMatches.FirstOrDefault(m => m.Status == MatchStatus.Ongoing);
                if (ongoingMatch != null)
                {
                    string tbl = ongoingMatch.TableId.HasValue && tableNames.TryGetValue(ongoingMatch.TableId.Value, out var tn)
                        ? $" ({tn})" : "";
                    statStage.SetValue($"Đang đấu{tbl}", FormatRoundName(ongoingMatch, groupNames));
                }
                else
                {
                    var koMatches = myMatches
                        .Where(m => RoundCode.IsKnockout(m.RoundName))
                        .OrderBy(m => RoundCode.KnockoutSize(m.RoundName))
                        .ToList();

                    if (koMatches.Count > 0)
                    {
                        var topKo = koMatches[0];
                        if (RoundCode.KnockoutSize(topKo.RoundName) == 2 && topKo.Status == MatchStatus.Completed)
                        {
                            if (topKo.WinnerId == playerId)
                                statStage.SetValue("🏆 Vô địch", "Thắng trận Chung kết");
                            else
                                statStage.SetValue("🥈 Á quân", "Về nhì Chung kết");
                        }
                        else
                        {
                            string koSub = topKo.Status == MatchStatus.Completed
                                ? (topKo.WinnerId == playerId ? "Đã vượt qua vòng" : "Dừng bước")
                                : "Đang chờ thi đấu";
                            statStage.SetValue(RoundCode.Display(topKo.RoundName), koSub);
                        }
                    }
                    else if (!hasDraw)
                    {
                        statStage.SetValue("Đã đăng ký", "Sẵn sàng bốc thăm");
                    }
                    else
                    {
                        int pendingCnt = myMatches.Count(m => m.Status == MatchStatus.Pending);
                        if (pendingCnt > 0)
                            statStage.SetValue("Đang thi đấu", $"Còn {pendingCnt} trận chưa đấu");
                        else
                            statStage.SetValue("Hoàn thành", "Đã kết thúc vòng bảng");
                    }
                }

                // 4. Bảng chi tiết từng trận của cơ thủ
                bool tourOngoing = tour?.Status == TournamentStatus.Ongoing;
                var matchRows = myMatches.Select(m =>
                {
                    bool isP1 = m.Player1Id == playerId;
                    Guid? oppId = isP1 ? m.Player2Id : m.Player1Id;
                    bool ready = m.Player1Id.HasValue && m.Player2Id.HasValue;

                    string oppName = oppId.HasValue && playerNames.TryGetValue(oppId.Value, out var name)
                        ? name
                        : (m.Status == MatchStatus.Completed ? "BYE" : "(chờ đối thủ)");

                    int myScore = isP1 ? m.ScorePlayer1 : m.ScorePlayer2;
                    int oppScore = isP1 ? m.ScorePlayer2 : m.ScorePlayer1;
                    string scoreText = ((m.Status == MatchStatus.Completed && ready) || m.Status == MatchStatus.Ongoing)
                        ? $"{myScore} - {oppScore}"
                        : "—";

                    string tableText = m.TableId.HasValue && tableNames.TryGetValue(m.TableId.Value, out var tn)
                        ? tn : "—";

                    string resultText;
                    if (m.Status == MatchStatus.Completed)
                    {
                        if (!ready && m.WinnerId == playerId) resultText = "Miễn đấu";
                        else resultText = m.WinnerId == playerId ? "Thắng" : "Thua";
                    }
                    else if (m.Status == MatchStatus.Ongoing)
                    {
                        resultText = "Đang đấu";
                    }
                    else
                    {
                        resultText = (tourOngoing && ready && !m.TableId.HasValue) ? "Chờ bàn" : "Chờ đấu";
                    }

                    return new
                    {
                        Round = FormatRoundName(m, groupNames),
                        Opponent = oppName,
                        Score = scoreText,
                        Table = tableText,
                        Result = resultText
                    };
                }).ToList();

                dgvPlayerMatches.SuspendLayout();
                dgvPlayerMatches.DataSource = matchRows;

                SetMatchColumn("Round", "Vòng", 85, false);
                SetMatchColumn("Opponent", "Đối thủ", 160, false);
                SetMatchColumn("Score", "Tỉ số", 62, true);
                SetMatchColumn("Table", "Bàn", 66, true);
                SetMatchColumn("Result", "Kết quả", 82, true);

                dgvPlayerMatches.ClearSelection();
                dgvPlayerMatches.ResumeLayout();

                lblDetailEmpty.Visible = matchRows.Count == 0;
                if (matchRows.Count == 0)
                {
                    lblDetailEmpty.Text = !hasDraw
                        ? "Giải đấu này chưa bốc thăm lịch thi đấu."
                        : "Cơ thủ chưa có trận đấu nào trong lịch giải này.";
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    ResetTournamentDetail($"Không tải được dữ liệu bốc thăm: {ex.Message}");
            }
        }

        private void SetMatchColumn(string name, string header, float weight, bool center)
        {
            var col = dgvPlayerMatches.Columns[name];
            if (col == null) return;
            col.HeaderText = header;
            col.FillWeight = weight;
            if (center) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        private static string FormatRoundName(MatchModel m, Dictionary<Guid, string> groupNames)
        {
            if (m.RoundName == RoundCode.Group)
                return m.GroupId.HasValue && groupNames.TryGetValue(m.GroupId.Value, out var g)
                    ? $"Bảng {g}"
                    : "Vòng bảng";
            return RoundCode.Display(m.RoundName);
        }

        private void ResetTournamentDetail(string message)
        {
            lblDetailTourName.Text = "";
            statGroupRank.SetValue("—", "");
            statRecord.SetValue("—", "");
            statStage.SetValue("—", "");
            dgvPlayerMatches.DataSource = null;
            lblDetailEmpty.Text = message;
            lblDetailEmpty.Visible = true;
        }

        private async void DgvTournaments_SelectionChanged(object? sender, EventArgs e)
        {
            if (_suppressTourSelectionChanged || !_selectedPlayerId.HasValue) return;
            if (dgvTournaments.SelectedRows.Count == 0 || dgvTournaments.CurrentRow == null) return;
            if (dgvTournaments.CurrentRow.Cells["Id"].Value is not Guid tourId) return;

            _selectedTournamentId = tourId;
            _tourDetailCts?.Cancel();
            _tourDetailCts?.Dispose();
            _tourDetailCts = new CancellationTokenSource();

            await LoadPlayerTournamentDetailAsync(_selectedPlayerId.Value, tourId, _tourDetailCts.Token);
        }

        private string GetStatusDisplay(string status) => status switch
        {
            "ongoing" => "Đang diễn ra",
            "completed" => "Đã kết thúc",
            "draft" => "Sắp diễn ra",
            "cancelled" => "Đã hủy",
            _ => status
        };

        private async void BtnAdd_Click(object sender, EventArgs e)
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManagePlayers, "thêm cơ thủ", this)) return;
            if (!ValidateInputs(ignorePlayerId: null)) return;

            string fullName = txtFullName.Text.Trim();
            string phone = txtPhone.Text.Trim();
            string email = txtEmail.Text.Trim().ToLowerInvariant();
            string rankLevel = cbRankLevel.SelectedItem!.ToString()!;
            string status = cbStatus.SelectedItem?.ToString() ?? "active";

            SetActionsEnabled(false);
            try
            {
                // Kiểm tra trùng Gmail trong bảng users trước khi tạo cơ thủ
                if (await AuthService.IsEmailTakenInUsersAsync(email))
                {
                    MessageBox.Show(
                        $"Email \"{email}\" đã tồn tại trong danh sách tài khoản hệ thống.\nVui lòng dùng Gmail khác cho cơ thủ này!",
                        "Trùng Gmail tài khoản",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtEmail.Focus();
                    txtEmail.SelectAll();
                    return;
                }

                string avatarUrl = await UploadAvatarToSupabaseAsync(_selectedLocalImagePath);
                var newPlayer = new PlayerModel
                {
                    FullName = fullName,
                    Phone = phone,
                    Email = email,
                    RankLevel = rankLevel,
                    Status = status,
                    AvatarUrl = avatarUrl,
                    CreatedAt = DateTime.UtcNow
                };

                var inserted = await SupabaseClient.Instance.From<PlayerModel>().Insert(newPlayer);
                Guid? createdId = inserted.Models.FirstOrDefault()?.Id ?? inserted.Model?.Id;

                if (!createdId.HasValue)
                    throw new InvalidOperationException("Không lấy được mã cơ thủ sau khi thêm.");

                // Tự động tạo tài khoản đăng nhập cho Cơ thủ (Gmail + mật khẩu ban đầu = SĐT)
                try
                {
                    await AuthService.CreatePlayerAccountAsync(createdId.Value, fullName, email, phone, status);
                }
                catch (Exception accEx)
                {
                    // Rollback cơ thủ vừa tạo nếu tạo tài khoản thất bại để tránh dữ liệu mồ côi
                    try
                    {
                        await SupabaseClient.Instance.From<PlayerModel>()
                            .Where(x => x.Id == createdId.Value)
                            .Delete();
                    }
                    catch { }

                    throw new InvalidOperationException($"Không thể tạo tài khoản cho cơ thủ: {accEx.Message}", accEx);
                }

                MessageBox.Show(
                    $"Thêm cơ thủ và tạo tài khoản thành công!\n\n" +
                    $"• Tên đăng nhập (Gmail): {email}\n" +
                    $"• Mật khẩu ban đầu (SĐT): {phone}\n" +
                    $"• Vai trò: Cơ thủ (bắt buộc đổi mật khẩu ở lần đăng nhập đầu tiên).",
                    "Thông báo",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                await LoadPlayerDataAsync(createdId);
                NotifyDashboardChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi thêm cơ thủ: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetActionsEnabled(true);
            }
        }

        private async void BtnUpdate_Click(object sender, EventArgs e)
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManagePlayers, "cập nhật cơ thủ", this)) return;
            if (!_selectedPlayerId.HasValue)
            {
                MessageBox.Show("Vui lòng chọn cơ thủ cần cập nhật từ danh sách!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (dgvPlayers.SelectedRows.Count > 1)
            {
                MessageBox.Show("Đang chọn nhiều cơ thủ. Vui lòng chỉ chọn 1 cơ thủ để cập nhật!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!ValidateInputs(ignorePlayerId: _selectedPlayerId.Value)) return;

            Guid targetId = _selectedPlayerId.Value;
            string fullName = txtFullName.Text.Trim();
            string phone = txtPhone.Text.Trim();
            string email = txtEmail.Text.Trim().ToLowerInvariant();
            string rankLevel = cbRankLevel.SelectedItem!.ToString()!;
            string status = cbStatus.SelectedItem?.ToString() ?? "active";

            SetActionsEnabled(false);
            try
            {
                // Kiểm tra trùng Gmail với tài khoản người khác
                if (await AuthService.IsEmailTakenInUsersAsync(email, ignorePlayerId: targetId))
                {
                    MessageBox.Show(
                        $"Email \"{email}\" đã được dùng bởi một tài khoản khác!",
                        "Trùng Gmail tài khoản",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtEmail.Focus();
                    txtEmail.SelectAll();
                    return;
                }

                // Kiểm tra nếu cơ thủ này hiện đang giữ vai trò Trọng tài
                string? oldEmail = _allPlayersCache.FirstOrDefault(p => p.Id == targetId)?.Email;
                var linkedUser = await PlayerRoleSyncService.FindUserByPlayerAsync(targetId, oldEmail ?? email);
                bool isCurrentlyReferee = linkedUser != null && UserRole.Normalize(linkedUser.Role) == UserRole.Referee;

                if (isCurrentlyReferee && !string.Equals(status, "inactive", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        "Tài khoản này hiện đang giữ vai trò Trọng tài nên trạng thái cơ thủ phải giữ là \"inactive\".\n" +
                        "Nếu muốn kích hoạt lại cơ thủ, hãy chuyển vai trò về Cơ thủ trong mục Quản lý người dùng.",
                        "Đang giữ vai trò Trọng tài",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    cbStatus.SelectedItem = "inactive";
                    return;
                }

                string avatarUrl = await UploadAvatarToSupabaseAsync(_selectedLocalImagePath);

                await SupabaseClient.Instance.From<PlayerModel>()
                    .Where(x => x.Id == targetId)
                    .Set(x => x.FullName, fullName)
                    .Set(x => x.Phone, phone)
                    .Set(x => x.Email, email)
                    .Set(x => x.RankLevel, rankLevel)
                    .Set(x => x.Status, status)
                    .Set(x => x.AvatarUrl, avatarUrl)
                    .Update();

                if (isCurrentlyReferee)
                {
                    // Không gọi SyncPlayerAccountAsync với "inactive" để tránh khóa nhầm tài khoản Trọng tài đang hoạt động
                    MessageBox.Show(
                        "Đã cập nhật hồ sơ cơ thủ (trạng thái giữ nguyên \"inactive\").\n" +
                        "Tài khoản đăng nhập Trọng tài vẫn giữ nguyên hoạt động.",
                        "Thông báo",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    await AuthService.SyncPlayerAccountAsync(targetId, fullName, email, phone, status);
                    MessageBox.Show("Cập nhật thông tin cơ thủ & đồng bộ tài khoản thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                await LoadPlayerDataAsync(targetId);
                NotifyDashboardChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi cập nhật cơ thủ: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetActionsEnabled(true);
            }
        }

        private async void BtnDelete_Click(object sender, EventArgs e)
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManagePlayers, "xóa cơ thủ", this)) return;

            var targets = dgvPlayers.SelectedRows
                .Cast<DataGridViewRow>()
                .OrderBy(r => r.Index)
                .Where(r => r.Cells["Id"].Value is Guid)
                .Select(r => (Id: (Guid)r.Cells["Id"].Value!, Name: r.Cells["FullName"].Value?.ToString() ?? ""))
                .ToList();

            if (targets.Count == 0)
            {
                MessageBox.Show("Vui lòng chọn cơ thủ cần xóa từ danh sách!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string names = string.Join("\n", targets.Take(10).Select(x => "• " + x.Name));
            if (targets.Count > 10) names += $"\n... và {targets.Count - 10} cơ thủ khác";

            var confirm = MessageBox.Show(
                $"Bạn có chắc muốn xóa {targets.Count} cơ thủ (kèm tài khoản đăng nhập liên kết)?\n\n{names}\n\nThao tác này không thể hoàn tác.",
                "Xác nhận xóa",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            SetActionsEnabled(false);
            try
            {
                int deleted = 0;
                var failed = new List<string>();

                foreach (var (targetId, name) in targets)
                {
                    try
                    {
                        string? playerEmail = _allPlayersCache.FirstOrDefault(p => p.Id == targetId)?.Email;
                        var linkedUser = await PlayerRoleSyncService.FindUserByPlayerAsync(targetId, playerEmail);
                        if (linkedUser != null && UserRole.Normalize(linkedUser.Role) == UserRole.Referee)
                        {
                            failed.Add($"• {name}: đang giữ vai trò Trọng tài (hãy đổi vai trò ở Quản lý người dùng trước khi xóa)");
                            continue;
                        }

                        await SupabaseClient.Instance
                            .From<PlayerModel>()
                            .Where(x => x.Id == targetId)
                            .Delete();

                        await AuthService.DeletePlayerAccountAsync(targetId);
                        deleted++;
                    }
                    catch (Exception ex)
                    {
                        bool inUse = ex.Message.Contains("foreign key", StringComparison.OrdinalIgnoreCase) ||
                                     ex.Message.Contains("23503", StringComparison.OrdinalIgnoreCase);
                        failed.Add($"• {name}: {(inUse ? "đang có lịch sử tham gia giải đấu" : ex.Message)}");
                    }
                }

                string msg = $"Đã xóa {deleted}/{targets.Count} cơ thủ.";
                if (failed.Count > 0)
                {
                    msg += "\n\nKhông xóa được:\n" + string.Join("\n", failed.Take(10));
                    if (failed.Count > 10) msg += $"\n... và {failed.Count - 10} cơ thủ khác";
                    msg += "\n\nVới cơ thủ đã từng tham gia giải, hãy chuyển Trạng thái sang \"inactive\" để khóa tài khoản thay vì xóa.";
                }

                MessageBox.Show(msg, "Kết quả xóa", MessageBoxButtons.OK,
                    failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);

                ClearForm();
                await LoadPlayerDataAsync();
                NotifyDashboardChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi xóa cơ thủ: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetActionsEnabled(true);
            }
        }

        #endregion

        #region Sự kiện chọn dòng (Debounce + Chạy song song)

        private async void DgvPlayers_SelectionChanged(object? sender, EventArgs e)
        {
            if (_suppressSelectionChanged) return;
            if (dgvPlayers.SelectedRows.Count == 0 || dgvPlayers.CurrentRow == null || dgvPlayers.CurrentRow.Cells["Id"].Value == null)
                return;

            _selectionCts?.Cancel();
            _selectionCts?.Dispose();
            _tourDetailCts?.Cancel();
            _selectionCts = new CancellationTokenSource();
            var token = _selectionCts.Token;

            var row = dgvPlayers.CurrentRow;
            if (row.Cells["Id"].Value is Guid playerGuid) _selectedPlayerId = playerGuid;
            else if (Guid.TryParse(row.Cells["Id"].Value?.ToString(), out Guid parsedGuid)) _selectedPlayerId = parsedGuid;

            _selectedTournamentId = null;
            _selectedLocalImagePath = null;
            txtFullName.Text = row.Cells["FullName"].Value?.ToString() ?? string.Empty;
            txtPhone.Text = row.Cells["Phone"].Value?.ToString() ?? string.Empty;
            txtEmail.Text = row.Cells["Email"].Value?.ToString() ?? string.Empty;
            cbRankLevel.SelectedItem = row.Cells["RankLevel"].Value?.ToString();
            cbStatus.SelectedItem = row.Cells["Status"].Value?.ToString() ?? "active";

            string avatarUrl = row.Cells["AvatarUrl"].Value?.ToString() ?? string.Empty;
            txtAvatarUrl.Text = avatarUrl;

            try
            {
                await Task.Delay(120, token);

                var imgTask = LoadImageFromUrlAsync(avatarUrl, token);
                var tourTask = _selectedPlayerId.HasValue
                    ? LoadPlayerTournamentsAsync(_selectedPlayerId.Value, token)
                    : Task.CompletedTask;

                await Task.WhenAll(imgTask, tourTask);
            }
            catch (OperationCanceledException) { }
        }

        #endregion

        #region Trợ lý & Kiểm tra dữ liệu (Validation)

        private void TxtPhone_KeyPress(object? sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }
        }

        private void SetActionsEnabled(bool enabled)
        {
            _actionsBusy = !enabled;
            UpdateActionButtons();
        }

        // Chọn nhiều cơ thủ: chỉ nút Xóa còn sáng, các nút khác bị vô hiệu hóa
        private void UpdateActionButtons()
        {
            bool multi = dgvPlayers.SelectedRows.Count > 1;

            btnDelete.Enabled = !_actionsBusy;
            btnAdd.Enabled = !_actionsBusy && !multi;
            btnUpdate.Enabled = !_actionsBusy && !multi;
            btnClear.Enabled = !_actionsBusy && !multi;
            btnChooseAvatar.Enabled = !_actionsBusy && !multi;
        }

        private void BtnClear_Click(object sender, EventArgs e) => ClearForm();

        private void ClearForm()
        {
            _selectionCts?.Cancel();
            _tourDetailCts?.Cancel();
            _selectedPlayerId = null;
            _selectedTournamentId = null;
            _selectedLocalImagePath = null;

            _suppressSelectionChanged = true;
            dgvPlayers.ClearSelection();
            _suppressSelectionChanged = false;

            _suppressTourSelectionChanged = true;
            dgvTournaments.DataSource = null;
            _suppressTourSelectionChanged = false;

            txtFullName.Clear();
            txtPhone.Clear();
            txtEmail.Clear();
            txtAvatarUrl.Clear();
            cbRankLevel.SelectedIndex = -1;
            cbStatus.SelectedIndex = 0;
            SetAvatarImage(null);
            lblTotalTournaments.Text = "Tổng số giải đã tham gia: 0";
            lblTotalTournaments.Invalidate();
            ResetTournamentDetail("Chọn một cơ thủ và giải đấu để xem chi tiết kết quả bốc thăm và thi đấu.");
            txtFullName.Focus();
        }

        private bool ValidateInputs(Guid? ignorePlayerId)
        {
            // 1. Họ và tên
            string fullName = txtFullName.Text.Trim();
            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length < 2 || fullName.Length > 100)
            {
                MessageBox.Show("Họ và tên cơ thủ phải từ 2 đến 100 ký tự!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtFullName.Focus();
                return false;
            }
            if (fullName.Any(char.IsDigit))
            {
                MessageBox.Show("Họ và tên không được chứa chữ số!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtFullName.Focus();
                return false;
            }

            // 2. Số điện thoại: bắt đầu bằng 0 và đúng 10 chữ số
            string phone = txtPhone.Text.Trim();
            if (string.IsNullOrWhiteSpace(phone))
            {
                MessageBox.Show("Vui lòng nhập Số điện thoại!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPhone.Focus();
                return false;
            }
            if (!phone.StartsWith("0") || phone.Length != 10 || !PhoneRegex.IsMatch(phone))
            {
                MessageBox.Show("Số điện thoại phải bắt đầu bằng số 0 và gồm đúng 10 chữ số (ví dụ: 0912345678)!", "Sai định dạng SĐT", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPhone.Focus();
                txtPhone.SelectAll();
                return false;
            }
            if (_allPlayersCache.Any(p => p.Id != ignorePlayerId && string.Equals(p.Phone?.Trim(), phone, StringComparison.Ordinal)))
            {
                MessageBox.Show("Số điện thoại này đã được đăng ký cho cơ thủ khác!", "Trùng dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPhone.Focus();
                txtPhone.SelectAll();
                return false;
            }

            // 3. Email: bắt buộc @gmail.com, chặn ".." và mọi đuôi .vn, .com.com...
            string email = txtEmail.Text.Trim();
            if (string.IsNullOrWhiteSpace(email))
            {
                MessageBox.Show("Vui lòng nhập Email (@gmail.com)!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return false;
            }
            if (email.Any(char.IsWhiteSpace))
            {
                MessageBox.Show("Email không được chứa khoảng trắng!", "Sai định dạng Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }
            if (email.Contains(".."))
            {
                MessageBox.Show("Email không được chứa 2 dấu chấm liên tiếp (..)!", "Sai định dạng Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }
            if (!email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase) || email.Count(c => c == '@') != 1)
            {
                MessageBox.Show("Email bắt buộc phải có đuôi chính xác là @gmail.com (không chấp nhận .vn, .com.com hoặc tên miền khác)!", "Sai định dạng Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }
            if (!GmailRegex.IsMatch(email))
            {
                MessageBox.Show("Tên Email trước @gmail.com chỉ gồm chữ cái không dấu, số và dấu chấm đơn (không bắt đầu hoặc kết thúc bằng dấu chấm)!", "Sai định dạng Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }
            if (_allPlayersCache.Any(p => p.Id != ignorePlayerId && string.Equals(p.Email?.Trim(), email, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Email này đã được sử dụng bởi cơ thủ khác!", "Trùng dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }

            // 4. Hạng cơ thủ
            if (cbRankLevel.SelectedIndex < 0)
            {
                MessageBox.Show("Vui lòng chọn Hạng (Rank) cho cơ thủ!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cbRankLevel.Focus();
                return false;
            }

            return true;
        }

        #endregion
    }
}