using PoolTournament.Models;
using PoolTournament.Forms;
using PoolTournament.Services;

namespace PoolTournament
{
    // ==========================================
    // THEME + HELPER DÙNG CHUNG
    // ==========================================
    internal static class UiTheme
    {
        public static readonly Color Gold = Color.FromArgb(255, 193, 7);
        public static readonly Color DarkBg = Color.FromArgb(10, 10, 10);
        public static readonly Color PanelBg = Color.FromArgb(20, 20, 20);
        public static readonly Color InputBg = Color.FromArgb(30, 30, 30);
        public static readonly Color Muted = Color.FromArgb(180, 180, 180);
        public static readonly Color Danger = Color.FromArgb(160, 40, 40);
        public static readonly Color Ok = Color.FromArgb(76, 175, 80);
        public static readonly Color Warn = Color.FromArgb(255, 152, 0);

        public static Button MakeButton(string text, int w, int h, Color back, Color fore, bool dimWhenDisabled = true)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Margin = new Padding(0, 0, 10, 0)
            };
            b.FlatAppearance.BorderSize = 0;

            if (dimWhenDisabled)
            {
                b.EnabledChanged += (s, e) =>
                {
                    b.BackColor = b.Enabled ? back : Color.FromArgb(38, 38, 38);
                    b.ForeColor = b.Enabled ? fore : Color.FromArgb(110, 110, 110);
                };
            }

            return b;
        }

        public static Label MakeLabel(string text, float size = 10f, bool bold = false, Color? color = null)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                ForeColor = color ?? Color.White,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular)
            };
        }

        public static NumericUpDown MakeNumber(int min, int max, int value, int width = 70)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Clamp(value, min, max),
                Width = width,
                BackColor = InputBg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.5f),
                TextAlign = HorizontalAlignment.Center,
                Margin = new Padding(0, 3, 10, 0)
            };
        }

        public static void StyleGrid(DataGridView g)
        {
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.MultiSelect = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.RowHeadersVisible = false;
            g.BackgroundColor = PanelBg;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = Color.FromArgb(50, 50, 50);
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 34;
            g.RowTemplate.Height = 30;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            g.ColumnHeadersDefaultCellStyle.BackColor = Gold;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.Black;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Gold;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.Black;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10, FontStyle.Bold);

            g.DefaultCellStyle.BackColor = PanelBg;
            g.DefaultCellStyle.ForeColor = Color.White;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(70, 55, 0);
            g.DefaultCellStyle.SelectionForeColor = Gold;
            g.DefaultCellStyle.Font = new Font("Segoe UI", 10);

            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(26, 26, 26);
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(70, 55, 0);
            g.AlternatingRowsDefaultCellStyle.SelectionForeColor = Gold;
        }

        public static DataGridViewTextBoxColumn Col(string name, string header, float weight, bool center = false)
        {
            var c = new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (center) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            return c;
        }
    }

    // ==========================================
    // BẢNG TRẬN ĐẤU + THAO TÁC (GÁN BÀN, NHẬP TỈ SỐ)
    // Dùng chung cho tab Loại trực tiếp và trang Bracket
    // ==========================================
    internal sealed class MatchBoard : Panel
    {
        private sealed class TableItem
        {
            public Guid Id { get; }
            public string Text { get; }
            public TableItem(Guid id, string text) { Id = id; Text = text; }
            public override string ToString() => Text;
        }

        private static readonly Font BoldFont = new("Segoe UI", 10f, FontStyle.Bold);

        // Khi mở từ trang Lịch thi đấu: dùng tông Midnight Navy & font Segoe UI giống ScheduleForm
        private readonly bool _midnight;
        private readonly Color _cBg, _cPanel, _cInput, _cGold, _cMuted, _cText, _cOk, _cWarn, _cGrid, _cAlt, _cSel;
        private readonly Font _titleFont, _labelFont, _inputFont;

        private readonly DataGridView _grid = new();
        private readonly Label _lblMatch;
        private readonly ComboBox _cboTable;
        private readonly Button _btnAssign;
        private readonly Button _btnSave;
        private readonly NumericUpDown _nud1;
        private readonly NumericUpDown _nud2;
        private int _race = 9;   // race theo loại bi của giải (đặt qua SetData)

        private readonly Func<Guid, Guid, Task> _onAssign;
        private readonly Func<Guid, int, int, Task> _onResult;

        private List<MatchModel> _matches = new();
        private Dictionary<Guid, PlayerModel> _players = new();
        private Dictionary<Guid, string> _groupNames = new();
        private List<TournamentTable> _tables = new();
        private bool _canEdit;
        private bool _binding;

        public MatchBoard(Func<Guid, Guid, Task> onAssign, Func<Guid, int, int, Task> onResult, bool midnightTheme = false)
        {
            _onAssign = onAssign;
            _onResult = onResult;
            _midnight = midnightTheme;

            _cBg = midnightTheme ? Color.FromArgb(6, 13, 36) : UiTheme.DarkBg;
            _cPanel = midnightTheme ? Color.FromArgb(11, 26, 64) : UiTheme.PanelBg;
            _cInput = midnightTheme ? Color.FromArgb(13, 27, 62) : UiTheme.InputBg;
            _cGold = midnightTheme ? Color.FromArgb(244, 196, 72) : UiTheme.Gold;
            _cMuted = midnightTheme ? Color.FromArgb(138, 160, 204) : UiTheme.Muted;
            _cText = midnightTheme ? Color.FromArgb(240, 246, 255) : Color.White;
            _cOk = midnightTheme ? Color.FromArgb(74, 222, 128) : UiTheme.Ok;
            _cWarn = midnightTheme ? Color.FromArgb(251, 191, 36) : UiTheme.Warn;
            _cGrid = midnightTheme ? Color.FromArgb(22, 46, 100) : Color.FromArgb(50, 50, 50);
            _cAlt = midnightTheme ? Color.FromArgb(14, 31, 74) : Color.FromArgb(26, 26, 26);
            _cSel = midnightTheme ? Color.FromArgb(37, 99, 235) : Color.FromArgb(70, 55, 0);
            _titleFont = new Font("Segoe UI", midnightTheme ? 10f : 11f, FontStyle.Bold);
            _labelFont = new Font("Segoe UI", midnightTheme ? 9.5f : 10f);
            _inputFont = new Font("Segoe UI", midnightTheme ? 9.5f : 10f);

            Dock = DockStyle.Fill;
            BackColor = _cBg;

            // ---------- lưới ----------
            _grid.Dock = DockStyle.Fill;
            UiTheme.StyleGrid(_grid);
            if (midnightTheme)
            {
                _grid.BackgroundColor = _cPanel;
                _grid.GridColor = _cGrid;
                _grid.ColumnHeadersHeight = 34;
                _grid.RowTemplate.Height = 32;
                _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(16, 36, 86);
                _grid.ColumnHeadersDefaultCellStyle.ForeColor = _cGold;
                _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(16, 36, 86);
                _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = _cGold;
                _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold);
                _grid.DefaultCellStyle.BackColor = _cPanel;
                _grid.DefaultCellStyle.ForeColor = _cText;
                _grid.DefaultCellStyle.SelectionBackColor = _cSel;
                _grid.DefaultCellStyle.SelectionForeColor = Color.White;
                _grid.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
                _grid.AlternatingRowsDefaultCellStyle.BackColor = _cAlt;
                _grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = _cSel;
                _grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = Color.White;
            }
            _grid.Columns.Add(UiTheme.Col("No", "#", 6, true));
            _grid.Columns.Add(UiTheme.Col("Round", "Vòng", 16));
            _grid.Columns.Add(UiTheme.Col("P1", "Cơ thủ 1", 24));
            _grid.Columns.Add(UiTheme.Col("Score", "Tỉ số", 10, true));
            _grid.Columns.Add(UiTheme.Col("P2", "Cơ thủ 2", 24));
            _grid.Columns.Add(UiTheme.Col("Table", "Bàn", 12, true));
            _grid.Columns.Add(UiTheme.Col("Status", "Trạng thái", 12, true));
            _grid.SelectionChanged += (s, e) => { if (!_binding) UpdateActions(); };

            // ---------- thanh thao tác ----------
            var bar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 96,
                BackColor = _cPanel,
                Padding = new Padding(14, 10, 14, 8)
            };

            _lblMatch = UiTheme.MakeLabel("Chọn một trận để thao tác", midnightTheme ? 9.5f : 11f, true, _cGold);
            _lblMatch.Font = _titleFont;
            _lblMatch.Location = new Point(14, 10);

            var row = new FlowLayoutPanel
            {
                Location = new Point(14, 46),
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight
            };

            var lblTable = UiTheme.MakeLabel("Bàn:", midnightTheme ? 9.5f : 10f, false, _cMuted);
            lblTable.Font = _labelFont;
            lblTable.Margin = new Padding(0, 7, 6, 0);

            _cboTable = new ComboBox
            {
                Width = 190,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = _cInput,
                ForeColor = _cText,
                Font = _inputFont,
                Margin = new Padding(0, 3, 10, 0)
            };
            _cboTable.SelectedIndexChanged += (s, e) => UpdateAssignEnabled();

            Color assignBg = midnightTheme ? Color.FromArgb(37, 99, 235) : UiTheme.InputBg;
            Color assignFg = midnightTheme ? Color.White : UiTheme.Gold;
            Color saveBg = midnightTheme ? Color.FromArgb(22, 105, 52) : UiTheme.Gold;
            Color saveFg = midnightTheme ? Color.White : Color.Black;

            _btnAssign = UiTheme.MakeButton("GÁN BÀN", 100, 32, assignBg, assignFg);
            _btnAssign.Margin = new Padding(0, 0, 30, 0);
            _btnAssign.Click += async (s, e) => await AssignAsync();

            var lblScore = UiTheme.MakeLabel("Tỉ số:", midnightTheme ? 9.5f : 10f, false, _cMuted);
            lblScore.Font = _labelFont;
            lblScore.Margin = new Padding(0, 7, 6, 0);

            _nud1 = UiTheme.MakeNumber(0, _race, 0, 60);
            _nud1.BackColor = _cInput;
            _nud1.ForeColor = _cText;
            _nud1.Font = _inputFont;
            var dash = UiTheme.MakeLabel("-", 12f, true, _cText);
            dash.Margin = new Padding(0, 5, 10, 0);
            _nud2 = UiTheme.MakeNumber(0, _race, 0, 60);
            _nud2.BackColor = _cInput;
            _nud2.ForeColor = _cText;
            _nud2.Font = _inputFont;

            _btnSave = UiTheme.MakeButton("LƯU KẾT QUẢ", 140, 32, saveBg, saveFg);
            _btnSave.Click += async (s, e) => await SaveAsync();

            if (midnightTheme)
            {
                foreach (var (b, bg, fg) in new[] { (_btnAssign, assignBg, assignFg), (_btnSave, saveBg, saveFg) })
                {
                    b.Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold);
                    b.EnabledChanged += (_, _) =>
                    {
                        b.BackColor = b.Enabled ? bg : Color.FromArgb(26, 42, 78);
                        b.ForeColor = b.Enabled ? fg : _cMuted;
                    };
                }
                bar.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(30, 62, 128) });
            }

            row.Controls.AddRange(new Control[]
            {
                lblTable, _cboTable, _btnAssign, lblScore, _nud1, dash, _nud2, _btnSave
            });

            bar.Controls.Add(_lblMatch);
            bar.Controls.Add(row);

            Controls.Add(_grid);
            Controls.Add(bar);
            _grid.BringToFront();

            UpdateActions();
        }

        private MatchModel? SelectedMatch
        {
            get
            {
                if (_grid.SelectedRows.Count == 0) return null;
                if (_grid.SelectedRows[0].Tag is not Guid id) return null;
                return _matches.FirstOrDefault(m => m.Id == id);
            }
        }

        public void SetData(
            List<MatchModel> matches,
            Dictionary<Guid, PlayerModel> players,
            Dictionary<Guid, string> groupNames,
            List<TournamentTable> tables,
            bool canEdit,
            int race = 9)
        {
            Guid? keep = SelectedMatch?.Id;

            // Race theo loại bi (8 bi = 8, 9 bi = 9, 10 bi = 10)
            _race = race;
            _nud1.Maximum = race;
            _nud2.Maximum = race;

            _matches = matches;
            _players = players;
            _groupNames = groupNames;
            _tables = tables;
            _canEdit = canEdit;

            _binding = true;
            _grid.SuspendLayout();
            _grid.Rows.Clear();

            var tableNames = tables.ToDictionary(t => t.Id, t => t.TableName);

            foreach (var m in matches)
            {
                string score = m.Status == MatchStatus.Completed && m.Player1Id.HasValue && m.Player2Id.HasValue
                    ? $"{m.ScorePlayer1} - {m.ScorePlayer2}"
                    : "—";

                string table = m.TableId.HasValue && tableNames.TryGetValue(m.TableId.Value, out var tn) ? tn : "";

                int idx = _grid.Rows.Add(
                    m.MatchNumber,
                    RoundText(m),
                    PlayerName(m.Player1Id, m),
                    score,
                    PlayerName(m.Player2Id, m),
                    table,
                    StatusText(m));

                var r = _grid.Rows[idx];
                r.Tag = m.Id;

                if (m.Status == MatchStatus.Completed && m.WinnerId.HasValue)
                {
                    var winnerCell = m.WinnerId == m.Player1Id ? r.Cells["P1"] : r.Cells["P2"];
                    winnerCell.Style.ForeColor = _cGold;
                    winnerCell.Style.Font = BoldFont;
                }

                r.Cells["Status"].Style.ForeColor = m.Status switch
                {
                    MatchStatus.Ongoing => _cWarn,
                    MatchStatus.Completed => _cOk,
                    _ => _cMuted
                };
            }

            _grid.ResumeLayout();

            // Chọn lại trận đang chọn; nếu không có thì chọn trận kế tiếp cần đấu
            DataGridViewRow? target = null;
            if (keep.HasValue)
                target = _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Tag is Guid g && g == keep.Value);

            target ??= _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r =>
            {
                var m = _matches.FirstOrDefault(x => r.Tag is Guid g && x.Id == g);
                return m != null && m.Status != MatchStatus.Completed && m.Player1Id.HasValue && m.Player2Id.HasValue;
            });

            target ??= _grid.Rows.Count > 0 ? _grid.Rows[0] : null;

            _grid.ClearSelection();
            if (target != null)
            {
                target.Selected = true;
                _grid.CurrentCell = target.Cells["P1"];
            }

            _binding = false;
            UpdateActions();
        }

        // ---------- hiển thị ----------
        private string RoundText(MatchModel m)
        {
            if (m.RoundName == RoundCode.Group)
                return m.GroupId.HasValue && _groupNames.TryGetValue(m.GroupId.Value, out var g)
                    ? $"Bảng {g}"
                    : "Vòng bảng";
            return RoundCode.Display(m.RoundName);
        }

        private string PlayerName(Guid? id, MatchModel m)
        {
            if (id.HasValue && _players.TryGetValue(id.Value, out var p)) return p.FullName;
            return m.Status == MatchStatus.Completed ? "BYE" : "(chờ kết quả)";
        }

        private static string StatusText(MatchModel m) => m.Status switch
        {
            MatchStatus.Ongoing => "Đang đấu",
            MatchStatus.Completed => "Hoàn thành",
            _ => "Chờ đấu"
        };

        // ---------- thao tác ----------
        private void UpdateActions()
        {
            var m = SelectedMatch;

            _cboTable.Items.Clear();

            if (m == null)
            {
                _lblMatch.Text = "Chọn một trận để thao tác";
                _cboTable.Enabled = _btnAssign.Enabled = _btnSave.Enabled = false;
                _nud1.Enabled = _nud2.Enabled = false;
                return;
            }

            bool ready = m.Player1Id.HasValue && m.Player2Id.HasValue;
            string n1 = PlayerName(m.Player1Id, m);
            string n2 = PlayerName(m.Player2Id, m);
            _lblMatch.Text = $"{RoundText(m)} · Trận #{m.MatchNumber}:   {n1}   vs   {n2}";

            // Chỉ liệt kê bàn đang hoạt động và còn trống (hoặc bàn đang gán cho chính trận này)
            TableItem? current = null;
            foreach (var t in _tables)
            {
                bool isCurrent = m.TableId == t.Id;
                if (!t.IsActive) continue;
                if (t.Status != TableStatus.Available && !isCurrent) continue;

                var item = new TableItem(t.Id, isCurrent ? $"{t.TableName} (đang gán)" : t.TableName);
                _cboTable.Items.Add(item);
                if (isCurrent) current = item;
            }

            if (current != null) _cboTable.SelectedItem = current;
            else if (_cboTable.Items.Count > 0) _cboTable.SelectedIndex = 0;

            bool hasScore = m.Status == MatchStatus.Completed || m.Status == MatchStatus.Ongoing;
            _nud1.Value = hasScore ? Math.Clamp(m.ScorePlayer1, 0, _race) : 0;
            _nud2.Value = hasScore ? Math.Clamp(m.ScorePlayer2, 0, _race) : 0;

            _nud1.Enabled = _nud2.Enabled = ready && _canEdit;
            _btnSave.Enabled = ready && _canEdit;
            _cboTable.Enabled = ready && _canEdit && m.Status != MatchStatus.Completed;
            UpdateAssignEnabled();
        }

        private void UpdateAssignEnabled()
        {
            var m = SelectedMatch;
            _btnAssign.Enabled = m != null
                && _canEdit
                && m.Status != MatchStatus.Completed
                && m.Player1Id.HasValue && m.Player2Id.HasValue
                && _cboTable.SelectedItem is TableItem;
        }

        private async Task AssignAsync()
        {
            var m = SelectedMatch;
            if (m == null || _cboTable.SelectedItem is not TableItem t) return;
            await _onAssign(m.Id, t.Id);
        }

        private async Task SaveAsync()
        {
            var m = SelectedMatch;
            if (m == null) return;
            await _onResult(m.Id, (int)_nud1.Value, (int)_nud2.Value);
        }
    }

    // ==========================================
    // TRANG CHI TIẾT GIẢI ĐẤU (MÔ TẢ)
    // ==========================================
    /// <summary>
    /// Trang mô tả chi tiết giải đấu (mở từ nút "VÀO GIẢI"):
    /// thông tin chung, thể thức thi đấu 8/9/10 bi (mỗi loại một race) và danh sách cơ thủ.
    /// Bốc thăm, nhập tỉ số và xếp bàn nằm ở các trang Bốc thăm / Bàn đấu.
    /// </summary>
    public class TournamentDetailForm : Form
    {
        // ---------- Mô tả thể thức từng loại bi ----------
        private sealed record FormatInfo(string Code, string Title, string Tagline, string[] Rules)
        {
            public int Race => TournamentService.RaceFor(Code);
        }

        private static readonly FormatInfo[] Formats =
        {
            new("8-ball", "BI-A LỖ 8 BI", "15 bi, chia nhóm bi đặc và bi sọc", new[]
            {
                "Dùng 15 bi và bi cái: một người đánh nhóm bi đặc (1–7), người kia đánh nhóm bi sọc (9–15).",
                "Nhóm bi được xác định khi có bi vào lỗ hợp lệ sau cú phá bi.",
                "Thắng ván khi đưa hợp lệ bi số 8 vào lỗ sau khi đã hết nhóm bi của mình.",
                "Đưa bi 8 vào lỗ sớm thì thua ván.",
                "Phạm lỗi: đối thủ được cầm bi trong tay."
            }),
            new("9-ball", "BI-A LỖ 9 BI", "9 bi đánh theo thứ tự số", new[]
            {
                "Dùng bi số 1–9 và bi cái, xếp hình thoi: bi 1 ở đỉnh, bi 9 ở giữa.",
                "Luôn phải đánh trúng bi nhỏ nhất còn trên bàn trước.",
                "Thắng ván khi đưa hợp lệ bi số 9 vào lỗ, kể cả khi bi 9 vào lỗ ngay cú phá bi hoặc nhờ cú combo.",
                "Phạm lỗi: đối thủ được cầm bi trong tay."
            }),
            new("10-ball", "BI-A LỖ 10 BI", "10 bi, phải gọi bi và gọi lỗ", new[]
            {
                "Dùng bi số 1–10 và bi cái, xếp hình tam giác: bi 1 ở đỉnh, bi 10 ở giữa.",
                "Luôn phải đánh trúng bi nhỏ nhất còn trên bàn trước.",
                "Phải gọi bi và lỗ trước mỗi cú đánh (trừ cú phá bi); bi vào lỗ không đúng như đã gọi thì không được tính.",
                "Thắng ván khi đưa hợp lệ bi số 10 vào đúng lỗ đã gọi.",
                "Phạm lỗi: đối thủ được cầm bi trong tay."
            })
        };

        private TournamentModel _tournament;
        private readonly Guid _tournamentId;
        private bool _loading;

        // Các control cần cập nhật sau khi tải dữ liệu
        private Label _lblTitle = null!;
        private Label _badgeGame = null!;
        private Label _badgeStatus = null!;
        private Label _badgeRace = null!;
        private Label _valTime = null!;
        private Label _valVenue = null!;
        private Label _valPlayers = null!;
        private Label _valProgress = null!;
        private Label _lblFlow = null!;
        private Label _lblPlayersTitle = null!;
        private FlowLayoutPanel _flpPlayers = null!;
        private Button _btnReload = null!;

        private readonly List<(string Code, Panel Outer, Label Tag)> _formatCards = new();

        public TournamentDetailForm(TournamentModel tournament)
        {
            _tournament = tournament;
            _tournamentId = tournament.Id;

            BuildUi();
            ApplyTournament(Array.Empty<PlayerModel>(), 0, 0);

            Load += async (s, e) => await LoadAsync();
        }

        // =====================================================
        // XÂY DỰNG GIAO DIỆN
        // =====================================================
        private void BuildUi()
        {
            Text = "CHI TIẾT GIẢI ĐẤU";
            BackColor = UiPaint.Bg;
            ForeColor = UiPaint.TextMain;
            Font = new Font("Segoe UI", 10f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1180, 760);
            WindowState = FormWindowState.Maximized;   // mở ra là toàn màn hình
            MinimumSize = new Size(1000, 640);

            var scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = UiPaint.Bg,
                Padding = new Padding(28, 20, 28, 24)
            };
            Controls.Add(scroll);

            var page = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = UiPaint.Bg
            };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            scroll.Controls.Add(page);

            // ----- Header: tên giải + huy hiệu + nút làm mới -----
            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Height = 96,
                MinimumSize = new Size(0, 96),
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 14),
                BackColor = UiPaint.Bg
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));

            var left = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = UiPaint.Bg
            };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _lblTitle = MakeLabel("", 22f, true, UiPaint.Gold);
            _lblTitle.AutoSize = false;
            _lblTitle.Dock = DockStyle.Fill;
            _lblTitle.AutoEllipsis = true;
            _lblTitle.TextAlign = ContentAlignment.MiddleLeft;

            var badges = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                BackColor = UiPaint.Bg
            };
            _badgeGame = MakeBadge();
            _badgeStatus = MakeBadge();
            _badgeRace = MakeBadge();
            badges.Controls.Add(_badgeGame);
            badges.Controls.Add(_badgeRace);
            badges.Controls.Add(_badgeStatus);

            left.Controls.Add(_lblTitle, 0, 0);
            left.Controls.Add(badges, 0, 1);
            header.Controls.Add(left, 0, 0);

            _btnReload = new Button
            {
                Text = "LÀM MỚI",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Size = new Size(120, 40),
                Margin = new Padding(0, 6, 0, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = UiPaint.CardHover,
                ForeColor = UiPaint.TextMain,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnReload.FlatAppearance.BorderColor = UiPaint.CardBorder;
            _btnReload.Click += async (s, e) => await LoadAsync();
            header.Controls.Add(_btnReload, 1, 0);

            page.Controls.Add(header);

            // ----- 4 thẻ thông tin chung -----
            var info = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Height = 92,
                MinimumSize = new Size(0, 92),
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 22),
                BackColor = UiPaint.Bg
            };
            // Ô thời gian chứa 2 ngày nên cần rộng hơn 3 ô còn lại
            foreach (float percent in new[] { 31f, 23f, 23f, 23f })
                info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percent));

            info.Controls.Add(MakeInfoCard("THỜI GIAN", out _valTime, false), 0, 0);
            info.Controls.Add(MakeInfoCard("ĐỊA ĐIỂM", out _valVenue, false), 1, 0);
            info.Controls.Add(MakeInfoCard("CƠ THỦ ĐĂNG KÝ", out _valPlayers, false), 2, 0);
            info.Controls.Add(MakeInfoCard("TIẾN ĐỘ TRẬN ĐẤU", out _valProgress, true), 3, 0);
            page.Controls.Add(info);

            // ----- Thể thức thi đấu 8 / 9 / 10 bi -----
            page.Controls.Add(MakeSectionTitle("THỂ THỨC THI ĐẤU"));

            var formats = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Height = 470,
                MinimumSize = new Size(0, 470),
                ColumnCount = 3,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 6),
                BackColor = UiPaint.Bg
            };
            for (int i = 0; i < 3; i++)
                formats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));

            for (int i = 0; i < Formats.Length; i++)
            {
                var card = MakeFormatCard(Formats[i], i == Formats.Length - 1, out var tag);
                _formatCards.Add((Formats[i].Code, card, tag));
                formats.Controls.Add(card, i, 0);
            }
            page.Controls.Add(formats);

            var note = MakeLabel("Mô tả tóm tắt theo luật phổ biến; ban tổ chức có thể quy định thêm cho từng giải.",
                9f, false, UiPaint.TextMuted);
            note.Margin = new Padding(0, 0, 0, 22);
            page.Controls.Add(note);

            // ----- Cách thức tổ chức giải -----
            page.Controls.Add(MakeSectionTitle("CÁCH THỨC TỔ CHỨC GIẢI"));

            var flowShell = MakeCardShell(UiPaint.CardBorder, 1, out var flowInner);
            flowShell.Dock = DockStyle.Fill;
            flowShell.Height = 180;
            flowShell.MinimumSize = new Size(0, 180);
            flowShell.Margin = new Padding(0, 0, 0, 22);
            _lblFlow = MakeLabel("", 10f, false, UiPaint.TextMain);
            _lblFlow.AutoSize = false;
            _lblFlow.Dock = DockStyle.Fill;
            flowInner.Controls.Add(_lblFlow);
            page.Controls.Add(flowShell);

            // ----- Danh sách cơ thủ -----
            _lblPlayersTitle = MakeSectionTitle("CƠ THỦ THAM GIA");
            page.Controls.Add(_lblPlayersTitle);

            var playersShell = MakeCardShell(UiPaint.CardBorder, 1, out var playersInner);
            playersShell.Dock = DockStyle.Fill;
            playersShell.Height = 230;
            playersShell.MinimumSize = new Size(0, 230);
            playersShell.Margin = new Padding(0, 0, 0, 0);
            _flpPlayers = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                BackColor = UiPaint.Card
            };
            playersInner.Controls.Add(_flpPlayers);
            page.Controls.Add(playersShell);
        }

        // =====================================================
        // TẢI DỮ LIỆU
        // =====================================================
        private async Task LoadAsync()
        {
            if (_loading) return;
            _loading = true;
            _btnReload.Enabled = false;

            try
            {
                _tournament = await TournamentService.GetTournamentAsync(_tournamentId);
                var participants = await TournamentService.GetParticipantsAsync(_tournamentId);
                var matches = await TournamentService.GetMatchesAsync(_tournamentId);

                int total = matches.Count;
                int done = matches.Count(m => m.Status == MatchStatus.Completed);

                ApplyTournament(participants, done, total);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không tải được chi tiết giải đấu:\n{ex.Message}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _loading = false;
                _btnReload.Enabled = true;
            }
        }

        // Đổ dữ liệu giải đấu lên giao diện
        private void ApplyTournament(IReadOnlyList<PlayerModel> participants, int doneMatches, int totalMatches)
        {
            var t = _tournament;
            int race = TournamentService.RaceFor(t);

            Text = $"CHI TIẾT GIẢI ĐẤU - {t.Title}";
            _lblTitle.Text = t.Title ?? "";

            SetBadge(_badgeGame, GameTypeText(t.GameType), UiPaint.Gold, Color.FromArgb(20, 20, 20));
            SetBadge(_badgeRace, $"RACE {race}", UiPaint.CardHover, UiPaint.Gold);
            SetStatusBadge(t.Status);

            _valTime.Text = $"{t.StartDate:dd/MM/yyyy} – {t.EndDate:dd/MM/yyyy}";
            _valVenue.Text = string.IsNullOrWhiteSpace(t.Venue) ? "Chưa cập nhật" : t.Venue;
            _valPlayers.Text = $"{participants.Count} / {t.MaxParticipants}";
            _valProgress.Text = totalMatches == 0
                ? "Chưa bốc thăm"
                : $"{doneMatches} / {totalMatches} trận";

            // Làm nổi bật thể thức của giải này
            foreach (var (code, outer, tag) in _formatCards)
            {
                bool current = code == NormalizeGameType(t.GameType);
                outer.BackColor = current ? UiPaint.Gold : UiPaint.CardBorder;
                outer.Padding = new Padding(current ? 2 : 1);
                tag.Visible = current;
            }

            _lblFlow.Text =
                "1.  Bốc thăm: các cơ thủ đã đăng ký được chia vào các bảng, hoặc xếp thẳng vào nhánh loại trực tiếp.\n" +
                "2.  Vòng bảng: thắng được 3 điểm, thua 0 điểm; xếp hạng theo điểm, rồi hiệu số ván, rồi số trận thắng.\n" +
                "3.  Loại trực tiếp: các cơ thủ xếp hạng cao nhất mỗi bảng đi tiếp; thắng thì vào vòng sau, thua bị loại.\n" +
                "4.  Chung kết: người thắng trận chung kết là nhà vô địch.\n\n" +
                $"Mỗi trận đua tới {race} ván ({GameTypeText(t.GameType)}): ai thắng {race} ván trước sẽ thắng trận, không có hòa.";

            _lblPlayersTitle.Text = $"CƠ THỦ THAM GIA ({participants.Count}/{t.MaxParticipants})";

            _flpPlayers.SuspendLayout();
            _flpPlayers.Controls.Clear();
            foreach (var p in participants.OrderBy(p => p.FullName, StringComparer.OrdinalIgnoreCase))
            {
                string text = string.IsNullOrWhiteSpace(p.RankLevel)
                    ? p.FullName
                    : $"{p.FullName}  ·  {p.RankLevel}";

                _flpPlayers.Controls.Add(new Label
                {
                    Text = text,
                    AutoSize = true,
                    BackColor = UiPaint.CardHover,
                    ForeColor = UiPaint.TextMain,
                    Font = new Font("Segoe UI", 9.5f),
                    Padding = new Padding(10, 6, 10, 6),
                    Margin = new Padding(4, 4, 4, 4)
                });
            }

            if (participants.Count == 0)
            {
                _flpPlayers.Controls.Add(new Label
                {
                    Text = "Chưa có cơ thủ nào đăng ký giải đấu này.",
                    AutoSize = true,
                    ForeColor = UiPaint.TextMuted,
                    Margin = new Padding(8)
                });
            }
            _flpPlayers.ResumeLayout();
        }

        // =====================================================
        // TIỆN ÍCH GIAO DIỆN
        // =====================================================
        private static string NormalizeGameType(string? gameType) => gameType switch
        {
            "8-ball" => "8-ball",
            "10-ball" => "10-ball",
            _ => "9-ball"
        };

        private static string GameTypeText(string? gameType) => NormalizeGameType(gameType) switch
        {
            "8-ball" => "Bi-a lỗ 8 bi",
            "10-ball" => "Bi-a lỗ 10 bi",
            _ => "Bi-a lỗ 9 bi"
        };

        private void SetStatusBadge(string? status)
        {
            switch (status)
            {
                case TournamentStatus.Ongoing:
                    SetBadge(_badgeStatus, "ĐANG DIỄN RA", Color.FromArgb(76, 175, 80), Color.FromArgb(10, 25, 12));
                    break;
                case TournamentStatus.Completed:
                    SetBadge(_badgeStatus, "ĐÃ KẾT THÚC", Color.FromArgb(120, 130, 160), Color.FromArgb(12, 16, 30));
                    break;
                case TournamentStatus.Cancelled:
                    SetBadge(_badgeStatus, "ĐÃ HỦY", Color.FromArgb(176, 52, 52), Color.White);
                    break;
                default:
                    SetBadge(_badgeStatus, "SẮP DIỄN RA", UiPaint.Accent, Color.White);
                    break;
            }
        }

        private static void SetBadge(Label badge, string text, Color back, Color fore)
        {
            badge.Text = text;
            badge.BackColor = back;
            badge.ForeColor = fore;
        }

        private static Label MakeBadge() => new()
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Padding = new Padding(12, 6, 12, 6),
            Margin = new Padding(0, 0, 10, 0)
        };

        private static Label MakeLabel(string text, float size, bool bold, Color color) => new()
        {
            Text = text,
            AutoSize = true,
            ForeColor = color,
            Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
            Margin = new Padding(0)
        };

        private static Label MakeSectionTitle(string text)
        {
            var lbl = MakeLabel(text, 12f, true, UiPaint.Gold);
            lbl.Margin = new Padding(0, 0, 0, 10);
            return lbl;
        }

        // Khung thẻ: viền (outer) + nền (inner)
        private static Panel MakeCardShell(Color border, int borderWidth, out Panel inner)
        {
            var outer = new Panel
            {
                BackColor = border,
                Padding = new Padding(borderWidth),
                Dock = DockStyle.Fill
            };
            inner = new Panel
            {
                BackColor = UiPaint.Card,
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 12, 16, 12)
            };
            outer.Controls.Add(inner);
            return outer;
        }

        private static Panel MakeInfoCard(string title, out Label value, bool last)
        {
            var outer = MakeCardShell(UiPaint.CardBorder, 1, out var inner);
            outer.Margin = new Padding(0, 0, last ? 0 : 12, 0);

            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));   // chữ rộng hết ô
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblTitle = MakeLabel(title, 9f, true, UiPaint.TextMuted);
            lblTitle.AutoSize = false;
            lblTitle.Dock = DockStyle.Fill;

            value = MakeLabel("—", 12f, true, UiPaint.TextMain);
            value.AutoSize = false;
            value.Dock = DockStyle.Fill;
            value.AutoEllipsis = true;
            value.TextAlign = ContentAlignment.MiddleLeft;

            tlp.Controls.Add(lblTitle, 0, 0);
            tlp.Controls.Add(value, 0, 1);
            inner.Controls.Add(tlp);
            return outer;
        }

        private static Panel MakeFormatCard(FormatInfo f, bool last, out Label tag)
        {
            var outer = MakeCardShell(UiPaint.CardBorder, 1, out var inner);
            outer.Margin = new Padding(0, 0, last ? 0 : 12, 0);

            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4
            };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));   // đủ 2 dòng mô tả
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Hàng 0: tên thể thức + nhãn "GIẢI NÀY"
            var head = new Panel { Dock = DockStyle.Fill, BackColor = UiPaint.Card };
            var title = MakeLabel(f.Title, 12f, true, UiPaint.TextMain);
            title.AutoSize = false;
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleLeft;

            tag = new Label
            {
                Text = "GIẢI NÀY",
                AutoSize = true,
                Dock = DockStyle.Right,
                BackColor = UiPaint.Gold,
                ForeColor = Color.FromArgb(20, 20, 20),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Padding = new Padding(8, 4, 8, 4),
                Visible = false
            };
            head.Controls.Add(title);
            head.Controls.Add(tag);

            // Hàng 1: race
            var race = MakeLabel($"RACE {f.Race}", 26f, true, UiPaint.Gold);
            race.AutoSize = false;
            race.Dock = DockStyle.Fill;
            race.TextAlign = ContentAlignment.MiddleLeft;

            // Hàng 2: mô tả ngắn
            var tagline = MakeLabel($"Ai thắng {f.Race} ván trước thắng trận.  {f.Tagline}", 9f, false, UiPaint.TextMuted);
            tagline.AutoSize = false;
            tagline.Dock = DockStyle.Fill;

            // Hàng 3: luật
            var rules = MakeLabel(string.Join("\n\n", f.Rules.Select(r => "•  " + r)), 9.5f, false, UiPaint.TextMain);
            rules.AutoSize = false;
            rules.Dock = DockStyle.Fill;

            tlp.Controls.Add(head, 0, 0);
            tlp.Controls.Add(race, 0, 1);
            tlp.Controls.Add(tagline, 0, 2);
            tlp.Controls.Add(rules, 0, 3);
            inner.Controls.Add(tlp);
            return outer;
        }
    }
}
