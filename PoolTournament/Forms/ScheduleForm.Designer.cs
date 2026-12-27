using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    // Giao diện của ScheduleForm được tách sang partial Designer theo quy ước PlayerForm.Designer.cs.
    // Bảng màu, nút bo tròn, ô nhập tối và kiểu chữ lưới đồng nhất với trang Cơ thủ.
    partial class ScheduleForm
    {
        // =========================================================
        // BẢNG MÀU MIDNIGHT NAVY (ĐỒNG BỘ PlayerForm.Designer.cs)
        // =========================================================
        internal static readonly Color BgMain = Color.FromArgb(6, 13, 36);
        internal static readonly Color BgCard = Color.FromArgb(11, 26, 64);
        internal static readonly Color BgHeader = Color.FromArgb(6, 13, 36);
        internal static readonly Color BgGridHead = Color.FromArgb(16, 36, 86);
        internal static readonly Color BgInput = Color.FromArgb(13, 27, 62);
        internal static readonly Color BgInputFocus = Color.FromArgb(17, 36, 80);
        internal static readonly Color BorderCard = Color.FromArgb(30, 62, 128);
        internal static readonly Color BorderInput = Color.FromArgb(36, 68, 134);
        internal static readonly Color AccentGold = Color.FromArgb(244, 196, 72);
        internal static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);
        internal static readonly Color AccentBlueHover = Color.FromArgb(59, 130, 246);
        internal static readonly Color AccentFocus = Color.FromArgb(64, 140, 255);
        internal static readonly Color AccentPurple = Color.FromArgb(124, 58, 237);
        internal static readonly Color AccentPurpleHover = Color.FromArgb(147, 83, 249);
        internal static readonly Color AccentGreen = Color.FromArgb(22, 105, 52);
        internal static readonly Color AccentGreenHover = Color.FromArgb(34, 134, 68);
        internal static readonly Color AccentRed = Color.FromArgb(220, 38, 38);
        internal static readonly Color AccentRedHover = Color.FromArgb(239, 68, 68);
        internal static readonly Color BtnSecondary = Color.FromArgb(24, 46, 94);
        internal static readonly Color BtnSecondaryHover = Color.FromArgb(36, 66, 128);
        internal static readonly Color TextMain = Color.FromArgb(240, 246, 255);
        internal static readonly Color TextMuted = Color.FromArgb(138, 160, 204);
        internal static readonly Color RowAlt = Color.FromArgb(14, 31, 74);
        internal static readonly Color RowSel = Color.FromArgb(37, 99, 235);
        private const string FullDateTimeFormat = "dd/MM/yyyy HH:mm:ss";

        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                components?.Dispose();
                _timeChoiceTimer?.Dispose();
            }
            base.Dispose(disposing);
        }

        // =========================================================
        // CUSTOM CONTROLS ĐỒNG BỘ TÔNG TỐI (KHÔNG VIỀN TRẮNG WINDOWS)
        // =========================================================
        // Cách vẽ bo góc giống hệt PlayerForm: Button Flat + Paint event + DoubleBuffered
        internal sealed class RoundedButton : Button
        {
            private Color _normalBg;
            private readonly Color _hoverBg;
            private Color _borderColor;

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color FillColor { get => _normalBg; set { _normalBg = value; Invalidate(); } }
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color BorderColor { get => _borderColor; set { _borderColor = value; Invalidate(); } }
            private readonly float _radius;
            private bool _hover;
            private bool _pressed;
            private bool _selected;

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public bool IsPill { get; set; }
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color SelectedBg { get; set; }

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public bool Selected
            {
                get => _selected;
                set { _selected = value; Invalidate(); }
            }

            protected override bool ShowFocusCues => false;

            public RoundedButton(Color normalBg, Color hoverBg, Color borderColor, float radius = 6f)
            {
                _normalBg = normalBg;
                _hoverBg = hoverBg;
                _borderColor = borderColor;
                _radius = radius;
                SelectedBg = hoverBg;

                typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.SetValue(this, true, null);
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                BackColor = normalBg;
                ForeColor = TextMain;
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
                Cursor = Cursors.Hand;
                UseVisualStyleBackColor = false;
                Margin = new Padding(0, 0, 8, 0);

                MouseEnter += (_, _) => { _hover = true; Invalidate(); };
                MouseLeave += (_, _) => { _hover = false; _pressed = false; Invalidate(); };
                MouseDown += (_, _) => { _pressed = true; Invalidate(); };
                MouseUp += (_, _) => { _pressed = false; Invalidate(); };
                GotFocus += (_, _) => Invalidate();
                LostFocus += (_, _) => Invalidate();
                EnabledChanged += (_, _) => Invalidate();
                Resize += (_, _) => Invalidate();
                Paint += (_, e) => DrawRounded(e.Graphics);
            }

            private void DrawRounded(Graphics g)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                Color parentBg = Parent?.BackColor ?? BgCard;
                g.Clear(parentBg);

                Color fillColor = !Enabled
                    ? Color.FromArgb(26, 42, 78)
                    : (_selected && IsPill ? SelectedBg : (_hover ? _hoverBg : _normalBg));
                Color textColor = Enabled ? ForeColor : TextMuted;

                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using var path = CreateRoundedPath(rect, _radius);
                using (var fill = new SolidBrush(fillColor))
                    g.FillPath(fill, path);

                // Nhấn/được focus -> thêm viền sáng (không dùng viền chấm mặc định của WinForms)
                if (Enabled && (_pressed || Focused))
                {
                    using var pen = new Pen(AccentFocus, 1.5f);
                    g.DrawPath(pen, path);
                }
                else if (_selected && IsPill)
                {
                    using var pen = new Pen(_borderColor != Color.Empty ? _borderColor : AccentGold, 1.4f);
                    g.DrawPath(pen, path);
                }
                else if (_borderColor != Color.Empty)
                {
                    using var pen = new Pen(_hover && Enabled ? AccentFocus : _borderColor, 1f);
                    g.DrawPath(pen, path);
                }

                var textRect = new Rectangle(4, 0, Math.Max(4, Width - 8), Height);
                TextRenderer.DrawText(g, Text, Font, textRect, textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        internal sealed class DarkInputPanel : Panel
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

        internal sealed class DarkComboBox : ComboBox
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

        internal sealed class DarkDateTimePicker : DateTimePicker
        {
            public DarkDateTimePicker()
            {
                Font = new Font("Segoe UI", 9.5F);
                BackColor = BgInput;
                ForeColor = TextMain;
                CalendarMonthBackground = BgInput;
                CalendarForeColor = TextMain;
                CalendarTitleBackColor = BgHeader;
                CalendarTitleForeColor = AccentGold;
                Cursor = Cursors.Hand;
            }

            private void PaintDark()
            {
                using var g = Graphics.FromHwnd(Handle);
                g.Clear(BgInput);
                TextRenderer.DrawText(g, Value.ToString(Format == DateTimePickerFormat.Custom ? CustomFormat : "dd/MM/yyyy"), Font, new Rectangle(8, 0, Width - 36, Height),
                    Enabled ? TextMain : TextMuted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                UiPaint.DrawIcon(g, IconKind.Schedule, new RectangleF(Width - 26, (Height - 16) / 2f, 16, 16), TextMuted);
            }

            // Bấm vào đâu trên ô cũng mở lịch
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (Format == DateTimePickerFormat.Short && e.Button == MouseButtons.Left && e.X < Width - 34)
                {
                    Focus();
                    SendKeys.Send("%{DOWN}");
                }
            }

            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override void OnValueChanged(EventArgs e)
            {
                base.OnValueChanged(e);
                Invalidate();
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == 0x000F && Width > 10 && Height > 10)
                {
                    if (Format == DateTimePickerFormat.Short || !Focused) PaintDark();
                    DrawRoundedFrame(this, 6f);
                }
            }
        }

        internal sealed class DarkNumericUpDown : NumericUpDown
        {
            public DarkNumericUpDown()
            {
                Font = new Font("Segoe UI", 9.5F);
                BackColor = BgInput;
                ForeColor = TextMain;
                BorderStyle = BorderStyle.FixedSingle;
                TextAlign = HorizontalAlignment.Center;
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == 0x000F && Width > 10 && Height > 10)
                    DrawRoundedFrame(this, 6f);
            }
        }

        private static void DrawRoundedFrame(Control control, float radius)
        {
            using var g = Graphics.FromHwnd(control.Handle);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentBg = control.Parent?.BackColor ?? BgCard;
            var rect = new RectangleF(0.5f, 0.5f, control.Width - 1f, control.Height - 1f);
            using var path = CreateRoundedPath(rect, radius);
            using (var region = new Region(new Rectangle(0, 0, control.Width, control.Height)))
            {
                region.Exclude(path);
                using var outside = new SolidBrush(parentBg);
                g.FillRegion(outside, region);
            }
            using var pen = new Pen(BorderInput, 1f);
            g.DrawPath(pen, path);
        }

        internal static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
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

        // TabControl không viền, không thanh tab (dùng nút riêng ở trên)
        private sealed class BorderlessTabControl : TabControl
        {
            protected override void WndProc(ref Message m)
            {
                const int TCM_ADJUSTRECT = 0x1328;
                if (m.Msg == TCM_ADJUSTRECT && !DesignMode) { m.Result = (IntPtr)1; return; }
                base.WndProc(ref m);
            }
        }

        internal sealed class RoundedCardPanel : Panel
        {
            public RoundedCardPanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = BgCard;
            }
        }

        internal static void StyleRoundedCard(RoundedCardPanel card, float radius)
        {
            card.BackColor = BgCard;
            card.Resize += (_, _) => card.Invalidate();
            card.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var bg = new SolidBrush(BgMain))
                    g.FillRectangle(bg, card.ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, card.Width - 1f, card.Height - 1f);
                if (rect.Width <= radius * 2 || rect.Height <= radius * 2) return;

                using var path = CreateRoundedPath(rect, 14f);
                using (var fill = new SolidBrush(BgCard))
                    g.FillPath(fill, path);
                using (var pen = new Pen(UiPaint.CardBorder, 1f))
                    g.DrawPath(pen, path);
                using var light = new Pen(Color.FromArgb(28, 255, 255, 255));
                g.DrawLine(light, 16, 1.5f, card.Width - 16, 1.5f);
            };
        }

        private void InitializeComponent()
        {
            Text = "Lịch thi đấu";
            BackColor = BgMain;
            ForeColor = TextMain;
            Dock = DockStyle.Fill;
            Font = new Font("Segoe UI", 9.5f);

            DataGridViewCellStyle altRowStyle = new DataGridViewCellStyle
            {
                BackColor = RowAlt,
                ForeColor = TextMain,
                Font = new Font("Segoe UI", 9.5F),
                Padding = new Padding(10, 0, 10, 0),
                SelectionBackColor = RowSel,
                SelectionForeColor = Color.White
            };
            DataGridViewCellStyle headerStyle = new DataGridViewCellStyle
            {
                BackColor = BgGridHead,
                ForeColor = AccentGold,
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                Padding = new Padding(10, 0, 10, 0),
                SelectionBackColor = BgGridHead,
                SelectionForeColor = AccentGold
            };
            DataGridViewCellStyle cellStyle = new DataGridViewCellStyle
            {
                BackColor = BgCard,
                ForeColor = TextMain,
                Font = new Font("Segoe UI", 9.5F),
                Padding = new Padding(10, 0, 10, 0),
                SelectionBackColor = RowSel,
                SelectionForeColor = Color.White
            };

            // Header (đồng nhất pnlHeader / pnlHeaderAccent của PlayerForm)
            pnlHeader = new Panel();
            pnlHeaderAccent = new Panel();
            lblHeaderTitle = new Label();
            lblHeaderSub = new Label();
            var pnlHeaderActions = new Panel();
            // Mặc định xanh navi, hover xanh dương, khi nhấn/focus thêm viền sáng
            _btnReload = new RoundedButton(BtnSecondary, AccentBlue, Color.Empty) { Size = new Size(90, 34) };

            // Banner: hàng trên gồm soạn lịch + 2 nút _btnScore / _btnConfig (cùng một hàng)
            pnlBanner = new RoundedCardPanel();
            var bannerLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, BackColor = BgCard, Margin = new Padding(0) };
            bannerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var bannerTop = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = BgCard, Margin = new Padding(0) };
            bannerTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bannerTop.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 242));
            filters1 = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0), BackColor = BgCard };
            bannerActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0), BackColor = BgCard };
            bannerLayout.Controls.Add(bannerTop, 0, 0);
            bannerTop.Controls.Add(filters1, 0, 0);
            bannerTop.Controls.Add(bannerActions, 1, 0);

            // Hàng 1: soạn lịch cho trận đang chọn
            _cboTournament = new DarkComboBox { Width = 187 };
            _dtDate = new DarkDateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = FullDateTimeFormat, ShowUpDown = false, Width = 206 };
            _nudMinutes = new DarkNumericUpDown { Minimum = 15, Maximum = 300, Value = TournamentService.DefaultMatchMinutes, Width = 70 };
            _cboTable = new DarkComboBox { Width = 140 };
            _btnAuto = new RoundedButton(AccentGold, Color.FromArgb(255, 209, 102), Color.Empty) { ForeColor = Color.FromArgb(28, 28, 28), Size = new Size(140, 34), AutoSize = false };
            _btnSave = new RoundedButton(Color.FromArgb(40, 120, 70), Color.FromArgb(52, 148, 88), Color.Empty) { Size = new Size(92, 34), AutoSize = false };
            _btnClear = new RoundedButton(AccentRed, AccentRedHover, Color.Empty) { Size = new Size(82, 34), AutoSize = false };
            _btnScore = new RoundedButton(AccentGreen, AccentGreenHover, Color.Empty) { Size = new Size(110, 32), AutoSize = false };
            _btnConfig = new RoundedButton(BtnSecondary, BtnSecondaryHover, BorderInput) { Size = new Size(120, 32), AutoSize = false };
            _btnExport = new RoundedButton(AccentBlue, AccentBlueHover, Color.Empty) { Size = new Size(105, 34) };
            _exportMenu = new ContextMenuStrip();

            // Hàng 2: tìm kiếm & bộ lọc (thứ tự: thời gian, bàn, vòng, trận, cơ thủ, giải đấu)
            pnlFilter2 = new RoundedCardPanel();
            filters2 = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = new Padding(0), BackColor = BgCard };
            _txtSearch = new TextBox();
            boxSearch = new DarkInputPanel(_txtSearch, true) { Size = new Size(190, 30) };
            _txtMatchNo = new TextBox();
            boxMatchNo = new DarkInputPanel(_txtMatchNo, false) { Size = new Size(58, 30) };
            _cboRound = new DarkComboBox { Width = 134 };
            _cboFilterTable = new DarkComboBox { Width = 117 };
            _cboStatus = new DarkComboBox { Width = 117 };
            _cboDateMode = new DarkComboBox { Width = 160 };
            _dtFilterDate = new DarkDateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = FullDateTimeFormat, Width = 206 };
            _nudYear = new DarkNumericUpDown { Minimum = 2000, Maximum = 2100, Value = DateTime.Today.Year, Width = 72 };
            _dtFrom = new DarkDateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = FullDateTimeFormat, Width = 206 };
            _dtTo = new DarkDateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = FullDateTimeFormat, Width = 206 };
            _dateInputs = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Height = 30, Margin = new Padding(6, 0, 0, 0), BackColor = BgCard };

            // Thanh tab + nút xuất file cùng hàng
            pnlScheduleBody = new Panel();
            tabStrip = new TableLayoutPanel { Dock = DockStyle.Top, Height = 44, ColumnCount = 2, RowCount = 1, BackColor = BgMain, Margin = new Padding(0, 0, 0, 6) };
            tabStrip.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tabStrip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tabStrip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124));
            tabButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 4, 0, 0), BackColor = BgMain };
            _btnTabAll = new RoundedButton(AccentBlue, AccentBlueHover, Color.Empty) { Text = "Tất cả", Size = new Size(104, 34), AutoSize = false, IsPill = true, SelectedBg = AccentBlueHover };
            _btnTabRecent = new RoundedButton(AccentBlue, AccentBlueHover, Color.Empty) { Text = "Vừa diễn ra", Size = new Size(128, 34), AutoSize = false, IsPill = true, SelectedBg = AccentBlueHover };
            _btnTabUpcoming = new RoundedButton(AccentPurple, AccentPurpleHover, Color.Empty) { Text = "Sắp diễn ra", Size = new Size(128, 34), AutoSize = false, IsPill = true, SelectedBg = AccentPurpleHover };
            exportWrap = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new Padding(0, 4, 4, 0), BackColor = BgMain };

            // 3 tab: nội dung giữ nguyên, chỉ đổi kiểu chữ/kiểu dáng lưới
            _tabs = new BorderlessTabControl
            {
                Dock = DockStyle.Fill,
                Appearance = TabAppearance.Normal,
                SizeMode = TabSizeMode.Fixed,
                ItemSize = new Size(1, 1),
                Padding = new Point(0, 0),
                Margin = new Padding(0),
                BackColor = BgMain
            };
            _gridToday = new DataGridView { Dock = DockStyle.Fill };
            _gridAll = new DataGridView { Dock = DockStyle.Fill };
            _gridRecent = new DataGridView { Dock = DockStyle.Fill };
            _gridUpcoming = new DataGridView { Dock = DockStyle.Fill };
            _lblTodayHint = new Label { AutoSize = true, ForeColor = Color.FromArgb(74, 222, 128), Padding = new Padding(4, 6, 0, 4), Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
            _lblAllHint = new Label { AutoSize = true, ForeColor = TextMuted, Padding = new Padding(4, 6, 0, 4), Font = new Font("Segoe UI", 9F) };
            _lblRecentHint = new Label { AutoSize = true, ForeColor = TextMuted, Padding = new Padding(4, 6, 0, 4), Font = new Font("Segoe UI", 9F) };
            _lblUpcomingHint = new Label { AutoSize = true, ForeColor = TextMuted, Padding = new Padding(4, 6, 0, 4), Font = new Font("Segoe UI", 9F) };
            _lblStatus = new Label { AutoSize = true, ForeColor = TextMuted, Padding = new Padding(4, 4, 0, 0), Font = new Font("Segoe UI", 8.5F) };
            _timeChoiceTimer = new System.Windows.Forms.Timer { Interval = 450 };

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(14, 0, 14, 10), BackColor = BgMain, Margin = new Padding(0) };

            // ---- pnlHeader (banner giống trang chủ) ----
            pnlHeader = new PageHero("LỊCH THI ĐẤU", "Xếp lịch, tìm kiếm và xuất lịch thi đấu", IconKind.Schedule)
            {
                Margin = new Padding(16, 10, 16, 0)
            };
            _btnReload.Text = "Tải lại";
            pnlHeader.Controls.Add(_btnReload);
            pnlHeader.Resize += (_, _) => _btnReload.Location = new Point(128, pnlHeader.Height - 44);

            // ---- Banner (hàng trên: soạn lịch + _btnScore / _btnConfig) ----
            StyleRoundedCard(pnlBanner, 12);
            pnlBanner.Dock = DockStyle.Fill;
            pnlBanner.Margin = new Padding(16, 10, 16, 0);
            pnlBanner.Padding = new Padding(14, 8, 14, 8);
            pnlBanner.Controls.Add(bannerLayout);

            _cboTournament.Placeholder = "Chọn giải đấu...";
            _cboTable.Placeholder = "Chọn bàn...";

            filters1.Controls.Add(MakeField("Bắt đầu", _dtDate));
            filters1.Controls.Add(MakeField("Phút/trận", _nudMinutes));
            filters1.Controls.Add(MakeField("Bàn (trận chọn)", _cboTable));
            var scheduleBtns = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(14, 25, 0, 0), BackColor = BgCard };
            _btnAuto.Text = "Tự động xếp lịch";
            _btnSave.Text = "Lưu lịch";
            _btnClear.Text = "Bỏ lịch";
            scheduleBtns.Controls.AddRange(new Control[] { _btnAuto, _btnSave, _btnClear });
            filters1.Controls.Add(scheduleBtns);
            foreach (var c in new Control[] { _dtDate, _nudMinutes, _cboTable, _cboTournament, _cboRound, _cboFilterTable, _cboStatus, _cboDateMode,
                                             _dtFilterDate, _nudYear, _dtFrom, _dtTo })
                c.Height = 30;
            _dtDate.Height = 30;
            _nudMinutes.Height = 30;

            _btnScore.Text = "Nhập tỉ số";
            _btnConfig.Text = "Cấu hình lịch";
            _btnScore.Margin = new Padding(0, 4, 8, 4);
            _btnConfig.Margin = new Padding(0, 4, 0, 4);
            bannerActions.Padding = new Padding(0, 11, 0, 0);
            // FlowDirection.RightToLeft: thêm Cấu hình trước -> hiển thị [Nhập tỉ số][Cấu hình lịch] sát lề phải, cùng hàng trên
            bannerActions.Controls.Add(_btnConfig);
            bannerActions.Controls.Add(_btnScore);
            _btnScore.Enabled = false;
            _btnConfig.Enabled = false;

            // ---- Panel filters2 ----
            StyleRoundedCard(pnlFilter2, 12);
            pnlFilter2.Dock = DockStyle.Fill;
            pnlFilter2.Margin = new Padding(16, 12, 16, 0);
            pnlFilter2.Padding = new Padding(14, 6, 14, 6);
            pnlFilter2.Controls.Add(filters2);

            _txtSearch.PlaceholderText = "Tìm cơ thủ / giải...";
            filters2.Controls.Add(MakeField("Thời gian", _cboDateMode, _dateInputs));
            filters2.Controls.Add(MakeField("Bàn", _cboFilterTable));
            filters2.Controls.Add(MakeField("Vòng", _cboRound));
            filters2.Controls.Add(MakeField("Trận", boxMatchNo));
            filters2.Controls.Add(MakeField("Cơ thủ", boxSearch));
            filters2.Controls.Add(MakeField("Giải đấu", _cboTournament));
            filters2.Controls.Add(MakeField("Trạng thái", _cboStatus));

            // ---- Tab strip + danh sách ----
            pnlScheduleBody.BackColor = BgMain;
            pnlScheduleBody.Dock = DockStyle.Fill;
            pnlScheduleBody.Padding = new Padding(16, 8, 16, 4);

            _btnTabToday = MakeTabBtn("Hôm nay");
            tabButtons.Controls.AddRange(new Control[] { _btnTabToday, _btnTabAll, _btnTabRecent, _btnTabUpcoming });
            _btnExport.Text = "Xuất lịch ▾";
            exportWrap.Controls.Add(_btnExport);
            tabStrip.Controls.Add(tabButtons, 0, 0);
            tabStrip.Controls.Add(exportWrap, 1, 0);

            var tabToday = MakeTab("Hôm nay", _lblTodayHint, _gridToday, showDuring: false, altRowStyle, headerStyle, cellStyle);
            var tabAll = MakeTab("Tất cả", _lblAllHint, _gridAll, showDuring: false, altRowStyle, headerStyle, cellStyle);
            var tabRecent = MakeTab("Vừa diễn ra", _lblRecentHint, _gridRecent, showDuring: true, altRowStyle, headerStyle, cellStyle);
            var tabUpcoming = MakeTab("Sắp diễn ra", _lblUpcomingHint, _gridUpcoming, showDuring: true, altRowStyle, headerStyle, cellStyle);
            _tabs.TabPages.AddRange(new[] { tabToday, tabAll, tabRecent, tabUpcoming });
            _tabs.BackColor = BgMain;
            _tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            _tabs.DrawItem += (_, e) =>
            {
                using var br = new SolidBrush(BgMain);
                e.Graphics.FillRectangle(br, e.Bounds);
            };
            _tabs.SelectedIndex = 0;

            pnlScheduleBody.Controls.Add(tabStrip);
            pnlScheduleBody.Controls.Add(_tabs);
            _tabs.BringToFront(); // bảng nằm dưới thanh nút, không bị che

            BuildStatsPanel();
            root.RowCount = 6;
            root.RowStyles.Clear();
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 164));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            root.Controls.Add(pnlHeader, 0, 0);
            root.Controls.Add(pnlBanner, 0, 1);
            root.Controls.Add(pnlFilter2, 0, 2);
            root.Controls.Add(_statsPanel, 0, 3);
            root.Controls.Add(pnlScheduleBody, 0, 4);
            root.Controls.Add(_lblStatus, 0, 5);
            Controls.Add(root);

            UpdateTabStrip();
            InitFilterChoices();
        }

        private void UpdateTabStrip()
        {
            _btnTabToday.Selected = _tabs.SelectedIndex == 0;
            _btnTabAll.Selected = _tabs.SelectedIndex == 1;
            _btnTabRecent.Selected = _tabs.SelectedIndex == 2;
            _btnTabUpcoming.Selected = _tabs.SelectedIndex == 3;
            foreach (var tab in new[] { _btnTabToday, _btnTabAll, _btnTabRecent, _btnTabUpcoming })
            {
                tab.SelectedBg = AccentBlue;
                tab.BorderColor = tab.Selected ? AccentGold : BorderInput;
                tab.FillColor = BtnSecondary;
                tab.ForeColor = tab.Selected ? Color.White : TextMuted;
            }
        }

        private void SelectTab(int index)
        {
            if (index >= 0 && index < _tabs.TabPages.Count)
                _tabs.SelectedIndex = index;
        }

        /// <summary>
        /// Khớp độ rộng ô lọc "Vòng" và "Cơ thủ" với đúng cột tương ứng trong bảng danh sách.
        /// </summary>
        private static int FullDateTimeWidth(DateTimePicker picker)
        {
            // Đủ chỗ cho "dd/MM/yyyy HH:mm:ss" + mũi tên lịch + đệm theo DPI hiện tại
            using var g = picker.CreateGraphics();
            int textW = TextRenderer.MeasureText(g, DateTime.Now.ToString(FullDateTimeFormat), picker.Font).Width;
            return Math.Max(206, textW + 40);
        }

        private void SyncFilterWidthsToGrid()
        {
            // Ô "Bắt đầu" và các ô "Thời gian" luôn hiển thị đủ ngày/tháng/năm giờ:phút:giây
            int dtW = FullDateTimeWidth(_dtDate);
            _dtDate.Width = dtW;
            _dtFilterDate.Width = dtW;
            _dtFrom.Width = dtW;
            _dtTo.Width = dtW;

            // Chưa đo được lưới thật (form chưa hiện) thì giữ nguyên độ rộng thiết kế
            if (_gridAll.Width < 400) return;
            _cboFilterTable.Width = Math.Clamp(_gridAll.Columns["table"]?.Width ?? 160, 160, 190);
            _cboRound.Width = Math.Clamp(_gridAll.Columns["round"]?.Width ?? 160, 160, 190);
            _cboStatus.Width = Math.Clamp(_gridAll.Columns["status"]?.Width ?? 160, 150, 190);
            _cboTournament.Width = Math.Clamp(_gridAll.Columns["tour"]?.Width ?? 220, 220, 260);
            boxSearch.Width = Math.Clamp(_gridAll.Columns["p1"]?.Width ?? 220, 200, 260);
        }

        private static RoundedButton MakeTabBtn(string text) => new RoundedButton(AccentBlue, AccentBlueHover, Color.Empty)
        {
            Text = text,
            Size = new Size(104, 34),
            AutoSize = false,
            IsPill = true,
            SelectedBg = AccentGreenHover
        };

        private static TabPage MakeTab(string name, Label hint, DataGridView grid, bool showDuring,
            DataGridViewCellStyle alt, DataGridViewCellStyle header, DataGridViewCellStyle cell)
        {
            ConfigureGrid(grid, showDuring, alt, header, cell);
            var page = new TabPage(name) { BackColor = BgMain, Padding = new Padding(0) };
            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = BgMain, Margin = new Padding(0) };
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.Controls.Add(hint, 0, 0);
            body.Controls.Add(grid, 0, 1);
            page.Controls.Add(body);
            return page;
        }

        private static void ConfigureGrid(DataGridView grid, bool showDuring,
            DataGridViewCellStyle alt, DataGridViewCellStyle header, DataGridViewCellStyle cell)
        {
            // Giữ nguyên danh sách cột, chỉ đồng nhất kiểu chữ & màu với PlayerForm
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.RowHeadersVisible = false;
            grid.BackgroundColor = BgCard;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.GridColor = Color.FromArgb(22, 46, 100);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 42;
            grid.RowTemplate.Height = 42;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.AlternatingRowsDefaultCellStyle = alt;
            grid.ColumnHeadersDefaultCellStyle = header;
            grid.DefaultCellStyle = cell;

            grid.AutoGenerateColumns = false;
            // Trạng thái vẽ thành nhãn bo tròn có chấm màu
            grid.CellPainting += (_, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null
                    || grid.Columns[e.ColumnIndex].Name != "status") return;
                e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
                string text = e.FormattedValue?.ToString() ?? "";
                Color color = text.StartsWith("Đang") ? Color.FromArgb(74, 222, 128)
                    : text.StartsWith("Chờ") ? Color.FromArgb(253, 224, 71)
                    : text.StartsWith("Xong") ? Color.FromArgb(147, 197, 253)
                    : Color.FromArgb(251, 146, 60);

                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
                var size = TextRenderer.MeasureText(g, text, font);
                float h = Math.Min(e.CellBounds.Height - 10, size.Height + 8);
                float w = Math.Min(e.CellBounds.Width - 8, size.Width + 28);
                var pill = new RectangleF(e.CellBounds.X + (e.CellBounds.Width - w) / 2f,
                    e.CellBounds.Y + (e.CellBounds.Height - h) / 2f, w, h);
                using var path = CreateRoundedPath(pill, h / 2f);
                using (var fill = new SolidBrush(Color.FromArgb(14, 30, 70))) g.FillPath(fill, path);
                using (var pen = new Pen(Color.FromArgb(150, color))) g.DrawPath(pen, path);
                using (var dot = new SolidBrush(color)) g.FillEllipse(dot, pill.X + 10, pill.Y + h / 2f - 3.5f, 7, 7);
                TextRenderer.DrawText(g, text, font,
                    Rectangle.Round(new RectangleF(pill.X + 20, pill.Y, w - 24, h)), color,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
                e.Handled = true;
            };
            grid.Columns.Clear(); // chỉ thêm đúng các cột dưới đây, không đặt ColumnCount
            if (showDuring) grid.Columns.Add(UiTheme.Col("during", "Giai đoạn", 10, true));
            grid.Columns.Add(UiTheme.Col("time", "Thời gian dự kiến", 15));
            grid.Columns.Add(UiTheme.Col("table", "Bàn", 9));
            grid.Columns.Add(UiTheme.Col("round", "Vòng", 10));
            grid.Columns.Add(UiTheme.Col("m", "Trận", 5, true));
            grid.Columns.Add(UiTheme.Col("p1", "Cơ thủ 1", 14));
            grid.Columns.Add(UiTheme.Col("p2", "Cơ thủ 2", 14));
            grid.Columns.Add(UiTheme.Col("status", "Trạng thái", 9, true));
            grid.Columns.Add(UiTheme.Col("tour", "Giải đấu", 13));
            grid.Columns.Add(UiTheme.Col("ref", "Trọng tài", 11));
            grid.Columns.Add(UiTheme.Col("actualStart", "Bắt đầu thực tế", 12));
            grid.Columns.Add(UiTheme.Col("actualEnd", "Kết thúc thực tế", 12));

            var playerFont = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            grid.Columns["p1"]!.DefaultCellStyle.Font = playerFont;
            grid.Columns["p2"]!.DefaultCellStyle.Font = playerFont;
        }

        internal static Control MakeField(string label, Control input, Control extra = null)
        {
            var p = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 10, 0), BackColor = BgCard };
            var l = new Label
            {
                Text = label,
                AutoSize = true,
                BackColor = BgCard,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(2, 1),
                UseMnemonic = false
            };
            input.Location = new Point(0, 25);
            p.Controls.Add(l);
            p.Controls.Add(input);
            if (extra != null)
            {
                extra.Location = new Point(input.Right + 6, 25);
                p.Controls.Add(extra);
            }
            p.Height = 60;
            return p;
        }


        private void BuildStatsPanel()
        {
            _statsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = BgMain,
                Padding = new Padding(16, 4, 16, 6),
                Margin = new Padding(0),
                WrapContents = true
            };
            _valStatTotal = new Label(); _statTotal = MakeStatCard("Tất cả trận", _valStatTotal, Color.FromArgb(245, 197, 24), Color.FromArgb(60, 46, 8));
            _valStatDone = new Label(); _statDone = MakeStatCard("Đã xong", _valStatDone, Color.FromArgb(59, 130, 246), Color.FromArgb(16, 38, 84));
            _valStatOngoing = new Label(); _statOngoing = MakeStatCard("Đang đấu", _valStatOngoing, Color.FromArgb(34, 197, 94), Color.FromArgb(10, 52, 30));
            _valStatPending = new Label(); _statPending = MakeStatCard("Chờ", _valStatPending, Color.FromArgb(253, 224, 71), Color.FromArgb(62, 54, 10));
            _valStatReady = new Label(); _statReady = MakeStatCard("Chờ thi đấu", _valStatReady, Color.FromArgb(99, 102, 241), Color.FromArgb(28, 28, 72));
            _valStatUnscheduled = new Label(); _statUnscheduled = MakeStatCard("Chưa xếp lịch", _valStatUnscheduled, Color.FromArgb(251, 146, 60), Color.FromArgb(68, 36, 10));
            _valStatNoTable = new Label(); _statNoTable = MakeStatCard("Chờ xếp bàn", _valStatNoTable, Color.FromArgb(132, 204, 22), Color.FromArgb(34, 54, 8));
            _statsPanel.Controls.AddRange(new Control[] { _statTotal, _statDone, _statOngoing, _statPending, _statReady, _statUnscheduled, _statNoTable });
            _statsPanel.Resize += (_, _) =>
            {
                int count = _statsPanel.Controls.Count;
                int usable = _statsPanel.ClientSize.Width - _statsPanel.Padding.Horizontal;
                int width = Math.Max(130, (usable - (count - 1) * 10) / count);
                for (int i = 0; i < count; i++)
                {
                    var c = _statsPanel.Controls[i];
                    c.Width = width;
                    c.Margin = new Padding(0, 6, i == count - 1 ? 0 : 10, 2);
                }
            };
        }

        private static Panel MakeStatCard(string title, Label valueLabel, Color accent, Color accentBg)
        {
            var card = new Panel
            {
                Width = 170,
                Height = 84,
                Margin = new Padding(0, 0, 10, 8),
                BackColor = Color.FromArgb(11, 26, 64),
                Padding = new Padding(10, 8, 10, 8)
            };
            card.BackColor = BgMain;
            card.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new RectangleF(0.5f, 0.5f, card.Width - 1, card.Height - 1);
                using var path = UiPaint.Round(rect, 14);
                UiPaint.FillCard(e.Graphics, path, rect, 0f);
                using var pen = new Pen(UiPaint.CardBorder);
                e.Graphics.DrawPath(pen, path);
                var circle = new RectangleF(card.Width - 58, (card.Height - 42) / 2f, 42, 42);
                using (var tint = new SolidBrush(Color.FromArgb(40, accent))) e.Graphics.FillEllipse(tint, circle);
                var icon = title == "Đang đấu" ? IconKind.Table
                    : title == "Đã xong" ? IconKind.Trophy
                    : title == "Tất cả trận" ? IconKind.Bracket
                    : IconKind.Schedule;
                UiPaint.DrawIcon(e.Graphics, icon, RectangleF.Inflate(circle, -11, -11), accent);
            };
            var lblTitle = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 20,
                ForeColor = Color.FromArgb(182, 198, 226),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.Text = "0";
            valueLabel.ForeColor = accent;
            valueLabel.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            valueLabel.BackColor = Color.Transparent;
            valueLabel.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(valueLabel);
            card.Controls.Add(lblTitle);
            return card;
        }
        private void InitFilterChoices()
        {
            _cboRound.Items.Clear();
            _cboRound.Items.Add(new RoundItem("", "(Tất cả vòng)"));
            foreach (var code in new[] { RoundCode.Knockout(64), RoundCode.Knockout(32), RoundCode.Knockout(16), RoundCode.Knockout(8), RoundCode.Knockout(4), RoundCode.Knockout(2) })
                _cboRound.Items.Add(new RoundItem(code, RoundCode.Display(code)));
            _cboRound.SelectedIndex = 0;

            _cboFilterTable.Items.Clear();
            _cboFilterTable.Items.Add(new TableItem(null, "(Tất cả bàn)"));
            _cboFilterTable.Items.Add(new TableItem(Guid.Empty, "(Chưa xếp bàn)"));
            _cboFilterTable.SelectedIndex = 0;

            _cboStatus.Items.Clear();
            _cboStatus.Items.AddRange(new object[] { "(Tất cả)", "Chờ", "Đang đấu", "Xong", "Chưa xếp lịch", "Chưa xếp" });
            _cboStatus.SelectedIndex = 0;

            _cboDateMode.Items.Clear();
            _cboDateMode.Items.AddRange(new object[] { "Mọi thời gian", "Theo ngày", "Theo năm", "Khoảng thời gian" });
            _cboDateMode.SelectedIndex = 0;

            _dtFrom.Value = DateTime.Today.AddDays(-7);
            _dtTo.Value = DateTime.Today;
            _dtFilterDate.Value = DateTime.Today;
            SyncDateInputs();
        }

        private void SyncDateInputs()
        {
            string mode = _cboDateMode.SelectedItem?.ToString() ?? "Mọi thời gian";
            _dateInputs.Controls.Clear();
            if (mode == "Theo ngày") _dateInputs.Controls.Add(_dtFilterDate);
            else if (mode == "Theo năm") _dateInputs.Controls.Add(_nudYear);
            else if (mode == "Khoảng thời gian")
            {
                _dateInputs.Controls.Add(_dtFrom);
                _dateInputs.Controls.Add(new Label { Text = "→", AutoSize = true, BackColor = BgCard, ForeColor = TextMuted, Margin = new Padding(4, 7, 4, 0) });
                _dateInputs.Controls.Add(_dtTo);
            }
        }

        // Header
        private Panel pnlHeader;
        private Panel pnlHeaderAccent;
        private Label lblHeaderTitle;
        private Label lblHeaderSub;

        // Banner & thanh tab
        private RoundedCardPanel pnlBanner;
        private FlowLayoutPanel filters1;
        private FlowLayoutPanel bannerActions;
        private RoundedCardPanel pnlFilter2;
        private FlowLayoutPanel filters2;
        private Panel pnlScheduleBody;
        private TableLayoutPanel tabStrip;
        private FlowLayoutPanel tabButtons;
        private FlowLayoutPanel exportWrap;
        private RoundedButton _btnTabToday;
        private RoundedButton _btnTabAll;
        private RoundedButton _btnTabRecent;
        private RoundedButton _btnTabUpcoming;
        private FlowLayoutPanel _statsPanel;
        private Label _valStatTotal, _valStatDone, _valStatOngoing, _valStatPending;
        private Label _valStatReady, _valStatUnscheduled, _valStatNoTable;
        private Panel _statTotal, _statDone, _statOngoing, _statPending;
        private Panel _statReady, _statUnscheduled, _statNoTable;

        // Hàng 1: chọn giải & soạn lịch cho trận đang chọn
        private DarkComboBox _cboTournament;
        private DarkDateTimePicker _dtDate;
        private DarkNumericUpDown _nudMinutes;
        private DarkComboBox _cboTable;
        private Button _btnScore;
        private Button _btnReload;
        private Button _btnAuto;
        private Button _btnSave;
        private Button _btnClear;
        private Button _btnConfig;
        private Button _btnExport;
        private ContextMenuStrip _exportMenu;

        // Hàng 2: tìm kiếm & bộ lọc
        private TextBox _txtSearch;
        private DarkInputPanel boxSearch;
        private DarkComboBox _cboRound;
        private TextBox _txtMatchNo;
        private DarkInputPanel boxMatchNo;
        private DarkComboBox _cboFilterTable;
        private DarkComboBox _cboStatus;
        private DarkComboBox _cboDateMode;
        private DarkDateTimePicker _dtFilterDate;
        private DarkNumericUpDown _nudYear;
        private DarkDateTimePicker _dtFrom;
        private DarkDateTimePicker _dtTo;
        private FlowLayoutPanel _dateInputs;

        // 4 tab: Hôm nay / Tất cả / Vừa diễn ra / Sắp diễn ra
        private TabControl _tabs;
        private DataGridView _gridToday;
        private DataGridView _gridAll;
        private DataGridView _gridRecent;
        private DataGridView _gridUpcoming;
        private Label _lblTodayHint;
        private Label _lblAllHint;
        private Label _lblRecentHint;
        private Label _lblUpcomingHint;
        private Label _lblStatus;
        private System.Windows.Forms.Timer _timeChoiceTimer;
    }
}