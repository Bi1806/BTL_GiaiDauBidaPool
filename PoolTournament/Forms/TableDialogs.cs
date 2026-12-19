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
                _options = await TableService.GetPendingMatchesForAssignAsync();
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
                    _lblHint.Text = $"Tìm thấy {_options.Count} trận đang chờ. Chọn 1 trận để bắt đầu:";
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

            _busy = true;
            _btnAssign.Enabled = false;
            try
            {
                await TournamentService.AssignTableAsync(_options[idx].MatchId, _table.Id);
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
    // 3. POPUP CẬP NHẬT TỶ SỐ TRẬN ĐANG ĐẤU
    // ==========================================
    internal sealed class UpdateScoreDialog : Form
    {
        private readonly ActiveMatchInfo _match;
        private readonly NumericUpDown _nud1;
        private readonly NumericUpDown _nud2;
        private readonly Button _btnSave;
        private bool _busy;

        public UpdateScoreDialog(string tableName, ActiveMatchInfo match)
        {
            _match = match;

            Text = $"Cập nhật tỷ số - {tableName}";
            BackColor = PoolTableTheme.FeltBg;
            ForeColor = PoolTableTheme.TextLight;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(460, 250);
            PoolTableTheme.ApplyDialogChrome(this);

            Controls.Add(new Label
            {
                Text = $"📊  CẬP NHẬT TỶ SỐ ({tableName.ToUpper()})",
                ForeColor = PoolTableTheme.Gold,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 16)
            });

            Controls.Add(new Label
            {
                Text = $"{match.TournamentTitle} • {match.RoundDisplay} - Trận #{match.MatchNumber}",
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(20, 48)
            });

            var pnl = new Panel
            {
                Location = new Point(20, 82),
                Size = new Size(420, 92),
                BackColor = PoolTableTheme.CardBg
            };

            var lblP1 = new Label
            {
                Text = match.Player1Name,
                ForeColor = PoolTableTheme.TextLight,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                Location = new Point(14, 16),
                Size = new Size(270, 24)
            };
            _nud1 = new NumericUpDown
            {
                Location = new Point(310, 14),
                Width = 85,
                Minimum = 0,
                Maximum = 99,
                Value = Math.Clamp(match.Score1, 0, 99),
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.Gold,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Center
            };

            var lblP2 = new Label
            {
                Text = match.Player2Name,
                ForeColor = PoolTableTheme.TextLight,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                Location = new Point(14, 54),
                Size = new Size(270, 24)
            };
            _nud2 = new NumericUpDown
            {
                Location = new Point(310, 52),
                Width = 85,
                Minimum = 0,
                Maximum = 99,
                Value = Math.Clamp(match.Score2, 0, 99),
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.Gold,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Center
            };

            pnl.Controls.AddRange(new Control[] { lblP1, _nud1, lblP2, _nud2 });
            Controls.Add(pnl);

            _btnSave = PoolTableTheme.MakeBtn("💾 Lưu kết quả & Trả bàn", 210, 36, PoolTableTheme.Gold, Color.Black);
            _btnSave.Location = new Point(100, 194);
            _btnSave.Click += async (s, e) => await SaveAsync();
            Controls.Add(_btnSave);

            var btnClose = PoolTableTheme.MakeBtn("Hủy", 120, 36, PoolTableTheme.CardBg, PoolTableTheme.TextLight);
            btnClose.Location = new Point(320, 194);
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);

            AcceptButton = _btnSave;
        }

        private async Task SaveAsync()
        {
            if (_busy) return;
            _busy = true;
            _btnSave.Enabled = false;
            try
            {
                await TournamentService.UpdateMatchResultAsync(
                    _match.MatchId,
                    (int)_nud1.Value,
                    (int)_nud2.Value);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Không thể lưu kết quả", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _btnSave.Enabled = true;
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
