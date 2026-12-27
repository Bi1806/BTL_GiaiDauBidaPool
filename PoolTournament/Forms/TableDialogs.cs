using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    internal static class PoolTableTheme
    {
        public static readonly Color FeltBg = UiPaint.Bg;
        public static readonly Color CardBg = UiPaint.Card;
        public static readonly Color CardHover = UiPaint.CardHover;
        public static readonly Color InputBg = Color.FromArgb(15, 31, 70);
        public static readonly Color BorderDim = UiPaint.CardBorder;
        public static readonly Color Gold = UiPaint.Gold;
        public static readonly Color TextLight = UiPaint.TextMain;
        public static readonly Color TextMuted = UiPaint.TextMuted;
        public static readonly Color Green = Color.FromArgb(70, 205, 150);
        public static readonly Color Blue = UiPaint.Accent;
        public static readonly Color Amber = Color.FromArgb(245, 158, 11);
        public static readonly Color Red = Color.FromArgb(205, 72, 72);

        public static Button MakeBtn(string text, int w, int h, Color bg, Color fg)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(w, h),
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.EnabledChanged += (s, e) =>
            {
                btn.BackColor = btn.Enabled ? bg : Color.FromArgb(18, 34, 72);
                btn.ForeColor = btn.Enabled ? fg : Color.FromArgb(95, 118, 160);
            };
            return btn;
        }

        public static void ApplyDialogChrome(Form form)
        {
            form.HandleCreated += (s, e) =>
                WinTheme.ApplyDarkTitleBar(form, UiPaint.Card, UiPaint.TextMain, UiPaint.CardBorder);
        }
    }

    // ==========================================
    // 1. POPUP THÊM / CHI TIẾT / SỬA / XÓA BÀN
    // ==========================================
    internal sealed class TableEditDialog : Form
    {
        private readonly TableOverview? _overview;
        private readonly TextBox _txtName;
        private readonly ComboBox _cboType;
        private readonly TextBox _txtLocation;
        private readonly NumericUpDown _nudOrder;
        private readonly CheckBox _chkActive;
        private readonly Button _btnSave;
        private readonly Button? _btnMaint;
        private readonly Button? _btnRelease;
        private readonly Button? _btnDelete;
        private bool _busy;

        public bool Changed { get; private set; }

        public TableEditDialog(TableOverview? overview, int suggestedSortOrder)
        {
            _overview = overview;
            bool isEdit = overview != null;

            Text = isEdit ? $"Chi tiết bàn: {overview!.Table.TableName}" : "Thêm bàn đấu mới";
            BackColor = PoolTableTheme.FeltBg;
            ForeColor = PoolTableTheme.TextLight;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(470, isEdit ? 445 : 335);
            PoolTableTheme.ApplyDialogChrome(this);

            var lblHeader = new Label
            {
                Text = isEdit ? $"🎱  CHI TIẾT & CẬP NHẬT BÀN" : "🎱  THÊM BÀN ĐẤU MỚI",
                ForeColor = PoolTableTheme.Gold,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 16)
            };
            Controls.Add(lblHeader);

            int y = 58;
            AddFieldLabel("Tên bàn (*):", 20, y);
            _txtName = MakeTextBox(150, y - 3, 290, overview?.Table.TableName ?? "");

            y += 42;
            AddFieldLabel("Loại bàn:", 20, y);
            _cboType = new ComboBox
            {
                Location = new Point(150, y - 3),
                Width = 290,
                DropDownStyle = ComboBoxStyle.DropDown,
                FlatStyle = FlatStyle.Flat,
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.TextLight,
                Font = new Font("Segoe UI", 10f)
            };
            _cboType.Items.AddRange(new object[]
            {
                "Pool 9 Ball", "Pool 8 Ball", "Pool 10 Ball", "Carom 3 Băng", "Snooker"
            });
            _cboType.Text = overview?.Table.TableType ?? "Pool 9 Ball";
            Controls.Add(_cboType);

            y += 42;
            AddFieldLabel("Khu vực:", 20, y);
            _txtLocation = MakeTextBox(150, y - 3, 290, overview?.Table.Location ?? "Khu A - Tầng 1");

            y += 42;
            AddFieldLabel("Thứ tự hiển thị:", 20, y);
            _nudOrder = new NumericUpDown
            {
                Location = new Point(150, y - 3),
                Width = 90,
                Minimum = 0,
                Maximum = 999,
                Value = Math.Clamp(overview?.Table.SortOrder ?? suggestedSortOrder, 0, 999),
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.TextLight,
                Font = new Font("Segoe UI", 10f),
                TextAlign = HorizontalAlignment.Center
            };
            Controls.Add(_nudOrder);

            _chkActive = new CheckBox
            {
                Text = "Đang kích hoạt (cho phép sử dụng)",
                Location = new Point(150, y + 36),
                AutoSize = true,
                Checked = overview?.Table.IsActive ?? true,
                ForeColor = PoolTableTheme.TextLight,
                Font = new Font("Segoe UI", 9.5f)
            };
            Controls.Add(_chkActive);

            y += 76;

            if (isEdit)
            {
                var table = overview!.Table;
                var match = overview.CurrentMatch;

                var infoBox = new Panel
                {
                    Location = new Point(20, y),
                    Size = new Size(420, 66),
                    BackColor = PoolTableTheme.CardBg,
                    Padding = new Padding(10)
                };
                var lblInfoTitle = new Label
                {
                    Text = match != null
                        ? $"Trận đang đấu: {match.TournamentTitle} ({match.RoundDisplay} #{match.MatchNumber})"
                        : $"Trạng thái hiện tại: {TableService.FormatStatus(table.Status)}",
                    ForeColor = PoolTableTheme.Gold,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    Location = new Point(10, 10),
                    AutoSize = true
                };
                var lblInfoSub = new Label
                {
                    Text = match != null
                        ? $"{match.Player1Name}  ({match.Score1})  vs  ({match.Score2})  {match.Player2Name}"
                        : "Chưa có trận đấu nào đang diễn ra trên bàn này.",
                    ForeColor = PoolTableTheme.TextMuted,
                    Font = new Font("Segoe UI", 9.5f),
                    Location = new Point(10, 35),
                    AutoSize = true
                };
                infoBox.Controls.Add(lblInfoTitle);
                infoBox.Controls.Add(lblInfoSub);
                Controls.Add(infoBox);

                y += 82;

                bool isInUse = table.Status == TableStatus.InUse || table.CurrentMatchId.HasValue;
                bool isMaint = table.Status == TableStatus.Maintenance;

                _btnMaint = PoolTableTheme.MakeBtn(
                    isMaint ? "✅ Mở lại bàn" : "🔧 Bảo trì",
                    130, 34,
                    isMaint ? PoolTableTheme.Green : PoolTableTheme.Amber,
                    Color.Black);
                _btnMaint.Location = new Point(20, y);
                _btnMaint.Enabled = !isInUse;
                _btnMaint.Click += async (s, e) => await RunActionAsync(async () =>
                {
                    await TableService.SetMaintenanceAsync(table.Id, !isMaint);
                    Changed = true;
                    DialogResult = DialogResult.OK;
                });
                Controls.Add(_btnMaint);

                _btnRelease = PoolTableTheme.MakeBtn(
                    "🔓 Giải phóng bàn",
                    150, 34,
                    PoolTableTheme.Blue,
                    Color.White);
                _btnRelease.Location = new Point(158, y);
                _btnRelease.Enabled = isInUse;
                _btnRelease.Click += async (s, e) =>
                {
                    var ok = MessageBox.Show(
                        $"Giải phóng khẩn cấp \"{table.TableName}\"?\nTrận đang đấu trên bàn (nếu chưa xong) sẽ được trả về trạng thái chờ.",
                        "Xác nhận giải phóng bàn",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (ok != DialogResult.Yes) return;

                    await RunActionAsync(async () =>
                    {
                        await TableService.ForceReleaseTableAsync(table.Id);
                        Changed = true;
                        DialogResult = DialogResult.OK;
                    });
                };
                Controls.Add(_btnRelease);

                _btnDelete = PoolTableTheme.MakeBtn(
                    "🗑 Xóa bàn",
                    124, 34,
                    PoolTableTheme.Red,
                    Color.White);
                _btnDelete.Location = new Point(316, y);
                _btnDelete.Enabled = !isInUse;
                _btnDelete.Click += async (s, e) =>
                {
                    var ok = MessageBox.Show(
                        $"Bạn có chắc chắn muốn xóa \"{table.TableName}\"?",
                        "Xác nhận xóa",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (ok != DialogResult.Yes) return;

                    await RunActionAsync(async () =>
                    {
                        await TableService.DeleteTableAsync(table.Id);
                        Changed = true;
                        DialogResult = DialogResult.OK;
                    });
                };
                Controls.Add(_btnDelete);

                y += 48;
            }

            _btnSave = PoolTableTheme.MakeBtn(
                isEdit ? "💾 Lưu thay đổi" : "➕ Thêm bàn",
                160, 36,
                PoolTableTheme.Gold,
                Color.Black);
            _btnSave.Location = new Point(150, y);
            _btnSave.Click += async (s, e) => await SaveAsync();
            Controls.Add(_btnSave);

            var btnCancel = PoolTableTheme.MakeBtn("Đóng", 120, 36, PoolTableTheme.CardBg, PoolTableTheme.TextLight);
            btnCancel.Location = new Point(320, y);
            btnCancel.Click += (s, e) => Close();
            Controls.Add(btnCancel);

            AcceptButton = _btnSave;
        }

        private void AddFieldLabel(string text, int x, int y)
        {
            Controls.Add(new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            });
        }

        private TextBox MakeTextBox(int x, int y, int width, string value)
        {
            var tb = new TextBox
            {
                Location = new Point(x, y),
                Width = width,
                Text = value,
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.TextLight,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f)
            };
            Controls.Add(tb);
            return tb;
        }

        private async Task SaveAsync()
        {
            await RunActionAsync(async () =>
            {
                if (_overview == null)
                {
                    await TableService.CreateTableAsync(
                        _txtName.Text,
                        _cboType.Text,
                        _txtLocation.Text,
                        (int)_nudOrder.Value,
                        _chkActive.Checked);
                }
                else
                {
                    await TableService.UpdateTableAsync(
                        _overview.Table.Id,
                        _txtName.Text,
                        _cboType.Text,
                        _txtLocation.Text,
                        (int)_nudOrder.Value,
                        _chkActive.Checked);
                }

                Changed = true;
                DialogResult = DialogResult.OK;
            });
        }

        private async Task RunActionAsync(Func<Task> action)
        {
            if (_busy) return;
            _busy = true;
            _btnSave.Enabled = false;
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                _btnSave.Enabled = true;
            }
        }
    }

    // ==========================================
    // 2. POPUP PHÂN CÔNG TRẬN LÊN BÀN TRỐNG
    // ==========================================
    internal sealed class AssignMatchDialog : Form
    {
        private readonly TournamentTable _table;
        private readonly ListBox _lstMatches;
        private readonly Label _lblHint;
        private readonly Button _btnAssign;
        private List<PendingMatchOption> _options = new();
        private bool _busy;

        public AssignMatchDialog(TournamentTable table)
        {
            _table = table;

            Text = $"Phân công trận đấu - {table.TableName}";
            BackColor = PoolTableTheme.FeltBg;
            ForeColor = PoolTableTheme.TextLight;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(560, 390);
            PoolTableTheme.ApplyDialogChrome(this);

            Controls.Add(new Label
            {
                Text = $"▶  CHỌN TRẬN ĐẤU CHO {table.TableName.ToUpper()}",
                ForeColor = PoolTableTheme.Gold,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 16)
            });

            _lblHint = new Label
            {
                Text = "Đang tải danh sách trận đấu đang chờ...",
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(20, 46)
            };
            Controls.Add(_lblHint);

            _lstMatches = new ListBox
            {
                Location = new Point(20, 74),
                Size = new Size(520, 240),
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.TextLight,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f),
                ItemHeight = 24
            };
            _lstMatches.DoubleClick += async (s, e) => await AssignSelectedAsync();
            Controls.Add(_lstMatches);

            _btnAssign = PoolTableTheme.MakeBtn("▶ Phân công lên bàn", 190, 36, PoolTableTheme.Green, Color.White);
            _btnAssign.Location = new Point(220, 330);
            _btnAssign.Enabled = false;
            _btnAssign.Click += async (s, e) => await AssignSelectedAsync();
            Controls.Add(_btnAssign);

            var btnClose = PoolTableTheme.MakeBtn("Đóng", 120, 36, PoolTableTheme.CardBg, PoolTableTheme.TextLight);
            btnClose.Location = new Point(420, 330);
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);

            Load += async (s, e) => await LoadPendingAsync();
        }

        private async Task LoadPendingAsync()
        {
            try
            {
                _options = await TableService.GetPendingMatchesForAssignAsync(_table.Id);
                _lstMatches.Items.Clear();
                foreach (var opt in _options)
                    _lstMatches.Items.Add(opt.DisplayText);

                if (_options.Count == 0)
                {
                    _lblHint.Text = "Hiện chưa có trận nào đang chờ (cần giải đang diễn ra & đủ 2 cơ thủ).";
                    _btnAssign.Enabled = false;
                }
                else
                {
                    _lblHint.Text = $"Tìm thấy {_options.Count} trận đang chờ. Ưu tiên: (1) đã xếp cho bàn này & có giờ dự kiến, (2) đã có giờ dự kiến, (3) đủ điều kiện còn lại. Chọn 1 trận để bắt đầu:";
                    _lstMatches.SelectedIndex = 0;
                    _btnAssign.Enabled = true;
                }
            }
            catch (Exception ex)
            {
                _lblHint.Text = "Không thể tải danh sách trận.";
                MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task AssignSelectedAsync()
        {
            if (_busy) return;
            int idx = _lstMatches.SelectedIndex;
            if (idx < 0 || idx >= _options.Count)
            {
                MessageBox.Show("Vui lòng chọn một trận đấu.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var selected = _options[idx];

            // Cảnh báo nếu gán ngay bây giờ sẽ lấn giờ dự kiến của trận kế tiếp trên chính bàn này.
            DateTime now = DateTime.Now;
            int dur = (selected.EstimatedMinutes >= 15 && selected.EstimatedMinutes <= 300)
                ? selected.EstimatedMinutes
                : TournamentService.DefaultMatchMinutes;
            DateTime endIfStartNow = now.AddMinutes(dur);
            var nextOnThisTable = _options
                .Where(x => x.MatchId != selected.MatchId
                            && x.TableId == _table.Id
                            && x.ScheduledTimeLocal.HasValue
                            && x.ScheduledTimeLocal.Value >= now)
                .OrderBy(x => x.ScheduledTimeLocal!.Value)
                .FirstOrDefault();
            if (nextOnThisTable != null && endIfStartNow > nextOnThisTable.ScheduledTimeLocal!.Value)
            {
                var dr = MessageBox.Show(
                    $"Nếu gán trận này lúc {now:HH:mm dd/MM}, dự kiến kết thúc khoảng {endIfStartNow:HH:mm dd/MM} (≈ {dur} phút), " +
                    $"sẽ lấn/đi quá giờ dự kiến bắt đầu trận tiếp theo trên {_table.TableName}:\n\n" +
                    $"  • {nextOnThisTable.RoundDisplay} - Trận #{nextOnThisTable.MatchNumber}: {nextOnThisTable.Player1Name} vs {nextOnThisTable.Player2Name}\n" +
                    $"  • Dự kiến bắt đầu: {nextOnThisTable.ScheduledTimeLocal:HH:mm dd/MM/yyyy}\n\n" +
                    "Bạn vẫn muốn gán bàn cho trận đã chọn không?",
                    "Cảnh báo lấn lịch bàn",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (dr != DialogResult.Yes) return;
            }

            _busy = true;
            _btnAssign.Enabled = false;
            try
            {
                await TournamentService.AssignTableAsync(selected.MatchId, _table.Id);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Không thể phân công", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _btnAssign.Enabled = true;
            }
            finally
            {
                _busy = false;
            }
        }
    }

    // ==========================================
    // 3. POPUP GHI TỶ SỐ TRẬN ĐANG ĐẤU (ĐUA TỚI RACE THEO LOẠI BI)
    //    Bấm +/- để ghi từng ván. Ai chạm 9 trước thì thắng:
    //    kết quả được chốt ngay, người thắng được tính điểm và bàn được trả.
    // ==========================================
    internal sealed class UpdateScoreDialog : Form
    {
        private readonly ActiveMatchInfo _match;
        private readonly bool _isGroup;

        private Label _lblScore1 = null!, _lblScore2 = null!;
        private Label _lblNeed1 = null!, _lblNeed2 = null!;
        private Button _btnMinus1 = null!, _btnPlus1 = null!;
        private Button _btnMinus2 = null!, _btnPlus2 = null!;
        private Button _btnClose = null!;
        private Label _lblStatus = null!;

        private int _s1, _s2;
        private bool _busy;

        public bool Changed { get; private set; }
        public bool Finished { get; private set; }
        public string WinnerName { get; private set; } = "";
        public int FinalScore1 => _s1;
        public int FinalScore2 => _s2;

        public UpdateScoreDialog(string tableName, ActiveMatchInfo match)
        {
            _match = match;
            _isGroup = match.RoundDisplay == RoundCode.Display(RoundCode.Group);
            _s1 = Math.Clamp(match.Score1, 0, _match.RaceTo);
            _s2 = Math.Clamp(match.Score2, 0, _match.RaceTo);

            Text = $"Ghi tỷ số - {tableName}";
            BackColor = PoolTableTheme.FeltBg;
            ForeColor = PoolTableTheme.TextLight;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(540, 390);
            PoolTableTheme.ApplyDialogChrome(this);

            Controls.Add(new Label
            {
                Text = $"📊  GHI TỶ SỐ ({tableName.ToUpper()})",
                ForeColor = PoolTableTheme.Gold,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 16)
            });

            Controls.Add(new Label
            {
                Text = $"{match.TournamentTitle} • {match.RoundDisplay} - Trận #{match.MatchNumber}",
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 46)
            });

            Controls.Add(new Label
            {
                Text = $"Đua tới {_match.RaceTo} ván: ai chạm {_match.RaceTo} trước sẽ thắng, hệ thống tự chốt kết quả và trả bàn.",
                ForeColor = PoolTableTheme.Amber,
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 72)
            });

            BuildPlayerRow(104, match.Player1Name,
                out _lblScore1, out _lblNeed1, out _btnMinus1, out _btnPlus1);
            BuildPlayerRow(190, match.Player2Name,
                out _lblScore2, out _lblNeed2, out _btnMinus2, out _btnPlus2);

            _btnMinus1.Click += async (s, e) => await ChangeAsync(-1, 0);
            _btnPlus1.Click += async (s, e) => await ChangeAsync(1, 0);
            _btnMinus2.Click += async (s, e) => await ChangeAsync(0, -1);
            _btnPlus2.Click += async (s, e) => await ChangeAsync(0, 1);

            _lblStatus = new Label
            {
                Location = new Point(20, 282),
                Size = new Size(500, 48),
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 10f),
                UseMnemonic = false,
                Text = "Đang thi đấu. Bấm + khi cơ thủ thắng một ván."
            };
            Controls.Add(_lblStatus);

            _btnClose = PoolTableTheme.MakeBtn("Đóng", 150, 38, PoolTableTheme.CardBg, PoolTableTheme.TextLight);
            _btnClose.Location = new Point(370, 338);
            _btnClose.Click += (s, e) => Close();
            Controls.Add(_btnClose);

            FormClosing += (s, e) =>
            {
                if (_busy) e.Cancel = true;
            };

            Render();
        }

        private void BuildPlayerRow(int y, string name,
            out Label lblScore, out Label lblNeed, out Button btnMinus, out Button btnPlus)
        {
            var pnl = new Panel
            {
                Location = new Point(20, y),
                Size = new Size(500, 76),
                BackColor = PoolTableTheme.CardBg
            };

            pnl.Controls.Add(new Label
            {
                Text = name,
                ForeColor = PoolTableTheme.TextLight,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                AutoEllipsis = true,
                UseMnemonic = false,
                Location = new Point(14, 12),
                Size = new Size(250, 26)
            });

            lblNeed = new Label
            {
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 9f),
                UseMnemonic = false,
                Location = new Point(14, 44),
                Size = new Size(250, 22)
            };
            pnl.Controls.Add(lblNeed);

            btnMinus = PoolTableTheme.MakeBtn("−", 56, 46, PoolTableTheme.Red, Color.White);
            btnMinus.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            btnMinus.Location = new Point(270, 15);
            pnl.Controls.Add(btnMinus);

            lblScore = new Label
            {
                Text = "0",
                ForeColor = PoolTableTheme.Gold,
                Font = new Font("Segoe UI", 26f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false,
                Location = new Point(330, 12),
                Size = new Size(80, 52)
            };
            pnl.Controls.Add(lblScore);

            btnPlus = PoolTableTheme.MakeBtn("+", 56, 46, PoolTableTheme.Green, Color.Black);
            btnPlus.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            btnPlus.Location = new Point(420, 15);
            pnl.Controls.Add(btnPlus);

            Controls.Add(pnl);
        }

        // Vẽ lại tỉ số, số ván còn thiếu và trạng thái các nút
        private void Render()
        {
            int race = _match.RaceTo;

            _lblScore1.Text = _s1.ToString();
            _lblScore2.Text = _s2.ToString();

            if (Finished)
            {
                bool p1Won = _s1 >= race;
                _lblNeed1.Text = p1Won ? "🏆 Thắng trận" : "";
                _lblNeed2.Text = p1Won ? "" : "🏆 Thắng trận";
                _lblNeed1.ForeColor = _lblNeed2.ForeColor = PoolTableTheme.Green;
                _lblScore1.ForeColor = p1Won ? PoolTableTheme.Green : PoolTableTheme.TextMuted;
                _lblScore2.ForeColor = p1Won ? PoolTableTheme.TextMuted : PoolTableTheme.Green;
            }
            else
            {
                _lblNeed1.Text = $"Còn {race - _s1} ván để thắng";
                _lblNeed2.Text = $"Còn {race - _s2} ván để thắng";
            }

            _btnClose.Text = Finished ? "Hoàn tất" : "Đóng";

            bool canEdit = !_busy && !Finished;
            _btnMinus1.Enabled = canEdit && _s1 > 0;
            _btnMinus2.Enabled = canEdit && _s2 > 0;
            _btnPlus1.Enabled = canEdit && _s1 < race;
            _btnPlus2.Enabled = canEdit && _s2 < race;
        }

        private async Task ChangeAsync(int d1, int d2)
        {
            if (_busy || Finished) return;

            int n1 = _s1 + d1;
            int n2 = _s2 + d2;
            if (n1 < 0 || n2 < 0 || n1 > _match.RaceTo || n2 > _match.RaceTo)
                return;

            _busy = true;
            Render();

            try
            {
                // Mỗi lần bấm đều lưu ngay; chạm 9 thì service tự chốt kết quả
                var r = await TournamentService.UpdateLiveScoreAsync(_match.MatchId, n1, n2);

                _s1 = r.Score1;
                _s2 = r.Score2;
                Changed = true;

                if (r.Finished)
                {
                    Finished = true;
                    WinnerName = r.WinnerName;

                    string extra = _isGroup
                        ? $"+{TournamentService.PointsPerWin} điểm vào bảng xếp hạng"
                        : _match.RoundDisplay == RoundCode.Display(RoundCode.Knockout(2))
                            ? "vô địch giải đấu"
                            : "đi tiếp vào vòng sau";

                    _lblStatus.ForeColor = PoolTableTheme.Green;
                    _lblStatus.Text =
                        $"🏆 {WinnerName} thắng {_s1} - {_s2}  ·  {extra}  ·  đã trả bàn.";
                }
                else
                {
                    _lblStatus.ForeColor = PoolTableTheme.TextMuted;
                    _lblStatus.Text = $"Đang thi đấu: {_s1} - {_s2}. Tỉ số đã được lưu.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Không thể ghi tỉ số",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                Render();
            }
        }
    }
}