using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public partial class UserManagementForm : Form
    {
        // Bảng màu Midnight Navy & Gold
        private static readonly Color BgMain = Color.FromArgb(8, 16, 36);
        private static readonly Color BgCard = Color.FromArgb(14, 29, 59);
        private static readonly Color BgCardHover = Color.FromArgb(19, 38, 76);
        private static readonly Color BgInput = Color.FromArgb(10, 21, 44);
        private static readonly Color BgInputFocus = Color.FromArgb(15, 31, 64);
        private static readonly Color BorderCard = Color.FromArgb(31, 54, 100);
        private static readonly Color BorderInput = Color.FromArgb(42, 72, 130);

        private static readonly Color AccentGold = Color.FromArgb(245, 194, 66);
        private static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        private static readonly Color AccentBlueHover = Color.FromArgb(96, 165, 250);
        private static readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        private static readonly Color AccentGreenHover = Color.FromArgb(52, 211, 153);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color AccentAmberHover = Color.FromArgb(251, 191, 36);
        private static readonly Color AccentRed = Color.FromArgb(220, 53, 69);
        private static readonly Color AccentRedHover = Color.FromArgb(239, 68, 68);
        private static readonly Color BtnSecondary = Color.FromArgb(26, 48, 92);
        private static readonly Color BtnSecondaryHover = Color.FromArgb(37, 66, 122);

        private static readonly Color TextMain = Color.FromArgb(241, 245, 249);
        private static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

        private static readonly Font GridBoldFont = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
        private static readonly Font KpiValueFont = new Font("Segoe UI", 18.5F, FontStyle.Bold);
        private static readonly Font KpiTitleFont = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold);
        private static readonly Font KpiSubFont = new Font("Segoe UI", 8.2F);

        private readonly Dictionary<Button, ButtonStyleState> _buttonStyles = new();
        private readonly Dictionary<Panel, KpiCardState> _kpiStates = new();
        private readonly List<DarkComboBoxStyler> _comboStylers = new();

        private List<User> _allUsers = new();
        private User? _selectedUser;
        private bool _isBusy;
        private bool _suppressFilter;

        public event EventHandler? UsersChanged;

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string? pszSubAppName, string? pszSubIdList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public UserManagementForm()
        {
            InitializeComponent();

            EnableDoubleBuffer(this);
            EnableDoubleBuffer(tlpRoot);
            EnableDoubleBuffer(dgvUsers);

            InitFilterItems();
            ApplyModernTheme();
            WireEvents();
        }

        private void InitFilterItems()
        {
            cboRoleFilter.Items.Clear();
            cboRoleFilter.Items.AddRange(new object[]
            {
                new FilterItem("", "Tất cả vai trò"),
                new FilterItem(UserRole.Admin, "Quản trị viên"),
                new FilterItem(UserRole.Referee, "Trọng tài"),
                new FilterItem(UserRole.Player, "Cơ thủ")
            });
            cboRoleFilter.SelectedIndex = 0;

            cboStatusFilter.Items.Clear();
            cboStatusFilter.Items.AddRange(new object[]
            {
                new FilterItem("", "Tất cả trạng thái"),
                new FilterItem(UserStatus.Active, "Hoạt động"),
                new FilterItem(UserStatus.Pending, "Chờ duyệt"),
                new FilterItem(UserStatus.Locked, "Bị khóa"),
                new FilterItem(UserStatus.Rejected, "Từ chối")
            });
            cboStatusFilter.SelectedIndex = 0;

            cboAssignRole.Items.Clear();
            cboAssignRole.Items.AddRange(new object[]
            {
                new FilterItem(UserRole.Admin, "Quản trị viên"),
                new FilterItem(UserRole.Referee, "Trọng tài"),
                new FilterItem(UserRole.Player, "Cơ thủ")
            });
            cboAssignRole.SelectedIndex = 1;
        }

        private void ApplyModernTheme()
        {
            // Icon vector ở header (tự căn giữa theo chiều cao thực tế của khối tiêu đề)
            EnableDoubleBuffer(pnlHeaderIcon);
            pnlHeaderIcon.Resize += (_, _) => pnlHeaderIcon.Invalidate();
            pnlHeaderIcon.Paint += (_, e) => DrawUsersHeaderIcon(e.Graphics, pnlHeaderIcon.ClientRectangle);

            // Thẻ bo góc
            StyleRoundedCard(pnlFilterCard, 10f);
            StyleRoundedCard(pnlGridCard, 10f);
            StyleRoundedCard(pnlBottomCard, 10f);

            // 4 thẻ KPI (có hiệu ứng hover và click để lọc nhanh)
            StyleKpiCard(pnlKpiTotal, "TỔNG TÀI KHOẢN", "Tất cả tài khoản hệ thống", AccentGold, 0);
            StyleKpiCard(pnlKpiPending, "CHỜ DUYỆT", "Trọng tài chờ phê duyệt", AccentAmber, 2);
            StyleKpiCard(pnlKpiActive, "HOẠT ĐỘNG", "Đang được phép đăng nhập", AccentGreen, 1);
            StyleKpiCard(pnlKpiLocked, "BỊ KHÓA", "Tạm khóa hoặc bị từ chối", AccentRed, 3);

            // Ô tìm kiếm tối + icon kính lúp
            StyleDarkInputPanel(pnlSearchBox, txtSearch, isSearch: true);

            // ComboBox tối bo góc (gắn qua NativeWindow để file .Designer.cs vẫn dùng ComboBox chuẩn)
            _comboStylers.Add(new DarkComboBoxStyler(cboRoleFilter));
            _comboStylers.Add(new DarkComboBoxStyler(cboStatusFilter));
            _comboStylers.Add(new DarkComboBoxStyler(cboAssignRole));

            // Nút bấm bo góc tự căn độ rộng theo chữ
            StyleRoundedButton(btnReload, BtnSecondary, BtnSecondaryHover, BorderInput, 114);
            StyleRoundedButton(btnApprove, AccentGreen, AccentGreenHover, Color.Empty, 104);
            StyleRoundedButton(btnReject, AccentRed, AccentRedHover, Color.Empty, 112);
            StyleRoundedButton(btnToggleLock, AccentAmber, AccentAmberHover, Color.Empty, 138);
            StyleRoundedButton(btnChangeRole, AccentBlue, AccentBlueHover, Color.Empty, 118);
            StyleRoundedButton(btnResetPassword, BtnSecondary, BtnSecondaryHover, BorderInput, 154);

            // Căn giữa header của các cột giữa bảng
            foreach (DataGridViewColumn col in dgvUsers.Columns)
            {
                if (col.DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleCenter)
                    col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }

        private void WireEvents()
        {
            Load += async (_, _) =>
            {
                AdjustResponsiveMetrics();
                await LoadUsersAsync();
            };

            Shown += (_, _) => AdjustResponsiveMetrics();
            DpiChangedAfterParent += (_, _) => AdjustResponsiveMetrics();

            VisibleChanged += async (_, _) =>
            {
                if (Visible && IsHandleCreated && !_isBusy && _allUsers.Count == 0)
                    await LoadUsersAsync();
            };

            Resize += (_, _) =>
            {
                pnlFilterCard.Invalidate();
                pnlBottomCard.Invalidate();
                pnlGridCard.Invalidate();
            };

            btnReload.Click += async (_, _) => await LoadUsersAsync(_selectedUser?.Id);

            txtSearch.TextChanged += (_, _) => ApplyFilter(_selectedUser?.Id);
            cboRoleFilter.SelectedIndexChanged += (_, _) =>
            {
                if (!_suppressFilter) ApplyFilter(_selectedUser?.Id);
            };
            cboStatusFilter.SelectedIndexChanged += (_, _) =>
            {
                if (!_suppressFilter) ApplyFilter(_selectedUser?.Id);
            };

            dgvUsers.HandleCreated += (_, _) => ApplyDarkScrollbars(dgvUsers);
            dgvUsers.SelectionChanged += DgvUsers_SelectionChanged;
            dgvUsers.CellFormatting += DgvUsers_CellFormatting;

            btnApprove.Click += async (_, _) => await UpdateSelectedStatusAsync(UserStatus.Active, "phê duyệt");
            btnReject.Click += async (_, _) => await UpdateSelectedStatusAsync(UserStatus.Rejected, "từ chối");
            btnToggleLock.Click += async (_, _) =>
            {
                if (_selectedUser == null) return;
                bool isLocked = UserStatus.Normalize(_selectedUser.Status) == UserStatus.Locked;
                await UpdateSelectedStatusAsync(
                    isLocked ? UserStatus.Active : UserStatus.Locked,
                    isLocked ? "mở khóa" : "khóa");
            };
            btnChangeRole.Click += async (_, _) => await ChangeSelectedRoleAsync();
            btnResetPassword.Click += async (_, _) => await ResetSelectedPasswordAsync();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            foreach (var styler in _comboStylers)
                styler.Dispose();
            _comboStylers.Clear();
            base.OnFormClosed(e);
        }

        // Tự tính lại chiều cao KPI theo DPI/font thực tế và căn giữa dọc mọi thanh công cụ
        private void AdjustResponsiveMetrics()
        {
            if (IsDisposed || tlpRoot.RowStyles.Count < 2) return;

            tlpRoot.SuspendLayout();

            // 1. Đo chính xác chiều cao 3 dòng KPI -> không bao giờ bị cắt dòng mô tả dưới cùng
            using (var g = CreateGraphics())
            {
                var flags = TextFormatFlags.Left | TextFormatFlags.NoPadding |
                            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                int hVal = TextRenderer.MeasureText(g, "0123456789", KpiValueFont, new Size(400, 200), flags).Height;
                int hTitle = TextRenderer.MeasureText(g, "TỔNG TÀI KHOẢN", KpiTitleFont, new Size(400, 120), flags).Height;
                int hSub = TextRenderer.MeasureText(g, "Đang được phép đăng nhập (gỳậ)", KpiSubFont, new Size(500, 120), flags).Height;

                int cardH = Math.Max(100, 12 + hVal + 3 + hTitle + 3 + hSub + 16);
                int rowH = cardH + tlpKpi.Margin.Vertical;
                tlpRoot.RowStyles[1].SizeType = SizeType.Absolute;
                tlpRoot.RowStyles[1].Height = rowH;
            }

            // 2. Đồng bộ chiều cao & căn giữa dọc thanh tìm kiếm / bộ lọc
            int filterH = Math.Max(36, Math.Max(cboRoleFilter.Height, cboStatusFilter.Height));
            pnlSearchBox.Height = filterH;
            SetCenteredMargin(pnlSearchBox, filterH, right: 18);
            SetCenteredMargin(lblRoleFilter, filterH, right: 8);
            SetCenteredMargin(cboRoleFilter, filterH, right: 18);
            SetCenteredMargin(lblStatusFilter, filterH, right: 8);
            SetCenteredMargin(cboStatusFilter, filterH, right: 0);

            // 3. Đồng bộ chiều cao & căn giữa dọc thanh thao tác đáy
            int actionH = Math.Max(36, cboAssignRole.Height);
            btnReload.Height = actionH;
            foreach (var b in new[] { btnApprove, btnReject, btnToggleLock, btnChangeRole, btnResetPassword })
                b.Height = actionH;
            pnlDivider.Height = Math.Max(22, actionH - 12);

            SetCenteredMargin(btnApprove, actionH, right: 8, bottom: 2);
            SetCenteredMargin(btnReject, actionH, right: 8, bottom: 2);
            SetCenteredMargin(btnToggleLock, actionH, right: 12, bottom: 2);
            SetCenteredMargin(pnlDivider, actionH, right: 14, bottom: 2);
            SetCenteredMargin(cboAssignRole, actionH, right: 8, bottom: 2);
            SetCenteredMargin(btnChangeRole, actionH, right: 8, bottom: 2);
            SetCenteredMargin(btnResetPassword, actionH, right: 0, bottom: 2);

            // 4. Tính lại độ rộng nút theo font hiện tại
            foreach (var kv in _buttonStyles)
                RecalcButtonWidth(kv.Key, kv.Value.MinWidth);

            tlpRoot.ResumeLayout(true);
            pnlKpiTotal.Invalidate();
            pnlKpiPending.Invalidate();
            pnlKpiActive.Invalidate();
            pnlKpiLocked.Invalidate();
            pnlHeaderIcon.Invalidate();
        }

        private static void SetCenteredMargin(Control c, int rowH, int right, int bottom = 0)
        {
            int h = c is Label lbl ? lbl.PreferredHeight : c.Height;
            int top = Math.Max(0, (rowH - h) / 2);
            c.Margin = new Padding(0, top, right, bottom);
        }

        #region Tải dữ liệu, Lọc & Sự kiện nghiệp vụ

        public async Task LoadUsersAsync(string? keepSelectedId = null)
        {
            if (_isBusy) return;
            SetBusy(true);
            try
            {
                _allUsers = await AuthService.GetAllUsersAsync();
                UpdateKpiCards();
                ApplyFilter(keepSelectedId);
                lblStatusFooter.Text = $"Đã tải {_allUsers.Count} tài khoản lúc {DateTime.Now:HH:mm:ss}";
            }
            catch (Exception ex)
            {
                lblStatusFooter.Text = $"Lỗi tải dữ liệu: {ex.Message}";
                MessageBox.Show($"Không thể tải danh sách tài khoản: {ex.Message}",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void UpdateKpiCards()
        {
            int total = _allUsers.Count;
            int pending = _allUsers.Count(u => UserStatus.Normalize(u.Status) == UserStatus.Pending);
            int active = _allUsers.Count(u => UserStatus.Normalize(u.Status) == UserStatus.Active);
            int locked = _allUsers.Count(u =>
            {
                string st = UserStatus.Normalize(u.Status);
                return st == UserStatus.Locked || st == UserStatus.Rejected;
            });

            SetKpiValue(pnlKpiTotal, total.ToString());
            SetKpiValue(pnlKpiPending, pending.ToString());
            SetKpiValue(pnlKpiActive, active.ToString());
            SetKpiValue(pnlKpiLocked, locked.ToString());
        }

        private void QuickFilterByStatus(int statusIndex)
        {
            _suppressFilter = true;
            if (statusIndex >= 0 && statusIndex < cboStatusFilter.Items.Count)
                cboStatusFilter.SelectedIndex = statusIndex;
            _suppressFilter = false;
            ApplyFilter(_selectedUser?.Id);
        }

        private void ApplyFilter(string? selectUserId = null)
        {
            string keyword = (txtSearch.Text ?? string.Empty).Trim();
            string roleFilter = (cboRoleFilter.SelectedItem as FilterItem)?.Value ?? string.Empty;
            string statusFilter = (cboStatusFilter.SelectedItem as FilterItem)?.Value ?? string.Empty;

            IEnumerable<User> query = _allUsers;

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(u =>
                    (!string.IsNullOrEmpty(u.FullName) && u.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(u.Username) && u.Username.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(u.Email) && u.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
            }

            if (!string.IsNullOrEmpty(roleFilter))
                query = query.Where(u => UserRole.Normalize(u.Role) == roleFilter);

            if (!string.IsNullOrEmpty(statusFilter))
                query = query.Where(u => UserStatus.Normalize(u.Status) == statusFilter);

            var rows = query
                .OrderBy(u => UserStatus.Normalize(u.Status) == UserStatus.Pending ? 0 : 1)
                .ThenBy(u => UserRole.Normalize(u.Role) switch
                {
                    UserRole.Admin => 0,
                    UserRole.Referee => 1,
                    _ => 2
                })
                .ThenBy(u => u.FullName)
                .Select(u => new UserGridRow(u))
                .ToList();

            dgvUsers.SuspendLayout();
            dgvUsers.DataSource = rows;
            dgvUsers.ClearSelection();

            if (!string.IsNullOrEmpty(selectUserId))
            {
                foreach (DataGridViewRow row in dgvUsers.Rows)
                {
                    if (row.DataBoundItem is UserGridRow item && item.User.Id == selectUserId)
                    {
                        row.Selected = true;
                        dgvUsers.CurrentCell = row.Cells[0];
                        break;
                    }
                }
            }
            else if (dgvUsers.Rows.Count > 0)
            {
                dgvUsers.Rows[0].Selected = true;
                dgvUsers.CurrentCell = dgvUsers.Rows[0].Cells[0];
            }

            dgvUsers.ResumeLayout();
            SyncSelectedUser();
        }

        private void DgvUsers_SelectionChanged(object? sender, EventArgs e) => SyncSelectedUser();

        private void SyncSelectedUser()
        {
            _selectedUser = dgvUsers.CurrentRow?.DataBoundItem is UserGridRow row ? row.User : null;
            UpdateActionControls();
        }

        private void UpdateActionControls()
        {
            bool isAdmin = AuthSession.IsAdmin;
            if (_selectedUser == null)
            {
                lblSelectionInfo.Text = "Chưa chọn tài khoản nào.";
                lblSelectionInfo.ForeColor = TextMuted;
                btnApprove.Enabled = false;
                btnReject.Enabled = false;
                btnToggleLock.Enabled = false;
                cboAssignRole.Enabled = false;
                btnChangeRole.Enabled = false;
                btnResetPassword.Enabled = false;
                return;
            }

            bool isSelf = string.Equals(_selectedUser.Id, AuthSession.CurrentUser?.Id, StringComparison.OrdinalIgnoreCase);
            string role = UserRole.Normalize(_selectedUser.Role);
            string status = UserStatus.Normalize(_selectedUser.Status);

            lblSelectionInfo.Text = isSelf
                ? $"Đang chọn: {_selectedUser.FullName} ({_selectedUser.Username})  —  Tài khoản hiện tại của bạn"
                : $"Đang chọn: {_selectedUser.FullName} ({_selectedUser.Username})  •  {UserRole.Display(role)}  •  {UserStatus.Display(status)}";
            lblSelectionInfo.ForeColor = isSelf ? AccentGold : TextMain;

            for (int i = 0; i < cboAssignRole.Items.Count; i++)
            {
                if (cboAssignRole.Items[i] is FilterItem fi && fi.Value == role)
                {
                    if (cboAssignRole.SelectedIndex != i)
                        cboAssignRole.SelectedIndex = i;
                    break;
                }
            }

            bool canAct = isAdmin && !_isBusy && !isSelf;
            btnApprove.Enabled = canAct && status == UserStatus.Pending;
            btnReject.Enabled = canAct && status == UserStatus.Pending;

            bool isLocked = status == UserStatus.Locked;
            UpdateButtonAppearance(
                btnToggleLock,
                isLocked ? "Mở khóa" : "Khóa tài khoản",
                isLocked ? AccentGreen : AccentAmber,
                isLocked ? AccentGreenHover : AccentAmberHover);
            btnToggleLock.Enabled = canAct && (status == UserStatus.Active || status == UserStatus.Locked);

            cboAssignRole.Enabled = canAct;
            btnChangeRole.Enabled = canAct;
            btnResetPassword.Enabled = canAct;
        }

        private async Task UpdateSelectedStatusAsync(string newStatus, string actionLabel)
        {
            if (_selectedUser == null) return;
            var target = _selectedUser;

            var confirm = MessageBox.Show(
                $"Bạn có chắc muốn {actionLabel} tài khoản \"{target.FullName}\" ({target.Username})?",
                "Xác nhận thao tác",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            SetBusy(true);
            try
            {
                await AuthService.UpdateUserStatusAsync(target.Id, newStatus);
                UsersChanged?.Invoke(this, EventArgs.Empty);
                await LoadUsersAsync(target.Id);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Thao tác thất bại: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async Task ChangeSelectedRoleAsync()
        {
            if (_selectedUser == null) return;
            var target = _selectedUser;
            string oldRole = UserRole.Normalize(target.Role);
            string newRole = (cboAssignRole.SelectedItem as FilterItem)?.Value ?? UserRole.Player;

            if (oldRole == newRole)
            {
                MessageBox.Show("Tài khoản này đang giữ đúng vai trò đã chọn.",
                    "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool reloadAfter = false;
            SetBusy(true);
            try
            {
                PlayerModel? linkedPlayer = await PlayerRoleSyncService.FindLinkedPlayerAsync(target);

                // 1. Chặn: không nằm trong danh sách cơ thủ (players) thì không được làm Cơ thủ
                if (newRole == UserRole.Player && linkedPlayer == null)
                {
                    string who = oldRole == UserRole.Referee ? "Trọng tài" : "Tài khoản";
                    MessageBox.Show(
                        $"{who} \"{target.FullName}\" ({target.Username}) không có trong danh sách cơ thủ (players) nên không thể chuyển sang vai trò Cơ thủ.",
                        "Không thể chuyển vai trò",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                // 2. Nếu rời vai trò Trọng tài -> kiểm tra phân công bàn
                List<TableRefereeRow> assignedTables = new();
                if (oldRole == UserRole.Referee && Guid.TryParse(target.Id, out Guid refUid))
                {
                    try
                    {
                        var allTables = await TableRefereeService.GetAllTableRowsAsync();
                        assignedTables = allTables
                            .Where(t => t.AssignedRefereeId.HasValue && t.AssignedRefereeId.Value == refUid)
                            .ToList();
                    }
                    catch
                    {
                        // Bỏ qua nếu chưa chạy SQL thêm cột assigned_referee_id
                    }

                    if (assignedTables.Any(t => string.Equals(t.Status, TableStatus.InUse, StringComparison.OrdinalIgnoreCase)))
                    {
                        MessageBox.Show(
                            $"Trọng tài \"{target.FullName}\" hiện đang trực một bàn đang thi đấu.\nVui lòng gỡ phân công ở màn hình Bàn đấu hoặc chờ hết trận trước khi đổi vai trò.",
                            "Đang trực bàn thi đấu",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                        return;
                    }
                }

                // 3. Xác định trạng thái cơ thủ cần đồng bộ
                string? targetPlayerStatus = null;
                string? oldPlayerStatus = linkedPlayer?.Status;
                string extraNote = "";

                if (oldRole == UserRole.Player && newRole == UserRole.Referee)
                {
                    if (linkedPlayer != null)
                    {
                        targetPlayerStatus = "inactive";
                        extraNote = $"\n• Hồ sơ cơ thủ \"{linkedPlayer.FullName}\" sẽ chuyển sang trạng thái: inactive.";
                    }
                    else
                    {
                        extraNote = "\n• Lưu ý: Không tìm thấy hồ sơ tương ứng trong danh sách cơ thủ.";
                    }
                }
                else if (oldRole == UserRole.Referee && newRole == UserRole.Player && linkedPlayer != null)
                {
                    targetPlayerStatus = "active";
                    extraNote = $"\n• Hồ sơ cơ thủ \"{linkedPlayer.FullName}\" sẽ được kích hoạt lại: active.";
                }

                if (assignedTables.Count > 0)
                    extraNote += "\n• Phân công trọng tài ở bàn trống sẽ tự động được gỡ bỏ.";

                if (UserStatus.Normalize(target.Status) == UserStatus.Locked)
                    extraNote += "\n• Lưu ý: Tài khoản đăng nhập hiện đang Bị khóa (cần Mở khóa riêng nếu muốn đăng nhập).";

                var confirm = MessageBox.Show(
                    $"Đổi vai trò của \"{target.FullName}\" từ {UserRole.Display(oldRole)} sang {UserRole.Display(newRole)}?{extraNote}",
                    "Xác nhận đổi vai trò",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;

                // 4. Đổi vai trò trong bảng users
                await AuthService.UpdateUserRoleAsync(target.Id, newRole);

                // 5. Đồng bộ trạng thái sang bảng players (có hoàn tác vai trò nếu lỗi)
                if (linkedPlayer != null && targetPlayerStatus != null &&
                    !string.Equals(oldPlayerStatus, targetPlayerStatus, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        await PlayerRoleSyncService.UpdatePlayerStatusAsync(linkedPlayer.Id, targetPlayerStatus);
                    }
                    catch (Exception syncEx)
                    {
                        try { await AuthService.UpdateUserRoleAsync(target.Id, oldRole); } catch { }
                        throw new InvalidOperationException(
                            $"Không thể cập nhật trạng thái cơ thủ (đã hoàn tác vai trò): {syncEx.Message}", syncEx);
                    }
                }

                // 6. Gỡ phân công ở các bàn trống nếu vừa rời vai trò Trọng tài
                foreach (var t in assignedTables)
                {
                    try { await TableRefereeService.ClearRefereeAsync(t.Id); } catch { }
                }

                string resultMsg = $"Đã đổi vai trò của \"{target.FullName}\" sang {UserRole.Display(newRole)}.";
                if (linkedPlayer != null && targetPlayerStatus != null)
                    resultMsg += $"\nTrạng thái cơ thủ đã chuyển thành \"{targetPlayerStatus}\".";

                MessageBox.Show(resultMsg, "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                reloadAfter = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Đổi vai trò thất bại: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }

            // Phải gọi ngoài khối SetBusy(true) để LoadUsersAsync không bị chặn bởi _isBusy
            if (reloadAfter)
            {
                UsersChanged?.Invoke(this, EventArgs.Empty);
                await LoadUsersAsync(target.Id);
            }
        }

        private async Task ResetSelectedPasswordAsync()
        {
            if (_selectedUser == null) return;
            var target = _selectedUser;

            using var dlg = new AdminResetPasswordDialog(target);
            if (dlg.ShowDialog(FindForm() ?? this) != DialogResult.OK) return;

            SetBusy(true);
            try
            {
                await AuthService.AdminResetPasswordAsync(target.Id, dlg.TempPassword);
                MessageBox.Show(
                    $"Đã đặt lại mật khẩu tạm cho \"{target.FullName}\".\nNgười dùng sẽ phải đổi mật khẩu ở lần đăng nhập kế tiếp.",
                    "Thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                await LoadUsersAsync(target.Id);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Đặt lại mật khẩu thất bại: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            UseWaitCursor = busy;
            btnReload.Enabled = !busy;
            UpdateActionControls();
        }

        private void DgvUsers_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvUsers.Rows[e.RowIndex].DataBoundItem is not UserGridRow row) return;

            string col = dgvUsers.Columns[e.ColumnIndex].Name;
            if (col == "RoleDisplay")
            {
                Color c = row.RoleCode switch
                {
                    UserRole.Admin => AccentGold,
                    UserRole.Referee => Color.FromArgb(96, 165, 250),
                    _ => Color.FromArgb(52, 211, 153)
                };
                e.CellStyle.ForeColor = c;
                e.CellStyle.SelectionForeColor = c;
                e.CellStyle.Font = GridBoldFont;
            }
            else if (col == "StatusDisplay")
            {
                Color c = row.StatusCode switch
                {
                    UserStatus.Active => Color.FromArgb(52, 211, 153),
                    UserStatus.Pending => Color.FromArgb(251, 191, 36),
                    UserStatus.Locked => Color.FromArgb(248, 113, 113),
                    UserStatus.Rejected => Color.FromArgb(244, 114, 182),
                    _ => TextMuted
                };
                e.CellStyle.ForeColor = c;
                e.CellStyle.SelectionForeColor = c;
                e.CellStyle.Font = GridBoldFont;
            }
            else if (col == "MustChangeText")
            {
                e.CellStyle.ForeColor = row.User.MustChangePassword ? Color.FromArgb(251, 191, 36) : TextMuted;
                e.CellStyle.Font = row.User.MustChangePassword ? GridBoldFont : dgvUsers.DefaultCellStyle.Font;
            }
        }

        #endregion

        #region Custom Painting & Helpers (tương thích 100% WinForms Designer)

        private void StyleRoundedCard(Panel card, float radius)
        {
            EnableDoubleBuffer(card);
            card.Resize += (_, _) => card.Invalidate();
            card.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var clear = new SolidBrush(card.Parent?.BackColor ?? BgMain))
                    g.FillRectangle(clear, card.ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, card.Width - 1f, card.Height - 1f);
                if (rect.Width < 10 || rect.Height < 10) return;

                using var path = CreateRoundedPath(rect, radius);
                using (var fill = new SolidBrush(BgCard))
                    g.FillPath(fill, path);
                using (var pen = new Pen(BorderCard, 1f))
                    g.DrawPath(pen, path);
            };
        }

        private void StyleKpiCard(Panel card, string title, string subtitle, Color accent, int quickStatusIndex)
        {
            EnableDoubleBuffer(card);
            var state = new KpiCardState(title, subtitle, accent);
            _kpiStates[card] = state;

            card.Resize += (_, _) => card.Invalidate();
            card.MouseEnter += (_, _) => { state.Hover = true; card.Invalidate(); };
            card.MouseLeave += (_, _) => { state.Hover = false; card.Invalidate(); };
            card.Click += (_, _) => QuickFilterByStatus(quickStatusIndex);

            card.Paint += (_, e) => DrawKpiCard(e.Graphics, card.ClientRectangle, state);
        }

        private void SetKpiValue(Panel card, string value)
        {
            if (_kpiStates.TryGetValue(card, out var state))
            {
                state.Value = value;
                card.Invalidate();
            }
        }

        private static void DrawKpiCard(Graphics g, Rectangle bounds, KpiCardState state)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (var clear = new SolidBrush(BgMain))
                g.FillRectangle(clear, bounds);

            var rect = new RectangleF(0.5f, 0.5f, bounds.Width - 1f, bounds.Height - 1f);
            if (rect.Width < 30 || rect.Height < 30) return;

            using var path = CreateRoundedPath(rect, 10f);
            using (var fill = new SolidBrush(state.Hover ? BgCardHover : BgCard))
                g.FillPath(fill, path);
            using (var pen = new Pen(state.Hover ? Color.FromArgb(165, state.Accent) : BorderCard, 1f))
                g.DrawPath(pen, path);

            // Vệt nhấn màu bên trái
            var clipState = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            using (var bar = new SolidBrush(state.Accent))
                g.FillRectangle(bar, 0, 0, 4f, bounds.Height);
            g.Restore(clipState);

            int left = 18;
            int availW = Math.Max(40, bounds.Width - left - 12);
            var flags = TextFormatFlags.Left | TextFormatFlags.NoPadding |
                        TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

            int hVal = TextRenderer.MeasureText(g, state.Value, KpiValueFont, new Size(availW, 120), flags).Height;
            int hTitle = TextRenderer.MeasureText(g, state.Title, KpiTitleFont, new Size(availW, 60), flags).Height;
            int hSub = TextRenderer.MeasureText(g, state.Subtitle, KpiSubFont, new Size(availW, 60), flags).Height;

            int gap1 = bounds.Height >= hVal + hTitle + hSub + 24 ? 3 : 1;
            int gap2 = bounds.Height >= hVal + hTitle + hSub + 24 ? 3 : 1;
            int totalH = hVal + gap1 + hTitle + gap2 + hSub;
            int y = Math.Max(6, (bounds.Height - totalH) / 2);

            TextRenderer.DrawText(g, state.Value, KpiValueFont, new Rectangle(left, y, availW, hVal + 2), state.Accent, flags);
            y += hVal + gap1;
            TextRenderer.DrawText(g, state.Title, KpiTitleFont, new Rectangle(left, y, availW, hTitle + 2), TextMain, flags);
            y += hTitle + gap2;
            TextRenderer.DrawText(g, state.Subtitle, KpiSubFont, new Rectangle(left, y, availW, hSub + 2), TextMuted, flags);
        }

        private static void StyleDarkInputPanel(Panel host, TextBox tb, bool isSearch)
        {
            EnableDoubleBuffer(host);
            bool focused = false;

            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = BgInput;
            tb.ForeColor = TextMain;

            void PositionInner()
            {
                int leftPad = isSearch ? 30 : 12;
                int rightPad = 10;
                int w = Math.Max(20, host.ClientSize.Width - leftPad - rightPad);
                int h = tb.PreferredHeight;
                int y = Math.Max(1, (host.ClientSize.Height - h) / 2);
                tb.SetBounds(leftPad, y, w, h);
            }

            tb.Enter += (_, _) => { focused = true; tb.BackColor = BgInputFocus; host.Invalidate(); };
            tb.Leave += (_, _) => { focused = false; tb.BackColor = BgInput; host.Invalidate(); };
            tb.FontChanged += (_, _) => PositionInner();
            host.Click += (_, _) => tb.Focus();
            host.Resize += (_, _) => { PositionInner(); host.Invalidate(); };
            host.Layout += (_, _) => PositionInner();

            host.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var clear = new SolidBrush(host.Parent?.BackColor ?? BgCard))
                    g.FillRectangle(clear, host.ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, host.Width - 1f, host.Height - 1f);
                using var path = CreateRoundedPath(rect, 7f);
                using (var fill = new SolidBrush(focused ? BgInputFocus : BgInput))
                    g.FillPath(fill, path);
                using (var pen = new Pen(focused ? AccentBlue : BorderInput, focused ? 1.4f : 1f))
                    g.DrawPath(pen, path);

                if (isSearch)
                {
                    float cy = host.Height / 2f;
                    using var p = new Pen(focused ? AccentBlueHover : TextMuted, 1.5f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    };
                    g.DrawEllipse(p, 10f, cy - 5.5f, 9f, 9f);
                    g.DrawLine(p, 17.5f, cy + 2f, 21.5f, cy + 6f);
                }
            };

            PositionInner();
        }

        private void StyleRoundedButton(Button btn, Color normalBg, Color hoverBg, Color border, int minWidth)
        {
            EnableDoubleBuffer(btn);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.UseMnemonic = false;

            var state = new ButtonStyleState(normalBg, hoverBg, border, minWidth);
            _buttonStyles[btn] = state;

            btn.MouseEnter += (_, _) => { state.Hover = true; btn.Invalidate(); };
            btn.MouseLeave += (_, _) => { state.Hover = false; btn.Invalidate(); };
            btn.EnabledChanged += (_, _) =>
            {
                btn.Cursor = btn.Enabled ? Cursors.Hand : Cursors.Default;
                btn.Invalidate();
            };

            btn.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var clear = new SolidBrush(btn.Parent?.BackColor ?? BgCard))
                    g.FillRectangle(clear, btn.ClientRectangle);

                var rect = new RectangleF(0.5f, 0.5f, btn.Width - 1f, btn.Height - 1f);
                using var path = CreateRoundedPath(rect, 7f);

                Color fillCol = !btn.Enabled
                    ? Color.FromArgb(24, 38, 68)
                    : (state.Hover ? state.HoverBg : state.NormalBg);

                Color textCol = !btn.Enabled
                    ? Color.FromArgb(132, 150, 182)
                    : (GetLuminance(fillCol) > 0.58 ? Color.FromArgb(15, 23, 42) : Color.White);

                using (var fill = new SolidBrush(fillCol))
                    g.FillPath(fill, path);

                Color bdCol = !btn.Enabled
                    ? Color.FromArgb(44, 64, 104)
                    : (state.Border != Color.Empty ? (state.Hover ? AccentBlueHover : state.Border) : Color.Empty);

                if (bdCol != Color.Empty)
                {
                    using var pen = new Pen(bdCol, 1f);
                    g.DrawPath(pen, path);
                }

                TextRenderer.DrawText(
                    g,
                    btn.Text,
                    btn.Font,
                    new Rectangle(0, 0, btn.Width, btn.Height),
                    textCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            };

            RecalcButtonWidth(btn, minWidth);
        }

        private void UpdateButtonAppearance(Button btn, string text, Color normalBg, Color hoverBg)
        {
            if (!_buttonStyles.TryGetValue(btn, out var state)) return;

            bool textChanged = btn.Text != text;
            state.NormalBg = normalBg;
            state.HoverBg = hoverBg;

            if (textChanged)
            {
                btn.Text = text;
                RecalcButtonWidth(btn, state.MinWidth);
                flpActions.PerformLayout();
            }

            btn.Invalidate();
        }

        private static void RecalcButtonWidth(Button btn, int minWidth)
        {
            var sz = TextRenderer.MeasureText(
                btn.Text,
                btn.Font,
                Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int targetW = Math.Max(minWidth, sz.Width + 28);
            if (btn.Width != targetW)
                btn.Width = targetW;
        }

        private static void DrawUsersHeaderIcon(Graphics g, Rectangle bounds)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var clear = new SolidBrush(BgMain))
                g.FillRectangle(clear, bounds);

            float size = 36f;
            float x = bounds.X + Math.Max(0f, (bounds.Width - size) / 2f);
            float y = bounds.Y + Math.Max(0f, (bounds.Height - size) / 2f);
            var r = new RectangleF(x, y, size, size);

            using var bg = new SolidBrush(Color.FromArgb(34, AccentGold));
            using var path = CreateRoundedPath(r, 9f);
            g.FillPath(bg, path);
            using var border = new Pen(Color.FromArgb(120, AccentGold), 1f);
            g.DrawPath(border, path);

            using var pen = new Pen(AccentGold, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawEllipse(pen, r.X + 10.5f, r.Y + 8.5f, 9f, 9f);
            g.DrawArc(pen, r.X + 6.5f, r.Y + 19.5f, 17f, 11f, 190, 160);
            g.DrawArc(pen, r.X + 19.5f, r.Y + 10.5f, 7f, 7f, -70, 140);
            g.DrawArc(pen, r.X + 19.5f, r.Y + 20.5f, 10f, 9f, 250, 100);
        }

        private static void EnableDoubleBuffer(Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(c, true, null);
        }

        private static void ApplyDarkScrollbars(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
        }

        private static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static double GetLuminance(Color c) =>
            (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

        private sealed class ButtonStyleState
        {
            public Color NormalBg { get; set; }
            public Color HoverBg { get; set; }
            public Color Border { get; }
            public int MinWidth { get; }
            public bool Hover { get; set; }

            public ButtonStyleState(Color normalBg, Color hoverBg, Color border, int minWidth)
            {
                NormalBg = normalBg;
                HoverBg = hoverBg;
                Border = border;
                MinWidth = minWidth;
            }
        }

        private sealed class KpiCardState
        {
            public string Title { get; }
            public string Subtitle { get; }
            public Color Accent { get; }
            public string Value { get; set; } = "0";
            public bool Hover { get; set; }

            public KpiCardState(string title, string subtitle, Color accent)
            {
                Title = title;
                Subtitle = subtitle;
                Accent = accent;
            }
        }

        private sealed class FilterItem
        {
            public string Value { get; }
            public string Text { get; }
            public FilterItem(string value, string text) { Value = value; Text = text; }
            public override string ToString() => Text;
        }

        private sealed class UserGridRow
        {
            public User User { get; }
            public string RoleCode { get; }
            public string StatusCode { get; }

            public string FullName => User.FullName;
            public string Username => User.Username;
            public string Email => string.IsNullOrWhiteSpace(User.Email) ? "—" : User.Email;
            public string RoleDisplay => UserRole.Display(RoleCode);
            public string StatusDisplay => UserStatus.Display(StatusCode);
            public string MustChangeText => User.MustChangePassword ? "Có" : "Không";
            public string CreatedText => User.CreatedAt.Year <= 1900
                ? "—"
                : User.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");

            public UserGridRow(User user)
            {
                User = user;
                RoleCode = UserRole.Normalize(user.Role);
                StatusCode = UserStatus.Normalize(user.Status);
            }
        }

        // Subclass NativeWindow để vẽ Dark ComboBox mượt mà mà không cần custom control trong .Designer.cs
        private sealed class DarkComboBoxStyler : NativeWindow, IDisposable
        {
            private const int WM_PAINT = 0x000F;
            private readonly ComboBox _cbo;
            private bool _hover;
            private bool _disposed;

            public DarkComboBoxStyler(ComboBox cbo)
            {
                _cbo = cbo;
                _cbo.DrawMode = DrawMode.OwnerDrawFixed;
                _cbo.DropDownStyle = ComboBoxStyle.DropDownList;
                _cbo.FlatStyle = FlatStyle.Flat;
                _cbo.BackColor = BgInput;
                _cbo.ForeColor = TextMain;

                _cbo.DrawItem += OnDrawItem;
                _cbo.MouseMove += OnMouseMove;
                _cbo.MouseLeave += OnMouseLeave;
                _cbo.GotFocus += OnInvalidate;
                _cbo.LostFocus += OnInvalidate;
                _cbo.DropDown += OnInvalidate;
                _cbo.DropDownClosed += OnInvalidate;
                _cbo.SelectedIndexChanged += OnInvalidate;
                _cbo.EnabledChanged += OnInvalidate;
                _cbo.Resize += OnInvalidate;
                _cbo.HandleCreated += OnHandleCreated;
                _cbo.HandleDestroyed += OnHandleDestroyed;

                if (_cbo.IsHandleCreated)
                    AssignHandle(_cbo.Handle);
            }

            private void OnHandleCreated(object? sender, EventArgs e)
            {
                if (!_disposed && Handle == IntPtr.Zero && _cbo.IsHandleCreated)
                    AssignHandle(_cbo.Handle);
            }

            private void OnHandleDestroyed(object? sender, EventArgs e)
            {
                if (Handle != IntPtr.Zero)
                    ReleaseHandle();
            }

            private void OnMouseMove(object? sender, MouseEventArgs e)
            {
                if (!_hover)
                {
                    _hover = true;
                    _cbo.Invalidate();
                }
            }

            private void OnMouseLeave(object? sender, EventArgs e)
            {
                if (_hover)
                {
                    _hover = false;
                    _cbo.Invalidate();
                }
            }

            private void OnInvalidate(object? sender, EventArgs e) => _cbo.Invalidate();

            private void OnDrawItem(object? sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool inList = (e.State & DrawItemState.ComboBoxEdit) == 0;
                bool selected = inList && (e.State & DrawItemState.Selected) != 0;

                using (var bg = new SolidBrush(selected ? AccentBlue : BgInput))
                    e.Graphics.FillRectangle(bg, e.Bounds);

                string text = _cbo.GetItemText(_cbo.Items[e.Index]);
                var bounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 14), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, _cbo.Font, bounds, selected ? Color.White : TextMain,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == WM_PAINT && !_disposed && _cbo.IsHandleCreated && _cbo.Width > 2 && _cbo.Height > 2)
                {
                    using var bmp = new Bitmap(_cbo.Width, _cbo.Height);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var clear = new SolidBrush(_cbo.Parent?.BackColor ?? BgCard))
                            g.FillRectangle(clear, 0, 0, _cbo.Width, _cbo.Height);

                        bool active = _cbo.Enabled && (_cbo.Focused || _cbo.DroppedDown);
                        var rect = new RectangleF(0.5f, 0.5f, _cbo.Width - 1f, _cbo.Height - 1f);
                        using var path = CreateRoundedPath(rect, 7f);

                        Color bgCol = !_cbo.Enabled ? Color.FromArgb(18, 32, 60) : (active ? BgInputFocus : BgInput);
                        Color bdCol = !_cbo.Enabled ? Color.FromArgb(35, 55, 92) : (active ? AccentBlue : (_hover ? AccentBlueHover : BorderInput));
                        Color txtCol = !_cbo.Enabled ? Color.FromArgb(120, 140, 172) : TextMain;

                        using (var fill = new SolidBrush(bgCol))
                            g.FillPath(fill, path);
                        using (var pen = new Pen(bdCol, active ? 1.4f : 1f))
                            g.DrawPath(pen, path);

                        string text = _cbo.SelectedIndex >= 0 && _cbo.SelectedItem != null
                            ? _cbo.GetItemText(_cbo.SelectedItem)
                            : "";
                        var textRect = new Rectangle(11, 0, Math.Max(10, _cbo.Width - 32), _cbo.Height);
                        TextRenderer.DrawText(g, text, _cbo.Font, textRect, txtCol,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.Left |
                            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                        float ax = _cbo.Width - 15f;
                        float ay = _cbo.Height / 2f - 2f;
                        using var ap = new Pen(_cbo.Enabled && (active || _hover) ? TextMain : TextMuted, 1.6f)
                        {
                            StartCap = LineCap.Round,
                            EndCap = LineCap.Round,
                            LineJoin = LineJoin.Round
                        };
                        g.DrawLines(ap, new[]
                        {
                            new PointF(ax - 4f, ay),
                            new PointF(ax, ay + 4f),
                            new PointF(ax + 4f, ay)
                        });
                    }

                    using var screen = Graphics.FromHwnd(Handle);
                    screen.DrawImageUnscaled(bmp, 0, 0);
                }
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;

                _cbo.DrawItem -= OnDrawItem;
                _cbo.MouseMove -= OnMouseMove;
                _cbo.MouseLeave -= OnMouseLeave;
                _cbo.GotFocus -= OnInvalidate;
                _cbo.LostFocus -= OnInvalidate;
                _cbo.DropDown -= OnInvalidate;
                _cbo.DropDownClosed -= OnInvalidate;
                _cbo.SelectedIndexChanged -= OnInvalidate;
                _cbo.EnabledChanged -= OnInvalidate;
                _cbo.Resize -= OnInvalidate;
                _cbo.HandleCreated -= OnHandleCreated;
                _cbo.HandleDestroyed -= OnHandleDestroyed;

                if (Handle != IntPtr.Zero)
                    ReleaseHandle();
            }
        }

        // Hộp thoại Admin đặt lại mật khẩu tạm (đồng bộ tông tối)
        private sealed class AdminResetPasswordDialog : Form
        {
            private readonly TextBox _txtPwd = new();
            private readonly Label _lblErr = new();
            public string TempPassword { get; private set; } = string.Empty;

            public AdminResetPasswordDialog(User target)
            {
                Text = "Đặt lại mật khẩu";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                StartPosition = FormStartPosition.CenterParent;
                BackColor = BgMain;
                ForeColor = TextMain;
                Font = new Font("Segoe UI", 9.5F);
                AutoScaleDimensions = new SizeF(96F, 96F);
                AutoScaleMode = AutoScaleMode.Dpi;
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;

                HandleCreated += (_, _) =>
                {
                    try
                    {
                        int useDark = 1;
                        DwmSetWindowAttribute(Handle, 20, ref useDark, sizeof(int));
                    }
                    catch { }
                };

                var tlp = new TableLayoutPanel
                {
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    BackColor = BgMain,
                    Padding = new Padding(24, 20, 24, 20),
                    ColumnCount = 1,
                    RowCount = 6
                };
                tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360F));

                var lblTitle = new Label
                {
                    Text = "ĐẶT LẠI MẬT KHẨU TẠM",
                    Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                    ForeColor = AccentGold,
                    AutoSize = true,
                    Margin = new Padding(0, 0, 0, 4)
                };

                var lblUser = new Label
                {
                    Text = $"Tài khoản: {target.FullName} ({target.Username})",
                    UseMnemonic = false,
                    ForeColor = TextMuted,
                    AutoSize = true,
                    MaximumSize = new Size(360, 0),
                    Margin = new Padding(0, 0, 0, 14)
                };

                var lblPwd = new Label
                {
                    Text = "Mật khẩu tạm mới (tối thiểu 6 ký tự)",
                    ForeColor = TextMain,
                    Font = new Font("Segoe UI Semibold", 9.2F),
                    AutoSize = true,
                    Margin = new Padding(0, 0, 0, 6)
                };

                _txtPwd.Font = new Font("Segoe UI", 9.8F);
                _txtPwd.PlaceholderText = "Nhập mật khẩu tạm...";
                var pwdBox = new Panel
                {
                    Dock = DockStyle.Fill,
                    Height = 40,
                    Cursor = Cursors.IBeam,
                    Margin = new Padding(0, 0, 0, 8)
                };
                pwdBox.Controls.Add(_txtPwd);
                StyleDarkInputPanel(pwdBox, _txtPwd, isSearch: false);

                _lblErr.ForeColor = Color.FromArgb(248, 113, 113);
                _lblErr.Font = new Font("Segoe UI", 8.8F);
                _lblErr.AutoSize = true;
                _lblErr.MaximumSize = new Size(360, 0);
                _lblErr.Visible = false;
                _lblErr.Margin = new Padding(0, 0, 0, 10);

                var btns = new FlowLayoutPanel
                {
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    FlowDirection = FlowDirection.RightToLeft,
                    Dock = DockStyle.Fill,
                    BackColor = BgMain,
                    Margin = new Padding(0, 10, 0, 0)
                };

                var btnOk = CreateDialogButton("Xác nhận", AccentGold, Color.FromArgb(250, 208, 92), Color.Empty, 124, 38);
                var btnCancel = CreateDialogButton("Hủy", BtnSecondary, BtnSecondaryHover, BorderInput, 96, 38);
                btnCancel.Margin = new Padding(0, 0, 10, 0);

                btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
                btnOk.Click += (_, _) =>
                {
                    string pwd = _txtPwd.Text.Trim();
                    string? err = PasswordHasher.ValidateStrength(pwd);
                    if (err != null)
                    {
                        _lblErr.Text = err;
                        _lblErr.Visible = true;
                        _txtPwd.Focus();
                        return;
                    }
                    TempPassword = pwd;
                    DialogResult = DialogResult.OK;
                    Close();
                };

                btns.Controls.Add(btnOk);
                btns.Controls.Add(btnCancel);

                tlp.Controls.Add(lblTitle, 0, 0);
                tlp.Controls.Add(lblUser, 0, 1);
                tlp.Controls.Add(lblPwd, 0, 2);
                tlp.Controls.Add(pwdBox, 0, 3);
                tlp.Controls.Add(_lblErr, 0, 4);
                tlp.Controls.Add(btns, 0, 5);

                Controls.Add(tlp);
                AcceptButton = btnOk;
                CancelButton = btnCancel;
            }

            private static Button CreateDialogButton(string text, Color normalBg, Color hoverBg, Color border, int width, int height)
            {
                bool hover = false;
                var btn = new Button
                {
                    Text = text,
                    UseMnemonic = false,
                    Font = new Font("Segoe UI Semibold", 9.2F, FontStyle.Bold),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Size = new Size(width, height)
                };
                btn.FlatAppearance.BorderSize = 0;
                EnableDoubleBuffer(btn);
                btn.MouseEnter += (_, _) => { hover = true; btn.Invalidate(); };
                btn.MouseLeave += (_, _) => { hover = false; btn.Invalidate(); };
                btn.Paint += (_, e) =>
                {
                    var g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var clear = new SolidBrush(BgMain))
                        g.FillRectangle(clear, btn.ClientRectangle);

                    var rect = new RectangleF(0.5f, 0.5f, btn.Width - 1f, btn.Height - 1f);
                    using var path = CreateRoundedPath(rect, 7f);
                    Color bg = hover ? hoverBg : normalBg;
                    Color fg = GetLuminance(bg) > 0.58 ? Color.FromArgb(15, 23, 42) : Color.White;
                    using (var fill = new SolidBrush(bg))
                        g.FillPath(fill, path);
                    if (border != Color.Empty)
                    {
                        using var pen = new Pen(hover ? AccentBlueHover : border, 1f);
                        g.DrawPath(pen, path);
                    }
                    TextRenderer.DrawText(g, btn.Text, btn.Font, new Rectangle(0, 0, btn.Width, btn.Height), fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                };
                return btn;
            }
        }

        #endregion
    }
}