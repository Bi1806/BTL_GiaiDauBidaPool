using System.Drawing.Drawing2D;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public partial class ScheduleForm : Form
    {
        private List<ScheduleRow> _rows = new();
        private List<ScheduleRow> _rowsToday = new();
        private List<ScheduleRow> _rowsAll = new();
        private List<ScheduleRow> _rowsRecent = new();
        private List<ScheduleRow> _rowsUpcoming = new();
        private List<TableItem> _tables = new();
        private bool _busy;
        private bool _suppressEditorEvents;
        private Guid? _selectedMatchId;
        private DateTime? _suggestedStart;
        private DateTime _lastAcceptedStart;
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
            InitializeComponent();
            WireEvents();
            _lastAcceptedStart = _dtDate.Value;

            // Không reload định kỳ; tải khi mở/chuyển lại trang hoặc nhấn "Tải lại"
            Load += async (_, _) => { ApplyPermissions(); await ReloadAsync(); };
            VisibleChanged += async (_, _) =>
            {
                if (Visible)
                {
                    ApplyPermissions();
                    if (!_busy) await ReloadAsync();
                }
            };
            Shown += (_, _) => SyncFilterWidthsToGrid();
            _tabs.ClientSizeChanged += (_, _) => SyncFilterWidthsToGrid();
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

            // Xếp lịch thủ công: chọn bàn trước -> đề xuất giờ; chọn giờ trước -> kiểm tra & liệt kê bàn khả thi
            _cboTable.SelectedIndexChanged += async (_, _) =>
            {
                if (_suppressEditorEvents || _busy) return;
                await OnTableChosenAsync();
            };
            _dtDate.ValueChanged += (_, _) =>
            {
                if (_suppressEditorEvents || _busy) return;
                _timeChoiceTimer.Stop();
                _timeChoiceTimer.Start();
            };
            _timeChoiceTimer.Tick += async (_, _) =>
            {
                _timeChoiceTimer.Stop();
                if (_suppressEditorEvents || _busy) return;
                await OnTimeChosenAsync();
            };
            _nudMinutes.ValueChanged += (_, _) =>
            {
                if (_suppressEditorEvents || _busy) return;
                _timeChoiceTimer.Stop();
                _timeChoiceTimer.Start();
            };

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

            foreach (var grid in new[] { _gridToday, _gridAll, _gridRecent, _gridUpcoming })
            {
                grid.SelectionChanged += (_, _) => SyncSelectionToEditor();
                grid.CellFormatting += (s, e) => FormatGridCellCore(s, e, SourceOf(grid));
                grid.DoubleClick += (s, _) =>
                {
                    if (grid.CurrentRow?.Tag is Guid id)
                    {
                        SelectTab(1);
                        Reselect(id);
                    }
                };
            }
            _btnTabToday.Click += (_, _) => SelectTab(0);
            _btnTabAll.Click += (_, _) => SelectTab(1);
            _btnTabRecent.Click += (_, _) => SelectTab(2);
            _btnTabUpcoming.Click += (_, _) => SelectTab(3);
            _tabs.SelectedIndexChanged += (_, _) =>
            {
                UpdateTabStrip();
                ApplyFilters();
                SyncSelectionToEditor();
            };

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

            // Nút không được phép nhấn thì mờ đi thay vì ẩn (đồng nhất PlayerForm)
            _btnAuto.Enabled = canSchedule;
            _btnSave.Enabled = canSchedule;
            _btnClear.Enabled = canSchedule;
            _btnConfig.Enabled = canSchedule && (SelectedTournamentId().HasValue || _selectedMatchId.HasValue);
            _dtDate.Enabled = canSchedule;
            _nudMinutes.Enabled = canSchedule;
            _cboTable.Enabled = canSchedule;

            _btnScore.Enabled = canScore && _selectedMatchId.HasValue;
            _btnExport.Enabled = AuthSession.IsAdmin || AuthSession.IsReferee;
            SyncSelectionToEditor();
        }
        private DataGridView ActiveGrid() => _tabs.SelectedIndex switch
        {
            0 => _gridToday,
            2 => _gridRecent,
            3 => _gridUpcoming,
            _ => _gridAll
        };

        private List<ScheduleRow> SourceOf(DataGridView grid) =>
            ReferenceEquals(grid, _gridToday) ? _rowsToday :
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
                var r = source[e.RowIndex];
                e.Value = r.StartLocal.HasValue
                    ? $"{r.StartLocal.Value:dd/MM/yyyy HH:mm} - {r.EndLocal:HH:mm}"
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
            _btnReload.Enabled = false;
            try
            {
                _lblStatus.Text = "Đang tải dữ liệu...";
                if (SupabaseClient.Instance == null) await SupabaseClient.InitializeAsync();
                int backfilled = await TournamentService.BackfillPlayedMatchTimesAsync();
                int normalized = await TournamentService.NormalizeScheduleWindowAsync();
                await LoadTournamentsAsync();
                await LoadTablesAsync();
                await ApplyTournamentConfigAsync();
                await LoadRowsAsync();
                _lblStatus.Text = "Đã tải lại lịch thi đấu.";
                if (backfilled > 0 || normalized > 0)
                    _lblStatus.Text += $" | Đã chuẩn hóa lịch: bổ sung {backfilled} trận, đưa về khung giờ giải {normalized} trận.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Lịch thi đấu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _lblStatus.Text = "Tải dữ liệu thất bại.";
            }
            finally { _busy = false; _btnReload.Enabled = true; }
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
            _cboFilterTable.Items.Add(new TableItem(Guid.Empty, "(Chưa xếp bàn)"));
            foreach (var t in _tables) _cboFilterTable.Items.Add(t);
            _cboFilterTable.SelectedIndex = 0;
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
                        || r.TournamentTitle.Contains(kw, StringComparison.OrdinalIgnoreCase)
                        || r.TableName.Contains(kw, StringComparison.OrdinalIgnoreCase)
                        || r.RefereeName.Contains(kw, StringComparison.OrdinalIgnoreCase);
                if (!hit) return false;
            }
            var round = _cboRound.SelectedItem as RoundItem;
            if (round != null && round.Code.Length > 0 && r.Match.RoundName != round.Code) return false;

            string mno = _txtMatchNo.Text.Trim();
            if (mno.Length > 0 && (!int.TryParse(mno, out int n) || r.Match.MatchNumber != n)) return false;

            var ft = _cboFilterTable.SelectedItem as TableItem;
            if (ft != null && ft.Id == Guid.Empty && r.Match.TableId.HasValue) return false;
            else if (ft?.Id.HasValue == true && r.Match.TableId != ft.Id) return false;

            string st = _cboStatus.SelectedItem?.ToString() ?? "(Tất cả)";
            if (st == "Chưa xếp lịch") { if (r.Match.ScheduledTime.HasValue) return false; }
            else if (st == "Chưa xếp") { if (r.Match.ScheduledTime.HasValue || r.Match.TableId.HasValue) return false; }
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
            _rowsToday = baseRows.Where(r =>
                    r.StartLocal?.Date == DateTime.Today
                    || r.Match.Status == MatchStatus.Ongoing
                    || r.ActualStartLocal?.Date == DateTime.Today
                    || r.ActualEndLocal?.Date == DateTime.Today)
                .OrderBy(r => r.Match.Status == MatchStatus.Ongoing ? 0 : 1)
                .ThenBy(r => r.StartLocal ?? r.ActualStartLocal ?? r.ActualEndLocal)
                .ThenBy(r => r.Match.MatchNumber)
                .ToList();
            _rowsRecent = _rows.Where(r => MatchesFilters(r, ignoreDate: true) && IsRecent(r, now, recentFrom)).ToList();
            _rowsUpcoming = _rows.Where(r => MatchesFilters(r, ignoreDate: true) && IsUpcoming(r, now, upcomingTo)).ToList();

            _lblTodayHint.Text = $"Hôm nay ({DateTime.Today:dd/MM/yyyy}): {_rowsToday.Count} trận (gồm lịch hôm nay, đang đấu, hoặc có thực tế trong ngày).";
            _lblAllHint.Text = $"Toàn bộ trận theo bộ lọc hiện tại: {_rowsAll.Count} trận.";
            _lblRecentHint.Text = $"Cửa sổ {recentFrom:dd/MM HH:mm} → {now:dd/MM HH:mm} | Đã diễn ra trong 5h & Đang diễn ra: {_rowsRecent.Count} trận.";
            _lblUpcomingHint.Text = $"Cửa sổ {now:dd/MM HH:mm} → {upcomingTo:dd/MM HH:mm} | Sắp diễn ra trong 5h: {_rowsUpcoming.Count} trận.";

            FillGrid(_gridToday, _rowsToday, false, now);
            FillGrid(_gridAll, _rowsAll, false, now);
            FillGrid(_gridRecent, _rowsRecent, true, now);
            FillGrid(_gridUpcoming, _rowsUpcoming, true, now);

            UpdateStats(GetActiveRowsForStats());
            _lblStatus.Text = $"Tổng: {_rows.Count} trận | Đang hiện: {_rowsAll.Count} | Đã xếp lịch: {_rows.Count(x => x.Match.ScheduledTime.HasValue)} | Chưa xếp: {_rows.Count(x => !x.Match.ScheduledTime.HasValue)}{_configSummary}";
            SyncSelectionToEditor();
        }

        private List<ScheduleRow> GetActiveRowsForStats() => ActiveGrid() == _gridToday ? _rowsToday :
            ActiveGrid() == _gridAll ? _rowsAll :
            ActiveGrid() == _gridRecent ? _rowsRecent : _rowsUpcoming;

        private void UpdateStats(List<ScheduleRow> list)
        {
            void Set(Label l, int v) { if (l != null) l.Text = v.ToString(); }
            Set(_valStatTotal, list.Count);
            Set(_valStatDone, list.Count(r => r.Match.Status == MatchStatus.Completed));
            Set(_valStatOngoing, list.Count(r => r.Match.Status == MatchStatus.Ongoing));
            Set(_valStatPending, list.Count(r => r.Match.Status == MatchStatus.Pending));
            Set(_valStatReady, list.Count(r => r.Match.Status == MatchStatus.Pending && r.StartLocal.HasValue && r.Match.TableId.HasValue));
            Set(_valStatUnscheduled, list.Count(r => !r.StartLocal.HasValue));
            Set(_valStatNoTable, list.Count(r => r.Match.Status == MatchStatus.Pending && !r.Match.TableId.HasValue));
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
                row.Cells[c++].Value = r.StartLocal?.ToString("dd/MM/yyyy HH:mm") ?? "(Chưa xếp)";
                row.Cells[c++].Value = r.TableName;
                row.Cells[c++].Value = r.RoundDisplay;
                row.Cells[c++].Value = r.Match.MatchNumber;
                row.Cells[c++].Value = r.Player1Name;
                row.Cells[c++].Value = r.Player2Name;
                row.Cells[c++].Value = r.Match.Status;
                row.Cells[c++].Value = r.TournamentTitle;
                row.Cells[c++].Value = r.RefereeName;
                row.Cells[c++].Value = r.ActualStartLocal?.ToString("dd/MM/yyyy HH:mm") ?? "";
                row.Cells[c].Value = r.ActualEndLocal?.ToString("dd/MM/yyyy HH:mm") ?? "";
            }
        }

        /// <summary>Giải dùng để xem/cấu hình lịch: ưu tiên giải đang chọn, nếu không có thì lấy giải của trận đang chọn.</summary>
        private Guid? ConfigTournamentId() => SelectedTournamentId() ?? SelectedRow()?.Match.TournamentId;

        private async Task ApplyTournamentConfigAsync()
        {
            var tourId = ConfigTournamentId();
            _tourTitle = (_cboTournament.SelectedItem as TournamentItem)?.Title ?? "(Tất cả giải đấu)";
            if (!tourId.HasValue)
            {
                _config = null;
                _configSummary = " | Chọn 1 giải hoặc 1 trận để xem/cấu hình giờ thi đấu.";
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
            var tourId = ConfigTournamentId();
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
            _suppressEditorEvents = true;
            _timeChoiceTimer.Stop();
            _suggestedStart = null;
            try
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
                    _btnConfig.Enabled = AuthSession.CanManageSchedule && SelectedTournamentId().HasValue;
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
                _btnConfig.Enabled = AuthSession.CanManageSchedule;
                _btnScore.Enabled = AuthSession.CanUpdateMatchScore
                    && row.Match.Player1Id.HasValue
                    && row.Match.Player2Id.HasValue
                    && !TournamentService.IsBye(row.Match);

                if (row.Match.ScheduledTime.HasValue)
                    _dtDate.Value = TournamentService.FromDbLocal(row.Match.ScheduledTime.Value);
                _lastAcceptedStart = _dtDate.Value;
                _nudMinutes.Value = Math.Clamp(row.Match.EstimatedMinutes > 0 ? row.Match.EstimatedMinutes : TournamentService.DefaultMatchMinutes, 15, 300);

                var tableId = row.Match.TableId;
                bool found = false;
                for (int i = 0; i < _cboTable.Items.Count; i++)
                {
                    if (((TableItem)_cboTable.Items[i]!).Id == tableId) { _cboTable.SelectedIndex = i; found = true; break; }
                }
                if (!found) _cboTable.SelectedIndex = 0;
            }
            finally { _suppressEditorEvents = false; }
        }

        private static bool IsWarning(string code) => code.EndsWith("_WARN", StringComparison.Ordinal);

        /// <summary>Chọn bàn trước: đề xuất giờ gần nhất khả thi so với hiện tại.</summary>
        private async Task OnTableChosenAsync()
        {
            var row = SelectedRow();
            var tableId = SelectedTableId();
            if (row == null || !tableId.HasValue || !AuthSession.CanManageSchedule) return;
            if (row.Match.Status == MatchStatus.Completed || row.Match.Status == MatchStatus.Ongoing) return;

            try
            {
                _timeChoiceTimer.Stop();
                var suggested = await TournamentService.SuggestSlotForTableAsync(row.Match.Id, tableId.Value, DateTime.Now);
                if (suggested == null)
                {
                    _suggestedStart = null;
                    string tableName = _tables.FirstOrDefault(t => t.Id == tableId)?.Name ?? "Bàn";
                    MessageBox.Show(this,
                        $"Không tìm được giờ hợp lý cho '{tableName}' trong ngày/khung giờ của giải " +
                        "(cần cách trận trước trên bàn ≥ 7 phút, nghỉ cơ thủ ≥ 45 phút, không trùng lịch kể cả liên giải).\n" +
                        "Hãy thử bàn khác hoặc chọn thời gian trước.",
                        "Đề xuất giờ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _suppressEditorEvents = true;
                _dtDate.Value = suggested.StartLocal;
                _nudMinutes.Value = Math.Clamp(suggested.DurationMinutes, (int)_nudMinutes.Minimum, (int)_nudMinutes.Maximum);
                _lastAcceptedStart = suggested.StartLocal;
                _suggestedStart = suggested.StartLocal;
                _lblStatus.Text = suggested.Reason;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Đề xuất giờ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { _suppressEditorEvents = false; }
        }

        /// <summary>Chọn thời gian trước: chặn vi phạm cứng, cảnh báo nghỉ/liên tiếp, liệt kê bàn khả thi.</summary>
        private async Task OnTimeChosenAsync()
        {
            var row = SelectedRow();
            if (row == null || !AuthSession.CanManageSchedule) return;
            if (row.Match.Status == MatchStatus.Completed || row.Match.Status == MatchStatus.Ongoing) return;

            var input = new ScheduleSlotInput(_dtDate.Value, (int)_nudMinutes.Value, SelectedTableId());
            List<ScheduleConflict> conflicts;
            try { conflicts = await TournamentService.ValidateScheduleAsync(row.Match.Id, input); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Kiểm tra lịch", MessageBoxButtons.OK, MessageBoxIcon.Error);
                RevertTime();
                return;
            }

            var hard = conflicts.Where(c => !IsWarning(c.Code)).ToList();
            if (hard.Count > 0)
            {
                MessageBox.Show(this,
                    "Không thể chọn thời gian này:\n" + string.Join("\n", hard.Select(c => "- " + c.Message)) +
                    "\n\nVui lòng chọn thời gian khác (trong khung giờ & ngày giải, không trùng lịch cơ thủ/bàn).",
                    "Thời gian không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RevertTime();
                return;
            }

            bool modifiedSuggestion = _suggestedStart.HasValue && _dtDate.Value != _suggestedStart.Value;
            var restWarns = conflicts.Where(c => c.Code == "REST_WARN" || c.Code == "TABLE_REST_WARN").ToList();
            if (restWarns.Count > 0)
            {
                string head = modifiedSuggestion
                    ? "Bạn đã sửa lịch đề xuất. Lịch này xếp 2 trận liên tiếp / không có đủ thời gian nghỉ (xét liên giải):\n"
                    : "Cảnh báo khoảng cách giữa các trận (xét liên giải):\n";
                var dr = MessageBox.Show(this,
                    head + string.Join("\n", restWarns.Select(c => "- " + c.Message)) +
                    "\n\nNên sắp xếp lại. Vẫn dùng thời gian này để chọn bàn?",
                    "Cân nhắc sắp xếp lại", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) { RevertTime(); return; }
            }

            try
            {
                var avail = await TournamentService.FindFeasibleTablesAsync(row.Match.Id, _dtDate.Value, (int)_nudMinutes.Value);
                var feasible = avail.Where(x => x.Feasible).ToList();
                if (feasible.Count == 0)
                {
                    string reason = avail.Count > 0 ? avail[0].Reason : "Không có bàn đang hoạt động";
                    MessageBox.Show(this, $"Không có bàn khả thi lúc {_dtDate.Value:dd/MM/yyyy HH:mm}: {reason}.\nVui lòng chọn thời gian khác.",
                        "Bàn khả thi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    RevertTime();
                    return;
                }
                using var dlg = new TableChoiceDialog(feasible, _dtDate.Value, avail.Where(x => !x.Feasible).ToList());
                if (dlg.ShowDialog(this) != DialogResult.OK) { RevertTime(); return; }

                _suppressEditorEvents = true;
                for (int i = 0; i < _cboTable.Items.Count; i++)
                {
                    if (((TableItem)_cboTable.Items[i]!).Id == dlg.ChosenTableId) { _cboTable.SelectedIndex = i; break; }
                }
                _lastAcceptedStart = _dtDate.Value;
                _lblStatus.Text = $"Đã chọn {_dtDate.Value:dd/MM/yyyy HH:mm} · bàn '{dlg.ChosenTableName}' ({feasible.Count} bàn khả thi).";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Bàn khả thi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                RevertTime();
            }
            finally { _suppressEditorEvents = false; }
        }

        private void RevertTime()
        {
            _suppressEditorEvents = true;
            _timeChoiceTimer.Stop();
            _dtDate.Value = _lastAcceptedStart;
            _suppressEditorEvents = false;
        }

        private async Task SaveAsync()
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManageSchedule, "xếp lịch thi đấu", this)) return;
            var row = SelectedRow();
            if (row == null) { MessageBox.Show(this, "Chọn một trận để xếp lịch."); return; }
            try
            {
                _timeChoiceTimer.Stop();
                _btnSave.Enabled = false;
                _btnClear.Enabled = false;
                var input = new ScheduleSlotInput(_dtDate.Value, (int)_nudMinutes.Value, SelectedTableId());
                var conflicts = await TournamentService.ValidateScheduleAsync(row.Match.Id, input);
                var warns = conflicts.Where(c => IsWarning(c.Code)).ToList();
                var hard = conflicts.Where(c => !IsWarning(c.Code)).ToList();
                if (hard.Count > 0)
                {
                    MessageBox.Show(this, "Không thể xếp lịch:\n" + string.Join("\n", hard.Select(c => "- " + c.Message)),
                        "Trùng lịch / ngoài khung giờ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (warns.Count > 0)
                {
                    bool restIssue = warns.Any(c => c.Code == "REST_WARN" || c.Code == "TABLE_REST_WARN");
                    bool editedSuggestion = _suggestedStart.HasValue && _dtDate.Value != _suggestedStart.Value;
                    string head = restIssue && editedSuggestion
                        ? "Bạn đã sửa lịch đề xuất và xếp 2 trận liên tiếp / không đủ thời gian nghỉ (xét liên giải):\n"
                        : restIssue
                            ? "Có trận xếp liên tiếp / không đủ thời gian nghỉ (xét liên giải), nên cân nhắc sắp xếp lại:\n"
                            : "Có cảnh báo về lịch thi đấu:\n";
                    var dr = MessageBox.Show(this,
                        head + string.Join("\n", warns.Select(c => "- " + c.Message)) + "\n\nVẫn lưu lịch?",
                        "Cảnh báo", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (dr != DialogResult.Yes) return;
                }

                await TournamentService.ScheduleMatchAsync(row.Match.Id, _dtDate.Value, (int)_nudMinutes.Value, SelectedTableId());
                await LoadRowsAsync();
                Reselect(row.Match.Id);
                _suggestedStart = null;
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
            if (row == null)
            {
                MessageBox.Show(this, "Vui lòng chọn một trận đấu trước.", "Nhập tỉ số");
                return;
            }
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
                Text = $"Nhập tỉ số · {row.RoundDisplay} · Trận #{row.Match.MatchNumber}",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(860, 268),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = BgMain,
                ForeColor = TextMain,
                Font = new Font("Segoe UI", 9.5F)
            };

            // Header đồng nhất ScheduleForm (Midnight Navy + Gold)
            var header = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = BgHeader, Padding = new Padding(20, 8, 20, 0) };
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = "NHẬP TỈ SỐ TRẬN ĐẤU",
                AutoSize = false,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                ForeColor = AccentGold,
                UseMnemonic = false
            });
            header.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(196, 154, 48) });
            dlg.Controls.Add(header);

            async Task RunDlg(Func<Task> action)
            {
                dlg.Enabled = false;
                try { await action(); dlg.DialogResult = DialogResult.OK; }
                catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                finally { dlg.Enabled = true; }
            }

            var board = new MatchBoard(
                (matchId, tableId) => RunDlg(() => TournamentService.AssignTableAsync(matchId, tableId)),
                (matchId, s1, s2) => RunDlg(() => TournamentService.UpdateMatchResultAsync(matchId, s1, s2)),
                midnightTheme: true);
            board.Dock = DockStyle.Fill;
            dlg.Controls.Add(board);
            board.BringToFront();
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
                DateTime tourEndDate = TournamentService.FromDbLocal(tour.EndDate);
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
                var rows = ActiveGrid() == _gridToday ? _rowsToday :
                           ActiveGrid() == _gridAll ? _rowsAll :
                           ActiveGrid() == _gridRecent ? _rowsRecent : _rowsUpcoming;
                if (rows.Count == 0)
                {
                    MessageBox.Show(this, "Không có trận nào để xuất ở tab này.");
                    return;
                }

                string suffix = ActiveGrid() == _gridToday ? "_HomNay" :
                                ActiveGrid() == _gridRecent ? "_VuaDienRa" :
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
            ClientSize = new Size(500, 420);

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
            _dtStart.Value = (tour.ScheduleStartDate.HasValue
                ? TournamentService.FromDbLocal(tour.ScheduleStartDate.Value)
                : TournamentService.FromDbLocal(tour.StartDate)).Date;

            StyleInput(_cboOpen); StyleInput(_cboClose);
            StyleInput(_nudDuration); StyleInput(_nudBreak); StyleInput(_nudRest);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

            // Tiêu đề cố định chiều cao: tên giải dài/chỉ 1 dòng với "..." không đẩy khuất các ô time
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            header.Controls.Add(new Label
            {
                Text = "CẤU HÌNH LỊCH THI ĐẤU",
                AutoSize = false, Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = UiPaint.TextMain
            }, 0, 0);
            header.Controls.Add(new Label
            {
                Text = tour.Title ?? "(Giải đấu)",
                AutoSize = false, Dock = DockStyle.Fill, AutoEllipsis = true,
                Font = new Font("Segoe UI", 9f),
                ForeColor = UiPaint.TextMuted
            }, 0, 1);
            root.Controls.Add(header, 0, 0);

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
            panel.Controls.Add(new Label
            {
                Text = label, AutoSize = false, Dock = DockStyle.Fill, AutoEllipsis = true,
                ForeColor = UiPaint.TextMuted, TextAlign = ContentAlignment.MiddleLeft
            }, 0, row);
            input.Anchor = AnchorStyles.Right;
            panel.Controls.Add(input, 1, row);
        }

        private static void StyleInput(Control c)
        {
            if (c is ComboBox cb) { cb.BackColor = UiTheme.InputBg; cb.ForeColor = Color.White; cb.FlatStyle = FlatStyle.Flat; }
            else if (c is NumericUpDown nud) { nud.BackColor = UiTheme.InputBg; nud.ForeColor = Color.White; }
        }
    }

    internal sealed class TableChoiceDialog : Form
    {
        public Guid ChosenTableId { get; private set; }
        public string ChosenTableName { get; private set; } = "";
        private readonly List<TableAvailability> _items;

        public TableChoiceDialog(
            IReadOnlyList<TableAvailability> feasible,
            DateTime startLocal,
            IReadOnlyList<TableAvailability> blocked)
        {
            _items = feasible.ToList();
            Text = "Chọn bàn khả thi";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(460, 320);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

            root.Controls.Add(new Label
            {
                Text = $"Bàn khả thi tại {startLocal:dd/MM/yyyy HH:mm} ({_items.Count} bàn):",
                AutoSize = false, Dock = DockStyle.Fill, AutoEllipsis = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = UiPaint.TextMain
            }, 0, 0);

            var list = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.InputBg,
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                IntegralHeight = false
            };
            foreach (var t in _items) list.Items.Add($"{t.TableName}  —  {t.Reason}");
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            root.Controls.Add(list, 0, 1);

            root.Controls.Add(new Label
            {
                Text = blocked.Count > 0
                    ? "Bàn không khả thi: " + string.Join("; ", blocked.Take(6).Select(b => $"{b.TableName} ({b.Reason})"))
                    : "",
                AutoSize = false, Dock = DockStyle.Fill, AutoEllipsis = true,
                ForeColor = UiPaint.TextMuted
            }, 0, 2);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight, WrapContents = false
            };
            var btnOk = UiTheme.MakeButton("Chọn bàn", 105, 32, UiPaint.Accent, Color.White);
            var btnCancel = UiTheme.MakeButton("Hủy", 75, 32, UiTheme.InputBg, Color.White);
            buttons.Controls.AddRange(new Control[] { btnOk, btnCancel });
            root.Controls.Add(buttons, 0, 3);
            Controls.Add(root);

            btnOk.Click += (_, _) =>
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= _items.Count) return;
                var chosen = _items[list.SelectedIndex];
                ChosenTableId = chosen.TableId;
                ChosenTableName = chosen.TableName;
                DialogResult = DialogResult.OK;
                Close();
            };
            btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
            list.DoubleClick += (_, _) => btnOk.PerformClick();
        }
    }
}