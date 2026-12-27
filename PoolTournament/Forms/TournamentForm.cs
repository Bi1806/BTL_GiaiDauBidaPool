using PoolTournament.Models;
using PoolTournament.Services;
using PoolTournament.Forms;
using static PoolTournament.Forms.ScheduleForm;

namespace PoolTournament
{
    public partial class TournamentForm : Form
    {
        // ==========================================
        // MÀU SẮC ĐỒNG BỘ VỚI TRANG CHỦ
        // ==========================================
        private static readonly Color Gold = AccentGold;
        private static readonly Color DarkBg = BgMain;
        private static readonly Color PanelBg = BgCard;
        private static readonly Color InputBg = BgInput;
        private static readonly Color Muted = TextMuted;
        private static readonly Color GoldHover = Color.FromArgb(255, 209, 102);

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
            new("draft", "●  Sắp diễn ra"),
            new("ongoing", "●  Đang diễn ra"),
            new("completed", "●  Đã kết thúc"),
            new("cancelled", "●  Đã hủy")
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

        private DashStatCard cardTotal = null!;
        private DashStatCard cardOngoing = null!;
        private DashStatCard cardDraft = null!;
        private DashStatCard cardCompleted = null!;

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
        // DỰNG GIAO DIỆN (đồng bộ với trang Lịch thi đấu)
        // ==========================================
        private void BuildUi()
        {
            Text = "QUẢN LÝ GIẢI ĐẤU";
            BackColor = DarkBg;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(1200, 720);
            MinimumSize = new Size(1020, 650);
            DoubleBuffered = true;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = DarkBg,
                Padding = new Padding(14, 0, 14, 10),
                Margin = new Padding(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 164));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildSummaryRow(), 0, 1);
            root.Controls.Add(BuildFilterBar(), 0, 2);
            root.Controls.Add(BuildContent(), 0, 3);

            dgvTournaments.SelectionChanged += Dgv_SelectionChanged;
            dgvTournaments.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) BtnOpen_Click(s, EventArgs.Empty);
            };
        }

        private Panel BuildHeader()
        {
            var header = new PageHero("GIẢI ĐẤU", "Tạo, cập nhật và theo dõi các giải đấu bida", IconKind.Trophy)
            {
                Margin = new Padding(16, 10, 16, 0)
            };
            var actions = new FlowLayoutPanel
            {
                Size = new Size(234, 34),
                WrapContents = false,
                BackColor = header.BackColor,
                FlowDirection = FlowDirection.LeftToRight
            };
            btnOpen = MakeButton(actions, "Chi tiết giải", 0, 0, 130, 34, AccentBlue, Color.White, AccentBlueHover);
            btnOpen.Click += BtnOpen_Click;
            btnRefresh = MakeButton(actions, "Tải lại", 0, 0, 90, 34, BtnSecondary, TextMain, AccentBlue);
            btnRefresh.Click += async (s, e) => await RunAsync(LoadDataAsync);
            header.Controls.Add(actions);
            header.Resize += (s, e) => actions.Location = new Point(128, header.Height - 44);
            return header;
        }

        private static RoundedCardPanel CreateCard(Padding margin, Padding padding)
        {
            var card = new RoundedCardPanel { Dock = DockStyle.Fill, Margin = margin, Padding = padding };
            StyleRoundedCard(card, 12);
            return card;
        }

        private Panel BuildSummaryRow()
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = DarkBg,
                Padding = new Padding(16, 10, 6, 0),
                Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            cardTotal = new DashStatCard(IconKind.Trophy, Gold, "TỔNG GIẢI ĐẤU", "Tất cả giải");
            cardOngoing = new DashStatCard(IconKind.Table, Color.FromArgb(70, 205, 150), "ĐANG DIỄN RA", "Đang thi đấu");
            cardDraft = new DashStatCard(IconKind.Schedule, Color.FromArgb(88, 160, 255), "SẮP DIỄN RA", "Chờ khai mạc");
            cardCompleted = new DashStatCard(IconKind.Bracket, Color.FromArgb(170, 132, 255), "ĐÃ KẾT THÚC", "Đã hoàn tất");
            var cards = new[] { cardTotal, cardOngoing, cardDraft, cardCompleted };
            for (int i = 0; i < 4; i++)
            {
                cards[i].Dock = DockStyle.Fill;
                cards[i].Margin = new Padding(0, 0, 10, 0);
                row.Controls.Add(cards[i], i, 0);
            }
            return row;
        }

        private Panel BuildFilterBar()
        {
            var card = CreateCard(new Padding(16, 12, 16, 0), new Padding(14, 6, 14, 6));
            var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = PanelBg, Margin = new Padding(0) };

            txtSearch = new TextBox { PlaceholderText = "Tìm theo tên giải..." };
            var searchBox = new DarkInputPanel(txtSearch, true) { Size = new Size(260, 30) };
            txtSearch.TextChanged += async (s, e) => await RebindGridAsync(false);

            cboFilter = new DarkComboBox { Width = 180 };
            cboFilter.Items.Add(new StatusItem("", "Tất cả trạng thái"));
            cboFilter.Items.AddRange(Statuses.Cast<object>().ToArray());
            cboFilter.SelectedIndex = 0;
            cboFilter.SelectedIndexChanged += async (s, e) => await RebindGridAsync(false);

            cboGameFilter = new DarkComboBox { Width = 180 };
            cboGameFilter.Items.Add(new GameTypeItem("", "Tất cả loại bi"));
            cboGameFilter.Items.AddRange(GameTypes.Cast<object>().ToArray());
            cboGameFilter.SelectedIndex = 0;
            cboGameFilter.SelectedIndexChanged += async (s, e) => await RebindGridAsync(false);

            filters.Controls.Add(MakeField("Tên giải", searchBox));
            filters.Controls.Add(MakeField("Trạng thái", cboFilter));
            filters.Controls.Add(MakeField("Loại bi", cboGameFilter));
            card.Controls.Add(filters);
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
                Padding = new Padding(16, 12, 16, 0),
                Margin = new Padding(0)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));

            var left = CreateCard(new Padding(0, 0, 10, 0), new Padding(10));
            dgvTournaments = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                BackgroundColor = PanelBg,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                GridColor = Color.FromArgb(22, 46, 100),
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 36,
                RowTemplate = { Height = 34 }
            };
            var cell = new DataGridViewCellStyle
            {
                BackColor = PanelBg,
                ForeColor = TextMain,
                Font = new Font("Segoe UI", 9.5f),
                Padding = new Padding(8, 0, 8, 0),
                SelectionBackColor = RowSel,
                SelectionForeColor = Color.White
            };
            dgvTournaments.DefaultCellStyle = cell;
            dgvTournaments.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle(cell) { BackColor = RowAlt };
            dgvTournaments.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle(cell)
            {
                BackColor = BgGridHead,
                ForeColor = Gold,
                SelectionBackColor = BgGridHead,
                SelectionForeColor = Gold,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold)
            };
            dgvTournaments.HandleCreated += (s, e) => WinTheme.ApplyDarkScrollbars(dgvTournaments);
            // Tô màu chữ theo trạng thái
            dgvTournaments.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.CellStyle == null || dgvTournaments.Columns[e.ColumnIndex].Name != "StatusText") return;
                string text = e.Value as string ?? "";
                Color color = text.Contains("Đang") ? Color.FromArgb(70, 205, 150)
                    : text.Contains("Sắp") ? Color.FromArgb(88, 160, 255)
                    : text.Contains("hủy") ? Color.FromArgb(240, 124, 116)
                    : Color.FromArgb(170, 132, 255);
                e.CellStyle.ForeColor = color;
                e.CellStyle.SelectionForeColor = Color.White;
            };
            left.Controls.Add(dgvTournaments);

            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = DarkBg,
                Margin = new Padding(0)
            };
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 292));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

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
            pnlDetail = CreateCard(new Padding(0, 0, 0, 10), new Padding(14, 8, 14, 10));

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = PanelBg,
                Margin = new Padding(0)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

            var title = new Label
            {
                Text = "THÔNG TIN GIẢI ĐẤU",
                ForeColor = Color.White,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            var fieldsPanel = new Panel { Dock = DockStyle.Fill, BackColor = PanelBg, AutoScroll = true, Margin = new Padding(0) };
            var fields = new TableLayoutPanel
            {
                ColumnCount = 3,
                RowCount = 3,
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = PanelBg,
                Margin = new Padding(0)
            };
            for (int i = 0; i < 3; i++) fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            for (int i = 0; i < 3; i++) fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            txtTitle = new TextBox { MaxLength = 150 };
            AddDetailField(fields, CreateDetailField("Tên giải *", new DarkInputPanel(txtTitle, false) { Height = 30 }), 0, 0, 2);

            cboGameType = new DarkComboBox();
            cboGameType.Items.AddRange(GameTypes.Cast<object>().ToArray());
            cboGameType.SelectedItem = GameTypes.First(g => g.Value == "9-ball");
            AddDetailField(fields, CreateDetailField("Loại bi", cboGameType), 0, 2);

            txtVenue = new TextBox();
            AddDetailField(fields, CreateDetailField("Địa điểm", new DarkInputPanel(txtVenue, false) { Height = 30 }), 1, 0, 3);

            dtpStart = new DarkDateTimePicker { Format = DateTimePickerFormat.Short };
            dtpEnd = new DarkDateTimePicker { Format = DateTimePickerFormat.Short };
            nudMax = new DarkNumericUpDown { Minimum = 2, Maximum = 128, Value = 16 };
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
                Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++) buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

            btnAdd = MakeButton(buttons, "Thêm", 0, 0, 80, 34, Gold, Color.FromArgb(28, 28, 28), GoldHover);
            btnUpdate = MakeButton(buttons, "Sửa", 0, 0, 80, 34, Color.FromArgb(40, 120, 70), Color.White, Color.FromArgb(52, 148, 88));
            btnDelete = MakeButton(buttons, "Xóa", 0, 0, 80, 34, AccentRed, Color.White, AccentRedHover);
            btnClear = MakeButton(buttons, "Làm mới", 0, 0, 90, 34, BtnSecondary, TextMain, BtnSecondaryHover);
            foreach (Button button in new[] { btnAdd, btnUpdate, btnDelete, btnClear })
            {
                button.Dock = DockStyle.Fill;
                button.Margin = new Padding(3, 2, 3, 2);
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
            if (columnSpan > 1) layout.SetColumnSpan(field, columnSpan);
        }

        private static Panel CreateDetailField(string caption, Control input)
        {
            var field = new Panel { Height = 56, Margin = new Padding(0, 0, 8, 6), BackColor = PanelBg };
            var label = new Label
            {
                Text = caption,
                Dock = DockStyle.Top,
                Height = 22,
                ForeColor = Muted,
                Font = new Font("Segoe UI", 8.5f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            input.Dock = DockStyle.Top;
            input.Margin = new Padding(0);
            field.Controls.Add(input);
            field.Controls.Add(label);
            return field;
        }

        private void BuildPlayersPanel()
        {
            pnlPlayers = CreateCard(new Padding(0), new Padding(14, 10, 14, 10));

            lblPlayers = new Label
            {
                Text = "CƠ THỦ THAM GIA",
                ForeColor = Color.White,
                BackColor = PanelBg,
                Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
                Location = new Point(14, 10),
                Width = 200,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            pnlPlayers.Controls.Add(lblPlayers);

            lstParticipants = new ListBox
            {
                Location = new Point(14, 46),
                Width = 390,
                Height = 100,
                IntegralHeight = false,
                BackColor = InputBg,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5f),
                // Chọn nhiều cơ thủ: Ctrl + click, Shift + click, hoặc Ctrl + A
                SelectionMode = SelectionMode.MultiExtended
            };
            lstParticipants.HandleCreated += (s, e) => WinTheme.ApplyDarkScrollbars(lstParticipants);
            lstParticipants.KeyDown += (s, e) =>
            {
                if (!e.Control || e.KeyCode != Keys.A) return;
                for (int i = 0; i < lstParticipants.Items.Count; i++)
                    lstParticipants.SetSelected(i, true);
                e.SuppressKeyPress = true;
            };
            pnlPlayers.Controls.Add(lstParticipants);

            btnAddPlayer = MakeButton(pnlPlayers, "+ Thêm cơ thủ", 230, 10, 140, 30, Gold, Color.FromArgb(28, 28, 28), GoldHover);
            btnRemovePlayer = MakeButton(pnlPlayers, "Xóa cơ thủ đã chọn", 14, 160, 390, 32, AccentRed, Color.White, AccentRedHover);

            pnlPlayers.Resize += (s, e) =>
            {
                int width = pnlPlayers.ClientSize.Width;
                int height = pnlPlayers.ClientSize.Height;
                lstParticipants.Size = new Size(Math.Max(100, width - 28), Math.Max(30, height - 96));
                lblPlayers.Width = Math.Max(80, width - btnAddPlayer.Width - 42);
                btnAddPlayer.Left = width - btnAddPlayer.Width - 14;
                btnRemovePlayer.Top = height - 42;
                btnRemovePlayer.Width = Math.Max(100, width - 28);
            };

            btnAddPlayer.Click += BtnAddPlayer_Click;
            btnRemovePlayer.Click += BtnRemovePlayer_Click;
            RefreshPlayerSection();
        }

        private static Button MakeButton(Control parent, string text, int x, int y, int w, int h,
            Color back, Color fore, Color hover)
        {
            var button = new RoundedButton(back, hover, Color.Empty)
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                ForeColor = fore
            };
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
            cardTotal.Value = _tournaments.Count.ToString();
            cardOngoing.Value = _tournaments.Count(t => t.Status == "ongoing").ToString();
            cardDraft.Value = _tournaments.Count(t => t.Status == "draft").ToString();
            cardCompleted.Value = _tournaments.Count(t => t.Status == "completed").ToString();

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