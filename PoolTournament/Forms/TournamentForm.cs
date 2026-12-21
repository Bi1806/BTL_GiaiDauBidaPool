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
        private Button btnRefresh = null!;
        private Button btnOpen = null!;
        private DataGridView dgvTournaments = null!;

        private Panel pnlDetail = null!;
        private TextBox txtTitle = null!;
        private TextBox txtDescription = null!;
        private DateTimePicker dtpStart = null!;
        private DateTimePicker dtpEnd = null!;
        private NumericUpDown nudMax = null!;
        private ComboBox cboStatus = null!;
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
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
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
                Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point),
                AutoSize = true,
                Location = new Point(3, 34)
            };
            panel.Controls.Add(title);
            panel.Controls.Add(subtitle);

            btnOpen = MakeButton(panel, "▶  VÀO GIẢI", 0, 0, 120, 38, Gold, Color.Black);
            btnOpen.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnOpen.Top = 10;
            btnOpen.Left = panel.Width - 120;
            btnOpen.Click += BtnOpen_Click;

            btnRefresh = MakeButton(panel, "⟳  TẢI LẠI", 0, 0, 110, 38, UiPaint.CardBorder, UiPaint.TextMain);
            btnRefresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRefresh.Top = 10;
            btnRefresh.Left = panel.Width - 242;
            btnRefresh.Click += async (s, e) => await RunAsync(LoadDataAsync);

            panel.Resize += (s, e) =>
            {
                btnOpen.Left = panel.Width - btnOpen.Width;
                btnRefresh.Left = panel.Width - btnOpen.Width - 10 - btnRefresh.Width;
            };
            return panel;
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
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 42));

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
                Padding = new Padding(14, 12, 14, 10)
            };

            var title = new Label
            {
                Text = "THÔNG TIN GIẢI ĐẤU",
                ForeColor = Gold,
                Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold, GraphicsUnit.Point),
                Dock = DockStyle.Top,
                Height = 28
            };
            pnlDetail.Controls.Add(title);

            AddLabel(pnlDetail, "Tên giải *", 0, 34);
            txtTitle = AddTextBox(pnlDetail, 0, 56, 390);
            txtTitle.MaxLength = 150;
            txtTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            AddLabel(pnlDetail, "Mô tả", 0, 88);
            txtDescription = AddTextBox(pnlDetail, 0, 110, 390);
            txtDescription.Multiline = true;
            txtDescription.Height = 48;
            txtDescription.ScrollBars = ScrollBars.Vertical;
            txtDescription.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            AddLabel(pnlDetail, "Ngày bắt đầu", 0, 164);
            dtpStart = new DateTimePicker
            {
                Location = new Point(0, 186),
                Width = 175,
                Format = DateTimePickerFormat.Short,
                CalendarMonthBackground = InputBg,
                Font = new Font("Segoe UI", 9.5f)
            };
            pnlDetail.Controls.Add(dtpStart);

            AddLabel(pnlDetail, "Ngày kết thúc", 190, 164);
            dtpEnd = new DateTimePicker
            {
                Location = new Point(190, 186),
                Width = 175,
                Format = DateTimePickerFormat.Short,
                CalendarMonthBackground = InputBg,
                Font = new Font("Segoe UI", 9.5f)
            };
            dtpEnd.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pnlDetail.Controls.Add(dtpEnd);

            AddLabel(pnlDetail, "Số cơ thủ tối đa", 0, 220);
            nudMax = new NumericUpDown
            {
                Location = new Point(0, 242),
                Width = 175,
                Minimum = 2,
                Maximum = 128,
                Value = 16,
                BackColor = InputBg,
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5f)
            };
            pnlDetail.Controls.Add(nudMax);

            AddLabel(pnlDetail, "Trạng thái", 190, 220);
            cboStatus = new ComboBox
            {
                Location = new Point(190, 242),
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = InputBg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };
            cboStatus.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cboStatus.Items.AddRange(Statuses.Cast<object>().ToArray());
            cboStatus.SelectedIndex = 0;
            pnlDetail.Controls.Add(cboStatus);

            pnlDetail.Resize += (s, e) =>
            {
                int w = pnlDetail.ClientSize.Width - 28;
                dtpEnd.Left = Math.Max(190, w - dtpEnd.Width);
                cboStatus.Left = Math.Max(190, w - cboStatus.Width);
                txtTitle.Width = w;
                txtDescription.Width = w;

                int buttonY = pnlDetail.Height - 48;
                int gap = 8;
                int buttonW = Math.Max(72, (w - gap * 3) / 4);
                btnAdd = EnsureButton(btnAdd, pnlDetail, "THÊM", 0, buttonY, buttonW, 34, Gold, Color.Black); btnAdd.Left = 0;
                btnUpdate = EnsureButton(btnUpdate, pnlDetail, "SỬA", buttonW + gap, buttonY, buttonW, 34, UiPaint.Accent, Color.White); btnUpdate.Left = buttonW + gap;
                btnDelete = EnsureButton(btnDelete, pnlDetail, "XÓA", (buttonW + gap) * 2, buttonY, buttonW, 34, Color.FromArgb(180, 62, 62), Color.White); btnDelete.Left = (buttonW + gap) * 2;
                btnClear = EnsureButton(btnClear, pnlDetail, "LÀM MỚI", (buttonW + gap) * 3, buttonY, buttonW, 34, InputBg, Gold); btnClear.Left = (buttonW + gap) * 3;
            };

            btnAdd = MakeButton(pnlDetail, "THÊM", 0, 280, 80, 34, Gold, Color.Black);
            btnUpdate = MakeButton(pnlDetail, "SỬA", 88, 280, 80, 34, UiPaint.Accent, Color.White);
            btnDelete = MakeButton(pnlDetail, "XÓA", 176, 280, 80, 34, Color.FromArgb(180, 62, 62), Color.White);
            btnClear = MakeButton(pnlDetail, "LÀM MỚI", 264, 280, 90, 34, InputBg, Gold);

            btnAdd.Click += BtnAdd_Click;
            btnUpdate.Click += BtnUpdate_Click;
            btnDelete.Click += BtnDelete_Click;
            btnClear.Click += BtnClear_Click;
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
                Font = new Font("Segoe UI", 9.5f)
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

            var rows = _tournaments
                .Where(t => keyword.Length == 0 ||
                            (t.Title ?? "").Contains(keyword, StringComparison.OrdinalIgnoreCase))
                .Where(t => statusFilter.Length == 0 || t.Status == statusFilter)
                .OrderByDescending(t => t.Status == "ongoing")
                .ThenByDescending(t => t.StartDate)
                .Select(t => new
                {
                    t.Id,
                    Title = t.Title,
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
                SetHeader("Title", "Tên giải", 200);
                SetHeader("StartDate", "Bắt đầu", 90);
                SetHeader("EndDate", "Kết thúc", 90);
                SetHeader("Registered", "Cơ thủ", 70);
                SetHeader("StatusText", "Trạng thái", 120);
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
            txtDescription.Text = t.Description ?? "";
            dtpStart.Value = ClampDate(t.StartDate);
            dtpEnd.Value = ClampDate(t.EndDate);
            nudMax.Value = Math.Min(Math.Max(t.MaxParticipants, (int)nudMax.Minimum), (int)nudMax.Maximum);

            int index = Array.FindIndex(Statuses, s => s.Value == t.Status);
            cboStatus.SelectedIndex = index >= 0 ? index : 0;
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
            txtDescription.Clear();
            dtpStart.Value = DateTime.Today;
            dtpEnd.Value = DateTime.Today;
            nudMax.Value = 16;
            cboStatus.SelectedIndex = 0;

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
                    Description = txtDescription.Text.Trim(),
                    StartDate = dtpStart.Value.Date,
                    EndDate = dtpEnd.Value.Date,
                    MaxParticipants = (int)nudMax.Value,
                    Status = (cboStatus.SelectedItem as StatusItem)?.Value ?? "draft",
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
                string title = txtTitle.Text.Trim();
                string description = txtDescription.Text.Trim();
                DateTime start = dtpStart.Value.Date;
                DateTime end = dtpEnd.Value.Date;
                int max = (int)nudMax.Value;
                string status = (cboStatus.SelectedItem as StatusItem)?.Value ?? "draft";

                await SupabaseClient.Instance
                    .From<TournamentModel>()
                    .Where(x => x.Id == id)
                    .Set(x => x.Title, title)
                    .Set(x => x.Description, description)
                    .Set(x => x.StartDate, start)
                    .Set(x => x.EndDate, end)
                    .Set(x => x.MaxParticipants, max)
                    .Set(x => x.Status, status)
                    .Update();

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

            using var dialog = new AddPlayersDialog(_availablePlayers, remainingSlots);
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

            int index = lstParticipants.SelectedIndex;
            if (index < 0 || index >= _registeredPlayers.Count)
            {
                Warn("Vui lòng chọn cơ thủ cần xóa khỏi giải!");
                return;
            }

            var player = _registeredPlayers[index];

            var confirm = MessageBox.Show(
                $"Xóa cơ thủ \"{player.FullName}\" khỏi giải \"{tournament.Title}\"?",
                "Xác nhận",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm != DialogResult.Yes) return;

            Guid tournamentId = tournament.Id;
            Guid playerId = player.Id;

            await RunAsync(async () =>
            {
                if (await TournamentService.HasDrawAsync(tournamentId))
                {
                    Warn("Giải đã bốc thăm nên không thể xóa cơ thủ. " +
                         "Hãy hủy bốc thăm trong màn hình chi tiết giải nếu muốn thay đổi danh sách.");
                    return;
                }

                await SupabaseClient.Instance
                    .From<TournamentParticipantModel>()
                    .Where(x => x.TournamentId == tournamentId && x.PlayerId == playerId)
                    .Delete();

                await LoadParticipantsAsync(tournamentId);
                await RebindGridAsync(false);
            });
        }
    }
}
