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
        private readonly Button _btnReload, _btnAuto, _btnDraw, _btnSchedule;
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
            bar.Controls.AddRange(new Control[] { _cbo, _btnReload, _btnAuto, _btnDraw, _btnSchedule });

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

        // Hộp thoại thao tác cho đúng một trận (tái sử dụng MatchBoard)
        private async void OpenMatch(MatchModel match)
        {
            if (_tournament == null || TournamentService.IsBye(match)) return;
            if (!AuthSession.CanUpdateMatchScore) return;
            bool wasCompleted = _tournament.Status == TournamentStatus.Completed;

            using var dlg = new Form
            {
                Text = $"{RoundCode.Display(match.RoundName)} · Trận #{match.MatchNumber}",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(860, 200),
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
                (matchId, s1, s2) => Run(() => TournamentService.UpdateMatchResultAsync(matchId, s1, s2)));
            dlg.Controls.Add(board);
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