using System.Drawing.Drawing2D;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public class ScheduleForm : Form
    {
        // Hàng 1: chọn giải & soạn lịch cho trận đang chọn
        private readonly ComboBox _cboTournament = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        private readonly DateTimePicker _dtDate = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy HH:mm", ShowUpDown = false, Width = 160 };
        private readonly NumericUpDown _nudMinutes = new() { Minimum = 15, Maximum = 300, Value = TournamentService.DefaultMatchMinutes, Width = 65 };
        private readonly ComboBox _cboTable = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        private readonly Button _btnScore = UiTheme.MakeButton("Nhập tỉ số", 105, 34, UiPaint.Accent, Color.White);
        private readonly Button _btnReload = UiTheme.MakeButton("Tải lại", 82, 34, UiTheme.InputBg, Color.White);
        private readonly Button _btnAuto = UiTheme.MakeButton("Tự động xếp lịch", 140, 34, UiTheme.Gold, Color.Black);
        private readonly Button _btnSave = UiTheme.MakeButton("Lưu lịch", 92, 34, Color.FromArgb(40, 120, 70), Color.White);
        private readonly Button _btnClear = UiTheme.MakeButton("Bỏ lịch", 82, 34, UiTheme.Danger, Color.White);
        private readonly Button _btnConfig = UiTheme.MakeButton("Cấu hình lịch", 115, 34, UiTheme.InputBg, Color.White);
        private readonly Button _btnExport = UiTheme.MakeButton("Xuất lịch ▾", 105, 34, UiTheme.InputBg, Color.White);
        private readonly ContextMenuStrip _exportMenu = new();

        // Hàng 2: tìm kiếm & bộ lọc
        private readonly TextBox _txtSearch = new() { Width = 175, BackColor = UiTheme.InputBg, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
        private readonly ComboBox _cboRound = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
        private readonly TextBox _txtMatchNo = new() { Width = 62, BackColor = UiTheme.InputBg, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
        private readonly ComboBox _cboFilterTable = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
        private readonly ComboBox _cboStatus = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 115 };
        private readonly ComboBox _cboDateMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
        private readonly DateTimePicker _dtFilterDate = new() { Format = DateTimePickerFormat.Short, Width = 112 };
        private readonly NumericUpDown _nudYear = new() { Minimum = 2000, Maximum = 2100, Value = DateTime.Today.Year, Width = 72 };
        private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Short, Width = 110 };
        private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Short, Width = 110 };
        private readonly FlowLayoutPanel _dateInputs = new() { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 20, 0, 0) };

        // 3 tab: Tất cả / Vừa diễn ra / Sắp diễn ra
        private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
        private readonly DataGridView _gridAll = new() { Dock = DockStyle.Fill };
        private readonly DataGridView _gridRecent = new() { Dock = DockStyle.Fill };
        private readonly DataGridView _gridUpcoming = new() { Dock = DockStyle.Fill };
        private readonly Label _lblAllHint = new() { AutoSize = true, ForeColor = UiPaint.TextMuted, Padding = new Padding(4, 6, 0, 4) };
        private readonly Label _lblRecentHint = new() { AutoSize = true, ForeColor = UiPaint.TextMuted, Padding = new Padding(4, 6, 0, 4) };
        private readonly Label _lblUpcomingHint = new() { AutoSize = true, ForeColor = UiPaint.TextMuted, Padding = new Padding(4, 6, 0, 4) };
        private readonly Label _lblStatus = new() { AutoSize = true, ForeColor = UiTheme.Muted, Padding = new Padding(0, 8, 0, 0) };
        private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 60_000 };

        private List<ScheduleRow> _rows = new();
        private List<ScheduleRow> _rowsAll = new();
        private List<ScheduleRow> _rowsRecent = new();
        private List<ScheduleRow> _rowsUpcoming = new();
        private List<TableItem> _tables = new();
        private bool _busy;
        private Guid? _selectedMatchId;
        private string _configSummary = "";
        private ScheduleConfig? _config;
        private string _tourTitle = "(Tất cả giải đấu)";

        private sealed class TournamentItem
        {
            public Guid? Id { get; }
            public string Title { get; }
            public TournamentItem(Guid? id, string title) { Id = id; Title = title; }
            public override string ToString() => Title;
        }
        private sealed class TableItem
        {
            public Guid? Id { get; }
            public string Name { get; }
            public TableItem(Guid? id, string name) { Id = id; Name = name; }
            public override string ToString() => Name;
        }
        private sealed class RoundItem
        {
            public string Code { get; }
            public string Text { get; }
            public RoundItem(string code, string text) { Code = code; Text = text; }
            public override string ToString() => Text;
        }

        private Guid? _requestedId;
        public void RequestTournament(Guid id) => _requestedId = id;

        public ScheduleForm()
        {
            Text = "Lịch thi đấu";
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Dock = DockStyle.Fill;
            Font = new Font("Segoe UI", 9.5f);

            InitFilterChoices();
            BuildUi();
            WireEvents();

            Load += async (_, _) => { ApplyPermissions(); await ReloadAsync(); };
            VisibleChanged += async (_, _) =>
            {
                if (Visible)
                {
                    ApplyPermissions();
                    if (!_busy) await ReloadAsync();
                }
            };
            _refreshTimer.Tick += (_, _) => { if (Visible && !_busy) ApplyFilters(); };
            _refreshTimer.Start();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(14) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 345));
            var title = new Label
            {
                Dock = DockStyle.Fill,
                Text = "LỊCH THI ĐẤU\nTìm kiếm, lọc theo vòng/trận/bàn/trạng thái/thời gian, xếp lịch thủ công & tự động.",
                ForeColor = UiPaint.TextMain,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                AutoSize = false
            };
            var headerBtns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            headerBtns.Controls.AddRange(new Control[] { _btnScore, _btnConfig, _btnExport });
            header.Controls.Add(title, 0, 0);
            header.Controls.Add(headerBtns, 1, 0);

            var filters1 = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = false, WrapContents = false, BackColor = Color.Transparent };
            filters1.Controls.Add(MakeField("Giải đấu", _cboTournament));
            filters1.Controls.Add(MakeField("Bắt đầu", _dtDate));
            filters1.Controls.Add(MakeField("Phút/trận", _nudMinutes));
            filters1.Controls.Add(MakeField("Bàn (trận chọn)", _cboTable));
            var btnPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 18, 0, 0) };
            btnPanel.Controls.AddRange(new Control[] { _btnReload, _btnAuto, _btnSave, _btnClear });
            filters1.Controls.Add(btnPanel);

            var filters2 = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = false, WrapContents = false, BackColor = Color.Transparent };
            filters2.Controls.Add(MakeField("Tìm cơ thủ / giải đấu", _txtSearch));
            filters2.Controls.Add(MakeField("Vòng", _cboRound));
            filters2.Controls.Add(MakeField("Trận #", _txtMatchNo));
            filters2.Controls.Add(MakeField("Bàn lọc", _cboFilterTable));
            filters2.Controls.Add(MakeField("Trạng thái", _cboStatus));
            filters2.Controls.Add(MakeField("Thời gian", _cboDateMode, _dateInputs));

            var tabAll = MakeTab("Tất cả", _lblAllHint, _gridAll, showDuring: false);
            var tabRecent = MakeTab("Vừa diễn ra", _lblRecentHint, _gridRecent, showDuring: true);
            var tabUpcoming = MakeTab("Sắp diễn ra", _lblUpcomingHint, _gridUpcoming, showDuring: true);
            _tabs.TabPages.AddRange(new[] { tabAll, tabRecent, tabUpcoming });

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(filters1, 0, 1);
            root.Controls.Add(filters2, 0, 2);
            root.Controls.Add(_tabs, 0, 3);
            root.Controls.Add(_lblStatus, 0, 4);
            Controls.Add(root);
        }

        private static TabPage MakeTab(string name, Label hint, DataGridView grid, bool showDuring)
        {
            ConfigureGrid(grid, showDuring);
            var page = new TabPage(name) { BackColor = UiPaint.Bg, Padding = new Padding(4) };
            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.Controls.Add(hint, 0, 0);
            body.Controls.Add(grid, 0, 1);
            page.Controls.Add(body);
            return page;
        }

        private static void ConfigureGrid(DataGridView grid, bool showDuring)
        {
            UiTheme.StyleGrid(grid);
            grid.AutoGenerateColumns = false;
            grid.Columns.Clear(); // chỉ thêm đúng các cột dưới đây, không đặt ColumnCount
            if (showDuring) grid.Columns.Add(UiTheme.Col("during", "Giai đoạn", 11, true));
            grid.Columns.Add(UiTheme.Col("time", "Thời gian", 18));
            grid.Columns.Add(UiTheme.Col("table", "Bàn", 10));
            grid.Columns.Add(UiTheme.Col("round", "Vòng", 12));
            grid.Columns.Add(UiTheme.Col("m", "Trận", 6, true));
            grid.Columns.Add(UiTheme.Col("p1", "Cơ thủ 1", 17));
            grid.Columns.Add(UiTheme.Col("p2", "Cơ thủ 2", 17));
            grid.Columns.Add(UiTheme.Col("status", "Trạng thái", 10, true));
            grid.Columns.Add(UiTheme.Col("tour", "Giải đấu", 16));
        }

        private Control MakeField(string label, Control input, Control? extra = null)
        {
            var p = new Panel { AutoSize = true, Margin = new Padding(0, 0, 10, 0) };
            var l = new Label { Text = label, AutoSize = true, ForeColor = UiPaint.TextMuted, Location = new Point(0, 0) };
            input.Location = new Point(0, 20);
            StyleInput(input);
            p.Controls.Add(l);
            p.Controls.Add(input);
            if (extra != null)
            {
                extra.Location = new Point(input.Right + 8, 20);
                p.Controls.Add(extra);
            }
            p.Height = 58;
            return p;
        }

        private static void StyleInput(Control c)
        {
            if (c is ComboBox cb) { cb.BackColor = UiTheme.InputBg; cb.ForeColor = Color.White; cb.FlatStyle = FlatStyle.Flat; }
            else if (c is DateTimePicker dt) { dt.CalendarMonthBackground = UiTheme.InputBg; }
            else if (c is NumericUpDown nud) { nud.BackColor = UiTheme.InputBg; nud.ForeColor = Color.White; }
            else if (c is TextBox tb) { tb.BorderStyle = BorderStyle.FixedSingle; }
        }

        private void WireEvents()
        {
            _btnReload.Click += async (_, _) => await ReloadAsync();
            _cboTournament.SelectedIndexChanged += async (_, _) =>
            {
                if (_busy) return;
                await ApplyTournamentConfigAsync();
                await LoadRowsAsync();
            };
            _btnSave.Click += async (_, _) => await SaveAsync();
            _btnClear.Click += async (_, _) => await ClearAsync();
            _btnAuto.Click += async (_, _) => await AutoAsync();
            _btnConfig.Click += async (_, _) => await OpenConfigAsync();
            _btnScore.Click += async (_, _) => await OpenScoreForSelectedAsync();
            // Tìm kiếm & bộ lọc
            _txtSearch.TextChanged += (_, _) => ApplyFilters();
            _txtMatchNo.TextChanged += (_, _) => ApplyFilters();
            _cboRound.SelectedIndexChanged += (_, _) => ApplyFilters();
            _cboFilterTable.SelectedIndexChanged += (_, _) => ApplyFilters();
            _cboStatus.SelectedIndexChanged += (_, _) => ApplyFilters();
            _cboDateMode.SelectedIndexChanged += (_, _) => { SyncDateInputs(); ApplyFilters(); };
            _dtFilterDate.ValueChanged += (_, _) => ApplyFilters();
            _nudYear.ValueChanged += (_, _) => ApplyFilters();
            _dtFrom.ValueChanged += (_, _) => ApplyFilters();
            _dtTo.ValueChanged += (_, _) => ApplyFilters();

            foreach (var grid in new[] { _gridAll, _gridRecent, _gridUpcoming })
            {
                grid.SelectionChanged += (_, _) => SyncSelectionToEditor();
                grid.CellFormatting += (s, e) => FormatGridCellCore(s, e, SourceOf(grid));
                grid.DoubleClick += (s, _) =>
                {
                    if (grid.CurrentRow?.Tag is Guid id)
                    {
                        _tabs.SelectedIndex = 0;
                        Reselect(id);
                    }
                };
            }
            _tabs.SelectedIndexChanged += (_, _) => SyncSelectionToEditor();

            // Xuất lịch theo tab đang xem
            _btnExport.Click += (_, _) => _exportMenu.Show(_btnExport, new Point(0, _btnExport.Height));
            _exportMenu.Items.Add("Xuất CSV (Excel)", null, (_, _) => ExportAsync("csv"));
            _exportMenu.Items.Add("Xuất HTML (in / chia sẻ)", null, (_, _) => ExportAsync("html"));
            _exportMenu.Items.Add("Xuất ICS (Google / Outlook Calendar)", null, (_, _) => ExportAsync("ics"));
        }
        private void ApplyPermissions()
        {
            bool canSchedule = AuthSession.CanManageSchedule;
            bool canScore = AuthSession.CanUpdateMatchScore;

            _btnAuto.Visible = canSchedule;
            _btnSave.Visible = canSchedule;
            _btnClear.Visible = canSchedule;
            _btnConfig.Visible = canSchedule;
            _dtDate.Enabled = canSchedule;
            _nudMinutes.Enabled = canSchedule;
            _cboTable.Enabled = canSchedule;

            _btnScore.Visible = canScore;
            _btnExport.Visible = AuthSession.IsAdmin || AuthSession.IsReferee;
        }
        private DataGridView ActiveGrid() => _tabs.SelectedIndex switch
        {
            1 => _gridRecent,
            2 => _gridUpcoming,
            _ => _gridAll
        };

        private List<ScheduleRow> SourceOf(DataGridView grid) =>
            ReferenceEquals(grid, _gridRecent) ? _rowsRecent :
            ReferenceEquals(grid, _gridUpcoming) ? _rowsUpcoming : _rowsAll;

        private void FormatGridCellCore(object? sender, DataGridViewCellFormattingEventArgs e, List<ScheduleRow> source)
        {
            if (e.RowIndex < 0 || e.RowIndex >= source.Count) return;
            var grid = (DataGridView)sender!;
            string col = grid.Columns[e.ColumnIndex].Name;
            var row = source[e.RowIndex].Match;
            if (col == "status")
            {
                e.Value = row.Status switch
                {
                    MatchStatus.Pending => "Chờ",
                    MatchStatus.Ongoing => "Đang đấu",
                    MatchStatus.Completed => "Xong",
                    _ => row.Status
                };
                e.FormattingApplied = true;
            }
            else if (col == "time")
            {
                e.Value = row.ScheduledTime.HasValue
                    ? $"{row.ScheduledTime.Value.ToLocalTime():dd/MM/yyyy HH:mm} - {row.ScheduledEndTime?.ToLocalTime():HH:mm}"
                    : "(Chưa xếp)";
                e.FormattingApplied = true;
            }
            else if (col == "during")
            {
                e.Value = ReferenceEquals(grid, _gridRecent)
                    ? (row.Status == MatchStatus.Ongoing ? "Đang diễn ra" : "Vừa diễn ra")
                    : "Sắp diễn ra";
                e.FormattingApplied = true;
            }
        }

        private async Task ReloadAsync()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                _lblStatus.Text = "Đang tải dữ liệu...";
                if (SupabaseClient.Instance == null) await SupabaseClient.InitializeAsync();
                int fixedCount = await TournamentService.BackfillPlayedMatchTimesAsync();
                await LoadTournamentsAsync();
                await LoadTablesAsync();
                await ApplyTournamentConfigAsync();
                await LoadRowsAsync();
                if (fixedCount > 0) _lblStatus.Text += $" | Đã bổ sung thời gian cho {fixedCount} trận đã đấu.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Lịch thi đấu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _lblStatus.Text = "Tải dữ liệu thất bại.";
            }
            finally { _busy = false; }
        }

        private async Task LoadTournamentsAsync()
        {
            var list = await SupabaseClient.Instance!.From<TournamentModel>().Get();
            var selected = _requestedId ?? (_cboTournament.SelectedItem as TournamentItem)?.Id;
            _requestedId = null;
            _cboTournament.Items.Clear();
            _cboTournament.Items.Add(new TournamentItem(null, "(Tất cả giải đấu)"));
            foreach (var t in list.Models.OrderByDescending(x => x.StartDate))
                _cboTournament.Items.Add(new TournamentItem(t.Id, t.Title ?? t.Id.ToString()));
            _cboTournament.SelectedIndex = 0;
            if (selected.HasValue)
            {
                for (int i = 0; i < _cboTournament.Items.Count; i++)
                    if (((TournamentItem)_cboTournament.Items[i]!).Id == selected) { _cboTournament.SelectedIndex = i; break; }
            }
        }

        private async Task LoadTablesAsync()
        {
            var list = await SupabaseClient.Instance!.From<TournamentTable>().Get();
            _tables = list.Models.Where(t => t.IsActive)
                .OrderBy(t => t.SortOrder).ThenBy(t => t.TableName)
                .Select(t => new TableItem(t.Id, t.TableName ?? "Bàn"))
                .ToList();
            _cboTable.Items.Clear();
            _cboTable.Items.Add(new TableItem(null, "(Chưa gán bàn)"));
            foreach (var t in _tables) _cboTable.Items.Add(t);
            _cboTable.SelectedIndex = 0;

            _cboFilterTable.Items.Clear();
            _cboFilterTable.Items.Add(new TableItem(null, "(Tất cả bàn)"));
            foreach (var t in _tables) _cboFilterTable.Items.Add(t);
            _cboFilterTable.SelectedIndex = 0;
        }

        private void InitFilterChoices()
        {
            _cboRound.Items.Clear();
            _cboRound.Items.Add(new RoundItem("", "(Tất cả vòng)"));
            foreach (var code in new[] { RoundCode.Knockout(64), RoundCode.Knockout(32), RoundCode.Knockout(16), RoundCode.Knockout(8), RoundCode.Knockout(4), RoundCode.Knockout(2) })
                _cboRound.Items.Add(new RoundItem(code, RoundCode.Display(code)));
            _cboRound.SelectedIndex = 0;

            _cboStatus.Items.Clear();
            _cboStatus.Items.AddRange(new object[] { "(Tất cả)", "Chờ", "Đang đấu", "Xong", "Chưa xếp lịch" });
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
                _dateInputs.Controls.Add(new Label { Text = "→", AutoSize = true, ForeColor = UiPaint.TextMuted, Margin = new Padding(4, 7, 4, 0) });
                _dateInputs.Controls.Add(_dtTo);
            }
        }

        private Guid? SelectedTournamentId() => (_cboTournament.SelectedItem as TournamentItem)?.Id;
        private Guid? SelectedTableId() => (_cboTable.SelectedItem as TableItem)?.Id;

        private async Task LoadRowsAsync()
        {
            _rows = await TournamentService.GetScheduleRowsAsync(SelectedTournamentId());
            ApplyFilters();
        }

        private bool MatchesFilters(ScheduleRow r, bool ignoreDate = false)
        {
            string kw = _txtSearch.Text.Trim();
            if (kw.Length > 0)
            {
                bool hit = r.Player1Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
                        || r.Player2Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
                        || r.TournamentTitle.Contains(kw, StringComparison.OrdinalIgnoreCase);
                if (!hit) return false;
            }
            var round = _cboRound.SelectedItem as RoundItem;
            if (round != null && round.Code.Length > 0 && r.Match.RoundName != round.Code) return false;

            string mno = _txtMatchNo.Text.Trim();
            if (mno.Length > 0 && (!int.TryParse(mno, out int n) || r.Match.MatchNumber != n)) return false;

            var ft = _cboFilterTable.SelectedItem as TableItem;
            if (ft?.Id.HasValue == true && r.Match.TableId != ft.Id) return false;

            string st = _cboStatus.SelectedItem?.ToString() ?? "(Tất cả)";
            if (st == "Chưa xếp lịch") { if (r.Match.ScheduledTime.HasValue) return false; }
            else if (st == "Chờ" && r.Match.Status != MatchStatus.Pending) return false;
            else if (st == "Đang đấu" && r.Match.Status != MatchStatus.Ongoing) return false;
            else if (st == "Xong" && r.Match.Status != MatchStatus.Completed) return false;

            if (!ignoreDate)
            {
                switch (_cboDateMode.SelectedItem?.ToString())
                {
                    case "Theo ngày":
                        if (!r.StartLocal.HasValue || r.StartLocal.Value.Date != _dtFilterDate.Value.Date) return false;
                        break;
                    case "Theo năm":
                        if (!r.StartLocal.HasValue || r.StartLocal.Value.Year != (int)_nudYear.Value) return false;
                        break;
                    case "Khoảng thời gian":
                        if (!r.StartLocal.HasValue) return false;
                        var d = r.StartLocal.Value.Date;
                        if (d < _dtFrom.Value.Date || d > _dtTo.Value.Date) return false;
                        break;
                }
            }
            return true;
        }

        private static DateTime EndLocalOf(ScheduleRow r) =>
            r.EndLocal ?? r.StartLocal!.Value.AddMinutes(r.Match.EstimatedMinutes > 0
                ? r.Match.EstimatedMinutes : TournamentService.DefaultMatchMinutes);

        private void ApplyFilters()
        {
            DateTime now = DateTime.Now;
            DateTime recentFrom = now.AddHours(-5);
            DateTime upcomingTo = now.AddHours(5);

            var baseRows = _rows.Where(r => MatchesFilters(r)).ToList();
            _rowsAll = baseRows;
            _rowsRecent = _rows.Where(r => MatchesFilters(r, ignoreDate: true) && IsRecent(r, now, recentFrom)).ToList();
            _rowsUpcoming = _rows.Where(r => MatchesFilters(r, ignoreDate: true) && IsUpcoming(r, now, upcomingTo)).ToList();

            _lblAllHint.Text = $"Toàn bộ trận theo bộ lọc hiện tại: {_rowsAll.Count} trận.";
            _lblRecentHint.Text = $"Cửa sổ {recentFrom:dd/MM HH:mm} → {now:dd/MM HH:mm} | Đã diễn ra trong 5h & Đang diễn ra: {_rowsRecent.Count} trận.";
            _lblUpcomingHint.Text = $"Cửa sổ {now:dd/MM HH:mm} → {upcomingTo:dd/MM HH:mm} | Sắp diễn ra trong 5h: {_rowsUpcoming.Count} trận.";

            FillGrid(_gridAll, _rowsAll, false, now);
            FillGrid(_gridRecent, _rowsRecent, true, now);
            FillGrid(_gridUpcoming, _rowsUpcoming, true, now);

            _lblStatus.Text = $"Tổng: {_rows.Count} trận | Đang hiện: {_rowsAll.Count} | Đã xếp lịch: {_rows.Count(x => x.Match.ScheduledTime.HasValue)} | Chưa xếp: {_rows.Count(x => !x.Match.ScheduledTime.HasValue)}{_configSummary}";
            SyncSelectionToEditor();
        }

        private static bool IsRecent(ScheduleRow r, DateTime now, DateTime from)
        {
            if (r.Match.Status == MatchStatus.Ongoing) return true;
            if (!r.StartLocal.HasValue) return false;
            var s = r.StartLocal.Value;
            var e = EndLocalOf(r);
            return e >= from && s <= now;
        }

        private static bool IsUpcoming(ScheduleRow r, DateTime now, DateTime to)
        {
            if (r.Match.Status == MatchStatus.Completed || !r.StartLocal.HasValue) return false;
            var s = r.StartLocal.Value;
            return s > now && s <= to;
        }

        private void FillGrid(DataGridView grid, List<ScheduleRow> source, bool showDuring, DateTime now)
        {
            grid.Rows.Clear();
            foreach (var r in source)
            {
                int idx = grid.Rows.Add();
                var row = grid.Rows[idx];
                row.Tag = r.Match.Id;
                int c = 0;
                if (showDuring)
                    row.Cells[c++].Value = ReferenceEquals(grid, _gridRecent)
                        ? (r.Match.Status == MatchStatus.Ongoing ? "Đang diễn ra" : "Vừa diễn ra")
                        : "Sắp diễn ra";
                row.Cells[c++].Value = r.Match.ScheduledTime?.ToLocalTime().ToString("dd/MM/yyyy HH:mm") ?? "(Chưa xếp)";
                row.Cells[c++].Value = r.TableName;
                row.Cells[c++].Value = r.RoundDisplay;
                row.Cells[c++].Value = r.Match.MatchNumber;
                row.Cells[c++].Value = r.Player1Name;
                row.Cells[c++].Value = r.Player2Name;
                row.Cells[c++].Value = r.Match.Status;
                row.Cells[c].Value = r.TournamentTitle;
            }
        }

        private async Task ApplyTournamentConfigAsync()
        {
            var tourId = SelectedTournamentId();
            _tourTitle = (_cboTournament.SelectedItem as TournamentItem)?.Title ?? "(Tất cả giải đấu)";
            if (!tourId.HasValue)
            {
                _config = null;
                _configSummary = " | Chọn 1 giải để xem/cấu hình giờ thi đấu.";
                _nudMinutes.Value = TournamentService.DefaultMatchMinutes;
                _btnConfig.Enabled = false;
                return;
            }
            _btnConfig.Enabled = AuthSession.CanManageSchedule;
            try
            {
                var cfg = await TournamentService.GetScheduleConfigAsync(tourId.Value);
                _config = cfg;
                _nudMinutes.Value = Math.Clamp(cfg.DurationMinutes, (int)_nudMinutes.Minimum, (int)_nudMinutes.Maximum);
                _configSummary = $" | Giải: {TournamentService.FormatClock(cfg.DayOpen)}-{TournamentService.FormatClock(cfg.DayClose)}, " +
                                 $"{cfg.DurationMinutes} phút/trận, nghỉ bàn {cfg.BreakMinutes} phút, nghỉ cơ thủ {cfg.MinRestMinutes} phút, " +
                                 $"bắt đầu {cfg.StartLocal:dd/MM/yyyy}";
            }
            catch (Exception ex)
            {
                _config = null;
                _configSummary = " | Cấu hình giải không hợp lệ: " + ex.Message;
            }
        }

        private async Task OpenConfigAsync()
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManageSchedule, "chỉnh sửa lịch thi đấu", this)) return;
            var tourId = SelectedTournamentId();
            if (!tourId.HasValue)
            {
                MessageBox.Show(this, "Hãy chọn 1 giải đấu cụ thể để cấu hình lịch.", "Cấu hình lịch");
                return;
            }
            try
            {
                var tour = await SupabaseClient.Instance!.From<TournamentModel>().Where(x => x.Id == tourId.Value).Single()
                    ?? throw new InvalidOperationException("Không tìm thấy giải đấu.");
                using var dlg = new ScheduleConfigDialog(tour);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                await TournamentService.SaveScheduleConfigAsync(tourId.Value, dlg.BuildConfig(), dlg.UseCustomStartDate);
                await ApplyTournamentConfigAsync();
                await LoadRowsAsync();
                _lblStatus.Text += " | Đã lưu cấu hình lịch.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Cấu hình lịch", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private ScheduleRow? SelectedRow()
        {
            if (ActiveGrid().CurrentRow?.Tag is Guid id)
                return SourceOf(ActiveGrid()).FirstOrDefault(r => r.Match.Id == id);
            return null;
        }

        private void SyncSelectionToEditor()
        {
            var row = SelectedRow();
            if (row == null)
            {
                _selectedMatchId = null;
                _dtDate.Enabled = false;
                _nudMinutes.Enabled = false;
                _cboTable.Enabled = false;
                _btnSave.Enabled = false;
                _btnClear.Enabled = false;
                _btnScore.Enabled = false;
                return;
            }

            _selectedMatchId = row.Match.Id;
            bool editable = AuthSession.CanManageSchedule
                && row.Match.Status != MatchStatus.Ongoing
                && row.Match.Status != MatchStatus.Completed;
            _dtDate.Enabled = editable;
            _nudMinutes.Enabled = editable;
            _cboTable.Enabled = editable;
            _btnSave.Enabled = editable;
            _btnClear.Enabled = editable;
            _btnScore.Enabled = AuthSession.CanUpdateMatchScore
                && row.Match.Player1Id.HasValue
                && row.Match.Player2Id.HasValue
                && !TournamentService.IsBye(row.Match);

            if (row.Match.ScheduledTime.HasValue)
                _dtDate.Value = row.Match.ScheduledTime.Value.ToLocalTime();
            _nudMinutes.Value = Math.Clamp(row.Match.EstimatedMinutes > 0 ? row.Match.EstimatedMinutes : TournamentService.DefaultMatchMinutes, 15, 300);

            var tableId = row.Match.TableId;
            for (int i = 0; i < _cboTable.Items.Count; i++)
            {
                if (((TableItem)_cboTable.Items[i]!).Id == tableId) { _cboTable.SelectedIndex = i; break; }
            }
        }

        private static bool IsWarning(string code) => code == "ORDER_WARN" || code == "WINDOW_WARN";

        private async Task SaveAsync()
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManageSchedule, "xếp lịch thi đấu", this)) return;
            var row = SelectedRow();
            if (row == null) { MessageBox.Show(this, "Chọn một trận để xếp lịch."); return; }
            try
            {
                _btnSave.Enabled = false;
                _btnClear.Enabled = false;
                var input = new ScheduleSlotInput(_dtDate.Value, (int)_nudMinutes.Value, SelectedTableId());
                var conflicts = await TournamentService.ValidateScheduleAsync(row.Match.Id, input);
                var warns = conflicts.Where(c => IsWarning(c.Code)).ToList();
                var hard = conflicts.Where(c => !IsWarning(c.Code)).ToList();
                if (hard.Count > 0)
                {
                    MessageBox.Show(this, "Không thể xếp lịch:\n" + string.Join("\n", hard.Select(c => "- " + c.Message)),
                        "Trùng lịch", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (warns.Count > 0)
                {
                    var dr = MessageBox.Show(this,
                        "Có cảnh báo về lịch thi đấu:\n" + string.Join("\n", warns.Select(c => "- " + c.Message)) + "\n\nVẫn lưu lịch?",
                        "Cảnh báo", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (dr != DialogResult.Yes) return;
                }

                await TournamentService.ScheduleMatchAsync(row.Match.Id, _dtDate.Value, (int)_nudMinutes.Value, SelectedTableId());
                await LoadRowsAsync();
                Reselect(row.Match.Id);
                _lblStatus.Text = "Đã lưu lịch trận đấu.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Lưu lịch", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { SyncSelectionToEditor(); }
        }

        private async Task ClearAsync()
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManageSchedule, "bỏ lịch thi đấu", this)) return;
            var row = SelectedRow();
            if (row == null) { MessageBox.Show(this, "Chọn một trận để bỏ lịch."); return; }
            try
            {
                _btnClear.Enabled = false;
                await TournamentService.ClearScheduleAsync(row.Match.Id);
                await LoadRowsAsync();
                Reselect(row.Match.Id);
                _lblStatus.Text = "Đã bỏ lịch trận đấu.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Bỏ lịch", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { SyncSelectionToEditor(); }
        }
        private async Task OpenScoreForSelectedAsync()
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanUpdateMatchScore, "nhập tỉ số trận đấu", this)) return;
            var row = SelectedRow();
            try
            {
                if (row == null)
            {
                MessageBox.Show(this, "Vui lòng chọn một trận đấu trước.", "Nhập tỉ số");
                return;
            }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Nhập tỉ số", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            if (SupabaseClient.Instance == null) await SupabaseClient.InitializeAsync();
            var tour = await TournamentService.GetTournamentAsync(row.Match.TournamentId);
            if (tour == null || tour.Status != TournamentStatus.Ongoing)
            {
                MessageBox.Show(this, "Chỉ nhập tỉ số được khi giải đấu đang diễn ra.", "Nhập tỉ số",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var players = (await SupabaseClient.Instance!.From<PlayerModel>().Get()).Models.ToDictionary(p => p.Id);
            var tables = (await SupabaseClient.Instance!.From<TournamentTable>().Get()).Models
                .OrderBy(t => t.SortOrder).ThenBy(t => t.TableName).ToList();

            using var dlg = new Form
            {
                Text = $"{row.RoundDisplay} · Trận #{row.Match.MatchNumber}",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(860, 200),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UiTheme.DarkBg,
                ForeColor = Color.White,
                Font = Font
            };

            async Task RunDlg(Func<Task> action)
            {
                dlg.Enabled = false;
                try { await action(); dlg.DialogResult = DialogResult.OK; }
                catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                finally { dlg.Enabled = true; }
            }

            var board = new MatchBoard(
                (matchId, tableId) => RunDlg(() => TournamentService.AssignTableAsync(matchId, tableId)),
                (matchId, s1, s2) => RunDlg(() => TournamentService.UpdateMatchResultAsync(matchId, s1, s2)));
            board.Dock = DockStyle.Fill;
            dlg.Controls.Add(board);
            board.SetData(new List<MatchModel> { row.Match }, players, new Dictionary<Guid, string>(), tables, true, row.RaceTo);

            if (dlg.ShowDialog(this) == DialogResult.OK)
                await LoadRowsAsync();
        }
        private async Task AutoAsync()
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManageSchedule, "tự động xếp lịch", this)) return;
            var tourId = SelectedTournamentId();
            if (!tourId.HasValue)
            {
                MessageBox.Show(this, "Hãy chọn 1 giải đấu cụ thể để tự động xếp lịch (tránh xếp nhầm nhiều giải).");
                return;
            }
            try
            {
                var tour = await SupabaseClient.Instance!.From<TournamentModel>().Where(x => x.Id == tourId.Value).Single()
                    ?? throw new InvalidOperationException("Không tìm thấy giải đấu.");
                DateTime tourEndDate = tour.EndDate.ToLocalTime();
                var cfg = await TournamentService.GetScheduleConfigAsync(tourId.Value);
                var confirm = MessageBox.Show(this,
                    "Tự động xếp lịch cho các trận CHƯA có lịch và ĐỦ 2 cơ thủ của giải này?\n\n" +
                    $"Theo cấu hình giải: {TournamentService.FormatClock(cfg.DayOpen)}-{TournamentService.FormatClock(cfg.DayClose)}, " +
                    $"{cfg.DurationMinutes} phút/trận, nghỉ bàn {cfg.BreakMinutes} phút, nghỉ cơ thủ {cfg.MinRestMinutes} phút, " +
                    $"bắt đầu {cfg.StartLocal:dd/MM/yyyy}, không quá ngày {tourEndDate:dd/MM/yyyy}.\n" +
                    "Ưu tiên vòng bảng rồi vòng knockout, không trùng bàn/cơ thủ/thời gian.",
                    "Tự động xếp lịch", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;

                _btnAuto.Enabled = false;
                var result = await TournamentService.AutoScheduleAsync(tourId.Value);
                await LoadRowsAsync();
                var msg = $"Đã xếp lịch: {result.Scheduled} trận.\nBỏ qua/chưa xếp: {result.Skipped} trận.";
                if (result.Conflicts.Count > 0)
                    msg += "\n\nChi tiết:\n" + string.Join("\n", result.Conflicts.Take(10).Select(c => "- " + c.Message));
                MessageBox.Show(this, msg, "Tự động xếp lịch", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Tự động xếp lịch", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { _btnAuto.Enabled = AuthSession.CanManageSchedule; }
        }

        private void ExportAsync(string format)
        {
            try
            {
                if (!AuthSession.EnsurePermission(AuthSession.IsAdmin || AuthSession.IsReferee, "xuất lịch thi đấu", this)) return;
                var rows = ActiveGrid() == _gridAll ? _rowsAll :
                           ActiveGrid() == _gridRecent ? _rowsRecent : _rowsUpcoming;
                if (rows.Count == 0)
                {
                    MessageBox.Show(this, "Không có trận nào để xuất ở tab này.");
                    return;
                }

                string suffix = ActiveGrid() == _gridRecent ? "_VuaDienRa" :
                                ActiveGrid() == _gridUpcoming ? "_SapDienRa" : "";
                string title = $"Lịch thi đấu - {_tourTitle}" + (suffix.Length > 0 ? $" - {_tabs.SelectedTab?.Text}" : "");
                string? configNote = _config == null ? null :
                    $"Giờ thi đấu {TournamentService.FormatClock(_config.DayOpen)}-{TournamentService.FormatClock(_config.DayClose)}, " +
                    $"{_config.DurationMinutes} phút/trận";

                using var sfd = new SaveFileDialog
                {
                    Title = "Xuất lịch thi đấu",
                    FileName = $"LichThiDau{suffix}.{format}",
                    DefaultExt = format,
                    Filter = format switch
                    {
                        "csv" => "CSV (Excel)|*.csv",
                        "html" => "HTML (in / chia sẻ)|*.html",
                        _ => "iCalendar (Google / Outlook)|*.ics"
                    }
                };
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                if (format == "csv") ScheduleExportService.ExportCsv(rows, sfd.FileName);
                else if (format == "html") ScheduleExportService.ExportHtml(rows, sfd.FileName, title, configNote);
                else ScheduleExportService.ExportIcs(rows, sfd.FileName, title);

                _lblStatus.Text = $"Đã xuất {rows.Count} trận ra {Path.GetFileName(sfd.FileName)}.";
                if (format == "html" && MessageBox.Show(this,
                    $"Đã lưu: {sfd.FileName}\n\nMở file trong trình duyệt để xem/in?",
                    "Xuất HTML", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Xuất lịch", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Reselect(Guid matchId)
        {
            foreach (DataGridViewRow row in ActiveGrid().Rows)
            {
                if (row.Tag is Guid id && id == matchId)
                {
                    row.Selected = true;
                    ActiveGrid().CurrentCell = row.Cells[0];
                    break;
                }
            }
        }
    }

    internal sealed class ScheduleConfigDialog : Form
    {
        private readonly ComboBox _cboOpen = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
        private readonly ComboBox _cboClose = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
        private readonly NumericUpDown _nudDuration = new() { Minimum = TournamentService.MinMatchMinutes, Maximum = TournamentService.MaxMatchMinutes, Width = 90 };
        private readonly NumericUpDown _nudBreak = new() { Minimum = 0, Maximum = 120, Width = 90 };
        private readonly NumericUpDown _nudRest = new() { Minimum = 0, Maximum = 240, Width = 90 };
        private readonly DateTimePicker _dtStart = new() { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Width = 140 };

        public bool UseCustomStartDate { get; private set; }

        public ScheduleConfigDialog(TournamentModel tour)
        {
            Text = "Cấu hình lịch thi đấu";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(480, 410);

            for (int h = 0; h < 24; h++)
            {
                foreach (int m in new[] { 0, 30 })
                {
                    string s = $"{h:00}:{m:00}";
                    _cboOpen.Items.Add(s);
                    _cboClose.Items.Add(s);
                }
            }

            var open = TournamentService.ParseClock(tour.DayOpenTime, new TimeSpan(8, 0, 0));
            var close = TournamentService.ParseClock(tour.DayCloseTime, new TimeSpan(22, 0, 0));
            _cboOpen.SelectedItem = TournamentService.FormatClock(open);
            _cboClose.SelectedItem = TournamentService.FormatClock(close);
            _nudDuration.Value = Math.Clamp(tour.MatchDurationMinutes > 0 ? tour.MatchDurationMinutes : TournamentService.DefaultMatchMinutes,
                (int)_nudDuration.Minimum, (int)_nudDuration.Maximum);
            _nudBreak.Value = Math.Clamp(tour.BreakMinutes, 0, 120);
            _nudRest.Value = Math.Clamp(tour.MinRestMinutes, 0, 240);
            _dtStart.Checked = tour.ScheduleStartDate.HasValue;
            _dtStart.Value = (tour.ScheduleStartDate?.ToLocalTime() ?? tour.StartDate.ToLocalTime()).Date;

            StyleInput(_cboOpen); StyleInput(_cboClose);
            StyleInput(_nudDuration); StyleInput(_nudBreak); StyleInput(_nudRest);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

            root.Controls.Add(new Label
            {
                Text = $"CẤU HÌNH LỊCH: {tour.Title}",
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = UiPaint.TextMain
            }, 0, 0);

            var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, Padding = new Padding(0, 6, 0, 0) };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            for (int i = 0; i < 6; i++) form.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            form.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            AddRow(form, 0, "Giờ mở cửa mỗi ngày", _cboOpen);
            AddRow(form, 1, "Giờ đóng cửa mỗi ngày", _cboClose);
            AddRow(form, 2, "Thời lượng mặc định 1 trận (phút)", _nudDuration);
            AddRow(form, 3, "Nghỉ giữa 2 trận trên cùng bàn (phút)", _nudBreak);
            AddRow(form, 4, "Nghỉ tối thiểu của cơ thủ (phút)", _nudRest);
            AddRow(form, 5, "Ghi đè ngày bắt đầu xếp lịch", _dtStart);

            var hint = new Label
            {
                Dock = DockStyle.Top,
                ForeColor = UiPaint.TextMuted,
                AutoSize = false,
                Height = 54,
                Text = "Các giá trị này được dùng khi tự động xếp lịch và làm mặc định khi xếp thủ công.\n" +
                       "Tự động xếp không vượt quá giờ đóng cửa và ngày kết thúc giải."
            };
            form.Controls.Add(hint, 0, 6);
            form.SetColumnSpan(hint, 2);
            root.Controls.Add(form, 0, 1);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            var btnSave = UiTheme.MakeButton("Lưu cấu hình", 120, 34, UiTheme.Gold, Color.Black);
            var btnCancel = UiTheme.MakeButton("Hủy", 80, 34, UiTheme.InputBg, Color.White);
            buttons.Controls.AddRange(new Control[] { btnSave, btnCancel });
            root.Controls.Add(buttons, 0, 2);

            Controls.Add(root);

            btnSave.Click += (_, _) =>
            {
                try
                {
                    var cfg = BuildConfig();
                    TournamentService.ValidateConfig(cfg);
                    UseCustomStartDate = _dtStart.Checked;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Cấu hình lịch", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        }

        public ScheduleConfig BuildConfig() => new(
            (int)_nudDuration.Value,
            (int)_nudBreak.Value,
            (int)_nudRest.Value,
            TournamentService.ParseClock(_cboOpen.SelectedItem?.ToString(), new TimeSpan(8, 0, 0)),
            TournamentService.ParseClock(_cboClose.SelectedItem?.ToString(), new TimeSpan(22, 0, 0)),
            _dtStart.Value.Date);

        private static void AddRow(TableLayoutPanel panel, int row, string label, Control input)
        {
            panel.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = UiPaint.TextMuted, Anchor = AnchorStyles.Left }, 0, row);
            input.Anchor = AnchorStyles.Right;
            panel.Controls.Add(input, 1, row);
        }

        private static void StyleInput(Control c)
        {
            if (c is ComboBox cb) { cb.BackColor = UiTheme.InputBg; cb.ForeColor = Color.White; cb.FlatStyle = FlatStyle.Flat; }
            else if (c is NumericUpDown nud) { nud.BackColor = UiTheme.InputBg; nud.ForeColor = Color.White; }
        }
    }
}