using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public class TableForm : Form
    {
        private List<TableOverview> _allOverviews = new();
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
                await RunAsync(LoadDataAsync);
                _loadedOnce = true;
            };

            // Trang được giữ lại khi chuyển menu -> tải lại để thấy trận vừa được xếp bàn từ trang Bốc thăm
            VisibleChanged += async (s, e) =>
            {
                _btnAdd.Visible = AuthSession.CanManageTables;
                if (Visible && _loadedOnce) await RunAsync(LoadDataAsync);
            };

            _flpCards.SizeChanged += (s, e) => AdjustCardWidths();
        }

        // ==========================================
        // DỰNG GIAO DIỆN CHÍNH (ĐỒNG BỘ TRANG CHỦ & GIẢI ĐẤU)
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
                Text = "Theo dõi trạng thái bàn, phân công trận và cập nhật tỷ số",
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

                // Bi số 8 trang trí bên trái tiêu đề
                DrawPoolBall(g, 2, 9, 44, Color.FromArgb(20, 20, 20), "8", Color.White);

                // Dãy bi 1-8 nhỏ gọn bên trái nút Tải lại (nếu đủ chỗ)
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

                // Vẽ icon kính lúp vector sắc nét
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
                PlaceholderText = "Tìm kiếm bàn đấu..."
            };
            _txtSearch.TextChanged += (s, e) => { if (!_suppressFilterEvents) RenderCards(); };
            searchWrap.Controls.Add(_txtSearch);
            bar.Controls.Add(searchWrap);

            int x = 296;
            var lblStatus = MakeFilterLabel("Trạng thái:", x, 18);
            bar.Controls.Add(lblStatus);
            x += lblStatus.PreferredWidth + 6;
            _cboStatus = MakeFilterCombo(x, 13, 142);
            _cboStatus.Items.AddRange(new object[]
            {
                new FilterItem("", "Tất cả"),
                new FilterItem(TableStatus.Available, "Đang trống"),
                new FilterItem(TableStatus.InUse, "Đang thi đấu"),
                new FilterItem(TableStatus.Maintenance, "Bảo trì"),
                new FilterItem("inactive", "Ngừng hoạt động")
            });
            _cboStatus.SelectedIndex = 0;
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
            // Chỉ query bảng tables 1 lần, tự tính summary từ _allOverviews
            _allOverviews = await TableService.GetTablesOverviewAsync();

            _lblTotalVal.Text = _allOverviews.Count.ToString();
            _lblAvailVal.Text = _allOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.Available).ToString();
            _lblInUseVal.Text = _allOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.InUse).ToString();
            _lblMaintVal.Text = _allOverviews.Count(o => o.Table.IsActive && o.Table.Status == TableStatus.Maintenance).ToString();

            RefreshTypeDropdown();
            RenderCards();

            _lblFooter.Text = $"Đã tải {_allOverviews.Count} bàn đấu lúc {DateTime.Now:HH:mm:ss}.";

            if (!IsDisposed && this.FindForm() is PoolTournament.MainForm mainForm)
                _ = mainForm.RefreshDashboardDataAsync();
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

            IEnumerable<TableOverview> query = _allOverviews;

            if (kw.Length > 0)
            {
                query = query.Where(o =>
                    (o.Table.TableName ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    (o.Table.TableType ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    (o.Table.Location ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase));
            }

            if (statusFilter == "inactive")
            {
                query = query.Where(o => !o.Table.IsActive);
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

            // Xác định trạng thái hiển thị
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
                accentColor = PoolTableTheme.Blue;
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
                Size = new Size(width, 258),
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
                using var pen = new Pen(Color.FromArgb(140, accentColor), 1.4f);
                g.DrawPath(pen, path);

                // Chấm tròn màu trạng thái góc trên trái
                using (var dotBrush = new SolidBrush(accentColor))
                    g.FillEllipse(dotBrush, 14, 15, 11, 11);

                // Badge pill trạng thái góc trên phải
                var badgeSize = g.MeasureString(badgeText, new Font("Segoe UI", 8.5f, FontStyle.Bold));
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
                    g, badgeText, new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    badgeRect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                // Hình bàn bida 2.5D ở giữa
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

            // Thanh banner trạng thái phụ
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

            // Hàng nút bấm dưới cùng
            int btnY = 212;
            int innerW = width - 24;

            bool canOperate = AuthSession.CanUpdateMatchScore;
            bool canManage = AuthSession.CanManageTables;
            // Bàn bảo trì / ngừng hoạt động chỉ có nút quản lý, nên người không phải Admin chỉ được xem
            bool hasMatchAction = t.IsActive && t.Status != TableStatus.Maintenance;

            if (!canOperate || (!canManage && !hasMatchAction))
            {
                card.Controls.Add(new Label
                {
                    Text = "Chế độ chỉ xem",
                    ForeColor = PoolTableTheme.TextMuted,
                    BackColor = Color.Transparent,
                    Font = new Font("Segoe UI", 9f, FontStyle.Italic),
                    Location = new Point(12, btnY),
                    Size = new Size(innerW, 32),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    TextAlign = ContentAlignment.MiddleCenter
                });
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

                // Nút Chi tiết chỉ dành cho người được quản lý bàn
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

                // Chia lại bề rộng theo số nút đang có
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

            using var dlg = new TableEditDialog(overview, overview.Table.SortOrder);
            if (dlg.ShowDialog(this.FindForm() ?? this) == DialogResult.OK && dlg.Changed)
            {
                await RunAsync(LoadDataAsync);
                _lblFooter.Text = $"Đã cập nhật bàn \"{overview.Table.TableName}\".";
            }
        }

        private async Task OpenAssignDialogAsync(TournamentTable table)
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanUpdateMatchScore, "điều hành bàn đấu", this)) return;

            using var dlg = new AssignMatchDialog(table);
            if (dlg.ShowDialog(this.FindForm() ?? this) == DialogResult.OK)
            {
                await RunAsync(LoadDataAsync);
                _lblFooter.Text = $"Đã phân công trận đấu lên bàn \"{table.TableName}\".";
            }
        }

        private async Task OpenUpdateScoreAsync(TableOverview overview)
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanUpdateMatchScore, "điều hành bàn đấu", this)) return;

            if (overview.CurrentMatch == null)
            {
                MessageBox.Show(
                    "Không tìm thấy thông tin trận đấu gắn với bàn này. Bạn có thể mở Chi tiết để giải phóng bàn.",
                    "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new UpdateScoreDialog(overview.Table.TableName, overview.CurrentMatch);
            dlg.ShowDialog(this.FindForm() ?? this);

            // Đã ghi tỉ số (kể cả khi chưa kết thúc trận) -> tải lại để thẻ bàn hiện tỉ số mới
            if (dlg.Changed)
            {
                await RunAsync(LoadDataAsync);
                _lblFooter.Text = dlg.Finished
                    ? $"🏆 {dlg.WinnerName} thắng {dlg.FinalScore1}-{dlg.FinalScore2}. Đã cập nhật điểm và trả bàn \"{overview.Table.TableName}\"."
                    : $"Đã cập nhật tỷ số bàn \"{overview.Table.TableName}\": {dlg.FinalScore1}-{dlg.FinalScore2}.";

                if (TopLevelControl is MainForm main)
                    _ = main.RefreshDashboardDataAsync();
            }
        }

        private async Task OpenCameraAsync(TableOverview overview)
        {
            if (!AuthSession.EnsurePermission(AuthSession.CanUpdateMatchScore, "điều hành bàn đấu", this)) return;

            if (overview.CurrentMatch == null)
            {
                MessageBox.Show("Bàn này chưa có thông tin trận đấu.", "Thông báo");
                return;
            }

            using (var f = new TableCameraForm(overview))
                f.ShowDialog(this.FindForm() ?? this);

            await RunAsync(LoadDataAsync); // cập nhật lại card sau khi đóng camera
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

            // Chân bàn tối ở dưới
            using (var legBrush = new SolidBrush(Color.FromArgb(30, 18, 10)))
            {
                g.FillRectangle(legBrush, area.Left + 14, area.Bottom - 10, 14, 10);
                g.FillRectangle(legBrush, area.Right - 28, area.Bottom - 10, 14, 10);
            }

            // Viền gỗ thành bàn
            using (var woodBrush = new LinearGradientBrush(
                area, Color.FromArgb(128, 72, 32), Color.FromArgb(74, 38, 16), LinearGradientMode.Vertical))
            using (var woodPen = new Pen(Color.FromArgb(45, 22, 10), 1.5f))
            {
                g.FillPolygon(woodBrush, outer);
                g.DrawPolygon(woodPen, outer);
            }

            // Mặt nỉ xanh bên trong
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

            // 6 lỗ bi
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

            // Số bàn ở giữa mặt nỉ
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

            // Vòng trắng chính giữa bi (tính theo float để tâm khớp tuyệt đối)
            float inner = size * 0.50f;
            float ix = x + (size - inner) / 2f;
            float iy = y + (size - inner) / 2f;
            var innerRect = new RectangleF(ix, iy, inner, inner);

            using var whiteBrush = new SolidBrush(Color.White);
            g.FillEllipse(whiteBrush, innerRect);

            // Chấm sáng bóng
            using var gloss = new SolidBrush(Color.FromArgb(65, 255, 255, 255));
            g.FillEllipse(gloss, x + size * 0.18f, y + size * 0.12f, size * 0.34f, size * 0.24f);

            // Vẽ số bằng GDI+ StringFormat căn giữa hình học chuẩn xác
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
                    // Bàn bida nhìn từ trên xuống với 6 lỗ nhỏ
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
                    // Vòng tròn nét mảnh + dấu tích sắc nét
                    g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(r.X + 7f, r.Y + r.Height * 0.52f),
                        new PointF(r.X + r.Width * 0.42f, r.Bottom - 7.5f),
                        new PointF(r.Right - 6.5f, r.Y + 8.5f)
                    });
                    break;
                case "cues":
                    // Hai cây cơ bida chéo nhau + bi nhỏ phía trên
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
                    // Biểu tượng cờ lê nét mảnh kiểu hiện đại (xoay -45 độ)
                    var state = g.Save();
                    g.TranslateTransform(r.X + r.Width / 2f, r.Y + r.Height / 2f);
                    g.RotateTransform(-45f);
                    using (var wPath = new GraphicsPath())
                    {
                        // Khe ngàm mở phía trên
                        wPath.AddLine(-2.6f, -10.5f, -2.6f, -6.2f);
                        wPath.AddArc(-2.6f, -8.8f, 5.2f, 5.2f, 180f, -180f);
                        wPath.AddLine(2.6f, -6.2f, 2.6f, -10.5f);
                        // Vòng ngoài đầu cờ lê bên phải nối xuống thân
                        wPath.AddArc(-6.2f, -11.5f, 12.4f, 11.2f, -65f, 145f);
                        // Cạnh phải thân xuống đuôi
                        wPath.AddLine(2.6f, -0.5f, 2.6f, 8.8f);
                        // Đuôi cờ lê bo tròn
                        wPath.AddArc(-2.6f, 6.2f, 5.2f, 5.2f, 0f, 180f);
                        // Cạnh trái thân lên đầu
                        wPath.AddLine(-2.6f, 8.8f, -2.6f, -0.5f);
                        // Vòng ngoài đầu cờ lê bên trái khép kín về khe mở
                        wPath.AddArc(-6.2f, -11.5f, 12.4f, 11.2f, 100f, 145f);
                        wPath.CloseFigure();

                        g.DrawPath(pen, wPath);
                    }
                    // Lỗ tròn nhỏ ở đuôi cờ lê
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
        // HELPERS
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
    }
}