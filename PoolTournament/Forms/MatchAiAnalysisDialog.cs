using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public sealed class MatchAiAnalysisDialog : Form
    {
        private readonly TournamentModel _tournament;
        private readonly List<MatchModel> _selectableMatches;
        private readonly Dictionary<Guid, PlayerModel> _players;

        private readonly ComboBox _cboMatch = new();
        private readonly Button _btnAnalyze = new();
        private readonly Button _btnApiKey = new();
        private readonly Label _lblStatus = new();
        private readonly Label _lblMatchMeta = new();

        private readonly WinProbBar _probBar = new();
        private readonly Label _lblHillHillVal = new();
        private readonly Label _lblPredScoreVal = new();
        private readonly Label _lblMathRefVal = new();

        private readonly DataGridView _dgvStats = new();
        private readonly Label _lblVerdict = new();
        private readonly TextBox _txtAnalysis = new();
        private readonly Label _lblFooterNote = new();

        private CancellationTokenSource? _cts;
        private bool _suppressCombo;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private sealed class MatchChoice
        {
            public MatchModel Match { get; }
            public string Label { get; }
            public MatchChoice(MatchModel m, string label) { Match = m; Label = label; }
            public override string ToString() => Label;
        }

        public MatchAiAnalysisDialog(
            TournamentModel tournament,
            List<MatchModel> allMatches,
            Dictionary<Guid, PlayerModel> players,
            Guid? initialMatchId = null)
        {
            _tournament = tournament;
            _players = players;
            _selectableMatches = allMatches
                .Where(m => !TournamentService.IsBye(m)
                            && m.Player1Id.HasValue && m.Player2Id.HasValue
                            && (m.Status == MatchStatus.Pending || m.Status == MatchStatus.Ongoing))
                .OrderBy(m => m.Status == MatchStatus.Ongoing ? 0 : 1)
                .ThenBy(m => m.MatchNumber)
                .ToList();

            Text = $"AI PHÂN TÍCH CHIẾN THẮNG • {tournament.Title}";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(880, 700);
            MinimumSize = new Size(780, 620);
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 9.5f);

            HandleCreated += (_, _) =>
            {
                try
                {
                    int dark = 1;
                    DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
                }
                catch { }
            };

            BuildUi();
            PopulateMatches(initialMatchId);

            Shown += async (_, _) => await RunAnalyzeAsync();
            FormClosing += (_, _) => _cts?.Cancel();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(18, 14, 18, 12),
                BackColor = UiPaint.Bg
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));   // Chọn trận + nút
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));   // Thông tin trận
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));  // Thanh tỉ lệ thắng
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));   // 3 thẻ Hill-Hill / Tỉ số / Mô hình
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 260));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // Nhận định AI
            Controls.Add(root);

            // 1. Thanh trên cùng (dùng TableLayoutPanel để phóng to không bị vỡ ComboBox)
            bool isAdmin = AuthSession.IsAdmin;
            var topBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = isAdmin ? 4 : 3,
                RowCount = 1,
                BackColor = UiPaint.Bg,
                Margin = new Padding(0)
            };
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 146));
            if (isAdmin)
                topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
            topBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblPick = new Label
            {
                Text = "Trận đấu:",
                Dock = DockStyle.Fill,
                ForeColor = UiPaint.Gold,
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            _cboMatch.Dock = DockStyle.Fill;
            _cboMatch.Margin = new Padding(0, 8, 10, 0);
            _cboMatch.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboMatch.FlatStyle = FlatStyle.Standard;
            _cboMatch.BackColor = Color.FromArgb(14, 34, 82);
            _cboMatch.ForeColor = Color.White;
            _cboMatch.SelectedIndexChanged += async (_, _) =>
            {
                if (!_suppressCombo) await RunAnalyzeAsync();
            };

            _btnAnalyze.Text = "🤖 Phân tích lại";
            _btnAnalyze.Dock = DockStyle.Fill;
            _btnAnalyze.Margin = new Padding(0, 6, isAdmin ? 8 : 0, 6);
            StyleButton(_btnAnalyze, UiPaint.Gold, Color.Black);
            _btnAnalyze.Click += async (_, _) => await RunAnalyzeAsync();

            topBar.Controls.Add(lblPick, 0, 0);
            topBar.Controls.Add(_cboMatch, 1, 0);
            topBar.Controls.Add(_btnAnalyze, 2, 0);

            if (isAdmin)
            {
                _btnApiKey.Text = "🔑 Gemini Key";
                _btnApiKey.Dock = DockStyle.Fill;
                _btnApiKey.Margin = new Padding(0, 6, 0, 6);
                StyleButton(_btnApiKey, Color.FromArgb(26, 52, 112), UiPaint.TextMain);
                _btnApiKey.Click += async (_, _) => await PromptApiKeyAsync();
                topBar.Controls.Add(_btnApiKey, 3, 0);
            }

            root.Controls.Add(topBar, 0, 0);

            // 2. Meta + trạng thái đang tải
            var metaPanel = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Bg };
            _lblMatchMeta.Dock = DockStyle.Fill;
            _lblMatchMeta.ForeColor = UiPaint.TextMuted;
            _lblMatchMeta.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatus.Dock = DockStyle.Right;
            _lblStatus.Width = 260;
            _lblStatus.ForeColor = UiPaint.Gold;
            _lblStatus.Font = new Font("Segoe UI Semibold", 9f, FontStyle.Italic);
            _lblStatus.TextAlign = ContentAlignment.MiddleRight;
            metaPanel.Controls.Add(_lblMatchMeta);
            metaPanel.Controls.Add(_lblStatus);
            root.Controls.Add(metaPanel, 0, 1);

            // 3. Thanh tỉ lệ thắng P1 vs P2
            _probBar.Dock = DockStyle.Fill;
            _probBar.Margin = new Padding(0, 4, 0, 8);
            root.Controls.Add(_probBar, 0, 2);

            // 4. 3 thẻ chỉ số (Hill-Hill, Tỉ số dự đoán, Mốc toán học)
            var metricsRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = UiPaint.Bg,
                Margin = new Padding(0, 0, 0, 8)
            };
            for (int i = 0; i < 3; i++)
                metricsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            metricsRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            metricsRow.Controls.Add(MakeMetricCard("TỈ LỆ NỔ HILL-HILL", "—", Color.FromArgb(245, 158, 11), new Padding(0, 0, 10, 0), _lblHillHillVal), 0, 0);
            metricsRow.Controls.Add(MakeMetricCard("TỈ SỐ AI DỰ ĐOÁN", "—", Color.FromArgb(52, 211, 153), new Padding(0, 0, 10, 0), _lblPredScoreVal), 1, 0);
            metricsRow.Controls.Add(MakeMetricCard("MỐC THỐNG KÊ GỐC", "—", Color.FromArgb(96, 165, 250), new Padding(0), _lblMathRefVal), 2, 0);
            root.Controls.Add(metricsRow, 0, 3);

            // 5. Bảng so sánh phong độ toàn bộ các giải
            ConfigureStatsGrid();
            root.Controls.Add(_dgvStats, 0, 4);

            // 6. Khung bình luận AI
            var aiBox = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiPaint.Card,
                Padding = new Padding(14, 10, 14, 10),
                Margin = new Padding(0, 8, 0, 0)
            };
            aiBox.Paint += (_, e) =>
            {
                using var pen = new Pen(UiPaint.CardBorder);
                e.Graphics.DrawRectangle(pen, 0, 0, aiBox.Width - 1, aiBox.Height - 1);
            };

            _lblVerdict.Dock = DockStyle.Top;
            _lblVerdict.Height = 28;
            _lblVerdict.ForeColor = UiPaint.Gold;
            _lblVerdict.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            _lblVerdict.TextAlign = ContentAlignment.MiddleLeft;
            _lblVerdict.AutoEllipsis = true;

            _lblFooterNote.Dock = DockStyle.Bottom;
            _lblFooterNote.Height = 22;
            _lblFooterNote.ForeColor = UiPaint.TextMuted;
            _lblFooterNote.Font = new Font("Segoe UI", 8.5f, FontStyle.Italic);
            _lblFooterNote.TextAlign = ContentAlignment.MiddleLeft;
            _lblFooterNote.AutoEllipsis = true;

            _txtAnalysis.Dock = DockStyle.Fill;
            _txtAnalysis.Multiline = true;
            _txtAnalysis.ReadOnly = true;
            _txtAnalysis.ScrollBars = ScrollBars.Vertical;
            _txtAnalysis.BorderStyle = BorderStyle.None;
            _txtAnalysis.BackColor = UiPaint.Card;
            _txtAnalysis.ForeColor = UiPaint.TextMain;
            _txtAnalysis.Font = new Font("Segoe UI", 9.8f);

            aiBox.Controls.Add(_txtAnalysis);
            aiBox.Controls.Add(_lblVerdict);
            aiBox.Controls.Add(_lblFooterNote);
            root.Controls.Add(aiBox, 0, 5);
        }

        private Panel MakeMetricCard(string title, string initialVal, Color accent, Padding margin, Label valLabel)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiPaint.Card,
                Margin = margin,
                Padding = new Padding(12, 8, 12, 6)
            };
            card.Paint += (_, e) =>
            {
                using var pen = new Pen(UiPaint.CardBorder);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                using var br = new SolidBrush(accent);
                e.Graphics.FillRectangle(br, 0, 0, 4, card.Height);
            };

            var lblT = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 20,
                ForeColor = UiPaint.TextMuted,
                Font = new Font("Segoe UI Semibold", 8.2f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            valLabel.Text = initialVal;
            valLabel.Dock = DockStyle.Fill;
            valLabel.ForeColor = accent;
            valLabel.Font = new Font("Segoe UI", 14.5f, FontStyle.Bold);
            valLabel.TextAlign = ContentAlignment.MiddleLeft;

            card.Controls.Add(valLabel);
            card.Controls.Add(lblT);
            return card;
        }

        private void ConfigureStatsGrid()
        {
            _dgvStats.Dock = DockStyle.Fill;
            _dgvStats.ReadOnly = true;
            _dgvStats.AllowUserToAddRows = false;
            _dgvStats.AllowUserToDeleteRows = false;
            _dgvStats.AllowUserToResizeRows = false;
            _dgvStats.RowHeadersVisible = false;
            _dgvStats.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvStats.MultiSelect = false;
            _dgvStats.BorderStyle = BorderStyle.FixedSingle;
            _dgvStats.BackgroundColor = UiPaint.Card;
            _dgvStats.GridColor = UiPaint.CardBorder;
            _dgvStats.EnableHeadersVisualStyles = false;

            _dgvStats.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(16, 36, 82),
                ForeColor = UiPaint.Gold,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleCenter
            };
            _dgvStats.ColumnHeadersHeight = 32;
            _dgvStats.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = UiPaint.Card,
                ForeColor = UiPaint.TextMain,
                SelectionBackColor = Color.FromArgb(26, 52, 112),
                SelectionForeColor = Color.White,
                Font = new Font("Segoe UI", 9.2f),
                Alignment = DataGridViewContentAlignment.MiddleCenter
            };
            _dgvStats.RowTemplate.Height = 26;

            _dgvStats.Columns.Clear();
            _dgvStats.Columns.Add(new DataGridViewTextBoxColumn { Name = "P1", HeaderText = "Cơ thủ 1", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 34 });
            _dgvStats.Columns.Add(new DataGridViewTextBoxColumn { Name = "Metric", HeaderText = "Chỉ số (toàn bộ các giải)", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 32 });
            _dgvStats.Columns.Add(new DataGridViewTextBoxColumn { Name = "P2", HeaderText = "Cơ thủ 2", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 34 });
        }

        private void PopulateMatches(Guid? initialMatchId)
        {
            _suppressCombo = true;
            _cboMatch.Items.Clear();

            foreach (var m in _selectableMatches)
            {
                string n1 = m.Player1Id.HasValue && _players.TryGetValue(m.Player1Id.Value, out var p1) ? p1.FullName : "TBD";
                string n2 = m.Player2Id.HasValue && _players.TryGetValue(m.Player2Id.Value, out var p2) ? p2.FullName : "TBD";
                string tag = m.Status == MatchStatus.Ongoing ? " [Đang đánh]" : " [Chưa đấu]";
                string label = $"{RoundCode.Display(m.RoundName)} #{m.MatchNumber}: {n1} vs {n2}{tag}";
                _cboMatch.Items.Add(new MatchChoice(m, label));
            }

            if (_cboMatch.Items.Count > 0)
            {
                int idx = initialMatchId.HasValue
                    ? _selectableMatches.FindIndex(m => m.Id == initialMatchId.Value)
                    : 0;
                _cboMatch.SelectedIndex = idx >= 0 ? idx : 0;
            }
            _suppressCombo = false;
        }

        private async Task RunAnalyzeAsync()
        {
            if (_cboMatch.SelectedItem is not MatchChoice choice)
            {
                _lblVerdict.Text = "Không còn trận chưa đấu hoặc đang đấu để phân tích.";
                _lblStatus.Text = "— Không có trận mới";
                _txtAnalysis.Text = "AI chỉ phân tích các trận chưa đấu hoặc đang đấu (trận đã kết thúc không nằm trong danh sách).";
                _btnAnalyze.Enabled = false;
                _cboMatch.Enabled = false;
                return;
            }

            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            _btnAnalyze.Enabled = false;
            _cboMatch.Enabled = false;
            _lblStatus.Text = "⏳ Đang tổng hợp các giải & gọi AI...";
            UseWaitCursor = true;

            try
            {
                var res = await MatchAiAnalyzerService.AnalyzeMatchAsync(_tournament, choice.Match, _players, ct);
                if (IsDisposed || ct.IsCancellationRequested) return;
                RenderResult(choice.Match, res);
                _lblStatus.Text = res.UsedAi ? "✨ Đã phân tích bằng Gemini AI" : "📊 Chế độ thống kê nội bộ";
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    _lblStatus.Text = "⚠ Lỗi phân tích";
                    MessageBox.Show(this, ex.Message, "Không thể phân tích", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                if (!IsDisposed)
                {
                    _btnAnalyze.Enabled = true;
                    _cboMatch.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        private void RenderResult(MatchModel match, MatchAnalysisResult r)
        {
            string liveTxt = r.IsOngoing
                ? $" • Đang đánh: {r.CurrentScore1} - {r.CurrentScore2}"
                : (r.IsCompleted ? $" • Kết quả thực tế: {r.CurrentScore1} - {r.CurrentScore2}" : " • Chưa bắt đầu");
            _lblMatchMeta.Text = $"{RoundCode.Display(match.RoundName)} · Trận #{match.MatchNumber} · Chạm {r.RaceTo}{liveTxt}";

            _probBar.SetData(r.Player1.FullName, r.Player1WinPct, r.Player2.FullName, r.Player2WinPct);

            _lblHillHillVal.Text = $"{r.HillHillPct:0.0}% ({r.RaceTo - 1}-{r.RaceTo - 1})";
            _lblPredScoreVal.Text = r.PredictedScore;
            _lblMathRefVal.Text = $"{r.MathPlayer1WinPct:0.0}% / {100.0 - r.MathPlayer1WinPct:0.0}%";

            _dgvStats.Columns["P1"]!.HeaderText = r.Player1.FullName;
            _dgvStats.Columns["P2"]!.HeaderText = r.Player2.FullName;
            _dgvStats.Rows.Clear();

            var p1 = r.Player1;
            var p2 = r.Player2;
            _dgvStats.Rows.Add($"{p1.TournamentsPlayed} giải", "Số giải tham gia", $"{p2.TournamentsPlayed} giải");
            _dgvStats.Rows.Add($"{p1.Wins}T - {p1.Losses}B ({p1.MatchWinRate:P0})", "Thành tích trận (tất cả giải)", $"{p2.Wins}T - {p2.Losses}B ({p2.MatchWinRate:P0})");
            _dgvStats.Rows.Add($"{p1.RacksWon}-{p1.RacksLost} ({p1.RackWinRate:P0})", "Tỉ lệ thắng ván (Racks)", $"{p2.RacksWon}-{p2.RacksLost} ({p2.RackWinRate:P0})");
            _dgvStats.Rows.Add(
                p1.RecentForm.Count > 0 ? string.Join(" ", p1.RecentForm) : "Chưa có",
                "Phong độ 5 trận gần nhất",
                p2.RecentForm.Count > 0 ? string.Join(" ", p2.RecentForm) : "Chưa có");
            _dgvStats.Rows.Add(
                p1.HillHillPlayed > 0 ? $"{p1.HillHillWins}/{p1.HillHillPlayed} ({p1.HillHillWinRate:P0})" : "0 trận",
                "Bản lĩnh Hill-Hill",
                p2.HillHillPlayed > 0 ? $"{p2.HillHillWins}/{p2.HillHillPlayed} ({p2.HillHillWinRate:P0})" : "0 trận");
            _dgvStats.Rows.Add(
                $"{r.H2H.Player1Wins} thắng",
                $"Đối đầu H2H ({r.H2H.TotalMatches} trận)",
                $"{r.H2H.Player2Wins} thắng");
            _dgvStats.Rows.Add(
                $"{p1.EloRating:0} (TB đối thủ {p1.OpponentAvgElo:0})",
                "Elo động & độ khó đối thủ",
                $"{p2.EloRating:0} (TB đối thủ {p2.OpponentAvgElo:0})");
            _dgvStats.Rows.Add(
                p1.KnockoutPlayed > 0 ? $"{p1.KnockoutWins}/{p1.KnockoutPlayed} ({p1.KnockoutWinRate:P0})" : "0 trận",
                "Thành tích Knockout",
                p2.KnockoutPlayed > 0 ? $"{p2.KnockoutWins}/{p2.KnockoutPlayed} ({p2.KnockoutWinRate:P0})" : "0 trận");
            _dgvStats.Rows.Add(
                $"{p1.StreakText} ({p1.AvgRackDiff:+0.0;-0.0;0.0}/trận)",
                "Chuỗi & hiệu số ván/trận",
                $"{p2.StreakText} ({p2.AvgRackDiff:+0.0;-0.0;0.0}/trận)");
            _dgvStats.Rows.Add(
                $"{r.P1SpreadMinus15Pct:0.0}%",
                "Xác suất thắng cách biệt ≥2 ván",
                $"{r.P2SpreadMinus15Pct:0.0}%");
            _dgvStats.Rows.Add(
                r.TopScores.Count > 0
                    ? string.Join(" · ", r.TopScores.Select(s => $"{s.ScoreText} ({s.ProbabilityPct:0.0}%)"))
                    : r.PredictedScore,
                $"Tổng ván kỳ vọng: {r.ExpectedTotalRacks:0.1}",
                $"Tin cậy: {r.DataConfidenceLabel} ({r.DataConfidencePct}%)");
            _dgvStats.ClearSelection();

            _lblVerdict.Text = "🎱  " + r.VerdictTitle;

            var lines = new List<string> { r.Analysis };
            if (r.KeyFactors.Count > 0)
            {
                lines.Add("");
                lines.Add("Điểm nhấn đáng chú ý:");
                foreach (var f in r.KeyFactors)
                    lines.Add("  • " + f);
            }
            if (!string.IsNullOrWhiteSpace(r.FunTip))
            {
                lines.Add("");
                lines.Add("💬 " + r.FunTip);
            }

            _txtAnalysis.Text = string.Join(Environment.NewLine, lines);
            _txtAnalysis.SelectionStart = 0;
            _lblFooterNote.Text = r.SourceNote;
        }

        private async Task PromptApiKeyAsync()
        {
            var (curKey, curModel, _) = await MatchAiAnalyzerService.LoadConfigAsync();

            using var dlg = new Form
            {
                Text = "Cấu hình Gemini AI dùng chung toàn hệ thống",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(560, 360),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UiPaint.Bg,
                ForeColor = UiPaint.TextMain,
                Font = Font
            };

            var lbl1 = new Label
            {
                Text = "Gemini API Key (Admin lưu 1 lần → tất cả tài khoản đều dùng được):",
                Location = new Point(20, 16),
                AutoSize = true,
                ForeColor = UiPaint.Gold
            };
            var txtKey = new TextBox
            {
                Location = new Point(20, 42),
                Width = 520,
                BackColor = Color.FromArgb(14, 34, 82),
                ForeColor = Color.White,
                UseSystemPasswordChar = true,
                Text = curKey
            };

            var lbl2 = new Label
            {
                Text = "Model Gemini:",
                Location = new Point(20, 80),
                AutoSize = true,
                ForeColor = UiPaint.TextMuted
            };
            var cboModel = new ComboBox
            {
                Location = new Point(20, 104),
                Width = 330,
                DropDownStyle = ComboBoxStyle.DropDown,
                BackColor = Color.FromArgb(14, 34, 82),
                ForeColor = Color.White
            };
            cboModel.Items.AddRange(new object[]
{
    "gemini-3.5-flash",
    "gemini-3.1-flash-lite",
    "gemini-3.5-flash-lite",
    "gemini-3-flash-preview",
    "gemini-3.1-flash-lite-preview",
    "gemini-flash-lite-latest"
});
            cboModel.Text = curModel;

            var btnTest = new Button { Text = "⚡ Kiểm tra kết nối", Size = new Size(176, 30), Location = new Point(364, 102) };
            StyleButton(btnTest, Color.FromArgb(30, 64, 130), UiPaint.Gold);

            var txtTestResult = new TextBox
            {
                Location = new Point(20, 146),
                Size = new Size(520, 142),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(10, 22, 52),
                ForeColor = UiPaint.TextMuted,
                Font = new Font("Consolas", 8.8f),
                Text = "Bấm \"Kiểm tra kết nối\" để xem log chi tiết DNS → GET /models → POST."
            };

            var btnSave = new Button { Text = "Lưu dùng chung", Size = new Size(146, 34), Location = new Point(394, 306) };
            StyleButton(btnSave, UiPaint.Gold, Color.Black);

            var btnCancel = new Button { Text = "Hủy", Size = new Size(88, 34), Location = new Point(298, 306) };
            StyleButton(btnCancel, UiPaint.CardBorder, UiPaint.TextMain);
            btnCancel.Click += (_, _) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

            using var testCts = new CancellationTokenSource();
            dlg.FormClosing += (_, _) => testCts.Cancel();

            btnTest.Click += async (_, _) =>
            {
                btnTest.Enabled = false;
                btnSave.Enabled = false;
                txtTestResult.ForeColor = UiPaint.Gold;
                txtTestResult.Text = "⏳ Đang chẩn đoán DNS → GET /models → POST...";

                var res = await MatchAiAnalyzerService.TestConnectionAsync(txtKey.Text, cboModel.Text, testCts.Token);
                if (dlg.IsDisposed) return;

                if (res.AvailableModels.Count > 0)
                {
                    cboModel.Items.Clear();
                    foreach (var m in res.AvailableModels) cboModel.Items.Add(m);
                }
                if (!string.IsNullOrWhiteSpace(res.WorkingModel))
                    cboModel.Text = res.WorkingModel;

                txtTestResult.ForeColor = res.Ok ? Color.FromArgb(110, 231, 183) : Color.FromArgb(248, 113, 113);
                txtTestResult.Text = res.Message;

                btnTest.Enabled = true;
                btnSave.Enabled = true;
            };

            btnSave.Click += async (_, _) =>
            {
                btnSave.Enabled = false;
                btnCancel.Enabled = false;
                btnTest.Enabled = false;
                var (savedShared, msg) = await MatchAiAnalyzerService.SaveConfigAsync(txtKey.Text, cboModel.Text);
                if (!dlg.IsDisposed)
                {
                    MessageBox.Show(dlg, msg, savedShared ? "Đã lưu" : "Lưu ý",
                        MessageBoxButtons.OK, savedShared ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
            };

            dlg.Controls.AddRange(new Control[] { lbl1, txtKey, lbl2, cboModel, btnTest, txtTestResult, btnCancel, btnSave });
            dlg.AcceptButton = btnSave;
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog(this) == DialogResult.OK)
                await RunAnalyzeAsync();
        }

        private static void StyleButton(Button b, Color bg, Color fg)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = bg;
            b.ForeColor = fg;
            b.Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
        }

        // Control vẽ thanh tỉ lệ thắng P1 vs P2 trực quan
        private sealed class WinProbBar : Control
        {
            private string _p1 = "Cơ thủ 1", _p2 = "Cơ thủ 2";
            private double _pct1 = 50, _pct2 = 50;

            public WinProbBar()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = UiPaint.Card;
            }

            public void SetData(string p1, double pct1, string p2, double pct2)
            {
                _p1 = p1;
                _p2 = p2;
                _pct1 = Math.Clamp(pct1, 1, 99);
                _pct2 = Math.Clamp(pct2, 1, 99);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var outer = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var bg = new SolidBrush(UiPaint.Card))
                    g.FillRectangle(bg, outer);
                using (var pen = new Pen(UiPaint.CardBorder))
                    g.DrawRectangle(pen, outer);

                int pad = 16;
                var nameFont = new Font("Segoe UI", 10.5f, FontStyle.Bold);
                var pctFont = new Font("Segoe UI", 13.5f, FontStyle.Bold);

                var leftNameRect = new Rectangle(pad, 10, Width / 2 - pad - 10, 26);
                var rightNameRect = new Rectangle(Width / 2 + 10, 10, Width / 2 - pad - 10, 26);

                TextRenderer.DrawText(g, _p1, nameFont, leftNameRect, Color.FromArgb(96, 165, 250),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, _p2, nameFont, rightNameRect, Color.FromArgb(248, 113, 113),
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                var leftPctRect = new Rectangle(pad, 36, 130, 26);
                var rightPctRect = new Rectangle(Width - pad - 130, 36, 130, 26);
                TextRenderer.DrawText(g, $"{_pct1:0.0}%", pctFont, leftPctRect, Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, $"{_pct2:0.0}%", pctFont, rightPctRect, Color.White, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

                var centerTitle = new Rectangle(Width / 2 - 90, 38, 180, 22);
                TextRenderer.DrawText(g, "TỈ LỆ CHIẾN THẮNG", new Font("Segoe UI Semibold", 8.2f, FontStyle.Bold),
                    centerTitle, UiPaint.Gold, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                // Thanh progress chia 2 màu
                int barW = Math.Max(40, Width - pad * 2);
                var barRect = new Rectangle(pad, 68, barW, 20);
                int splitX = barRect.Left + (int)Math.Round(barRect.Width * (_pct1 / 100.0));

                var rLeft = new Rectangle(barRect.Left, barRect.Top, Math.Max(4, splitX - barRect.Left), barRect.Height);
                var rRight = new Rectangle(rLeft.Right, barRect.Top, Math.Max(4, barRect.Right - rLeft.Right), barRect.Height);

                using (var b1 = new LinearGradientBrush(barRect, Color.FromArgb(37, 99, 235), Color.FromArgb(56, 189, 248), 0f))
                    g.FillRectangle(b1, rLeft);
                using (var b2 = new LinearGradientBrush(barRect, Color.FromArgb(244, 63, 94), Color.FromArgb(220, 38, 38), 0f))
                    g.FillRectangle(b2, rRight);

                // Vạch chia 50%
                int midX = barRect.Left + barRect.Width / 2;
                using var midPen = new Pen(Color.FromArgb(160, 255, 255, 255), 1.5f) { DashStyle = DashStyle.Dot };
                g.DrawLine(midPen, midX, barRect.Top - 2, midX, barRect.Bottom + 2);

                nameFont.Dispose();
                pctFont.Dispose();
            }
        }
    }
}