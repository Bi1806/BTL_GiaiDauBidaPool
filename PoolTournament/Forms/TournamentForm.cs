using PoolTournament.Models;
using PoolTournament.Services;
using PoolTournament.Forms;

namespace PoolTournament
{
    public partial class TournamentForm : Form
    {
        // ==========================================
        // MÀU SẮC ĐỒNG BỘ VỚI TRANG CHỦ
        // ==========================================
        private static readonly Color Gold = UiPaint.Gold;
        private static readonly Color DarkBg = UiPaint.Bg;
        private static readonly Color PanelBg = UiPaint.Card;
        private static readonly Color InputBg = Color.FromArgb(15, 31, 70);
        private static readonly Color Muted = UiPaint.TextMuted;

        // Trạng thái giải đấu: giá trị lưu DB <-> chữ hiển thị
        private sealed class StatusItem
        {
            public string Value { get; }
            public string Text { get; }

            public StatusItem(string value, string text)
            {
                Value = value;
                Text = text;
            }

            public override string ToString() => Text;
        }

        private sealed class GameTypeItem
        {
            public string Value { get; }
            public string Text { get; }

            public GameTypeItem(string value, string text)
            {
                Value = value;
                Text = text;
            }

            public override string ToString() => Text;
        }

        private static readonly GameTypeItem[] GameTypes =
        {
            new("8-ball", "Bi-a lỗ 8 bi"),
            new("9-ball", "Bi-a lỗ 9 bi"),
            new("10-ball", "Bi-a lỗ 10 bi")
        };

        private static readonly StatusItem[] Statuses =
        {
            new("draft", "⏳ Sắp diễn ra"),
            new("ongoing", "🔴 Đang diễn ra"),
            new("completed", "✅ Đã kết thúc"),
            new("cancelled", "❌ Đã hủy")
        };

        // ==========================================
        // DỮ LIỆU
        // ==========================================
        private List<TournamentModel> _tournaments = new();
        private List<PlayerModel> _allPlayers = new();
        private Dictionary<Guid, int> _participantCounts = new();

        private List<PlayerModel> _registeredPlayers = new();
        private List<PlayerModel> _availablePlayers = new();
        private HashSet<Guid> _registeredIds = new();

        private Guid? _selectedId;
        private Guid? _participantsLoadedFor;
        private bool _binding;
        private bool _busy;

        // ==========================================
        // CONTROLS
        // ==========================================
        private TextBox txtSearch = null!;
        private ComboBox cboFilter = null!;
        private ComboBox cboGameFilter = null!;
        private Button btnRefresh = null!;
        private Button btnOpen = null!;
        private DataGridView dgvTournaments = null!;

        private Panel pnlDetail = null!;
        private TextBox txtTitle = null!;
        private ComboBox cboGameType = null!;
        private TextBox txtVenue = null!;
        private DateTimePicker dtpStart = null!;
        private DateTimePicker dtpEnd = null!;
        private NumericUpDown nudMax = null!;
        private Button btnAdd = null!;
        private Button btnUpdate = null!;
        private Button btnDelete = null!;
        private Button btnClear = null!;

        private Label lblTotalVal = null!;
        private Label lblOngoingVal = null!;
        private Label lblDraftVal = null!;
        private Label lblCompletedVal = null!;

        private Panel pnlPlayers = null!;
        private Label lblPlayers = null!;
        private ListBox lstParticipants = null!;
        private Button btnAddPlayer = null!;
        private Button btnRemovePlayer = null!;

        public TournamentForm()
        {
            InitializeComponent();
            BuildUi();

            this.Load += async (s, e) => await RunAsync(LoadDataAsync);
        }

        private TournamentModel? CurrentTournament =>
            _selectedId.HasValue
                ? _tournaments.FirstOrDefault(t => t.Id == _selectedId.Value)
                : null;

        // ==========================================
        // DỰNG GIAO DIỆN
        // ==========================================
        private void BuildUi()
        {
            Text = "QUẢN LÝ GIẢI ĐẤU";
            BackColor = DarkBg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1200, 720);
            MinimumSize = new Size(1020, 650);
            DoubleBuffered = true;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = DarkBg,
                Padding = new Padding(24, 18, 24, 18),
                Margin = new Padding(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildSummaryRow(), 0, 1);
            root.Controls.Add(BuildContent(), 0, 2);

            dgvTournaments.SelectionChanged += Dgv_SelectionChanged;
            dgvTournaments.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) BtnOpen_Click(s, EventArgs.Empty);
            };
        }

        private Panel BuildHeader()
        {
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = DarkBg };

            var title = new Label
            {
                Text = "GIẢI ĐẤU",
                ForeColor = UiPaint.TextMain,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Point),
                AutoSize = true,
                Location = new Point(2, 4)
            };
            var subtitle = new Label
            {
                Text = "Tạo, cập nhật và theo dõi các giải đấu bida",
                ForeColor = Muted,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point),
                AutoSize = true,
                Location = new Point(3, 38)
            };
            panel.Controls.Add(title);
            panel.Controls.Add(subtitle);

            // Nút xem chi tiết giải: icon "i" + chữ phía sau (vẽ bằng code nên nét đều ở mọi font)
            btnOpen = MakeButton(panel, "", 0, 0, 150, 38, Gold, Color.Black);
            btnOpen.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnOpen.Top = 10;
            btnOpen.Left = panel.Width - btnOpen.Width;
            btnOpen.AccessibleName = "Xem chi tiết giải đấu";
            btnOpen.Paint += PaintDetailIcon;
            btnOpen.Click += BtnOpen_Click;
            new ToolTip().SetToolTip(btnOpen, "Xem chi tiết giải đấu");

            btnRefresh = MakeButton(panel, "⟳  TẢI LẠI", 0, 0, 110, 38, UiPaint.CardBorder, UiPaint.TextMain);
            btnRefresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRefresh.Top = 10;
            btnRefresh.Left = panel.Width - btnOpen.Width - 10 - btnRefresh.Width;
            btnRefresh.Click += async (s, e) => await RunAsync(LoadDataAsync);

            panel.Resize += (s, e) =>
            {
                btnOpen.Left = panel.Width - btnOpen.Width;
                btnRefresh.Left = panel.Width - btnOpen.Width - 10 - btnRefresh.Width;
            };
            return panel;
        }

        private static void PaintDetailIcon(object? sender, PaintEventArgs e)
        {
            if (sender is not Button btn) return;

            const string caption = "CHI TIẾT GIẢI";
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            // Canh giữa cả cụm (icon + khoảng cách + chữ) trong nút
            int d = (int)(btn.Height * 0.58f);
            int gap = d / 3;
            Size textSize = TextRenderer.MeasureText(g, caption, btn.Font, Size.Empty, flags);
            int x = (btn.Width - (d + gap + textSize.Width)) / 2;
            int y = (btn.Height - d) / 2;
            Color color = btn.Enabled ? btn.ForeColor : SystemColors.GrayText;

            using (var pen = new Pen(color, d * 0.09f))
                g.DrawEllipse(pen, x, y, d, d);

            using (var brush = new SolidBrush(color))
            {
                float w = d * 0.12f;
                float cx = x + d / 2f;
                g.FillEllipse(brush, cx - w / 2, y + d * 0.21f, w, w);      // chấm chữ i
                g.FillRectangle(brush, cx - w / 2, y + d * 0.43f, w, d * 0.36f); // thân chữ i
            }

            var textPoint = new Point(x + d + gap, (btn.Height - textSize.Height) / 2);
            TextRenderer.DrawText(g, caption, btn.Font, textPoint, color, flags);
        }

        private Panel BuildSummaryRow()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = DarkBg,
                Padding = new Padding(0, 8, 0, 12),
                Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++) panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            panel.Controls.Add(CreateSummaryCard("TỔNG GIẢI ĐẤU", Gold, out lblTotalVal), 0, 0);
            panel.Controls.Add(CreateSummaryCard("ĐANG DIỄN RA", Color.FromArgb(88, 160, 255), out lblOngoingVal), 1, 0);
            panel.Controls.Add(CreateSummaryCard("SẮP DIỄN RA", Color.FromArgb(70, 205, 150), out lblDraftVal), 2, 0);
            panel.Controls.Add(CreateSummaryCard("ĐÃ KẾT THÚC", Color.FromArgb(170, 132, 255), out lblCompletedVal), 3, 0);
            return panel;
        }

        private Panel CreateSummaryCard(string title, Color accent, out Label valueLabel)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PanelBg,
                Margin = new Padding(0, 0, 12, 0),
                Padding = new Padding(16, 10, 16, 8)
            };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var border = new Pen(UiPaint.CardBorder);
                e.Graphics.DrawRectangle(border, 0, 0, card.Width - 1, card.Height - 1);
                using var accentBrush = new SolidBrush(accent);
                e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);
            };

            valueLabel = new Label
            {
                Text = "0",
                ForeColor = accent,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Point),
                Dock = DockStyle.Top,
                Height = 42,
                TextAlign = ContentAlignment.MiddleLeft
            };
            var titleLabel = new Label
            {
                Text = title,
                ForeColor = Muted,
                Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold, GraphicsUnit.Point),
                Dock = DockStyle.Bottom,
                Height = 24,
                TextAlign = ContentAlignment.MiddleLeft
            };
            card.Controls.Add(titleLabel);
            card.Controls.Add(valueLabel);
            return card;
        }

        private Panel BuildContent()
        {
            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = DarkBg,
                Margin = new Padding(0)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

            var left = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PanelBg,
                Margin = new Padding(0, 0, 10, 0),
                Padding = new Padding(12)
            };

            txtSearch = AddTextBox(left, 12, 12, 260);
            txtSearch.PlaceholderText = "Tìm theo tên giải...";
            txtSearch.Dock = DockStyle.None;
            txtSearch.Location = new Point(12, 12);
            txtSearch.Width = 260;
            txtSearch.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            txtSearch.TextChanged += async (s, e) => await RebindGridAsync(false);

            cboFilter = new ComboBox
            {
                Location = new Point(282, 12),
                Width = 175,
                Height = 32,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = InputBg,
                ForeColor = UiPaint.TextMain,
                Font = new Font("Segoe UI", 9.5f)
            };
            cboFilter.Items.Add(new StatusItem("", "Tất cả trạng thái"));
            cboFilter.Items.AddRange(Statuses.Cast<object>().ToArray());
            cboFilter.SelectedIndex = 0;
            cboFilter.SelectedIndexChanged += async (s, e) => await RebindGridAsync(false);
            left.Controls.Add(cboFilter);

            // Bộ lọc theo loại bi (8/9/10 bi), đặt cạnh bộ lọc trạng thái
            cboGameFilter = new ComboBox
            {
                Location = new Point(467, 12),
                Width = 175,
                Height = 32,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = InputBg,
                ForeColor = UiPaint.TextMain,
                Font = new Font("Segoe UI", 9.5f)
            };
            cboGameFilter.Items.Add(new GameTypeItem("", "Tất cả loại bi"));
            cboGameFilter.Items.AddRange(GameTypes.Cast<object>().ToArray());
            cboGameFilter.SelectedIndex = 0;
            cboGameFilter.SelectedIndexChanged += async (s, e) => await RebindGridAsync(false);
            left.Controls.Add(cboGameFilter);

            dgvTournaments = new DataGridView
            {
                Location = new Point(12, 58),
                Size = new Size(600, 400),
                Dock = DockStyle.None,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                BackgroundColor = PanelBg,
                BorderStyle = BorderStyle.None,
                GridColor = UiPaint.CardBorder,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 38,
                RowTemplate = { Height = 38 }
            };
            dgvTournaments.ColumnHeadersDefaultCellStyle.BackColor = UiPaint.CardBorder;
            dgvTournaments.ColumnHeadersDefaultCellStyle.ForeColor = UiPaint.TextMain;
            dgvTournaments.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            dgvTournaments.DefaultCellStyle.BackColor = PanelBg;
            dgvTournaments.DefaultCellStyle.ForeColor = UiPaint.TextMain;
            dgvTournaments.DefaultCellStyle.SelectionBackColor = Color.FromArgb(35, 74, 138);
            dgvTournaments.DefaultCellStyle.SelectionForeColor = Color.White;
            dgvTournaments.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
            dgvTournaments.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(13, 30, 69);
            left.Controls.Add(dgvTournaments);

            left.Resize += (s, e) =>
            {
                dgvTournaments.SetBounds(12, 58, Math.Max(100, left.Width - 24), Math.Max(100, left.Height - 70));
            };

            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = DarkBg,
                Margin = new Padding(0)
            };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 48));

            BuildDetailPanel();
            BuildPlayersPanel();
            right.Controls.Add(pnlDetail, 0, 0);
            right.Controls.Add(pnlPlayers, 0, 1);

            content.Controls.Add(left, 0, 0);
            content.Controls.Add(right, 1, 0);
            return content;
        }

        private void BuildDetailPanel()
        {
            pnlDetail = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PanelBg,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(14, 8, 14, 8)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = PanelBg,
                Margin = new Padding(0)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            var title = new Label
            {
                Text = "THÔNG TIN GIẢI ĐẤU",
                ForeColor = Gold,
                Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold, GraphicsUnit.Point),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var fieldsPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PanelBg,
                AutoScroll = true,
                Margin = new Padding(0)
            };

            // Lưới 3 cột, Dock = Top để chiều rộng luôn bằng panel.
            // Chỉ giữ các trường hiển thị trong bảng danh sách giải đấu.
            var fields = new TableLayoutPanel
            {
                ColumnCount = 3,
                RowCount = 3,
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = PanelBg,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            for (int i = 0; i < 3; i++)
                fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            for (int i = 0; i < fields.RowCount; i++)
                fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Hàng 0: Tên giải | Loại bi
            txtTitle = CreateDetailTextBox();
            txtTitle.MaxLength = 150;
            AddDetailField(fields, CreateDetailField("Tên giải *", txtTitle), 0, 0, 2);

            cboGameType = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = InputBg,
                ForeColor = UiPaint.TextMain,
                Font = new Font("Segoe UI", 10f),
                Height = 36
            };
            cboGameType.Items.AddRange(GameTypes.Cast<object>().ToArray());
            cboGameType.SelectedItem = GameTypes.First(g => g.Value == "9-ball");
            AddDetailField(fields, CreateDetailField("Loại bi", cboGameType), 0, 2);

            // Hàng 1: Địa điểm (gộp tên CLB và địa chỉ vào một ô)
            txtVenue = CreateDetailTextBox();
            AddDetailField(fields, CreateDetailField("Địa điểm", txtVenue), 1, 0, 3);

            // Hàng 2: Ngày bắt đầu | Ngày kết thúc | Số cơ thủ tối đa (trạng thái tự cập nhật theo ngày, không nhập tay)
            dtpStart = CreateDetailDatePicker();
            dtpEnd = CreateDetailDatePicker();
            nudMax = CreateDetailNumber(2, 128, 16, false);
            AddDetailField(fields, CreateDetailField("Ngày bắt đầu", dtpStart), 2, 0);
            AddDetailField(fields, CreateDetailField("Ngày kết thúc", dtpEnd), 2, 1);
            AddDetailField(fields, CreateDetailField("Số cơ thủ tối đa", nudMax), 2, 2);

            fieldsPanel.Controls.Add(fields);

            var buttons = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = PanelBg,
                Margin = new Padding(-3, 4, -3, 0)
            };
            for (int i = 0; i < 4; i++)
                buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

            btnAdd = MakeButton(buttons, "THÊM", 0, 0, 80, 40, Gold, Color.Black);
            btnUpdate = MakeButton(buttons, "SỬA", 0, 0, 80, 40, UiPaint.Accent, Color.White);
            btnDelete = MakeButton(buttons, "XÓA", 0, 0, 80, 40, Color.FromArgb(180, 62, 62), Color.White);
            btnClear = MakeButton(buttons, "LÀM MỚI", 0, 0, 90, 40, InputBg, Gold);
            foreach (Button button in new[] { btnAdd, btnUpdate, btnDelete, btnClear })
            {
                button.Dock = DockStyle.Fill;
                button.Margin = new Padding(3, 0, 3, 0);
            }

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(fieldsPanel, 0, 1);
            layout.Controls.Add(buttons, 0, 2);
            pnlDetail.Controls.Add(layout);

            btnAdd.Click += BtnAdd_Click;
            btnUpdate.Click += BtnUpdate_Click;
            btnDelete.Click += BtnDelete_Click;
            btnClear.Click += BtnClear_Click;
        }

        private static void AddDetailField(TableLayoutPanel layout, Control field, int row, int column = 0, int columnSpan = 1)
        {
            field.Dock = DockStyle.Fill;
            layout.Controls.Add(field, column, row);
            if (columnSpan > 1)
                layout.SetColumnSpan(field, columnSpan);
        }

        private static Panel CreateDetailField(string caption, Control input)
        {
            var field = new Panel
            {
                Height = input is TextBox { Multiline: true } ? 106 : 72,
                Margin = new Padding(0, 0, 8, 8),
                BackColor = PanelBg
            };
            var label = new Label
            {
                Text = caption,
                Dock = DockStyle.Top,
                Height = 24,
                ForeColor = Gold,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point),
                TextAlign = ContentAlignment.MiddleLeft
            };
            input.Dock = DockStyle.Top;
            input.Margin = new Padding(0);
            field.Controls.Add(input);
            field.Controls.Add(label);
            return field;
        }

        private static TextBox CreateDetailTextBox(bool multiline = false, int height = 36)
        {
            return new TextBox
            {
                Multiline = multiline,
                Height = height,
                ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
                AcceptsReturn = multiline,
                WordWrap = true,
                BackColor = InputBg,
                ForeColor = UiPaint.TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point),
                AutoSize = false
            };
        }

        private static DateTimePicker CreateDetailDatePicker()
        {
            return new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                CalendarMonthBackground = InputBg,
                Font = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point),
                Height = 36
            };
        }

        private static NumericUpDown CreateDetailNumber(decimal minimum, decimal maximum, decimal value, bool thousandsSeparator)
        {
            return new NumericUpDown
            {
                Minimum = minimum,
                Maximum = maximum,
                Value = value,
                ThousandsSeparator = thousandsSeparator,
                DecimalPlaces = 0,
                BackColor = InputBg,
                ForeColor = UiPaint.TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point),
                Height = 36
            };
        }

        private static Button EnsureButton(Button? button, Control parent, string text, int x, int y, int w, int h, Color back, Color fore)
        {
            if (button != null) return button;
            button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            button.FlatAppearance.BorderSize = 0;
            parent.Controls.Add(button);
            return button;
        }

        private void BuildPlayersPanel()
        {
            pnlPlayers = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PanelBg,
                Padding = new Padding(14, 10, 14, 10)
            };

            lblPlayers = new Label
            {
                Text = "CƠ THỦ THAM GIA",
                ForeColor = Gold,
                Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(14, 10),
                Width = 200,
                Height = 26,
                TextAlign = ContentAlignment.MiddleLeft
            };
            pnlPlayers.Controls.Add(lblPlayers);

            lstParticipants = new ListBox
            {
                Location = new Point(14, 42),
                Width = 390,
                Height = 120,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = InputBg,
                ForeColor = UiPaint.TextMain,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5f),
                // Chọn nhiều cơ thủ: Ctrl + click, Shift + click, hoặc Ctrl + A
                SelectionMode = SelectionMode.MultiExtended
            };
            lstParticipants.KeyDown += (s, e) =>
            {
                if (!e.Control || e.KeyCode != Keys.A) return;
                for (int i = 0; i < lstParticipants.Items.Count; i++)
                    lstParticipants.SetSelected(i, true);
                e.SuppressKeyPress = true;
            };
            pnlPlayers.Controls.Add(lstParticipants);

            btnAddPlayer = MakeButton(pnlPlayers, "+ THÊM CƠ THỦ", 230, 8, 174, 30, Gold, Color.Black);
            btnAddPlayer.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRemovePlayer = MakeButton(pnlPlayers, "XÓA CƠ THỦ ĐÃ CHỌN", 14, 168, 390, 30,
                Color.FromArgb(180, 62, 62), Color.White);
            btnRemovePlayer.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;

            pnlPlayers.Resize += (s, e) =>
            {
                int width = pnlPlayers.ClientSize.Width;
                lstParticipants.Width = Math.Max(100, width - 28);
                lstParticipants.Height = Math.Max(40, pnlPlayers.ClientSize.Height - 94);
                lblPlayers.Width = Math.Max(80, width - btnAddPlayer.Width - 42);
                btnAddPlayer.Left = width - btnAddPlayer.Width - 14;
                btnRemovePlayer.Top = pnlPlayers.ClientSize.Height - 42;
                btnRemovePlayer.Width = Math.Max(100, width - 28);
            };

            btnAddPlayer.Click += BtnAddPlayer_Click;
            btnRemovePlayer.Click += BtnRemovePlayer_Click;
            RefreshPlayerSection();
        }

        // ---------- Helper tạo control ----------
        private Label AddLabel(Control parent, string text, int x, int y)
        {
            var label = new Label
            {
                Text = text,
                ForeColor = Gold,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = false,
                Width = 190,
                Height = 22,
                Location = new Point(x, y)
            };
            parent.Controls.Add(label);
            return label;
        }

        private TextBox AddTextBox(Control parent, int x, int y, int width)
        {
            var textBox = new TextBox
            {
                Location = new Point(x, y),
                Width = width,
                BackColor = InputBg,
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10.5f)
            };
            textBox.Enter += (s, e) => textBox.BackColor = Color.FromArgb(45, 45, 45);
            textBox.Leave += (s, e) => textBox.BackColor = InputBg;
            parent.Controls.Add(textBox);
            return textBox;
        }

        private Button MakeButton(Control parent, string text, int x, int y, int w, int h, Color back, Color fore)
        {
            var button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            button.FlatAppearance.BorderSize = 0;
            parent.Controls.Add(button);
            return button;
        }

        // ==========================================
        // CHẠY TÁC VỤ BẤT ĐỒNG BỘ (khóa UI + bắt lỗi)
        // ==========================================
        private async Task RunAsync(Func<Task> action)
        {
            if (_busy) return;

            _busy = true;
            this.UseWaitCursor = true;
            pnlDetail.Enabled = false;
            pnlPlayers.Enabled = false;

            try
            {
                await SupabaseClient.InitializeAsync();

                if (SupabaseClient.Instance == null)
                    throw new Exception("Supabase chưa được khởi tạo.");

                await action();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Có lỗi xảy ra:\n\n" + ex.Message,
                    "Lỗi Supabase",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
            finally
            {
                _busy = false;
                this.UseWaitCursor = false;
                pnlDetail.Enabled = true;
                pnlPlayers.Enabled = true;

                if (!IsDisposed && this.FindForm() is PoolTournament.MainForm mainForm)
                    _ = mainForm.RefreshDashboardDataAsync();
            }
        }

        // ==========================================
        // TẢI DỮ LIỆU
        // ==========================================
        private async Task LoadDataAsync()
        {
            var client = SupabaseClient.Instance;

            // Tự chuyển "Sắp diễn ra" -> "Đang diễn ra" khi đến ngày bắt đầu (lỗi mạng thì bỏ qua, vẫn tải danh sách)
            try { await TournamentService.SyncStatusByDateAsync(); }
            catch { /* không chặn việc hiển thị danh sách */ }

            var tournamentRes = await client.From<TournamentModel>().Get();
            _tournaments = tournamentRes.Models;

            var participantRes = await client.From<TournamentParticipantModel>().Get();
            _participantCounts = participantRes.Models
                .GroupBy(p => p.TournamentId)
                .ToDictionary(g => g.Key, g => g.Count());

            var playerRes = await client.From<PlayerModel>().Get();
            _allPlayers = playerRes.Models;

            await RebindGridAsync(true);
        }

        private async Task LoadParticipantsAsync(Guid tournamentId)
        {
            var res = await SupabaseClient.Instance
                .From<TournamentParticipantModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Get();

            // Người dùng đã chọn giải khác trong lúc chờ -> bỏ kết quả cũ
            if (_selectedId != tournamentId) return;

            _registeredIds = res.Models.Select(m => m.PlayerId).ToHashSet();
            _participantCounts[tournamentId] = res.Models.Count;
            _participantsLoadedFor = tournamentId;

            _registeredPlayers = _allPlayers
                .Where(p => _registeredIds.Contains(p.Id))
                .OrderBy(p => p.FullName)
                .ToList();

            _availablePlayers = _allPlayers
                .Where(p => !_registeredIds.Contains(p.Id))
                .OrderBy(p => p.FullName)
                .ToList();
        }

        // ==========================================
        // HIỂN THỊ DANH SÁCH GIẢI ĐẤU
        // ==========================================
        private async Task RebindGridAsync(bool forceParticipants)
        {
            lblTotalVal.Text = _tournaments.Count.ToString();
            lblOngoingVal.Text = _tournaments.Count(t => t.Status == "ongoing").ToString();
            lblDraftVal.Text = _tournaments.Count(t => t.Status == "draft").ToString();
            lblCompletedVal.Text = _tournaments.Count(t => t.Status == "completed").ToString();

            string keyword = txtSearch.Text.Trim();
            string statusFilter = (cboFilter.SelectedItem as StatusItem)?.Value ?? "";
            string gameFilter = (cboGameFilter.SelectedItem as GameTypeItem)?.Value ?? "";

            var rows = _tournaments
                .Where(t => keyword.Length == 0 ||
                            (t.Title ?? "").Contains(keyword, StringComparison.OrdinalIgnoreCase))
                .Where(t => statusFilter.Length == 0 || t.Status == statusFilter)
                .Where(t => gameFilter.Length == 0 || t.GameType == gameFilter)
                .OrderByDescending(t => t.Status == "ongoing")
                .ThenByDescending(t => t.StartDate)
                .Select(t => new
                {
                    t.Id,
                    Title = t.Title,
                    GameTypeText = GetGameTypeText(t.GameType),
                    Venue = t.Venue ?? "",
                    StartDate = t.StartDate.ToString("dd/MM/yyyy"),
                    EndDate = t.EndDate.ToString("dd/MM/yyyy"),
                    Registered = $"{(_participantCounts.TryGetValue(t.Id, out var c) ? c : 0)}/{t.MaxParticipants}",
                    StatusText = GetStatusText(t.Status)
                })
                .ToList();

            _binding = true;
            try
            {
                dgvTournaments.DataSource = rows;

                var idColumn = dgvTournaments.Columns["Id"];
                if (idColumn != null) idColumn.Visible = false;
                SetHeader("Title", "Tên giải", 155);
                SetHeader("GameTypeText", "Loại bi", 90);
                SetHeader("Venue", "Địa điểm", 105);
                SetHeader("StartDate", "Bắt đầu", 82);
                SetHeader("EndDate", "Kết thúc", 82);
                SetHeader("Registered", "Cơ thủ", 65);
                SetHeader("StatusText", "Trạng thái", 105);
                dgvTournaments.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

                // Chọn lại dòng đang chọn (nếu còn trong danh sách)
                DataGridViewRow? match = null;
                if (_selectedId.HasValue)
                {
                    foreach (DataGridViewRow row in dgvTournaments.Rows)
                    {
                        if (row.Cells["Id"].Value is Guid g && g == _selectedId.Value)
                        {
                            match = row;
                            break;
                        }
                    }
                }

                if (match != null)
                {
                    dgvTournaments.CurrentCell = match.Cells["Title"];
                    match.Selected = true;
                }
                else
                {
                    dgvTournaments.ClearSelection();
                    dgvTournaments.CurrentCell = null;
                }
            }
            finally
            {
                _binding = false;
            }

            await ShowSelectedAsync(forceParticipants);
        }

        private void SetHeader(string column, string header, float fillWeight)
        {
            var col = dgvTournaments.Columns[column];
            if (col == null) return;
            col.HeaderText = header;
            col.FillWeight = fillWeight;
        }

        private static string GetStatusText(string? status)
        {
            var item = Statuses.FirstOrDefault(s => s.Value == status);
            return item?.Text ?? (status ?? "");
        }

        private static string GetGameTypeText(string? gameType)
        {
            var item = GameTypes.FirstOrDefault(g => g.Value == gameType);
            return item?.Text ?? GameTypes.First(g => g.Value == "9-ball").Text;
        }

        // ==========================================
        // CHỌN MỘT GIẢI -> ĐỔ LÊN FORM
        // ==========================================
        private async void Dgv_SelectionChanged(object? sender, EventArgs e)
        {
            if (_binding || _busy) return;
            await ShowSelectedAsync(false);
        }

        private Guid? GetGridSelectedId()
        {
            var row = dgvTournaments.CurrentRow;
            if (row == null) return null;
            return row.Cells["Id"].Value is Guid g ? g : null;
        }

        private async Task ShowSelectedAsync(bool forceParticipants)
        {
            var id = GetGridSelectedId();
            var tournament = id.HasValue
                ? _tournaments.FirstOrDefault(t => t.Id == id.Value)
                : null;

            if (tournament == null)
            {
                ClearForm();
                return;
            }

            _selectedId = tournament.Id;
            FillForm(tournament);

            if (forceParticipants || _participantsLoadedFor != tournament.Id)
            {
                try
                {
                    await LoadParticipantsAsync(tournament.Id);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Không tải được danh sách cơ thủ của giải:\n\n" + ex.Message,
                        "Lỗi Supabase",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                }
            }

            RefreshPlayerSection();
        }

        private void FillForm(TournamentModel t)
        {
            txtTitle.Text = t.Title ?? "";
            cboGameType.SelectedItem = GameTypes.FirstOrDefault(g => g.Value == (t.GameType ?? "9-ball"))
                ?? GameTypes.First(g => g.Value == "9-ball");
            txtVenue.Text = t.Venue ?? "";
            dtpStart.Value = ClampDate(t.StartDate);
            dtpEnd.Value = ClampDate(t.EndDate);
            nudMax.Value = Math.Min(Math.Max(t.MaxParticipants, (int)nudMax.Minimum), (int)nudMax.Maximum);

        }

        private static DateTime ClampDate(DateTime d)
        {
            if (d < DateTimePicker.MinimumDateTime || d > DateTimePicker.MaximumDateTime)
                return DateTime.Today;
            return d;
        }

        private void ClearForm()
        {
            _selectedId = null;
            _participantsLoadedFor = null;
            _registeredIds = new HashSet<Guid>();
            _registeredPlayers = new List<PlayerModel>();
            _availablePlayers = new List<PlayerModel>();

            txtTitle.Clear();
            cboGameType.SelectedItem = GameTypes.First(g => g.Value == "9-ball");
            txtVenue.Clear();
            dtpStart.Value = DateTime.Today;
            dtpEnd.Value = DateTime.Today;
            nudMax.Value = 16;

            RefreshPlayerSection();
        }

        // ==========================================
        // KIỂM TRA DỮ LIỆU NHẬP
        // ==========================================
        private bool ValidateInputs(bool isUpdate)
        {
            string title = txtTitle.Text.Trim();

            if (title.Length == 0)
            {
                Warn("Vui lòng nhập tên giải đấu!");
                txtTitle.Focus();
                return false;
            }

            if (title.Length < 3)
            {
                Warn("Tên giải đấu phải có ít nhất 3 ký tự!");
                txtTitle.Focus();
                return false;
            }

            if (dtpEnd.Value.Date < dtpStart.Value.Date)
            {
                Warn("Ngày kết thúc không được trước ngày bắt đầu!");
                dtpEnd.Focus();
                return false;
            }

            Guid? excludeId = isUpdate ? _selectedId : null;
            bool duplicated = _tournaments.Any(t =>
                t.Id != excludeId &&
                string.Equals(t.Title?.Trim(), title, StringComparison.OrdinalIgnoreCase));

            if (duplicated)
            {
                Warn("Đã có giải đấu trùng tên này!");
                txtTitle.Focus();
                return false;
            }

            if (isUpdate && _registeredIds.Count > nudMax.Value)
            {
                Warn($"Giải đã có {_registeredIds.Count} cơ thủ đăng ký, " +
                     "không thể đặt số cơ thủ tối đa thấp hơn con số này!");
                nudMax.Focus();
                return false;
            }

            return true;
        }

        private static void Warn(string message)
        {
            MessageBox.Show(message, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // Cột start_date/end_date là kiểu date (không có múi giờ). Đánh dấu Kind = Utc để thư viện
        // serialize đúng ngày đã chọn, không bị quy đổi múi giờ làm lệch sang ngày hôm trước.
        private static DateTime DateForDb(DateTime value) =>
            DateTime.SpecifyKind(value.Date, DateTimeKind.Utc);

        private static string? OptionalText(string value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        // ==========================================
        // THÊM / SỬA / XÓA GIẢI ĐẤU
        // ==========================================
        private async void BtnAdd_Click(object? sender, EventArgs e)
        {
            if (!ValidateInputs(isUpdate: false)) return;

            await RunAsync(async () =>
            {
                var newTournament = new TournamentModel
                {
                    Title = txtTitle.Text.Trim(),
                    GameType = (cboGameType.SelectedItem as GameTypeItem)?.Value ?? "9-ball",
                    Venue = OptionalText(txtVenue.Text),
                    StartDate = DateForDb(dtpStart.Value),
                    EndDate = DateForDb(dtpEnd.Value),
                    MaxParticipants = (int)nudMax.Value,
                    Status = TournamentStatus.Draft, // trạng thái tự cập nhật theo ngày khi tải danh sách
                    CreatedAt = DateTime.UtcNow
                };

                var res = await SupabaseClient.Instance
                    .From<TournamentModel>()
                    .Insert(newTournament);

                _selectedId = res.Models.FirstOrDefault()?.Id;

                MessageBox.Show("Tạo giải đấu thành công!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                await LoadDataAsync();
            });
        }

        private async void BtnUpdate_Click(object? sender, EventArgs e)
        {
            if (!_selectedId.HasValue)
            {
                Warn("Vui lòng chọn giải đấu cần sửa từ danh sách!");
                return;
            }

            if (!ValidateInputs(isUpdate: true)) return;

            Guid id = _selectedId.Value;

            await RunAsync(async () =>
            {
                // Đọc bản ghi hiện tại rồi cập nhật cả model (Update(model)) thay vì
                // chuỗi .Set(...): .Set với giá trị null của cột chuỗi gây lỗi
                // "Expected Value to be of Type: String" khi người dùng để trống ô tùy chọn.
                var existing = await SupabaseClient.Instance
                    .From<TournamentModel>()
                    .Where(x => x.Id == id)
                    .Single();

                if (existing == null)
                {
                    Warn("Không tìm thấy giải đấu này (có thể đã bị xóa). Hãy bấm TẢI LẠI.");
                    return;
                }

                bool datesChanged = dtpStart.Value.Date != existing.StartDate.Date
                    || dtpEnd.Value.Date != existing.EndDate.Date;

                existing.Title = txtTitle.Text.Trim();
                existing.GameType = (cboGameType.SelectedItem as GameTypeItem)?.Value ?? "9-ball";
                existing.Venue = OptionalText(txtVenue.Text);
                existing.StartDate = DateForDb(dtpStart.Value);
                existing.EndDate = DateForDb(dtpEnd.Value);
                existing.MaxParticipants = (int)nudMax.Value;
                // Đổi ngày: giải đã kết thúc được mở lại để trạng thái bám theo ngày mới
                // (ngay sau đó SyncStatusByDateAsync sẽ đặt lại cho đúng). Giải đã hủy giữ nguyên.
                if (datesChanged && existing.Status == TournamentStatus.Completed)
                    existing.Status = TournamentStatus.Draft;

                DateTime wantStart = dtpStart.Value.Date;
                DateTime wantEnd = dtpEnd.Value.Date;

                await SupabaseClient.Instance
                    .From<TournamentModel>()
                    .Update(existing);

                // Đọc lại để chắc chắn CSDL đã lưu đúng ngày (phát hiện lệch múi giờ hoặc không lưu được)
                var saved = await SupabaseClient.Instance
                    .From<TournamentModel>()
                    .Where(x => x.Id == id)
                    .Single();

                if (saved != null &&
                    (saved.StartDate.Date != wantStart || saved.EndDate.Date != wantEnd))
                {
                    Warn($"Ngày đã lưu trong CSDL ({saved.StartDate:dd/MM/yyyy} - {saved.EndDate:dd/MM/yyyy}) " +
                         $"khác ngày bạn chọn ({wantStart:dd/MM/yyyy} - {wantEnd:dd/MM/yyyy}).\n" +
                         "Hãy gửi thông báo này cho người phụ trách để kiểm tra.");
                    await LoadDataAsync();
                    return;
                }

                MessageBox.Show("Cập nhật giải đấu thành công!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                await LoadDataAsync();
            });
        }

        private void BtnOpen_Click(object? sender, EventArgs e)
        {
            var tournament = CurrentTournament;
            if (tournament == null)
            {
                Warn("Vui lòng chọn giải đấu cần mở từ danh sách!");
                return;
            }

            var form = new TournamentDetailForm(tournament);

            // Khi đóng, tải lại danh sách để cập nhật trạng thái / số cơ thủ
            form.FormClosed += async (s, ev) => await RunAsync(LoadDataAsync);
            form.Show(this);
        }

        private async void BtnDelete_Click(object? sender, EventArgs e)
        {
            var tournament = CurrentTournament;
            if (tournament == null)
            {
                Warn("Vui lòng chọn giải đấu cần xóa từ danh sách!");
                return;
            }

            int count = _participantCounts.TryGetValue(tournament.Id, out var c) ? c : 0;

            var confirm = MessageBox.Show(
                $"Bạn có chắc muốn xóa giải \"{tournament.Title}\"?\n\n" +
                (count > 0
                    ? $"Danh sách {count} cơ thủ đã đăng ký cũng sẽ bị xóa.\n"
                    : "") +
                "Toàn bộ bảng đấu, lịch thi đấu và kết quả của giải cũng sẽ bị xóa.\n" +
                "Hành động này không thể hoàn tác.",
                "Xác nhận xóa",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (confirm != DialogResult.Yes) return;

            Guid id = tournament.Id;

            await RunAsync(async () =>
            {
                // Xóa cả bảng đấu, trận đấu, danh sách đăng ký rồi mới xóa giải
                await TournamentService.DeleteTournamentAsync(id);

                _selectedId = null;
                _participantsLoadedFor = null;

                MessageBox.Show("Đã xóa giải đấu!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                await LoadDataAsync();
            });
        }

        private void BtnClear_Click(object? sender, EventArgs e)
        {
            _binding = true;
            try
            {
                dgvTournaments.ClearSelection();
                dgvTournaments.CurrentCell = null;
            }
            finally
            {
                _binding = false;
            }

            ClearForm();
            txtTitle.Focus();
        }

        // ==========================================
        // QUẢN LÝ CƠ THỦ THAM GIA GIẢI
        // ==========================================
        private static bool IsOpenForRegistration(TournamentModel t) =>
            t.Status != "completed" && t.Status != "cancelled";

        // Cơ thủ bị đình chỉ (suspended) hoặc ngừng hoạt động (inactive) không được thêm vào giải
        private static bool IsEligiblePlayer(PlayerModel p)
        {
            string status = (p.Status ?? "").Trim();
            return !status.Equals("suspended", StringComparison.OrdinalIgnoreCase)
                && !status.Equals("inactive", StringComparison.OrdinalIgnoreCase);
        }

        private void RefreshPlayerSection()
        {
            var tournament = CurrentTournament;

            lstParticipants.Items.Clear();

            if (tournament == null)
            {
                lblPlayers.Text = "Chọn một giải đấu để quản lý cơ thủ";
                btnAddPlayer.Enabled = false;
                btnRemovePlayer.Enabled = false;
                return;
            }

            foreach (var p in _registeredPlayers)
                lstParticipants.Items.Add($"{p.FullName}  -  {p.RankLevel}");

            lblPlayers.Text = $"Cơ thủ tham gia: {_registeredPlayers.Count}/{tournament.MaxParticipants}";

            bool open = IsOpenForRegistration(tournament);
            btnAddPlayer.Enabled = open;
            btnRemovePlayer.Enabled = open;
        }

        private async void BtnAddPlayer_Click(object? sender, EventArgs e)
        {
            var tournament = CurrentTournament;
            if (tournament == null)
            {
                Warn("Vui lòng chọn một giải đấu trước!");
                return;
            }

            if (!IsOpenForRegistration(tournament))
            {
                Warn("Giải đấu đã kết thúc hoặc đã hủy, không thể thêm cơ thủ!");
                return;
            }

            int remainingSlots = tournament.MaxParticipants - _registeredIds.Count;
            if (remainingSlots <= 0)
            {
                Warn($"Giải đã đủ {tournament.MaxParticipants} cơ thủ. " +
                     "Hãy tăng số cơ thủ tối đa nếu muốn thêm.");
                return;
            }

            var eligiblePlayers = _availablePlayers.Where(IsEligiblePlayer).ToList();
            if (eligiblePlayers.Count == 0)
            {
                Warn("Không còn cơ thủ nào đủ điều kiện để thêm " +
                     "(cơ thủ suspended hoặc inactive không được tham gia).");
                return;
            }

            using var dialog = new AddPlayersDialog(eligiblePlayers, remainingSlots);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            var selectedPlayers = dialog.SelectedPlayers;
            if (selectedPlayers.Count > remainingSlots)
            {
                Warn($"Chỉ còn {remainingSlots} chỗ trống, không thể thêm {selectedPlayers.Count} cơ thủ.");
                return;
            }

            if (selectedPlayers.Count == 0) return;

            Guid tournamentId = tournament.Id;
            btnAddPlayer.Enabled = false;

            await RunAsync(async () =>
            {
                if (await TournamentService.HasDrawAsync(tournamentId))
                {
                    Warn("Giải đã bốc thăm nên không thể thêm cơ thủ. " +
                         "Hãy hủy bốc thăm trong màn hình chi tiết giải nếu muốn thay đổi danh sách.");
                    return;
                }

                var playersToAdd = selectedPlayers
                    .Where(p => !_registeredIds.Contains(p.Id))
                    .ToList();
                if (playersToAdd.Count == 0)
                {
                    Warn("Các cơ thủ đã chọn đều đã đăng ký trong giải.");
                    return;
                }

                // Đọc lại trạng thái mới nhất, vì cơ thủ có thể vừa bị khóa ở màn hình quản lý cơ thủ
                var latestRes = await SupabaseClient.Instance.From<PlayerModel>().Get();
                _allPlayers = latestRes.Models;
                var eligibleIds = _allPlayers.Where(IsEligiblePlayer).Select(p => p.Id).ToHashSet();

                var blocked = playersToAdd.Where(p => !eligibleIds.Contains(p.Id)).ToList();
                if (blocked.Count > 0)
                {
                    Warn("Không thể thêm các cơ thủ đã bị khóa, ngừng hoạt động hoặc đã bị xóa:\n\n" +
                         string.Join("\n", blocked.Select(p => p.FullName)));
                    playersToAdd = playersToAdd.Where(p => eligibleIds.Contains(p.Id)).ToList();
                    if (playersToAdd.Count == 0)
                    {
                        await LoadParticipantsAsync(tournamentId);
                        return;
                    }
                }

                var participants = playersToAdd.Select(p => new TournamentParticipantModel
                {
                    TournamentId = tournamentId,
                    PlayerId = p.Id,
                    RegisteredAt = DateTime.UtcNow
                }).ToList();

                await SupabaseClient.Instance
                    .From<TournamentParticipantModel>()
                    .Insert(participants);

                await LoadParticipantsAsync(tournamentId);
                await RebindGridAsync(false);

                MessageBox.Show($"Đã thêm {participants.Count} cơ thủ", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            });

            RefreshPlayerSection();
        }

        private async void BtnRemovePlayer_Click(object? sender, EventArgs e)
        {
            var tournament = CurrentTournament;
            if (tournament == null) return;

            var players = lstParticipants.SelectedIndices
                .Cast<int>()
                .Where(i => i >= 0 && i < _registeredPlayers.Count)
                .Select(i => _registeredPlayers[i])
                .ToList();

            if (players.Count == 0)
            {
                Warn("Vui lòng chọn cơ thủ cần xóa khỏi giải!");
                return;
            }

            string names = string.Join("\n", players.Take(10).Select(p => "• " + p.FullName));
            if (players.Count > 10) names += $"\n... và {players.Count - 10} cơ thủ khác";

            var confirm = MessageBox.Show(
                $"Xóa {players.Count} cơ thủ khỏi giải \"{tournament.Title}\"?\n\n{names}",
                "Xác nhận",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm != DialogResult.Yes) return;

            Guid tournamentId = tournament.Id;

            await RunAsync(async () =>
            {
                if (await TournamentService.HasDrawAsync(tournamentId))
                {
                    Warn("Giải đã bốc thăm nên không thể xóa cơ thủ. " +
                         "Hãy hủy bốc thăm trong màn hình chi tiết giải nếu muốn thay đổi danh sách.");
                    return;
                }

                try
                {
                    foreach (var player in players)
                    {
                        Guid playerId = player.Id;
                        await SupabaseClient.Instance
                            .From<TournamentParticipantModel>()
                            .Where(x => x.TournamentId == tournamentId && x.PlayerId == playerId)
                            .Delete();
                    }
                }
                finally
                {
                    // Lỗi giữa chừng vẫn phải tải lại để danh sách khớp với CSDL
                    await LoadParticipantsAsync(tournamentId);
                    await RebindGridAsync(false);
                }

                MessageBox.Show($"Đã xóa {players.Count} cơ thủ khỏi giải", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            });

            RefreshPlayerSection();
        }
    }
}