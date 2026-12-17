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
            BackColor = PoolTableTheme.FeltBg;
            ForeColor = PoolTableTheme.TextLight;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1240, 760);
            MinimumSize = new Size(1020, 640);
            DoubleBuffered = true;

            BuildUi();

            Load += async (s, e) => await RunAsync(LoadDataAsync);
            Resize += (s, e) => AdjustCardWidths();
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
                BackColor = PoolTableTheme.FeltBg,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));   // Header gỗ
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));  // 4 Card thống kê
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));   // Thanh lọc & thêm bàn
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // Lưới card bàn đấu
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));   // Thanh trạng thái
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildSummaryRow(), 0, 1);
            root.Controls.Add(BuildFilterBar(), 0, 2);
            root.Controls.Add(BuildCardsArea(), 0, 3);
            root.Controls.Add(BuildFooter(), 0, 4);
        }

        private Panel BuildHeader()
        {
            var pnl = new BufferedPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            pnl.Resize += (s, e) => pnl.Invalidate();
            pnl.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var brush = new LinearGradientBrush(
                    pnl.ClientRectangle,
                    Color.FromArgb(72, 40, 20),
                    Color.FromArgb(46, 24, 12),
                    LinearGradientMode.Vertical))
                {
                    g.FillRectangle(brush, pnl.ClientRectangle);
                }

                // Viền vàng Gold dưới header
                using (var pen = new Pen(Color.FromArgb(180, 140, 40), 2))
                {
                    g.DrawLine(pen, 0, pnl.Height - 1, pnl.Width, pnl.Height - 1);
                }

                // Bi số 8 bên trái (căn giữa dọc)
                const int leftBallSize = 46;
                int leftBallY = (pnl.Height - leftBallSize) / 2;
                DrawPoolBall(g, 22, leftBallY, leftBallSize, Color.FromArgb(20, 20, 20), "8", Color.White);

                // Tiêu đề + phụ đề (căn giữa dọc theo khối 2 dòng, không dùng Label để tránh đè/mất dấu &)
                const string title = "QUẢN LÝ BÀN ĐẤU";
                const string subtitle = "POOL BILLIARDS CLUB  •  TABLE & MATCH MONITOR";
                using var titleFont = new Font("Segoe UI", 17.5f, FontStyle.Bold);
                using var subFont = new Font("Segoe UI", 9f, FontStyle.Regular);

                var titleSz = TextRenderer.MeasureText(g, title, titleFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                var subSz = TextRenderer.MeasureText(g, subtitle, subFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                const int gap = 2;
                int totalTextH = titleSz.Height + gap + subSz.Height;
                int textTop = (pnl.Height - totalTextH) / 2;
                const int textLeft = 82;

                TextRenderer.DrawText(
                    g, title, titleFont,
                    new Point(textLeft, textTop),
                    PoolTableTheme.Gold,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(
                    g, subtitle, subFont,
                    new Point(textLeft + 2, textTop + titleSz.Height + gap),
                    Color.FromArgb(215, 190, 140),
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                // Dãy bi màu từ 1 đến 8 trang trí bên phải (căn giữa dọc)
                var balls = new (Color c, string num)[]
                {
                    (Color.FromArgb(234, 179, 8),  "1"), // Vàng
                    (Color.FromArgb(37, 99, 235),  "2"), // Xanh dương
                    (Color.FromArgb(220, 38, 38),  "3"), // Đỏ
                    (Color.FromArgb(147, 51, 234), "4"), // Tím
                    (Color.FromArgb(249, 115, 22), "5"), // Cam
                    (Color.FromArgb(22, 163, 74),  "6"), // Xanh lá
                    (Color.FromArgb(153, 27, 27),  "7"), // Nâu đỏ
                    (Color.FromArgb(20, 20, 20),   "8")  // Đen
                };

                const int smallBallSize = 30;
                const int ballStep = 35;
                int smallBallY = (pnl.Height - smallBallSize) / 2;
                int rightMargin = 22;
                int startX = pnl.Width - rightMargin - (balls.Length - 1) * ballStep - smallBallSize;

                for (int i = 0; i < balls.Length; i++)
                {
                    int bx = startX + i * ballStep;
                    if (bx > textLeft + Math.Max(titleSz.Width, subSz.Width) + 24)
                        DrawPoolBall(g, bx, smallBallY, smallBallSize, balls[i].c, balls[i].num, Color.White);
                }
            };

            return pnl;
        }

        private Panel BuildSummaryRow()
        {
            var container = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = PoolTableTheme.FeltBg,
                Padding = new Padding(18, 12, 18, 10),
                Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++)
                container.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            container.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            container.Controls.Add(CreateStatCard("Tổng số bàn", "0", Color.White, PoolTableTheme.BorderDim, "table", "", out _lblTotalVal), 0, 0);
            container.Controls.Add(CreateStatCard("Đang trống", "0", PoolTableTheme.Green, PoolTableTheme.BorderDim, "check", TableStatus.Available, out _lblAvailVal), 1, 0);
            container.Controls.Add(CreateStatCard("Đang thi đấu", "0", PoolTableTheme.Blue, PoolTableTheme.BorderDim, "cues", TableStatus.InUse, out _lblInUseVal), 2, 0);
            container.Controls.Add(CreateStatCard("Bảo trì", "0", PoolTableTheme.Amber, PoolTableTheme.Gold, "wrench", TableStatus.Maintenance, out _lblMaintVal), 3, 0);

            return container;
        }

        private Panel CreateStatCard(
            string title,
            string initialValue,
            Color accentColor,
            Color borderColor,
            string iconType,
            string filterStatus,
            out Label valueLabel)
        {
            var card = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(6, 2, 6, 2),
                BackColor = PoolTableTheme.FeltBg,
                Cursor = Cursors.Hand
            };
            card.Resize += (s, e) => card.Invalidate();

            card.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(2, 2, card.Width - 5, card.Height - 5);
                using var path = RoundedRect(rect, 12);
                using var bg = new SolidBrush(PoolTableTheme.CardBg);
                using var pen = new Pen(borderColor, borderColor == PoolTableTheme.Gold ? 1.8f : 1.2f);
                g.FillPath(bg, path);
                g.DrawPath(pen, path);

                int iconY = Math.Max(10, (card.Height - 44) / 2);
                DrawStatIcon(g, iconType, accentColor, new Rectangle(18, iconY, 44, 44));
            };

            var lblTitle = new Label
            {
                Text = title,
                ForeColor = PoolTableTheme.TextMuted,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(78, 12),
                Cursor = Cursors.Hand
            };

            valueLabel = new Label
            {
                Text = initialValue,
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 19f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(78, 32),
                Cursor = Cursors.Hand
            };

            EventHandler onClick = (s, e) =>
            {
                SelectStatusFilter(filterStatus);
                RenderCards();
            };
            card.Click += onClick;
            lblTitle.Click += onClick;
            valueLabel.Click += onClick;

            card.Controls.Add(lblTitle);
            card.Controls.Add(valueLabel);
            return card;
        }

        private Panel BuildFilterBar()
        {
            var bar = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 8, 24, 6),
                Margin = new Padding(0),
                BackColor = PoolTableTheme.FeltBg
            };

            var searchWrap = new BufferedPanel
            {
                Location = new Point(24, 10),
                Size = new Size(270, 36),
                BackColor = PoolTableTheme.InputBg
            };
            searchWrap.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(PoolTableTheme.BorderDim, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, searchWrap.Width - 1, searchWrap.Height - 1);
                using var f = new Font("Segoe UI", 10f);
                using var b = new SolidBrush(PoolTableTheme.TextMuted);
                e.Graphics.DrawString("🔍", f, b, 8, 7);
            };

            _txtSearch = new TextBox
            {
                Location = new Point(32, 7),
                Width = 228,
                BorderStyle = BorderStyle.None,
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.TextLight,
                Font = new Font("Segoe UI", 10.5f),
                PlaceholderText = "Tìm kiếm bàn đấu..."
            };
            _txtSearch.TextChanged += (s, e) => { if (!_suppressFilterEvents) RenderCards(); };
            searchWrap.Controls.Add(_txtSearch);
            bar.Controls.Add(searchWrap);

            int x = 312;
            bar.Controls.Add(MakeFilterLabel("Trạng thái:", x, 17));
            _cboStatus = MakeFilterCombo(x + 82, 12, 145);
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

            x += 242;
            bar.Controls.Add(MakeFilterLabel("Loại bàn:", x, 17));
            _cboType = MakeFilterCombo(x + 70, 12, 145);
            _cboType.Items.Add("Tất cả");
            _cboType.SelectedIndex = 0;
            _cboType.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) RenderCards(); };
            bar.Controls.Add(_cboType);

            x += 230;
            bar.Controls.Add(MakeFilterLabel("Sắp xếp:", x, 17));
            _cboSort = MakeFilterCombo(x + 68, 12, 140);
            _cboSort.Items.AddRange(new object[]
            {
                new FilterItem("order", "Thứ tự bàn"),
                new FilterItem("name", "Tên bàn"),
                new FilterItem("status", "Trạng thái")
            });
            _cboSort.SelectedIndex = 0;
            _cboSort.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) RenderCards(); };
            bar.Controls.Add(_cboSort);

            _btnReload = PoolTableTheme.MakeBtn("⟳", 40, 36, PoolTableTheme.CardBg, PoolTableTheme.Gold);
            _btnReload.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnReload.Location = new Point(bar.Width - 190, 10);
            _btnReload.Click += async (s, e) => await RunAsync(LoadDataAsync);
            bar.Controls.Add(_btnReload);

            _btnAdd = PoolTableTheme.MakeBtn("+ Thêm bàn", 122, 36, PoolTableTheme.Gold, Color.Black);
            _btnAdd.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnAdd.Location = new Point(bar.Width - 144, 10);
            _btnAdd.Click += async (s, e) => await OpenAddDialogAsync();
            bar.Controls.Add(_btnAdd);

            bar.Resize += (s, e) =>
            {
                _btnAdd.Left = bar.Width - _btnAdd.Width - 24;
                _btnReload.Left = _btnAdd.Left - _btnReload.Width - 8;
            };

            return bar;
        }

        private Panel BuildCardsArea()
        {
            var host = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 4, 18, 6),
                BackColor = PoolTableTheme.FeltBg
            };

            _flpCards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = PoolTableTheme.FeltBg,
                Padding = new Padding(0)
            };

            _lblEmpty = new Label
            {
                Text = "Chưa có bàn đấu nào phù hợp điều kiện lọc.",
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 12f, FontStyle.Italic),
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
                BackColor = Color.FromArgb(7, 34, 25),
                Margin = new Padding(0)
            };
            _lblFooter = new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = PoolTableTheme.TextMuted,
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
            var summaryTask = TableService.GetSummaryAsync();
            var listTask = TableService.GetTablesOverviewAsync();
            await Task.WhenAll(summaryTask, listTask);

            var summary = summaryTask.Result;
            _allOverviews = listTask.Result;

            _lblTotalVal.Text = summary.Total.ToString();
            _lblAvailVal.Text = summary.Available.ToString();
            _lblInUseVal.Text = summary.InUse.ToString();
            _lblMaintVal.Text = summary.Maintenance.ToString();

            RefreshTypeDropdown();
            RenderCards();

            _lblFooter.Text = $"Đã tải {_allOverviews.Count} bàn đấu lúc {DateTime.Now:HH:mm:ss}.";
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
            if (_flpCards == null || _flpCards.Controls.Count == 0) return;
            int cardW = ComputeCardWidth();
            _flpCards.SuspendLayout();
            foreach (Control c in _flpCards.Controls)
                c.Width = cardW;
            _flpCards.ResumeLayout(true);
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
                subBannerBg = Color.FromArgb(60, 22, 26);
                subBannerFg = Color.FromArgb(248, 113, 113);
            }
            else if (t.Status == TableStatus.InUse)
            {
                badgeText = "Đang thi đấu";
                accentColor = PoolTableTheme.Blue;
                subBannerText = match != null
                    ? $"⚔ {match.Player1Name} ({match.Score1}-{match.Score2}) {match.Player2Name}"
                    : "⚔ Đang có trận thi đấu";
                subBannerBg = Color.FromArgb(20, 48, 82);
                subBannerFg = Color.FromArgb(147, 197, 253);
            }
            else if (t.Status == TableStatus.Maintenance)
            {
                badgeText = "Bảo trì";
                accentColor = PoolTableTheme.Amber;
                subBannerText = "⚠ Đang sửa chữa";
                subBannerBg = Color.FromArgb(62, 46, 16);
                subBannerFg = Color.FromArgb(252, 211, 77);
            }
            else
            {
                badgeText = "Đang trống";
                accentColor = PoolTableTheme.Green;
                subBannerText = "✓ Sẵn sàng thi đấu";
                subBannerBg = Color.FromArgb(18, 66, 44);
                subBannerFg = Color.FromArgb(110, 231, 183);
            }

            var card = new BufferedPanel
            {
                Size = new Size(width, 258),
                Margin = new Padding(6, 6, 6, 8),
                BackColor = PoolTableTheme.FeltBg
            };

            string tableNo = ExtractTableNumber(t.TableName, t.SortOrder);

            card.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var borderRect = new Rectangle(1, 1, card.Width - 3, card.Height - 3);
                using var path = RoundedRect(borderRect, 10);
                using var bg = new SolidBrush(PoolTableTheme.CardBg);
                using var pen = new Pen(Color.FromArgb(130, accentColor), 1.4f);
                g.FillPath(bg, path);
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
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true
            };
            card.Controls.Add(lblBanner);

            // Hàng nút bấm dưới cùng
            int btnY = 212;
            int innerW = width - 24;

            if (!t.IsActive)
            {
                var btnDetail = PoolTableTheme.MakeBtn("👁 Chi tiết", innerW, 32, Color.FromArgb(30, 56, 46), PoolTableTheme.TextLight);
                btnDetail.Location = new Point(12, btnY);
                btnDetail.Click += async (s, e) => await OpenDetailDialogAsync(overview);
                card.Controls.Add(btnDetail);
            }
            else if (t.Status == TableStatus.Maintenance)
            {
                var btnMaint = PoolTableTheme.MakeBtn("🔧 Cập nhật / Mở bàn", innerW, 32, Color.FromArgb(72, 54, 20), PoolTableTheme.Gold);
                btnMaint.Location = new Point(12, btnY);
                btnMaint.Click += async (s, e) => await OpenDetailDialogAsync(overview);
                card.Controls.Add(btnMaint);
            }
            else if (t.Status == TableStatus.InUse)
            {
                int wLeft = (innerW - 8) * 58 / 100;
                int wRight = innerW - 8 - wLeft;

                var btnScore = PoolTableTheme.MakeBtn("📊 Cập nhật tỷ số", wLeft, 32, PoolTableTheme.Blue, Color.White);
                btnScore.Location = new Point(12, btnY);
                btnScore.Click += async (s, e) => await OpenUpdateScoreAsync(overview);

                var btnDetail = PoolTableTheme.MakeBtn("ⓘ Chi tiết", wRight, 32, Color.FromArgb(30, 56, 46), PoolTableTheme.TextLight);
                btnDetail.Location = new Point(12 + wLeft + 8, btnY);
                btnDetail.Click += async (s, e) => await OpenDetailDialogAsync(overview);

                card.Controls.Add(btnScore);
                card.Controls.Add(btnDetail);
            }
            else
            {
                int wLeft = (innerW - 8) * 58 / 100;
                int wRight = innerW - 8 - wLeft;

                var btnAssign = PoolTableTheme.MakeBtn("▶ Phân công trận", wLeft, 32, PoolTableTheme.Green, Color.White);
                btnAssign.Location = new Point(12, btnY);
                btnAssign.Click += async (s, e) => await OpenAssignDialogAsync(overview.Table);

                var btnDetail = PoolTableTheme.MakeBtn("ⓘ Chi tiết", wRight, 32, Color.FromArgb(30, 56, 46), PoolTableTheme.TextLight);
                btnDetail.Location = new Point(12 + wLeft + 8, btnY);
                btnDetail.Click += async (s, e) => await OpenDetailDialogAsync(overview);

                card.Controls.Add(btnAssign);
                card.Controls.Add(btnDetail);
            }

            return card;
        }

        // ==========================================
        // CÁC HÀNH ĐỘNG MỞ POPUP
        // ==========================================
        private async Task OpenAddDialogAsync()
        {
            int nextOrder = _allOverviews.Count == 0 ? 1 : _allOverviews.Max(o => o.Table.SortOrder) + 1;
            using var dlg = new TableEditDialog(null, nextOrder);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Changed)
                await RunAsync(LoadDataAsync);
        }

        private async Task OpenDetailDialogAsync(TableOverview overview)
        {
            using var dlg = new TableEditDialog(overview, overview.Table.SortOrder);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Changed)
                await RunAsync(LoadDataAsync);
        }

        private async Task OpenAssignDialogAsync(TournamentTable table)
        {
            using var dlg = new AssignMatchDialog(table);
            if (dlg.ShowDialog(this) == DialogResult.OK)
                await RunAsync(LoadDataAsync);
        }

        private async Task OpenUpdateScoreAsync(TableOverview overview)
        {
            if (overview.CurrentMatch == null)
            {
                MessageBox.Show(
                    "Không tìm thấy thông tin trận đấu gắn với bàn này. Bạn có thể mở Chi tiết để giải phóng bàn.",
                    "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new UpdateScoreDialog(overview.Table.TableName, overview.CurrentMatch);
            if (dlg.ShowDialog(this) == DialogResult.OK)
                await RunAsync(LoadDataAsync);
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
            using var pen = new Pen(color, 2.4f);
            using var brush = new SolidBrush(color);

            switch (iconType)
            {
                case "table":
                    g.DrawRectangle(pen, r.X + 4, r.Y + 12, r.Width - 8, 16);
                    g.DrawLine(pen, r.X + 8, r.Y + 28, r.X + 8, r.Y + 38);
                    g.DrawLine(pen, r.Right - 8, r.Y + 28, r.Right - 8, r.Y + 38);
                    break;
                case "check":
                    g.FillEllipse(brush, r);
                    using (var tickPen = new Pen(PoolTableTheme.CardBg, 3.2f))
                    {
                        g.DrawLines(tickPen, new[]
                        {
                            new Point(r.X + 12, r.Y + 22),
                            new Point(r.X + 19, r.Y + 30),
                            new Point(r.X + 32, r.Y + 15)
                        });
                    }
                    break;
                case "cues":
                    using (var handlePen = new Pen(color, 4.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    using (var tipPen = new Pen(Color.White, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        // Hai cây cơ bida chéo nhau
                        g.DrawLine(handlePen, r.X + 8, r.Bottom - 8, r.X + 20, r.Bottom - 20);
                        g.DrawLine(pen, r.X + 20, r.Bottom - 20, r.Right - 9, r.Y + 9);
                        g.DrawLine(tipPen, r.Right - 11, r.Y + 11, r.Right - 7, r.Y + 7);

                        g.DrawLine(handlePen, r.Right - 8, r.Bottom - 8, r.Right - 20, r.Bottom - 20);
                        g.DrawLine(pen, r.Right - 20, r.Bottom - 20, r.X + 9, r.Y + 9);
                        g.DrawLine(tipPen, r.X + 11, r.Y + 11, r.X + 7, r.Y + 7);
                    }
                    break;
                case "wrench":
                    using (var f = new Font("Segoe UI", 22f, FontStyle.Bold))
                        TextRenderer.DrawText(g, "🔧", f, r, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
            public BufferedPanel() => DoubleBuffered = true;
        }
    }
}
