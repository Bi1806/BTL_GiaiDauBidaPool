using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    // ==========================================
    // TRANG BRACKET: sơ đồ loại trực tiếp. Bấm vào một trận để gán bàn / nhập tỉ số.
    // Chạy được cả khi nhúng trong MainForm và khi mở dạng cửa sổ riêng.
    // ==========================================
    public partial class BracketForm : Form
    {
        private sealed class TournamentItem
        {
            public TournamentModel Model { get; }
            public TournamentItem(TournamentModel m) { Model = m; }
            public override string ToString() => Model.Title;
        }

        private readonly ComboBox _cbo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 340, FlatStyle = FlatStyle.Flat };
        private readonly BracketPanel _bracket = new() { Dock = DockStyle.Fill };
        private readonly Label _lblInfo = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly Button _btnReload, _btnAuto, _btnDraw, _btnSchedule, _btnAi;
        private readonly TableLayoutPanel _root = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };

        private TournamentModel? _tournament;
        private List<MatchModel> _matches = new();
        private Dictionary<Guid, PlayerModel> _players = new();
        private List<TournamentTable> _tables = new();
        private Guid? _requestedId;
        private bool _busy, _binding, _loadedOnce;

        public BracketForm()
        {
            Text = "BRACKET - SƠ ĐỒ THI ĐẤU";
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 9.5f);
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1200, 720);

            // ----- tiêu đề: cúp + bi số 8 -----
            var header = new BufferedPanel { Dock = DockStyle.Fill, BackColor = UiPaint.Bg };
            header.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float u = header.Height / 56f; // co giãn theo DPI
                UiPaint.DrawIcon(g, IconKind.Trophy, new RectangleF(4 * u, 8 * u, 40 * u, 40 * u), UiPaint.Gold);
                using var font = new Font("Segoe UI", 18f, FontStyle.Bold);
                TextRenderer.DrawText(g, "SƠ ĐỒ THI ĐẤU", font, new Point((int)(54 * u), (int)(10 * u)), UiPaint.Gold);
                UiPaint.DrawBall(g, new RectangleF(header.Width - 52 * u, 6 * u, 44 * u, 44 * u), 8);
            };
            header.Resize += (s, e) => header.Invalidate();

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
            _cbo.BackColor = Color.FromArgb(14, 34, 82);
            _cbo.ForeColor = Color.White;
            _cbo.Margin = new Padding(0, 6, 12, 0);

            _btnReload = MakeButton("⟳  Tải lại", 100);
            _btnAuto = MakeButton("🎱  Xếp bàn tự động", 170);
            _btnDraw = MakeButton("🎲  Bốc thăm", 130);
            _btnSchedule = MakeButton("📅  Lịch thi đấu", 140);
            _btnAi = MakeButton("🤖  AI Phân tích", 150);
            _btnAi.BackColor = Color.FromArgb(58, 44, 18);
            bar.Controls.AddRange(new Control[] { _cbo, _btnReload, _btnAuto, _btnDraw, _btnSchedule, _btnAi });

            _root.Padding = new Padding(20, 12, 20, 12);
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56 * DeviceDpi / 96));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46 * DeviceDpi / 96));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30 * DeviceDpi / 96));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _root.Controls.Add(header, 0, 0);
            _root.Controls.Add(bar, 0, 1);
            _root.Controls.Add(_lblInfo, 0, 2);
            _root.Controls.Add(_bracket, 0, 3);
            Controls.Add(_root);

            _cbo.SelectedIndexChanged += async (s, e) =>
            {
                if (!_binding) await RunAsync(ReloadSelectedAsync);
            };
            _btnReload.Click += async (s, e) => await RunAsync(LoadAllAsync);
            _btnAuto.Click += async (s, e) =>
            {
                if (!AuthSession.EnsurePermission(AuthSession.CanUpdateMatchScore, "xếp bàn tự động", this)) return;
                await RunAsync(async () =>
                {
                    var r = await TournamentService.AutoAssignTablesAsync(_tournament!.Id);
                    await ReloadSelectedAsync();
                    _lblInfo.Text = $"Đã xếp {r.Assigned} trận lên bàn, còn {r.Waiting} trận chờ.";
                });
            };
            _btnDraw.Click += (s, e) =>
            {
                if (_tournament != null && TopLevelControl is MainForm main) main.OpenDraw(_tournament.Id);
            };
            _btnSchedule.Click += (s, e) =>
            {
                if (_tournament != null && TopLevelControl is MainForm main) main.OpenSchedule(_tournament.Id);
            };
            _btnAi.Click += (s, e) => OpenAiAnalysis(null);
            _bracket.MatchClicked += OpenMatch;

            Load += async (s, e) =>
            {
                ApplyPermissions();
                await RunAsync(LoadAllAsync);
                _loadedOnce = true;
            };
            VisibleChanged += async (s, e) =>
            {
                if (Visible) ApplyPermissions();
                if (Visible && _loadedOnce) await RunAsync(LoadAllAsync);
            };
        }

        public void RequestTournament(Guid id) => _requestedId = id;

        private void ApplyPermissions()
        {
            _btnAuto.Visible = AuthSession.CanUpdateMatchScore;
            _btnDraw.Visible = !TopLevel && AuthSession.CanManageDraw;
            _btnSchedule.Visible = !TopLevel && AuthSession.CanViewSchedule;
        }

        private static Button MakeButton(string text, int width)
        {
            var b = new Button
            {
                Text = text,
                MinimumSize = new Size(width, 34),
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(22, 50, 118),
                ForeColor = UiPaint.Gold,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 3, 8, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private async Task RunAsync(Func<Task> action)
        {
            if (_busy) return;
            _busy = true;
            UseWaitCursor = true;
            _root.Enabled = false;
            try
            {
                await SupabaseClient.InitializeAsync();
                await action();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Không thực hiện được", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                UseWaitCursor = false;
                _root.Enabled = true;
            }
        }

        private async Task LoadAllAsync()
        {
            var res = await SupabaseClient.Instance.From<TournamentModel>().Get();
            var list = res.Models
                .Where(t => t.Status != TournamentStatus.Cancelled)
                .OrderBy(t => t.Status == TournamentStatus.Ongoing ? 0 : t.Status == TournamentStatus.Draft ? 1 : 2)
                .ThenByDescending(t => t.StartDate)
                .ToList();

            Guid? keep = _requestedId ?? (_cbo.SelectedItem as TournamentItem)?.Model.Id;
            _requestedId = null;

            _binding = true;
            _cbo.Items.Clear();
            foreach (var t in list) _cbo.Items.Add(new TournamentItem(t));
            int idx = keep.HasValue ? list.FindIndex(t => t.Id == keep.Value) : -1;
            _cbo.SelectedIndex = idx >= 0 ? idx : list.Count > 0 ? 0 : -1;
            _binding = false;

            await ReloadSelectedAsync();
        }

        private async Task ReloadSelectedAsync()
        {
            var db = SupabaseClient.Instance;
            var selected = (_cbo.SelectedItem as TournamentItem)?.Model;

            _tournament = selected == null ? null : await TournamentService.GetTournamentAsync(selected.Id);
            _matches = selected == null ? new() : await TournamentService.GetMatchesAsync(selected.Id);
            _players = (await db.From<PlayerModel>().Get()).Models.ToDictionary(p => p.Id);
            _tables = (await db.From<TournamentTable>().Get()).Models
                .OrderBy(t => t.SortOrder).ThenBy(t => t.TableName).ToList();

            var knockout = _matches.Where(m => RoundCode.IsKnockout(m.RoundName)).ToList();
            _bracket.SetData(knockout, _players, _tables.ToDictionary(t => t.Id, t => t.TableName));

            _btnAuto.Enabled = knockout.Count > 0 && _tournament?.Status == TournamentStatus.Ongoing;
            _btnDraw.Enabled = _btnSchedule.Enabled = _tournament != null;
            _btnAi.Enabled = _tournament != null &&
                _matches.Any(m => !TournamentService.IsBye(m) && m.Player1Id.HasValue && m.Player2Id.HasValue);

            if (_tournament == null)
                _lblInfo.Text = "Chưa có giải đấu nào.";
            else if (knockout.Count == 0)
                _lblInfo.Text = "Giải này chưa có nhánh đấu.";
            else if (_tournament.Status != TournamentStatus.Ongoing)
                _lblInfo.Text = _tournament.Status == TournamentStatus.Completed
                    ? "Giải đã kết thúc."
                    : "Giải chưa diễn ra nên chưa nhập được kết quả.";
            else
            {
                var real = knockout.Where(m => !TournamentService.IsBye(m)).ToList();
                _lblInfo.Text = AuthSession.CanUpdateMatchScore
                    ? $"Đã xong {real.Count(m => m.Status == MatchStatus.Completed)}/{real.Count} trận  ·  Bấm vào một trận để gán bàn hoặc nhập tỉ số."
                    : $"Đã xong {real.Count(m => m.Status == MatchStatus.Completed)}/{real.Count} trận  ·  Chế độ chỉ xem ({AuthSession.RoleDisplayName}).";
            }
        }

        private void OpenAiAnalysis(Guid? initialMatchId)
        {
            if (_tournament == null) return;
            bool hasAny = _matches.Any(m => !TournamentService.IsBye(m) && m.Player1Id.HasValue && m.Player2Id.HasValue);
            if (!hasAny)
            {
                MessageBox.Show("Chưa có trận đấu nào đủ 2 cơ thủ để phân tích.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new MatchAiAnalysisDialog(_tournament, _matches, _players, initialMatchId);
            dlg.ShowDialog(this.FindForm() ?? this);
        }

        // Hộp thoại thao tác cho đúng một trận (tái sử dụng MatchBoard + nút AI Phân tích)
        // Hộp thoại thao tác cho đúng một trận (MatchBoard + thanh tỉ lệ cơ bản + nút AI chuyên sâu)
        private async void OpenMatch(MatchModel match)
        {
            if (_tournament == null || TournamentService.IsBye(match)) return;

            bool hasBothPlayers = match.Player1Id.HasValue && match.Player2Id.HasValue;
            bool canAnalyze = hasBothPlayers &&
                              (match.Status == MatchStatus.Pending || match.Status == MatchStatus.Ongoing);

            // Chế độ chỉ xem: chỉ mở AI cho trận chưa đấu hoặc đang đấu
            if (!AuthSession.CanUpdateMatchScore)
            {
                if (canAnalyze) OpenAiAnalysis(match.Id);
                else if (hasBothPlayers)
                    MessageBox.Show(this, "Trận đấu đã kết thúc — chỉ phân tích trận chưa đấu hoặc đang đấu.",
                        "Không khả dụng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool wasCompleted = _tournament.Status == TournamentStatus.Completed;

            using var dlg = new Form
            {
                Text = $"{RoundCode.Display(match.RoundName)} · Trận #{match.MatchNumber}",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(860, canAnalyze ? 328 : (hasBothPlayers ? 248 : 200)),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UiTheme.DarkBg,
                ForeColor = Color.White,
                Font = Font
            };

            async Task Run(Func<Task> action)
            {
                dlg.Enabled = false;
                try
                {
                    await action();
                    dlg.DialogResult = DialogResult.OK;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(dlg, ex.Message, "Không thực hiện được", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                finally
                {
                    dlg.Enabled = true;
                }
            }

            var board = new MatchBoard(
                (matchId, tableId) => Run(() => TournamentService.AssignTableAsync(matchId, tableId)),
                (matchId, s1, s2) => Run(async () =>
                {
                    await TournamentService.UpdateMatchResultAsync(matchId, s1, s2);
                    MatchAiAnalyzerService.InvalidateCache();
                }));
            board.Dock = DockStyle.Fill;

            // Fill thêm trước, Bottom thêm sau để không bị đè
            dlg.Controls.Add(board);

            using var previewCts = new CancellationTokenSource();
            dlg.FormClosing += (_, _) => previewCts.Cancel();

            if (canAnalyze)
            {
                QuickWinPreview? preview = null;
                bool loadFailed = false;

                var probStrip = new BufferedPanel
                {
                    Dock = DockStyle.Bottom,
                    Height = 76,
                    BackColor = Color.FromArgb(12, 26, 58),
                    Cursor = Cursors.Hand
                };

                probStrip.Paint += (_, e) =>
                {
                    var g = e.Graphics;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    int w = probStrip.Width;
                    int h = probStrip.Height;
                    const int padX = 16;

                    using var borderPen = new Pen(Color.FromArgb(40, 68, 126));
                    g.DrawLine(borderPen, 0, 0, w, 0);
                    g.DrawLine(borderPen, 0, h - 1, w, h - 1);

                    using var fontName = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);
                    using var fontSub = new Font("Segoe UI", 8.3f);
                    using var fontMid = new Font("Segoe UI Semibold", 8f, FontStyle.Bold);

                    var blueColor = Color.FromArgb(96, 165, 250);
                    var redColor = Color.FromArgb(248, 113, 113);

                    if (preview == null)
                    {
                        string msg = loadFailed
                            ? "Không tính được tỉ lệ cơ bản — bấm AI Phân tích kèo để thử lại."
                            : "⏳  Đang tính tỉ lệ chiến thắng cơ bản...";
                        TextRenderer.DrawText(g, msg, fontSub,
                            new Rectangle(padX, 0, w - padX * 2, h),
                            loadFailed ? redColor : UiPaint.Gold,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        return;
                    }

                    // Hàng 1: tên + % hai bên, nhãn ở giữa
                    string leftTxt = $"{preview.Player1Name}   {preview.Player1WinPct:0.0}%";
                    string rightTxt = $"{preview.Player2WinPct:0.0}%   {preview.Player2Name}";
                    string midTxt = $"TỈ LỆ CƠ BẢN · CHẠM {preview.RaceTo}";

                    int midW = 200;
                    int sideW = Math.Max(80, (w - padX * 2 - midW) / 2);

                    TextRenderer.DrawText(g, leftTxt, fontName,
                        new Rectangle(padX, 9, sideW, 22), blueColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    TextRenderer.DrawText(g, midTxt, fontMid,
                        new Rectangle((w - midW) / 2, 10, midW, 20), UiPaint.Gold,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                    TextRenderer.DrawText(g, rightTxt, fontName,
                        new Rectangle(w - padX - sideW, 9, sideW, 22), redColor,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    // Hàng 2: thanh tỉ lệ xanh vs đỏ
                    int barY = 34;
                    int barH = 12;
                    int barW = Math.Max(40, w - padX * 2);
                    double ratio = Math.Clamp(preview.Player1WinPct / 100.0, 0.03, 0.97);
                    int blueW = (int)Math.Round(barW * ratio);

                    using (var blueBrush = new SolidBrush(Color.FromArgb(46, 134, 255)))
                        g.FillRectangle(blueBrush, padX, barY, blueW, barH);
                    using (var redBrush = new SolidBrush(Color.FromArgb(232, 65, 78)))
                        g.FillRectangle(redBrush, padX + blueW, barY, barW - blueW, barH);
                    using (var midPen = new Pen(Color.FromArgb(180, 255, 255, 255), 1f))
                        g.DrawLine(midPen, padX + barW / 2, barY - 2, padX + barW / 2, barY + barH + 2);

                    // Hàng 3: thông số ngắn & gợi ý bấm AI chuyên sâu
                    string hintTxt = "Bấm để xem Elo & AI phân tích chuyên sâu →";
                    var hintFlags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter
                                  | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                    int hintW = TextRenderer.MeasureText(g, hintTxt, fontSub, Size.Empty, hintFlags).Width + 8;
                    int leftBriefW = Math.Max(40, barW - hintW - 12);

                    string brief = $"{preview.Player1Brief}  ·  Hill-Hill {preview.HillHillPct:0.0}%  ·  {preview.H2HBrief}  ·  {preview.Player2Brief}";
                    TextRenderer.DrawText(g, brief, fontSub,
                        new Rectangle(padX, 51, leftBriefW, 20), UiPaint.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    TextRenderer.DrawText(g, hintTxt, fontSub,
                        new Rectangle(w - padX - hintW, 51, hintW, 20), UiPaint.Gold,
                        hintFlags);
                };

                probStrip.Click += (_, _) => OpenAiAnalysis(match.Id);

                var footer = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 48,
                    BackColor = UiPaint.Bg,
                    Padding = new Padding(12, 7, 12, 7)
                };
                var btnAiMatch = MakeButton("🤖  AI Phân tích kèo && tỉ lệ Hill-Hill", 270);
                btnAiMatch.BackColor = Color.FromArgb(58, 44, 18);
                btnAiMatch.Dock = DockStyle.Right;
                btnAiMatch.Click += (_, _) => OpenAiAnalysis(match.Id);
                footer.Controls.Add(btnAiMatch);

                dlg.Controls.Add(probStrip);
                dlg.Controls.Add(footer);

                var curTour = _tournament;
                var curPlayers = _players;
                dlg.Shown += async (_, _) =>
                {
                    try
                    {
                        var res = await MatchAiAnalyzerService.ComputeQuickPreviewAsync(
                            curTour, match, curPlayers, previewCts.Token);
                        if (dlg.IsDisposed || previewCts.IsCancellationRequested) return;
                        preview = res;
                        probStrip.Invalidate();
                    }
                    catch (OperationCanceledException) { }
                    catch
                    {
                        if (dlg.IsDisposed || previewCts.IsCancellationRequested) return;
                        loadFailed = true;
                        probStrip.Invalidate();
                    }
                };
            }
            else if (hasBothPlayers)
            {
                var footer = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 48,
                    BackColor = UiPaint.Bg,
                    Padding = new Padding(12, 7, 12, 7)
                };
                var lblClosed = new Label
                {
                    Text = "Trận đã kết thúc — AI chỉ phân tích trận chưa đấu hoặc đang đấu.",
                    Dock = DockStyle.Fill,
                    ForeColor = UiPaint.TextMuted,
                    Font = new Font("Segoe UI", 9f, FontStyle.Italic),
                    TextAlign = ContentAlignment.MiddleLeft
                };
                var btnDisabled = MakeButton("🤖  Chỉ phân tích trận mới", 230);
                btnDisabled.Enabled = false;
                btnDisabled.BackColor = Color.FromArgb(38, 42, 54);
                btnDisabled.ForeColor = UiPaint.TextMuted;
                btnDisabled.Dock = DockStyle.Right;
                footer.Controls.Add(lblClosed);
                footer.Controls.Add(btnDisabled);
                dlg.Controls.Add(footer);
            }

            board.SetData(new List<MatchModel> { match }, _players, new Dictionary<Guid, string>(), _tables,
                _tournament.Status == TournamentStatus.Ongoing,
                TournamentService.RaceFor(_tournament));

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            await RunAsync(ReloadSelectedAsync);

            if (!wasCompleted && _tournament?.Status == TournamentStatus.Completed)
            {
                var final = _matches.FirstOrDefault(m => m.RoundName == RoundCode.Knockout(2));
                if (final?.WinnerId != null && _players.TryGetValue(final.WinnerId.Value, out var p))
                    MessageBox.Show($"🏆 Nhà vô địch: {p.FullName}", "Chúc mừng",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}