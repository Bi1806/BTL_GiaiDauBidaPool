using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public class TableForm : Form
    {
        private List<TableOverview> _allOverviews = new();
        private Dictionary<Guid, Guid?> _refereeByTable = new();
        private Dictionary<Guid, User> _usersById = new();
        private List<User> _activeReferees = new();
        private TableTournamentContext _tourContext = new();
        private readonly ToolTip _toolTip = new();

        private bool _busy;
        private bool _loadedOnce;
        private bool _suppressFilterEvents;

        // Summary labels
        private Label _lblTotalVal = null!;
        private Label _lblAvailVal = null!;
        private Label _lblInUseVal = null!;
        private Label _lblMaintVal = null!;

        // Filter controls
        private TextBox _txtSearch = null!;
        private ComboBox _cboStatus = null!;
        private ComboBox _cboType = null!;
        private ComboBox _cboSort = null!;
        private Button _btnAdd = null!;
        private Button _btnReload = null!;

        // Grid container & status bar
        private FlowLayoutPanel _flpCards = null!;
        private Label _lblEmpty = null!;
        private Label _lblFooter = null!;

        public TableForm()
        {
            Text = "QUẢN LÝ BÀN ĐẤU - POOL TOURNAMENT";
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1240, 760);
            MinimumSize = new Size(1020, 640);
            DoubleBuffered = true;

            BuildUi();

            Load += async (s, e) =>
            {
                _btnAdd.Visible = AuthSession.CanManageTables;
                RefreshStatusFilterOptions();
                await RunAsync(LoadDataAsync);
                _loadedOnce = true;
            };

            // Trang được giữ lại khi chuyển menu -> tải lại để thấy trận vừa được xếp bàn / phân công mới
            VisibleChanged += async (s, e) =>
            {
                _btnAdd.Visible = AuthSession.CanManageTables;
                RefreshStatusFilterOptions();
                if (Visible && _loadedOnce) await RunAsync(LoadDataAsync);
            };

            _flpCards.SizeChanged += (s, e) => AdjustCardWidths();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _toolTip.Dispose();
            base.Dispose(disposing);
        }

        // ==========================================
        // DỰNG GIAO DIỆN CHÍNH
        // ==========================================
        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = UiPaint.Bg,
                Margin = new Padding(0),
                Padding = new Padding(24, 18, 24, 12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));   // Header
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));  // 4 Card thống kê
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));   // Thanh lọc
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // Lưới card bàn đấu
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));   // Thanh trạng thái
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildSummaryRow(), 0, 1);
            root.Controls.Add(BuildFilterBar(), 0, 2);
            root.Controls.Add(BuildCardsArea(), 0, 3);
            root.Controls.Add(BuildFooter(), 0, 4);
        }

        private Panel BuildHeader()
        {
            var panel = new BufferedPanel { Dock = DockStyle.Fill, BackColor = UiPaint.Bg, Margin = new Padding(0) };

            var title = new Label
            {
                Text = "BÀN ĐẤU",
                ForeColor = UiPaint.TextMain,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Point),
                AutoSize = true,
                Location = new Point(56, 2)
            };

            var subtitle = new Label
            {
                Text = "Theo dõi trạng thái bàn, phân công trọng tài và cập nhật tỷ số",
                ForeColor = UiPaint.TextMuted,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point),
                AutoSize = true,
                Location = new Point(57, 38)
            };

            panel.Controls.Add(title);
            panel.Controls.Add(subtitle);

            _btnAdd = PoolTableTheme.MakeBtn("+  THÊM BÀN", 130, 38, UiPaint.Gold, Color.Black);
            _btnAdd.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnAdd.Top = 11;
            _btnAdd.Left = panel.Width - _btnAdd.Width;
            _btnAdd.Click += async (s, e) => await OpenAddDialogAsync();
            panel.Controls.Add(_btnAdd);

            _btnReload = PoolTableTheme.MakeBtn("⟳  TẢI LẠI", 110, 38, UiPaint.CardBorder, UiPaint.TextMain);
            _btnReload.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnReload.Top = 11;
            _btnReload.Left = panel.Width - _btnAdd.Width - 10 - _btnReload.Width;
            _btnReload.Click += async (s, e) => await RunAsync(LoadDataAsync);
            panel.Controls.Add(_btnReload);

            panel.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                DrawPoolBall(g, 2, 9, 44, Color.FromArgb(20, 20, 20), "8", Color.White);

                var balls = new (Color c, string num)[]
                {
                    (Color.FromArgb(234, 179, 8),  "1"),
                    (Color.FromArgb(37, 99, 235),  "2"),
                    (Color.FromArgb(220, 38, 38),  "3"),
                    (Color.FromArgb(147, 51, 234), "4"),
                    (Color.FromArgb(249, 115, 22), "5"),
                    (Color.FromArgb(22, 163, 74),  "6"),
                    (Color.FromArgb(153, 27, 27),  "7"),
                    (Color.FromArgb(20, 20, 20),   "8")
                };

                const int ballSize = 26;
                const int step = 30;
                int ballY = (panel.Height - ballSize) / 2 - 1;
                int minX = subtitle.Right + 28;
                int startX = _btnReload.Left - 20 - (balls.Length - 1) * step - ballSize;

                if (startX >= minX)
                {
                    for (int i = 0; i < balls.Length; i++)
                        DrawPoolBall(g, startX + i * step, ballY, ballSize, balls[i].c, balls[i].num, Color.White);
                }
            };

            panel.Resize += (s, e) =>
            {
                _btnAdd.Left = panel.Width - _btnAdd.Width;
                _btnReload.Left = panel.Width - _btnAdd.Width - 10 - _btnReload.Width;
                panel.Invalidate();
            };

            return panel;
        }

        private Panel BuildSummaryRow()
        {
            var container = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = UiPaint.Bg,
                Padding = new Padding(0, 8, 0, 12),
                Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++)
                container.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            container.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            container.Controls.Add(CreateStatCard("TỔNG SỐ BÀN", "0", UiPaint.Gold, "table", "", new Padding(0, 0, 12, 0), out _lblTotalVal), 0, 0);
            container.Controls.Add(CreateStatCard("ĐANG TRỐNG", "0", PoolTableTheme.Green, "check", TableStatus.Available, new Padding(0, 0, 12, 0), out _lblAvailVal), 1, 0);
            container.Controls.Add(CreateStatCard("ĐANG THI ĐẤU", "0", PoolTableTheme.Blue, "cues", TableStatus.InUse, new Padding(0, 0, 12, 0), out _lblInUseVal), 2, 0);
            container.Controls.Add(CreateStatCard("BẢO TRÌ", "0", PoolTableTheme.Amber, "wrench", TableStatus.Maintenance, new Padding(0), out _lblMaintVal), 3, 0);

            return container;
        }

        private Panel CreateStatCard(
            string title,
            string initialValue,
            Color accent,
            string iconType,
            string filterStatus,
            Padding margin,
            out Label valueLabel)
        {
            var card = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = UiPaint.Card,
                Margin = margin,
                Padding = new Padding(16, 10, 14, 8),
                Cursor = Cursors.Hand
            };
            card.Resize += (s, e) => card.Invalidate();

            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var border = new Pen(UiPaint.CardBorder);
                e.Graphics.DrawRectangle(border, 0, 0, card.Width - 1, card.Height - 1);
                using var accentBrush = new SolidBrush(accent);
                e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);
            };

            var textPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiPaint.Card,
                Cursor = Cursors.Hand
            };

            var iconPanel = new BufferedPanel
            {
                Dock = DockStyle.Right,
                Width = 64,
                BackColor = UiPaint.Card,
                Cursor = Cursors.Hand
            };
            iconPanel.Resize += (s, e) => iconPanel.Invalidate();
            iconPanel.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                const int badgeSize = 46;
                int bx = (iconPanel.Width - badgeSize) / 2;
                int by = (iconPanel.Height - badgeSize) / 2;
                var badgeRect = new Rectangle(bx, by, badgeSize, badgeSize);

                using (var badgePath = RoundedRect(badgeRect, 12))
                using (var fillBrush = new SolidBrush(Color.FromArgb(30, accent)))
                using (var borderPen = new Pen(Color.FromArgb(95, accent), 1.2f))
                {
                    g.FillPath(fillBrush, badgePath);
                    g.DrawPath(borderPen, badgePath);
                }

                var iconRect = new Rectangle(bx + 10, by + 10, badgeSize - 20, badgeSize - 20);
                DrawStatIcon(g, iconType, accent, iconRect);
            };

            valueLabel = new Label
            {
                Text = initialValue,
                ForeColor = accent,
                BackColor = UiPaint.Card,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Point),
                Dock = DockStyle.Top,
                Height = 42,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand
            };

            var lblTitle = new Label
            {
                Text = title,
                ForeColor = UiPaint.TextMuted,
                BackColor = UiPaint.Card,
                Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold, GraphicsUnit.Point),
                Dock = DockStyle.Bottom,
                Height = 24,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand
            };

            EventHandler onClick = (s, e) =>
            {
                SelectStatusFilter(filterStatus);
                RenderCards();
            };
            card.Click += onClick;
            textPanel.Click += onClick;
            iconPanel.Click += onClick;
            lblTitle.Click += onClick;
            valueLabel.Click += onClick;

            textPanel.Controls.Add(lblTitle);
            textPanel.Controls.Add(valueLabel);

            card.Controls.Add(textPanel);
            card.Controls.Add(iconPanel);
            return card;
        }

        private Panel BuildFilterBar()
        {
            var bar = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 10, 12, 10),
                Margin = new Padding(0, 0, 0, 8),
                BackColor = UiPaint.Card
            };
            bar.Resize += (s, e) => bar.Invalidate();
            bar.Paint += (s, e) =>
            {
                using var pen = new Pen(UiPaint.CardBorder);
                e.Graphics.DrawRectangle(pen, 0, 0, bar.Width - 1, bar.Height - 1);
            };

            var searchWrap = new BufferedPanel
            {
                Location = new Point(12, 12),
                Size = new Size(270, 32),
                BackColor = PoolTableTheme.InputBg
            };
            searchWrap.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(UiPaint.CardBorder, 1);
                g.DrawRectangle(pen, 0, 0, searchWrap.Width - 1, searchWrap.Height - 1);

                using var iconPen = new Pen(UiPaint.TextMuted, 1.7f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                g.DrawEllipse(iconPen, 10, 9, 10, 10);
                g.DrawLine(iconPen, 18.5f, 17.5f, 23f, 22f);
            };

            _txtSearch = new TextBox
            {
                Location = new Point(32, 6),
                Width = 228,
                BorderStyle = BorderStyle.None,
                BackColor = PoolTableTheme.InputBg,
                ForeColor = UiPaint.TextMain,
                Font = new Font("Segoe UI", 10f),
                PlaceholderText = "Tìm kiếm bàn đấu / trọng tài..."
            };
            _txtSearch.TextChanged += (s, e) => { if (!_suppressFilterEvents) RenderCards(); };
            searchWrap.Controls.Add(_txtSearch);
            bar.Controls.Add(searchWrap);

            int x = 296;
            var lblStatus = MakeFilterLabel("Trạng thái:", x, 18);
            bar.Controls.Add(lblStatus);
            x += lblStatus.PreferredWidth + 6;
            _cboStatus = MakeFilterCombo(x, 13, 148);
            RefreshStatusFilterOptions();
            _cboStatus.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) RenderCards(); };
            bar.Controls.Add(_cboStatus);
            _cboStatus.BringToFront();

            x += _cboStatus.Width + 14;
            var lblType = MakeFilterLabel("Loại bàn:", x, 18);
            bar.Controls.Add(lblType);
            x += lblType.PreferredWidth + 6;
            _cboType = MakeFilterCombo(x, 13, 142);
            _cboType.Items.Add("Tất cả");
            _cboType.SelectedIndex = 0;
            _cboType.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) RenderCards(); };
            bar.Controls.Add(_cboType);
            _cboType.BringToFront();

            x += _cboType.Width + 14;
            var lblSort = MakeFilterLabel("Sắp xếp:", x, 18);
            bar.Controls.Add(lblSort);
            x += lblSort.PreferredWidth + 6;
            _cboSort = MakeFilterCombo(x, 13, 136);
            _cboSort.Items.AddRange(new object[]
            {
                new FilterItem("order", "Thứ tự bàn"),
                new FilterItem("name", "Tên bàn"),
                new FilterItem("status", "Trạng thái")
            });
            _cboSort.SelectedIndex = 0;
            _cboSort.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) RenderCards(); };
            bar.Controls.Add(_cboSort);
            _cboSort.BringToFront();

            return bar;
        }

        private void RefreshStatusFilterOptions()
        {
            if (_cboStatus == null) return;
            string currentVal = (_cboStatus.SelectedItem as FilterItem)?.Value ?? "";
            bool isRef = IsCurrentUserReferee();

            bool hasMine = _cboStatus.Items.Cast<object>().OfType<FilterItem>().Any(i => i.Value == "mine");
            if (_cboStatus.Items.Count > 0 && hasMine == isRef) return;

            _suppressFilterEvents = true;
            try
            {
                _cboStatus.Items.Clear();
                _cboStatus.Items.Add(new FilterItem("", "Tất cả"));
                if (isRef)
                    _cboStatus.Items.Add(new FilterItem("mine", "Bàn tôi trực"));
                _cboStatus.Items.Add(new FilterItem(TableStatus.Available, "Đang trống"));
                _cboStatus.Items.Add(new FilterItem(TableStatus.InUse, "Đang thi đấu"));
                _cboStatus.Items.Add(new FilterItem(TableStatus.Maintenance, "Bảo trì"));
                _cboStatus.Items.Add(new FilterItem("inactive", "Ngừng hoạt động"));

                SelectStatusFilter(currentVal);
            }
            finally
            {
                _suppressFilterEvents = false;
            }
        }

        private Panel BuildCardsArea()
        {
            var host = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 4, 0, 4),
                BackColor = UiPaint.Bg
            };

            _flpCards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = UiPaint.Bg,
                Padding = new Padding(0)
            };
            _flpCards.HandleCreated += (s, e) => WinTheme.ApplyDarkScrollbars(_flpCards);

            _lblEmpty = new Label
            {
                Text = "Chưa có bàn đấu nào phù hợp điều kiện lọc.",
                ForeColor = UiPaint.TextMuted,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Italic),
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };

            host.Controls.Add(_flpCards);
            host.Controls.Add(_lblEmpty);
            return host;
        }

        private Panel BuildFooter()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiPaint.Bg,
                Margin = new Padding(0)
            };
            _lblFooter = new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(2, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = UiPaint.TextMuted,
                Font = new Font("Segoe UI", 9f),
                Text = "Sẵn sàng."
            };
            pnl.Controls.Add(_lblFooter);
            return pnl;
        }

        // ==========================================
        // TẢI DỮ LIỆU & RENDER CARD
        // ==========================================
        private async Task LoadDataAsync()
        {
            var overviewTask = TableService.GetTablesOverviewAsync();
            var refRowsTask = TableRefereeService.GetAllTableRowsAsync();
            var usersTask = AuthService.GetAllUsersAsync();

            await Task.WhenAll(overviewTask, refRowsTask, usersTask);

            _allOverviews = overviewTask.Result;
            var refRows = refRowsTask.Result;
            var allUsers = usersTask.Result;

            _refereeByTable = refRows.ToDictionary(r => r.Id, r => r.AssignedRefereeId);

            _usersById = new Dictionary<Guid, User>();
            foreach (var u in allUsers)
            {
                if (Guid.TryParse(u.Id, out Guid uid))
                    _usersById[uid] = u;
            }

            _activeReferees = allUsers
                .Where(u =>
                    UserRole.Normalize(u.Role) == UserRole.Referee &&
                    UserStatus.Normalize(u.Status) == UserStatus.Active)
                .OrderBy(u => u.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            bool tourCtxWarning = false;
            try
            {
                _tourContext = await TableRefereeService.BuildTournamentContextAsync(allUsers, refRows, throwOnMatchError: false);
            }
            catch
            {
                _tourContext = new TableTournamentContext();
                tourCtxWarning = true;
            }

            _lblTotalVal.Text = _allOverviews.Count.ToString();
            _lblAvailVal.Text = _allOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.Available).ToString();
            _lblInUseVal.Text = _allOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.InUse).ToString();
            _lblMaintVal.Text = _allOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.Maintenance).ToString();

            RefreshTypeDropdown();
            RenderCards();
            UpdateDefaultFooter(tourCtxWarning);

            if (!IsDisposed && this.FindForm() is PoolTournament.MainForm mainForm)
                _ = mainForm.RefreshDashboardDataAsync();
        }

        private void UpdateDefaultFooter(bool tourCtxWarning = false)
        {
            string time = DateTime.Now.ToString("HH:mm:ss");
            int conflictCount = _refereeByTable.Count(kv =>
                kv.Value.HasValue && _tourContext.GetConflict(kv.Key, kv.Value.Value) != null);

            if (AuthSession.IsAdmin)
            {
                int busyRefs = _refereeByTable.Values
                    .Where(v => v.HasValue)
                    .Select(v => v!.Value)
                    .Distinct()
                    .Count();
                string conflictNote = conflictCount > 0
                    ? $" • ⚠ {conflictCount} bàn có trọng tài trùng giải đấu!"
                    : "";
                string warnNote = tourCtxWarning ? " • (Chưa tải được dữ liệu kiểm tra giải)" : "";
                _lblFooter.Text = $"Đã tải {_allOverviews.Count} bàn đấu ({busyRefs}/{_activeReferees.Count} trọng tài đang trực) lúc {time}{conflictNote}{warnNote}.";
            }
            else if (IsCurrentUserReferee())
            {
                Guid? myId = TryParseCurrentUserId();
                var myTable = myId.HasValue
                    ? _allOverviews.FirstOrDefault(o =>
                        _refereeByTable.TryGetValue(o.Table.Id, out var rid) && rid == myId.Value)
                    : null;

                if (myTable != null && myId.HasValue)
                {
                    var myConflict = _tourContext.GetConflict(myTable.Table.Id, myId.Value);
                    _lblFooter.Text = myConflict != null
                        ? $"⚠ Bạn đang có tên trong giải \"{myConflict.TournamentTitle}\" nên không được bắt {myTable.Table.TableName} (chỉ xem camera, lúc {time})."
                        : $"Đã tải {_allOverviews.Count} bàn đấu • Bạn đang trực: {myTable.Table.TableName} • Các bàn khác: chỉ xem (cập nhật lúc {time}).";
                }
                else
                {
                    _lblFooter.Text = $"Đã tải {_allOverviews.Count} bàn đấu • Bạn chưa được phân công bàn nào (chế độ chỉ xem, lúc {time}).";
                }
            }
            else
            {
                _lblFooter.Text = $"Đã tải {_allOverviews.Count} bàn đấu lúc {time}.";
            }
        }

        private void RefreshTypeDropdown()
        {
            string? current = _cboType.SelectedItem?.ToString();
            var types = _allOverviews
                .Select(o => (o.Table.TableType ?? "").Trim())
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t)
                .ToList();

            _suppressFilterEvents = true;
            try
            {
                _cboType.Items.Clear();
                _cboType.Items.Add("Tất cả");
                foreach (var t in types) _cboType.Items.Add(t);

                int idx = current != null ? _cboType.Items.IndexOf(current) : 0;
                _cboType.SelectedIndex = idx >= 0 ? idx : 0;
            }
            finally
            {
                _suppressFilterEvents = false;
            }
        }

        private void SelectStatusFilter(string statusCode)
        {
            _suppressFilterEvents = true;
            try
            {
                for (int i = 0; i < _cboStatus.Items.Count; i++)
                {
                    if (_cboStatus.Items[i] is FilterItem item && item.Value == statusCode)
                    {
                        _cboStatus.SelectedIndex = i;
                        return;
                    }
                }
                if (_cboStatus.Items.Count > 0)
                    _cboStatus.SelectedIndex = 0;
            }
            finally
            {
                _suppressFilterEvents = false;
            }
        }

        private void RenderCards()
        {
            string kw = _txtSearch.Text.Trim();
            string statusFilter = (_cboStatus.SelectedItem as FilterItem)?.Value ?? "";
            string typeFilter = _cboType.SelectedItem?.ToString() ?? "Tất cả";
            string sortKey = (_cboSort.SelectedItem as FilterItem)?.Value ?? "order";
            Guid? myId = TryParseCurrentUserId();

            IEnumerable<TableOverview> query = _allOverviews;

            if (kw.Length > 0)
            {
                query = query.Where(o =>
                {
                    string refName = GetRefereeDisplayName(o.Table.Id) ?? "";
                    return (o.Table.TableName ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                           (o.Table.TableType ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                           (o.Table.Location ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                           refName.Contains(kw, StringComparison.OrdinalIgnoreCase);
                });
            }

            if (statusFilter == "inactive")
            {
                query = query.Where(o => !o.Table.IsActive);
            }
            else if (statusFilter == "mine")
            {
                query = query.Where(o =>
                    myId.HasValue &&
                    _refereeByTable.TryGetValue(o.Table.Id, out var rid) &&
                    rid == myId.Value);
            }
            else if (statusFilter.Length > 0)
            {
                query = query.Where(o => o.Table.IsActive && o.Table.Status == statusFilter);
            }

            if (typeFilter != "Tất cả")
            {
                query = query.Where(o =>
                    string.Equals((o.Table.TableType ?? "").Trim(), typeFilter, StringComparison.OrdinalIgnoreCase));
            }

            query = sortKey switch
            {
                "name" => query.OrderBy(o => o.Table.TableName, StringComparer.OrdinalIgnoreCase),
                "status" => query.OrderBy(o => StatusOrder(o.Table)).ThenBy(o => o.Table.SortOrder),
                _ => query.OrderBy(o => o.Table.SortOrder).ThenBy(o => o.Table.TableName, StringComparer.OrdinalIgnoreCase)
            };

            var items = query.ToList();

            _flpCards.SuspendLayout();
            try
            {
                foreach (Control c in _flpCards.Controls) c.Dispose();
                _flpCards.Controls.Clear();

                int cardW = ComputeCardWidth();
                foreach (var item in items)
                {
                    _flpCards.Controls.Add(BuildTableCard(item, cardW));
                }

                _lblEmpty.Visible = items.Count == 0;
                _flpCards.Visible = items.Count > 0;
            }
            finally
            {
                _flpCards.ResumeLayout(true);
            }
        }

        private int ComputeCardWidth()
        {
            int avail = _flpCards.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8;
            if (avail <= 0) avail = 1160;
            int cols = avail >= 1060 ? 4 : (avail >= 780 ? 3 : 2);
            return Math.Max(240, (avail / cols) - 14);
        }

        private void AdjustCardWidths()
        {
            if (_flpCards == null || _flpCards.Controls.Count == 0 || _flpCards.ClientSize.Width <= 0) return;
            int cardW = ComputeCardWidth();
            _flpCards.SuspendLayout();
            foreach (Control c in _flpCards.Controls)
            {
                if (c.Width != cardW)
                {
                    c.Width = cardW;
                }
                c.Invalidate();
            }
            _flpCards.ResumeLayout(true);
            _flpCards.PerformLayout();
        }

        private Control BuildTableCard(TableOverview overview, int width)
        {
            var t = overview.Table;
            var match = overview.CurrentMatch;

            bool isAdmin = AuthSession.IsAdmin;
            bool isReferee = IsCurrentUserReferee();
            bool canManage = AuthSession.CanManageTables;
            Guid? currentUserId = TryParseCurrentUserId();
            Guid? assignedRefId = _refereeByTable.TryGetValue(t.Id, out var rid) ? rid : null;
            bool isAssignedToMe = assignedRefId.HasValue && currentUserId.HasValue && assignedRefId.Value == currentUserId.Value;
            string? assignedRefName = GetRefereeDisplayName(t.Id);

            // Kiểm tra xung đột: trọng tài đang phụ trách bàn nhưng lại có tên trong giải của bàn đó
            var assignedConflict = assignedRefId.HasValue
                ? _tourContext.GetConflict(t.Id, assignedRefId.Value)
                : null;
            bool isMyConflict = isAssignedToMe && assignedConflict != null;

            // Quyền thao tác tỷ số / trận trên BÀN NÀY:
            // - Admin: toàn quyền trên mọi bàn
            // - Trọng tài: CHỈ thao tác được trên bàn mình được phân công VÀ không có tên trong giải của bàn đó
            // - Cơ thủ / vai trò khác: chỉ xem
            bool canOperateThisTable = isAdmin || (isReferee && isAssignedToMe && assignedConflict == null);
            bool hasMatchAction = t.IsActive && t.Status != TableStatus.Maintenance;

            string badgeText;
            Color accentColor;
            string subBannerText;
            Color subBannerBg;
            Color subBannerFg;

            if (!t.IsActive)
            {
                badgeText = "Ngừng hoạt động";
                accentColor = PoolTableTheme.Red;
                subBannerText = "⊘ Không khả dụng";
                subBannerBg = Color.FromArgb(46, 22, 40);
                subBannerFg = Color.FromArgb(248, 128, 128);
            }
            else if (t.Status == TableStatus.InUse)
            {
                badgeText = "Đang thi đấu";
                accentColor = assignedConflict != null
                    ? PoolTableTheme.Red
                    : (isAssignedToMe ? PoolTableTheme.Green : PoolTableTheme.Blue);
                subBannerText = match != null
                    ? $"⚔ {match.Player1Name} ({match.Score1}-{match.Score2}) {match.Player2Name}"
                    : "⚔ Đang có trận thi đấu";
                subBannerBg = Color.FromArgb(18, 46, 98);
                subBannerFg = Color.FromArgb(165, 208, 255);
            }
            else if (t.Status == TableStatus.Maintenance)
            {
                badgeText = "Bảo trì";
                accentColor = PoolTableTheme.Amber;
                subBannerText = "⚠ Đang sửa chữa";
                subBannerBg = Color.FromArgb(48, 40, 28);
                subBannerFg = UiPaint.Gold;
            }
            else
            {
                badgeText = "Đang trống";
                accentColor = PoolTableTheme.Green;
                subBannerText = "✓ Sẵn sàng thi đấu";
                subBannerBg = Color.FromArgb(14, 54, 62);
                subBannerFg = Color.FromArgb(110, 231, 183);
            }

            var card = new BufferedPanel
            {
                Size = new Size(width, 294),
                Margin = new Padding(6, 6, 6, 8),
                BackColor = UiPaint.Bg
            };

            string tableNo = ExtractTableNumber(t.TableName, t.SortOrder);

            card.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var borderRect = new Rectangle(1, 1, card.Width - 3, card.Height - 3);
                using var path = RoundedRect(borderRect, 10);
                UiPaint.FillCard(g, path, borderRect, false);
                bool highlightBorder = isAssignedToMe || assignedConflict != null;
                using var pen = new Pen(
                    assignedConflict != null
                        ? Color.FromArgb(220, PoolTableTheme.Red)
                        : (isAssignedToMe ? Color.FromArgb(200, PoolTableTheme.Green) : Color.FromArgb(140, accentColor)),
                    highlightBorder ? 1.8f : 1.4f);
                g.DrawPath(pen, path);

                using (var dotBrush = new SolidBrush(accentColor))
                    g.FillEllipse(dotBrush, 14, 15, 11, 11);

                var badgeFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                var badgeSize = g.MeasureString(badgeText, badgeFont);
                int bw = (int)badgeSize.Width + 18;
                var badgeRect = new Rectangle(card.Width - bw - 12, 10, bw, 22);
                using (var bPath = RoundedRect(badgeRect, 11))
                using (var bFill = new SolidBrush(Color.FromArgb(210, accentColor.R / 2, accentColor.G / 2, accentColor.B / 2)))
                using (var bPen = new Pen(accentColor, 1))
                {
                    g.FillPath(bFill, bPath);
                    g.DrawPath(bPen, bPath);
                }
                TextRenderer.DrawText(
                    g, badgeText, badgeFont,
                    badgeRect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                var tableRect = new Rectangle(22, 42, card.Width - 44, 104);
                DrawPoolTableGraphic(g, tableRect, tableNo, t.IsActive);
            };

            // Tên bàn
            var lblName = new Label
            {
                Text = t.TableName,
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Location = new Point(30, 10),
                Size = new Size(width - 150, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true
            };
            card.Controls.Add(lblName);

            // Loại bàn | Khu vực
            string typePart = string.IsNullOrWhiteSpace(t.TableType) ? "Pool" : t.TableType.Trim();
            string locPart = string.IsNullOrWhiteSpace(t.Location) ? "Khu chung" : t.Location.Trim();
            var lblMeta = new Label
            {
                Text = $"{typePart}  |  {locPart}",
                ForeColor = PoolTableTheme.TextMuted,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9f),
                Location = new Point(12, 150),
                Size = new Size(width - 24, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true
            };
            card.Controls.Add(lblMeta);

            // Banner trận / trạng thái phụ
            var lblBanner = new Label
            {
                Text = subBannerText,
                BackColor = subBannerBg,
                ForeColor = subBannerFg,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Location = new Point(12, 174),
                Size = new Size(width - 24, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true
            };
            card.Controls.Add(lblBanner);

            // Dòng thông tin Trọng tài phụ trách + nút Phân công / Đổi TT (chỉ Admin)
            card.Controls.Add(BuildRefereeStrip(
                overview, width - 24, hasMatchAction, isAssignedToMe, assignedRefId, assignedRefName, assignedConflict, canManage));

            // Hàng nút bấm thao tác dưới cùng
            int btnY = 246;
            int innerW = width - 24;

            if (!canOperateThisTable)
            {
                bool canViewOtherCamera = isReferee && t.IsActive && t.Status == TableStatus.InUse;
                string viewOnlyText;
                string viewOnlyTooltip;

                if (isMyConflict && assignedConflict != null)
                {
                    viewOnlyText = "⚠ Không được bắt (trùng giải)";
                    viewOnlyTooltip = $"Bạn đang có tên trong giải \"{assignedConflict.TournamentTitle}\" nên không được sửa tỷ số bàn này.";
                }
                else if (isReferee && hasMatchAction)
                {
                    if (t.Status == TableStatus.InUse)
                        viewOnlyText = assignedRefId.HasValue
                            ? "👁 Chỉ xem (TT khác trực)"
                            : "👁 Chỉ xem (chưa phân công)";
                    else
                        viewOnlyText = assignedRefId.HasValue
                            ? "👁 Chỉ xem (TT khác giữ)"
                            : "👁 Chỉ xem (chờ phân công)";
                    viewOnlyTooltip = viewOnlyText;
                }
                else
                {
                    viewOnlyText = "Chế độ chỉ xem";
                    viewOnlyTooltip = viewOnlyText;
                }

                if (canViewOtherCamera)
                {
                    const int wCam = 40;
                    var lblView = new Label
                    {
                        Text = viewOnlyText,
                        ForeColor = isMyConflict ? Color.FromArgb(252, 165, 165) : PoolTableTheme.TextMuted,
                        BackColor = isMyConflict ? Color.FromArgb(56, 20, 26) : Color.FromArgb(16, 30, 56),
                        Font = new Font("Segoe UI", 8.5f, isMyConflict ? FontStyle.Bold : FontStyle.Italic),
                        Location = new Point(12, btnY),
                        Size = new Size(innerW - wCam - 8, 32),
                        TextAlign = ContentAlignment.MiddleCenter,
                        AutoEllipsis = true
                    };
                    _toolTip.SetToolTip(lblView, viewOnlyTooltip + " — bấm icon camera để xem trực tiếp");

                    var btnCamera = PoolTableTheme.MakeBtn("📹", wCam, 32, UiPaint.CardBorder, UiPaint.TextMain);
                    btnCamera.Location = new Point(12 + innerW - wCam, btnY);
                    _toolTip.SetToolTip(btnCamera, "Xem camera trực tiếp (không sửa được tỷ số)");
                    btnCamera.Click += async (s, e) => await OpenCameraAsync(overview);

                    card.Controls.Add(lblView);
                    card.Controls.Add(btnCamera);

                    card.SizeChanged += (s, e) =>
                    {
                        int iw = card.Width - 24;
                        btnCamera.Location = new Point(12 + iw - wCam, btnY);
                        lblView.Width = Math.Max(40, iw - wCam - 8);
                    };
                }
                else
                {
                    var lblView = new Label
                    {
                        Text = viewOnlyText,
                        ForeColor = isMyConflict ? Color.FromArgb(252, 165, 165) : PoolTableTheme.TextMuted,
                        BackColor = isMyConflict ? Color.FromArgb(56, 20, 26) : Color.FromArgb(16, 30, 56),
                        Font = new Font("Segoe UI", 8.5f, isMyConflict ? FontStyle.Bold : FontStyle.Italic),
                        Location = new Point(12, btnY),
                        Size = new Size(innerW, 32),
                        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                        TextAlign = ContentAlignment.MiddleCenter,
                        AutoEllipsis = true
                    };
                    _toolTip.SetToolTip(lblView, viewOnlyTooltip);
                    card.Controls.Add(lblView);
                }
            }
            else if (!t.IsActive)
            {
                var btnDetail = PoolTableTheme.MakeBtn("👁 Chi tiết", innerW, 32, UiPaint.CardBorder, UiPaint.TextMain);
                btnDetail.Location = new Point(12, btnY);
                btnDetail.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                btnDetail.Click += async (s, e) => await OpenDetailDialogAsync(overview);
                card.Controls.Add(btnDetail);
            }
            else if (t.Status == TableStatus.Maintenance)
            {
                var btnMaint = PoolTableTheme.MakeBtn("🔧 Cập nhật / Mở bàn", innerW, 32, Color.FromArgb(52, 42, 24), UiPaint.Gold);
                btnMaint.Location = new Point(12, btnY);
                btnMaint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                btnMaint.Click += async (s, e) => await OpenDetailDialogAsync(overview);
                card.Controls.Add(btnMaint);
            }
            else if (t.Status == TableStatus.InUse)
            {
                const int wCam = 40;

                var btnScore = PoolTableTheme.MakeBtn("📊 Cập nhật tỷ số", innerW, 32, UiPaint.Accent, Color.White);
                btnScore.Location = new Point(12, btnY);
                btnScore.Click += async (s, e) => await OpenUpdateScoreAsync(overview);
                card.Controls.Add(btnScore);

                Button? btnDetail = null;
                if (canManage)
                {
                    btnDetail = PoolTableTheme.MakeBtn("ⓘ Chi tiết", 80, 32, UiPaint.CardBorder, UiPaint.TextMain);
                    btnDetail.Click += async (s, e) => await OpenDetailDialogAsync(overview);
                    card.Controls.Add(btnDetail);
                }

                var btnCamera = PoolTableTheme.MakeBtn("📹", wCam, 32, UiPaint.CardBorder, UiPaint.TextMain);
                btnCamera.Click += async (s, e) => await OpenCameraAsync(overview);
                card.Controls.Add(btnCamera);

                void LayoutButtons()
                {
                    int iw = card.Width - 24;
                    btnCamera.Location = new Point(12 + iw - wCam, btnY);

                    if (btnDetail == null)
                    {
                        btnScore.Width = iw - wCam - 8;
                        return;
                    }

                    int wl = (iw - wCam - 16) * 58 / 100;
                    btnScore.Width = wl;
                    btnDetail.Location = new Point(12 + wl + 8, btnY);
                    btnDetail.Width = iw - wCam - 16 - wl;
                }

                LayoutButtons();
                card.SizeChanged += (s, e) => LayoutButtons();
            }
            else
            {
                int wLeft = (innerW - 8) * 58 / 100;
                int wRight = innerW - 8 - wLeft;

                var btnAssign = PoolTableTheme.MakeBtn("▶ Phân công trận", wLeft, 32, PoolTableTheme.Green, Color.FromArgb(8, 22, 30));
                btnAssign.Location = new Point(12, btnY);
                btnAssign.Click += async (s, e) => await OpenAssignDialogAsync(overview.Table);
                card.Controls.Add(btnAssign);

                if (canManage)
                {
                    var btnDetail = PoolTableTheme.MakeBtn("ⓘ Chi tiết", wRight, 32, UiPaint.CardBorder, UiPaint.TextMain);
                    btnDetail.Location = new Point(12 + wLeft + 8, btnY);
                    btnDetail.Click += async (s, e) => await OpenDetailDialogAsync(overview);

                    card.SizeChanged += (s, e) =>
                    {
                        int iw = card.Width - 24;
                        int wl = (iw - 8) * 58 / 100;
                        int wr = iw - 8 - wl;
                        btnAssign.Width = wl;
                        btnDetail.Left = 12 + wl + 8;
                        btnDetail.Width = wr;
                    };

                    card.Controls.Add(btnDetail);
                }
                else
                {
                    btnAssign.Width = innerW;
                    btnAssign.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                }
            }

            return card;
        }

        private Control BuildRefereeStrip(
            TableOverview overview,
            int innerW,
            bool hasMatchAction,
            bool isAssignedToMe,
            Guid? assignedRefId,
            string? assignedRefName,
            RefereeTournamentConflict? assignedConflict,
            bool canManage)
        {
            Color bg;
            Color bd;
            Color fg;
            string text;
            string tooltip;

            if (!hasMatchAction)
            {
                bg = Color.FromArgb(20, 32, 56);
                bd = Color.FromArgb(40, 58, 92);
                fg = PoolTableTheme.TextMuted;
                text = "⚖ Không áp dụng trọng tài";
                tooltip = text;
            }
            else if (assignedConflict != null)
            {
                string display = assignedRefName ?? "Trọng tài";
                bg = Color.FromArgb(62, 22, 28);
                bd = Color.FromArgb(190, PoolTableTheme.Red);
                fg = Color.FromArgb(252, 165, 165);
                if (isAssignedToMe)
                {
                    text = $"⚠ Trùng giải: {assignedConflict.TournamentTitle}";
                    tooltip = $"Bạn đang có tên trong giải \"{assignedConflict.TournamentTitle}\" nên không được bắt bàn này.";
                }
                else
                {
                    text = $"⚠ TT: {display} (trùng giải)";
                    tooltip = $"Trọng tài {display} đang có tên trong giải \"{assignedConflict.TournamentTitle}\" — cần đổi trọng tài khác!";
                }
            }
            else if (isAssignedToMe)
            {
                bg = Color.FromArgb(14, 58, 52);
                bd = Color.FromArgb(110, PoolTableTheme.Green);
                fg = Color.FromArgb(110, 231, 183);
                text = "⚖ Bạn đang phụ trách bàn này";
                tooltip = $"Trọng tài phụ trách: {assignedRefName ?? AuthSession.CurrentUser?.FullName}";
            }
            else if (assignedRefId.HasValue)
            {
                string display = assignedRefName ?? "Trọng tài";
                bg = Color.FromArgb(26, 40, 74);
                bd = Color.FromArgb(90, UiPaint.Gold);
                fg = UiPaint.Gold;
                text = $"⚖ TT: {display}";
                tooltip = $"Trọng tài phụ trách: {display}";
            }
            else if (overview.Table.Status == TableStatus.InUse)
            {
                bg = Color.FromArgb(46, 38, 22);
                bd = Color.FromArgb(120, PoolTableTheme.Amber);
                fg = Color.FromArgb(251, 191, 36);
                text = "⚖ TT: Chưa phân công";
                tooltip = "Chưa có trọng tài phụ trách bàn đang thi đấu này";
            }
            else
            {
                bg = Color.FromArgb(16, 30, 56);
                bd = UiPaint.CardBorder;
                fg = PoolTableTheme.TextMuted;
                text = "⚖ TT: Trống";
                tooltip = "Bàn chưa được gán trọng tài";
            }

            var strip = new BufferedPanel
            {
                Location = new Point(12, 208),
                Size = new Size(innerW, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.Transparent
            };
            strip.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, strip.Width - 1, strip.Height - 1);
                using var path = RoundedRect(rect, 6);
                using var fill = new SolidBrush(bg);
                using var pen = new Pen(bd, 1f);
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            };

            bool showAssignBtn = canManage && hasMatchAction;
            if (showAssignBtn)
            {
                string btnText = assignedRefId.HasValue ? "Đổi TT" : "Phân công";
                var btnFont = new Font("Segoe UI", 8f, FontStyle.Bold);

                // Đo chiều rộng chữ theo DPI hiện tại để không bị xuống dòng / cắt chữ
                int textW = TextRenderer.MeasureText(
                    btnText,
                    btnFont,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                int btnW = Math.Max(assignedRefId.HasValue ? 70 : 94, textW + 24);
                const int btnH = 24;

                var btnRef = PoolTableTheme.MakeBtn(
                    btnText,
                    btnW,
                    btnH,
                    assignedConflict != null
                        ? Color.FromArgb(153, 27, 27)
                        : (assignedRefId.HasValue ? Color.FromArgb(36, 56, 98) : Color.FromArgb(62, 52, 22)),
                    assignedConflict != null ? Color.White : UiPaint.Gold);
                btnRef.Font = btnFont;
                btnRef.Padding = Padding.Empty;
                btnRef.Margin = Padding.Empty;
                btnRef.UseCompatibleTextRendering = false;
                btnRef.TextAlign = ContentAlignment.MiddleCenter;
                btnRef.Location = new Point(strip.Width - btnW - 4, (strip.Height - btnH) / 2);
                btnRef.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                btnRef.Click += async (s, e) => await OpenAssignRefereeDialogAsync(overview);
                strip.Controls.Add(btnRef);

                var lblRef = new Label
                {
                    Text = text,
                    ForeColor = fg,
                    BackColor = Color.Transparent,
                    Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
                    Location = new Point(8, 1),
                    Size = new Size(Math.Max(40, strip.Width - btnW - 16), 28),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true
                };
                _toolTip.SetToolTip(lblRef, tooltip);
                strip.Controls.Add(lblRef);
            }
            else
            {
                var lblRef = new Label
                {
                    Text = text,
                    ForeColor = fg,
                    BackColor = Color.Transparent,
                    Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
                    Dock = DockStyle.Fill,
                    Padding = new Padding(8, 0, 8, 0),
                    TextAlign = ContentAlignment.MiddleCenter,
                    AutoEllipsis = true
                };
                _toolTip.SetToolTip(lblRef, tooltip);
                strip.Controls.Add(lblRef);
            }

            return strip;
        }

        // ==========================================
        // KIỂM TRA QUYỀN & XUNG ĐỘT TRỰC TIẾP TRÊN DB
        // ==========================================
        private async Task<bool> EnsureCanOperateTableAsync(TournamentTable table, string actionName)
        {
            if (AuthSession.IsAdmin) return true;

            if (!IsCurrentUserReferee())
            {
                MessageBox.Show(
                    $"Bạn chỉ có quyền xem màn hình bàn đấu, không thể {actionName}.",
                    "Không có quyền",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }

            Guid? currentUserId = TryParseCurrentUserId();
            Guid? latestRefId;
            try
            {
                await SupabaseClient.InitializeAsync();
                latestRefId = await TableRefereeService.GetAssignedRefereeIdAsync(table.Id);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể kiểm tra phân công trọng tài: {ex.Message}",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            if (!currentUserId.HasValue || latestRefId != currentUserId.Value)
            {
                string msg = latestRefId.HasValue
                    ? $"Bạn không được phân công trực \"{table.TableName}\". Bạn chỉ có thể {actionName} ở bàn mình được phân công."
                    : $"Bàn \"{table.TableName}\" chưa được Quản trị viên phân công trọng tài. Bạn chỉ có thể xem màn hình.";
                MessageBox.Show(msg, "Không có quyền thao tác bàn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                await RunAsync(LoadDataAsync);
                return false;
            }

            // Chặn thêm trường hợp trọng tài đang có tên trong giải đấu của bàn này
            RefereeTournamentConflict? conflict;
            try
            {
                conflict = await TableRefereeService.GetTournamentConflictAsync(table.Id, currentUserId.Value);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể kiểm tra xung đột giải đấu của trọng tài: {ex.Message}",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            if (conflict != null)
            {
                MessageBox.Show(
                    $"Bạn đang có tên trong giải \"{conflict.TournamentTitle}\" nên không được {actionName} ở bàn \"{table.TableName}\".\n" +
                    "Vui lòng báo Quản trị viên đổi trọng tài khác cho bàn này.",
                    "Xung đột trọng tài - giải đấu",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                await RunAsync(LoadDataAsync);
                return false;
            }

            return true;
        }

        // ==========================================
        // CÁC HÀNH ĐỘNG MỞ POPUP
        // ==========================================
        private async Task OpenAddDialogAsync()
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManageTables, "quản lý bàn đấu", this)) return;

            int nextOrder = _allOverviews.Count == 0 ? 1 : _allOverviews.Max(o => o.Table.SortOrder) + 1;
            using var dlg = new TableEditDialog(null, nextOrder);
            if (dlg.ShowDialog(this.FindForm() ?? this) == DialogResult.OK && dlg.Changed)
            {
                await RunAsync(LoadDataAsync);
                _lblFooter.Text = "Đã thêm bàn đấu mới thành công.";
            }
        }

        private async Task OpenDetailDialogAsync(TableOverview overview)
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanManageTables, "quản lý bàn đấu", this)) return;

            bool wasInUse = overview.Table.Status == TableStatus.InUse;
            using var dlg = new TableEditDialog(overview, overview.Table.SortOrder);
            if (dlg.ShowDialog(this.FindForm() ?? this) == DialogResult.OK && dlg.Changed)
            {
                if (wasInUse)
                    await TableRefereeService.ReleaseRefereeIfTableFreeAsync(overview.Table.Id);

                await RunAsync(LoadDataAsync);
                _lblFooter.Text = $"Đã cập nhật bàn \"{overview.Table.TableName}\".";
            }
        }

        private async Task OpenAssignRefereeDialogAsync(TableOverview overview)
        {
            if (!AuthSession.EnsurePermission(AuthSession.IsAdmin, "phân công trọng tài", this)) return;

            // Tải lại nhanh dữ liệu phân công & giải đấu mới nhất (tránh mở dialog bằng dữ liệu cũ)
            UseWaitCursor = true;
            try
            {
                await SupabaseClient.InitializeAsync();
                var refRowsTask = TableRefereeService.GetAllTableRowsAsync();
                var usersTask = AuthService.GetAllUsersAsync();
                await Task.WhenAll(refRowsTask, usersTask);

                var freshRows = refRowsTask.Result;
                var freshUsers = usersTask.Result;

                _refereeByTable = freshRows.ToDictionary(r => r.Id, r => r.AssignedRefereeId);
                _usersById = new Dictionary<Guid, User>();
                foreach (var u in freshUsers)
                {
                    if (Guid.TryParse(u.Id, out Guid uid))
                        _usersById[uid] = u;
                }
                _activeReferees = freshUsers
                    .Where(u =>
                        UserRole.Normalize(u.Role) == UserRole.Referee &&
                        UserStatus.Normalize(u.Status) == UserStatus.Active)
                    .OrderBy(u => u.FullName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                _tourContext = await TableRefereeService.BuildTournamentContextAsync(freshUsers, freshRows, throwOnMatchError: true);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể kiểm tra danh sách giải đấu của trọng tài: {ex.Message}",
                    "Lỗi tải dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            finally
            {
                UseWaitCursor = false;
            }

            Guid? currentRefId = _refereeByTable.TryGetValue(overview.Table.Id, out var rid) ? rid : null;
            using var dlg = new AssignRefereeDialog(
                overview.Table,
                currentRefId,
                _activeReferees,
                _refereeByTable,
                _allOverviews,
                _tourContext);

            if (dlg.ShowDialog(this.FindForm() ?? this) == DialogResult.OK)
            {
                await RunAsync(LoadDataAsync);
                _lblFooter.Text = dlg.SelectedRefereeId.HasValue
                    ? $"Đã phân công trọng tài {dlg.SelectedRefereeName} trực \"{overview.Table.TableName}\"."
                    : $"Đã gỡ phân công trọng tài khỏi \"{overview.Table.TableName}\".";
            }
        }

        private async Task OpenAssignDialogAsync(TournamentTable table)
        {
            if (!await EnsureCanOperateTableAsync(table, "phân công trận đấu")) return;

            using var dlg = new AssignMatchDialog(table);
            if (dlg.ShowDialog(this.FindForm() ?? this) == DialogResult.OK)
            {
                // Nếu bàn đã gán sẵn trọng tài mà trận vừa xếp thuộc giải có tên trọng tài đó -> tự gỡ phân công
                string? conflictClearedMsg = null;
                try
                {
                    Guid? latestRefId = await TableRefereeService.GetAssignedRefereeIdAsync(table.Id);
                    if (latestRefId.HasValue)
                    {
                        var conflict = await TableRefereeService.GetTournamentConflictAsync(table.Id, latestRefId.Value);
                        if (conflict != null)
                        {
                            string refName = _usersById.TryGetValue(latestRefId.Value, out var u)
                                ? (string.IsNullOrWhiteSpace(u.FullName) ? u.Username : u.FullName.Trim())
                                : "Trọng tài";

                            await TableRefereeService.ClearRefereeAsync(table.Id);
                            conflictClearedMsg =
                                $"Đã xếp trận lên \"{table.TableName}\", nhưng trọng tài \"{refName}\" đang có tên trong giải \"{conflict.TournamentTitle}\".\n" +
                                "Hệ thống đã tự gỡ phân công trọng tài khỏi bàn này. Vui lòng phân công trọng tài khác!";
                        }
                    }
                }
                catch (Exception ex)
                {
                    conflictClearedMsg =
                        $"Đã xếp trận lên \"{table.TableName}\", nhưng không kiểm tra/gỡ được xung đột trọng tài: {ex.Message}";
                }

                await RunAsync(LoadDataAsync);
                if (!string.IsNullOrEmpty(conflictClearedMsg))
                {
                    MessageBox.Show(conflictClearedMsg, "Đã tự gỡ trọng tài trùng giải",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _lblFooter.Text = $"Đã xếp trận và gỡ trọng tài trùng giải khỏi \"{table.TableName}\".";
                }
                else
                {
                    _lblFooter.Text = $"Đã phân công trận đấu lên bàn \"{table.TableName}\".";
                }
            }
        }

        private async Task OpenUpdateScoreAsync(TableOverview overview)
        {
            if (!await EnsureCanOperateTableAsync(overview.Table, "cập nhật tỷ số")) return;

            if (overview.CurrentMatch == null)
            {
                MessageBox.Show(
                    "Không tìm thấy thông tin trận đấu gắn với bàn này. Bạn có thể mở Chi tiết để giải phóng bàn.",
                    "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new UpdateScoreDialog(overview.Table.TableName, overview.CurrentMatch);
            dlg.ShowDialog(this.FindForm() ?? this);

            if (dlg.Changed)
            {
                if (dlg.Finished)
                {
                    try { await TableRefereeService.ClearRefereeAsync(overview.Table.Id); } catch { }
                }

                await RunAsync(LoadDataAsync);
                _lblFooter.Text = dlg.Finished
                    ? $"🏆 {dlg.WinnerName} thắng {dlg.FinalScore1}-{dlg.FinalScore2}. Đã trả bàn \"{overview.Table.TableName}\" và giải phóng trọng tài."
                    : $"Đã cập nhật tỷ số bàn \"{overview.Table.TableName}\": {dlg.FinalScore1}-{dlg.FinalScore2}.";

                if (TopLevelControl is MainForm main)
                    _ = main.RefreshDashboardDataAsync();
            }
        }

        private async Task OpenCameraAsync(TableOverview overview)
        {
            if (overview.CurrentMatch == null)
            {
                MessageBox.Show("Bàn này chưa có thông tin trận đấu.", "Thông báo");
                return;
            }

            bool isAdmin = AuthSession.IsAdmin;
            bool isReferee = IsCurrentUserReferee();
            if (!isAdmin && !isReferee)
            {
                MessageBox.Show("Bạn không có quyền mở camera bàn đấu.",
                    "Không có quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool readOnly = true;
            if (isAdmin)
            {
                readOnly = false;
            }
            else
            {
                Guid? currentUserId = TryParseCurrentUserId();
                try
                {
                    await SupabaseClient.InitializeAsync();
                    Guid? latestRefId = await TableRefereeService.GetAssignedRefereeIdAsync(overview.Table.Id);
                    if (!currentUserId.HasValue || latestRefId != currentUserId.Value)
                    {
                        readOnly = true;
                    }
                    else
                    {
                        var conflict = await TableRefereeService.GetTournamentConflictAsync(overview.Table.Id, currentUserId.Value);
                        if (conflict != null)
                        {
                            readOnly = true;
                            MessageBox.Show(
                                $"Bạn đang có tên trong giải \"{conflict.TournamentTitle}\" nên không được sửa tỷ số bàn \"{overview.Table.TableName}\".\n" +
                                "Camera vẫn sẽ mở ở chế độ CHỈ XEM.",
                                "Chế độ chỉ xem (trùng giải)",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                        }
                        else
                        {
                            readOnly = false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"Không kiểm tra được phân công trọng tài / giải đấu, sẽ mở camera ở chế độ chỉ xem.\n({ex.Message})",
                        "Lưu ý", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    readOnly = true;
                }
            }

            using (var f = new TableCameraForm(overview, overview.CurrentMatch?.RaceTo ?? 0, readOnly: readOnly))
                f.ShowDialog(this.FindForm() ?? this);

            if (!readOnly)
            {
                try { await TableRefereeService.ReleaseRefereeIfTableFreeAsync(overview.Table.Id); } catch { }
            }

            await RunAsync(LoadDataAsync);
        }

        // ==========================================
        // HELPERS PHÂN QUYỀN & DỮ LIỆU
        // ==========================================
        private static bool IsCurrentUserReferee() =>
            AuthSession.CurrentUser != null &&
            UserRole.Normalize(AuthSession.CurrentUser.Role) == UserRole.Referee;

        private static Guid? TryParseCurrentUserId()
        {
            string? raw = AuthSession.CurrentUser?.Id;
            return Guid.TryParse(raw, out Guid id) ? id : null;
        }

        private string? GetRefereeDisplayName(Guid tableId)
        {
            if (!_refereeByTable.TryGetValue(tableId, out var rid) || !rid.HasValue)
                return null;
            if (_usersById.TryGetValue(rid.Value, out var u))
                return string.IsNullOrWhiteSpace(u.FullName) ? u.Username : u.FullName.Trim();
            return "Trọng tài";
        }

        // ==========================================
        // VẼ VECTOR GDI+ (BÀN BIDA, BI POOL, ICON)
        // ==========================================
        private static void DrawPoolTableGraphic(Graphics g, Rectangle area, string tableNumber, bool isActive)
        {
            int topInset = 12;
            PointF[] outer =
            {
                new(area.Left + topInset, area.Top + 4),
                new(area.Right - topInset, area.Top + 4),
                new(area.Right, area.Bottom - 8),
                new(area.Left, area.Bottom - 8)
            };

            using (var legBrush = new SolidBrush(Color.FromArgb(30, 18, 10)))
            {
                g.FillRectangle(legBrush, area.Left + 14, area.Bottom - 10, 14, 10);
                g.FillRectangle(legBrush, area.Right - 28, area.Bottom - 10, 14, 10);
            }

            using (var woodBrush = new LinearGradientBrush(
                area, Color.FromArgb(128, 72, 32), Color.FromArgb(74, 38, 16), LinearGradientMode.Vertical))
            using (var woodPen = new Pen(Color.FromArgb(45, 22, 10), 1.5f))
            {
                g.FillPolygon(woodBrush, outer);
                g.DrawPolygon(woodPen, outer);
            }

            int padX = 11, padY = 9;
            PointF[] felt =
            {
                new(outer[0].X + padX, outer[0].Y + padY),
                new(outer[1].X - padX, outer[1].Y + padY),
                new(outer[2].X - padX - 2, outer[2].Y - padY),
                new(outer[3].X + padX + 2, outer[3].Y - padY)
            };

            Color feltTop = isActive ? Color.FromArgb(16, 128, 80) : Color.FromArgb(42, 72, 60);
            Color feltBot = isActive ? Color.FromArgb(10, 92, 58) : Color.FromArgb(30, 52, 44);
            using (var feltBrush = new LinearGradientBrush(area, feltTop, feltBot, LinearGradientMode.Vertical))
            using (var feltPen = new Pen(Color.FromArgb(8, 60, 38), 1f))
            {
                g.FillPolygon(feltBrush, felt);
                g.DrawPolygon(feltPen, felt);
            }

            PointF[] pockets =
            {
                felt[0],
                new((felt[0].X + felt[1].X) / 2f, felt[0].Y - 1),
                felt[1],
                felt[2],
                new((felt[2].X + felt[3].X) / 2f, felt[2].Y + 1),
                felt[3]
            };
            using (var pBrush = new SolidBrush(Color.FromArgb(18, 18, 18)))
            {
                foreach (var p in pockets)
                    g.FillEllipse(pBrush, p.X - 4.5f, p.Y - 4.5f, 9f, 9f);
            }

            using var numFont = new Font("Segoe UI", 22f, FontStyle.Bold);
            TextRenderer.DrawText(
                g,
                tableNumber,
                numFont,
                area,
                isActive ? Color.White : Color.FromArgb(170, 180, 175),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private static void DrawPoolBall(Graphics g, int x, int y, int size, Color ballColor, string number, Color numColor)
        {
            using var ballBrush = new SolidBrush(ballColor);
            g.FillEllipse(ballBrush, x, y, size, size);

            float inner = size * 0.50f;
            float ix = x + (size - inner) / 2f;
            float iy = y + (size - inner) / 2f;
            var innerRect = new RectangleF(ix, iy, inner, inner);

            using var whiteBrush = new SolidBrush(Color.White);
            g.FillEllipse(whiteBrush, innerRect);

            using var gloss = new SolidBrush(Color.FromArgb(65, 255, 255, 255));
            g.FillEllipse(gloss, x + size * 0.18f, y + size * 0.12f, size * 0.34f, size * 0.24f);

            using var font = new Font("Segoe UI", size * 0.26f, FontStyle.Bold, GraphicsUnit.Point);
            using var numBrush = new SolidBrush(Color.FromArgb(20, 20, 20));
            using var sf = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            var textRect = new RectangleF(ix, iy + 0.5f, inner, inner);
            g.DrawString(number, font, numBrush, textRect, sf);
        }

        private static void DrawStatIcon(Graphics g, string iconType, Color color, Rectangle r)
        {
            using var pen = new Pen(color, 2.0f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var brush = new SolidBrush(color);

            switch (iconType)
            {
                case "table":
                    using (var tablePath = RoundedRect(new Rectangle(r.X + 1, r.Y + 5, r.Width - 2, r.Height - 10), 3))
                        g.DrawPath(pen, tablePath);
                    int cy1 = r.Y + 5, cy2 = r.Bottom - 5;
                    int[] px = { r.X + 1, r.X + r.Width / 2, r.Right - 1 };
                    foreach (var x in px)
                    {
                        g.FillEllipse(brush, x - 2f, cy1 - 2f, 4f, 4f);
                        g.FillEllipse(brush, x - 2f, cy2 - 2f, 4f, 4f);
                    }
                    break;
                case "check":
                    g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(r.X + 7f, r.Y + r.Height * 0.52f),
                        new PointF(r.X + r.Width * 0.42f, r.Bottom - 7.5f),
                        new PointF(r.Right - 6.5f, r.Y + 8.5f)
                    });
                    break;
                case "cues":
                    using (var buttPen = new Pen(color, 3.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(buttPen, r.X + 3, r.Bottom - 3, r.X + 9, r.Bottom - 9);
                        g.DrawLine(pen, r.X + 9, r.Bottom - 9, r.Right - 3, r.Y + 3);

                        g.DrawLine(buttPen, r.Right - 3, r.Bottom - 3, r.Right - 9, r.Bottom - 9);
                        g.DrawLine(pen, r.Right - 9, r.Bottom - 9, r.X + 3, r.Y + 3);
                    }
                    g.FillEllipse(brush, r.X + r.Width / 2f - 2.5f, r.Y + 1f, 5f, 5f);
                    break;
                case "wrench":
                    var state = g.Save();
                    g.TranslateTransform(r.X + r.Width / 2f, r.Y + r.Height / 2f);
                    g.RotateTransform(-45f);
                    using (var wPath = new GraphicsPath())
                    {
                        wPath.AddLine(-2.6f, -10.5f, -2.6f, -6.2f);
                        wPath.AddArc(-2.6f, -8.8f, 5.2f, 5.2f, 180f, -180f);
                        wPath.AddLine(2.6f, -6.2f, 2.6f, -10.5f);
                        wPath.AddArc(-6.2f, -11.5f, 12.4f, 11.2f, -65f, 145f);
                        wPath.AddLine(2.6f, -0.5f, 2.6f, 8.8f);
                        wPath.AddArc(-2.6f, 6.2f, 5.2f, 5.2f, 0f, 180f);
                        wPath.AddLine(-2.6f, 8.8f, -2.6f, -0.5f);
                        wPath.AddArc(-6.2f, -11.5f, 12.4f, 11.2f, 100f, 145f);
                        wPath.CloseFigure();
                        g.DrawPath(pen, wPath);
                    }
                    g.DrawEllipse(pen, -1.0f, 7.7f, 2.0f, 2.0f);
                    g.Restore(state);
                    break;
            }
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static string ExtractTableNumber(string? name, int sortOrder)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                var m = Regex.Match(name, @"\d+");
                if (m.Success)
                {
                    if (int.TryParse(m.Value, out int n))
                        return n < 10 ? $"0{n}" : n.ToString();
                    return m.Value;
                }
            }
            return sortOrder < 10 ? $"0{sortOrder}" : sortOrder.ToString();
        }

        private static int StatusOrder(TournamentTable t)
        {
            if (!t.IsActive) return 3;
            return t.Status switch
            {
                TableStatus.InUse => 0,
                TableStatus.Available => 1,
                TableStatus.Maintenance => 2,
                _ => 4
            };
        }

        // ==========================================
        // HELPERS UI
        // ==========================================
        private static Label MakeFilterLabel(string text, int x, int y) => new()
        {
            Text = text,
            Location = new Point(x, y),
            AutoSize = true,
            ForeColor = PoolTableTheme.TextMuted,
            Font = new Font("Segoe UI", 9.5f)
        };

        private static ComboBox MakeFilterCombo(int x, int y, int w) => new()
        {
            Location = new Point(x, y),
            Width = w,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = PoolTableTheme.InputBg,
            ForeColor = PoolTableTheme.TextLight,
            Font = new Font("Segoe UI", 9.5f)
        };

        private async Task RunAsync(Func<Task> action)
        {
            if (_busy) return;
            _busy = true;
            _btnReload.Enabled = false;
            _btnAdd.Enabled = false;
            try
            {
                await SupabaseClient.InitializeAsync();
                await action();
            }
            catch (Exception ex)
            {
                _lblFooter.Text = $"Lỗi: {ex.Message}";
                MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                _btnReload.Enabled = true;
                _btnAdd.Enabled = true;
            }
        }

        private sealed class FilterItem
        {
            public string Value { get; }
            public string Text { get; }
            public FilterItem(string value, string text) { Value = value; Text = text; }
            public override string ToString() => Text;
        }

        private sealed class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
            }
        }

        // ==========================================
        // HỘP THOẠI PHÂN CÔNG TRỌNG TÀI CHO BÀN
        // ==========================================
        private sealed class AssignRefereeDialog : Form
        {
            private readonly TournamentTable _table;
            private readonly (Guid TournamentId, string Title)? _tableTour;
            private readonly ComboBox _cboRef = new();
            private readonly Label _lblHint = new();
            private readonly Button _btnSave;
            private readonly Button _btnCancel;

            public Guid? SelectedRefereeId { get; private set; }
            public string? SelectedRefereeName { get; private set; }

            [DllImport("dwmapi.dll")]
            private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

            private sealed class RefChoice
            {
                public Guid? RefereeId { get; }
                public string DisplayName { get; }
                public string Label { get; }
                public bool IsBusyElsewhere { get; }
                public string? BusyTableName { get; }
                public RefereeTournamentConflict? TournamentConflict { get; }
                public List<string> ActiveTours { get; }

                public RefChoice(
                    Guid? refId,
                    string displayName,
                    string label,
                    bool isBusyElsewhere,
                    string? busyTableName,
                    RefereeTournamentConflict? tournamentConflict,
                    List<string> activeTours)
                {
                    RefereeId = refId;
                    DisplayName = displayName;
                    Label = label;
                    IsBusyElsewhere = isBusyElsewhere;
                    BusyTableName = busyTableName;
                    TournamentConflict = tournamentConflict;
                    ActiveTours = activeTours;
                }

                public override string ToString() => Label;
            }

            public AssignRefereeDialog(
                TournamentTable table,
                Guid? currentRefId,
                List<User> activeReferees,
                Dictionary<Guid, Guid?> refByTable,
                List<TableOverview> allOverviews,
                TableTournamentContext tourContext)
            {
                _table = table;
                _tableTour = tourContext.GetTableTournament(table.Id);

                Text = $"Phân công trọng tài - {table.TableName}";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                StartPosition = FormStartPosition.CenterParent;
                BackColor = UiPaint.Bg;
                ForeColor = UiPaint.TextMain;
                Font = new Font("Segoe UI", 9.5f);
                AutoScaleDimensions = new SizeF(96f, 96f);
                AutoScaleMode = AutoScaleMode.Dpi;
                ClientSize = new Size(500, 276);

                HandleCreated += (_, _) =>
                {
                    try
                    {
                        int useDark = 1;
                        DwmSetWindowAttribute(Handle, 20, ref useDark, sizeof(int));
                    }
                    catch { }
                };

                var topAccent = new Panel { Dock = DockStyle.Top, Height = 3, BackColor = UiPaint.Gold };
                Controls.Add(topAccent);

                var lblTitle = new Label
                {
                    Text = $"PHÂN CÔNG TRỌNG TÀI • {table.TableName.ToUpperInvariant()}",
                    Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                    ForeColor = UiPaint.Gold,
                    AutoSize = true,
                    Location = new Point(24, 20)
                };

                var lblSub = new Label
                {
                    Text = _tableTour.HasValue
                        ? $"Bàn đang có trận thuộc giải \"{_tableTour.Value.Title}\". Trọng tài có tên trong giải này sẽ bị chặn."
                        : "Trọng tài sẽ chỉ sửa được tỷ số trên bàn này và tự động trống khi hết trận.",
                    ForeColor = UiPaint.TextMuted,
                    Font = new Font("Segoe UI", 8.8f),
                    Location = new Point(24, 48),
                    Size = new Size(452, 34)
                };

                var lblField = new Label
                {
                    Text = "Chọn trọng tài phụ trách",
                    ForeColor = UiPaint.TextMain,
                    Font = new Font("Segoe UI Semibold", 9.3f, FontStyle.Bold),
                    AutoSize = true,
                    Location = new Point(24, 90)
                };

                _cboRef.Location = new Point(24, 114);
                _cboRef.Size = new Size(452, 34);
                _cboRef.DropDownStyle = ComboBoxStyle.DropDownList;
                _cboRef.FlatStyle = FlatStyle.Flat;
                _cboRef.DrawMode = DrawMode.OwnerDrawFixed;
                _cboRef.ItemHeight = 28;
                _cboRef.BackColor = PoolTableTheme.InputBg;
                _cboRef.ForeColor = UiPaint.TextMain;
                _cboRef.DrawItem += DrawRefItem;

                var tableNameById = allOverviews.ToDictionary(o => o.Table.Id, o => o.Table.TableName);

                var choices = new List<RefChoice>
                {
                    new(null, "", "— Bỏ phân công (Để trống) —", false, null, null, new List<string>())
                };

                var refEntries = new List<RefChoice>();
                foreach (var u in activeReferees)
                {
                    if (!Guid.TryParse(u.Id, out Guid uid)) continue;
                    string name = string.IsNullOrWhiteSpace(u.FullName) ? u.Username : u.FullName.Trim();

                    var busyEntry = refByTable.FirstOrDefault(kv => kv.Value == uid && kv.Key != table.Id);
                    bool isBusyElsewhere = busyEntry.Key != Guid.Empty;
                    string? busyTable = isBusyElsewhere && tableNameById.TryGetValue(busyEntry.Key, out var tn)
                        ? tn
                        : (isBusyElsewhere ? "bàn khác" : null);

                    var conflict = tourContext.GetConflict(table.Id, uid);
                    var activeTours = tourContext.GetActiveTournamentTitlesForReferee(uid);

                    string statusTxt;
                    if (conflict != null)
                    {
                        statusTxt = uid == currentRefId
                            ? $"Đang trực • ⚠ Trùng giải \"{conflict.TournamentTitle}\""
                            : $"⚠ Trùng giải \"{conflict.TournamentTitle}\" (không được bắt)";
                    }
                    else if (uid == currentRefId)
                    {
                        statusTxt = "Đang trực bàn này";
                    }
                    else if (isBusyElsewhere)
                    {
                        statusTxt = $"Đang trực {busyTable}";
                    }
                    else if (!_tableTour.HasValue && activeTours.Count > 0)
                    {
                        statusTxt = $"Trống (có tên ở {activeTours.Count} giải)";
                    }
                    else
                    {
                        statusTxt = "Trống";
                    }

                    refEntries.Add(new RefChoice(
                        uid,
                        name,
                        $"{name} ({u.Username}) — {statusTxt}",
                        isBusyElsewhere,
                        busyTable,
                        conflict,
                        activeTours));
                }

                // Ưu tiên: Đang trực hợp lệ -> Trống -> Đang trực bàn khác -> Trùng giải
                choices.AddRange(refEntries
                    .OrderBy(c =>
                        c.TournamentConflict != null ? 3 :
                        (c.RefereeId == currentRefId ? 0 :
                        (c.IsBusyElsewhere ? 2 : 1)))
                    .ThenBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase));

                foreach (var c in choices) _cboRef.Items.Add(c);

                int selectedIdx = choices.FindIndex(c => c.RefereeId == currentRefId);
                _cboRef.SelectedIndex = selectedIdx >= 0 ? selectedIdx : 0;

                _lblHint.Location = new Point(24, 156);
                _lblHint.Size = new Size(452, 42);
                _lblHint.Font = new Font("Segoe UI", 8.8f);

                _btnSave = PoolTableTheme.MakeBtn("LƯU PHÂN CÔNG", 156, 36, UiPaint.Gold, Color.Black);
                _btnSave.Location = new Point(320, 220);
                _btnSave.Click += async (_, _) => await SaveAsync();

                _btnCancel = PoolTableTheme.MakeBtn("HỦY", 104, 36, UiPaint.CardBorder, UiPaint.TextMain);
                _btnCancel.Location = new Point(206, 220);
                _btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

                _cboRef.SelectedIndexChanged += (_, _) => UpdateHint();
                UpdateHint();

                if (activeReferees.Count == 0)
                {
                    _lblHint.Text = "Chưa có tài khoản Trọng tài nào ở trạng thái Hoạt động.";
                    _lblHint.ForeColor = Color.FromArgb(251, 191, 36);
                }

                Controls.AddRange(new Control[] { lblTitle, lblSub, lblField, _cboRef, _lblHint, _btnCancel, _btnSave });
                AcceptButton = _btnSave;
                CancelButton = _btnCancel;
            }

            private void DrawRefItem(object? sender, DrawItemEventArgs e)
            {
                if (e.Index < 0 || _cboRef.Items[e.Index] is not RefChoice choice) return;

                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var bg = new SolidBrush(selected ? Color.FromArgb(30, 64, 130) : PoolTableTheme.InputBg))
                    e.Graphics.FillRectangle(bg, e.Bounds);

                Color fg = selected
                    ? Color.White
                    : (!choice.RefereeId.HasValue
                        ? PoolTableTheme.TextMuted
                        : (choice.TournamentConflict != null
                            ? Color.FromArgb(248, 113, 113)
                            : (choice.IsBusyElsewhere
                                ? Color.FromArgb(251, 191, 36)
                                : Color.FromArgb(110, 231, 183))));

                var rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 12), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, choice.Label, _cboRef.Font, rect, fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            private void UpdateHint()
            {
                if (_cboRef.SelectedItem is not RefChoice choice)
                {
                    _lblHint.Text = "";
                    _btnSave.Enabled = false;
                    return;
                }

                if (!choice.RefereeId.HasValue)
                {
                    _lblHint.Text = "Bàn sẽ ở trạng thái chưa có trọng tài (chỉ Admin sửa được tỷ số).";
                    _lblHint.ForeColor = PoolTableTheme.TextMuted;
                    _btnSave.Enabled = true;
                }
                else if (choice.TournamentConflict != null)
                {
                    _lblHint.Text = $"⛔ Không thể phân công: {choice.DisplayName} đang có tên trong giải \"{choice.TournamentConflict.TournamentTitle}\". Hãy chọn trọng tài khác.";
                    _lblHint.ForeColor = Color.FromArgb(248, 113, 113);
                    _btnSave.Enabled = false;
                }
                else if (choice.IsBusyElsewhere)
                {
                    _lblHint.Text = $"⚠ Trọng tài này đang trực {choice.BusyTableName}. Hãy chờ hết trận hoặc gỡ khỏi bàn đó trước.";
                    _lblHint.ForeColor = Color.FromArgb(251, 191, 36);
                    _btnSave.Enabled = false;
                }
                else if (!_tableTour.HasValue && choice.ActiveTours.Count > 0)
                {
                    string list = string.Join(", ", choice.ActiveTours.Take(2));
                    if (choice.ActiveTours.Count > 2) list += "...";
                    _lblHint.Text = $"⚠ Lưu ý: {choice.DisplayName} đang có tên trong giải ({list}). Hệ thống sẽ chặn/gỡ nếu bàn nhận trận giải đó.";
                    _lblHint.ForeColor = Color.FromArgb(251, 191, 36);
                    _btnSave.Enabled = true;
                }
                else
                {
                    _lblHint.Text = $"✓ Trọng tài {choice.DisplayName} sẵn sàng phụ trách {_table.TableName}.";
                    _lblHint.ForeColor = Color.FromArgb(110, 231, 183);
                    _btnSave.Enabled = true;
                }
            }

            private async Task SaveAsync()
            {
                if (_cboRef.SelectedItem is not RefChoice choice || choice.IsBusyElsewhere || choice.TournamentConflict != null)
                    return;

                _btnSave.Enabled = false;
                _btnCancel.Enabled = false;
                UseWaitCursor = true;
                try
                {
                    await TableRefereeService.AssignRefereeAsync(_table.Id, choice.RefereeId);
                    SelectedRefereeId = choice.RefereeId;
                    SelectedRefereeName = choice.DisplayName;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Không thể phân công", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                finally
                {
                    UseWaitCursor = false;
                    _btnCancel.Enabled = true;
                    UpdateHint();
                }
            }
        }
    }
}