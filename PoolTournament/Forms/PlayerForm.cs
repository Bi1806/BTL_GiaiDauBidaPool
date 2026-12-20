using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using PoolTournament.Models;

namespace PoolTournament
{
    public partial class PlayerForm : Form
    {
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static readonly ConcurrentDictionary<string, byte[]> _avatarCache = new ConcurrentDictionary<string, byte[]>();

        // Regex chuẩn: SĐT bắt đầu bằng 0 và đúng 10 chữ số
        private static readonly Regex PhoneRegex = new Regex(@"^0\d{9}$", RegexOptions.Compiled);
        // Regex chuẩn: Chỉ nhận @gmail.com, không có 2 dấu chấm liên tiếp, không chấm đầu/cuối phần tên
        private static readonly Regex GmailRegex = new Regex(@"^[a-zA-Z0-9]+(\.[a-zA-Z0-9]+)*@gmail\.com$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private List<PlayerModel> _allPlayersCache = new List<PlayerModel>();
        private List<TournamentModel> _allTournamentsCache = new List<TournamentModel>();
        private CancellationTokenSource? _selectionCts;
        private Guid? _selectedPlayerId = null;
        private string? _selectedLocalImagePath;
        private bool _suppressSelectionChanged = false;

        public PlayerForm()
        {
            InitializeComponent();
            EnableDoubleBuffer(dgvPlayers);
            EnableDoubleBuffer(dgvTournaments);

            // Chặn nhập chữ cái trực tiếp ở ô Số điện thoại
            txtPhone.KeyPress += TxtPhone_KeyPress;

            this.Load += PlayerForm_Load;
            this.Resize += (s, e) => ApplySplitterRatio();
        }

        private static void EnableDoubleBuffer(Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(c, true, null);
        }

        private void ApplySplitterRatio()
        {
            if (splitContainer == null || splitContainer.Width < 860) return;

            const int min1 = 560;
            const int min2 = 280;
            int max = splitContainer.Width - min2 - splitContainer.SplitterWidth;
            if (max < min1) return;

            splitContainer.Panel1MinSize = min1;
            splitContainer.Panel2MinSize = min2;

            int want = (int)(splitContainer.Width * 0.62);
            splitContainer.SplitterDistance = Math.Clamp(want, min1, max);
        }

        private async void PlayerForm_Load(object? sender, EventArgs e)
        {
            ApplySplitterRatio();
            try
            {
                if (SupabaseClient.Instance == null)
                    await SupabaseClient.InitializeAsync();

                var playersTask = LoadPlayerDataAsync();
                var toursTask = LoadAllTournamentsCacheAsync();
                await Task.WhenAll(playersTask, toursTask);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Khởi tạo kết nối Supabase thất bại: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _selectionCts?.Cancel();
            _selectionCts?.Dispose();
            picAvatar.Image?.Dispose();
            picAvatar.Image = null;
            base.OnFormClosed(e);
        }

        #region Chọn Ảnh & Upload Supabase Storage

        private void BtnChooseAvatar_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*";
                openFileDialog.Title = "Chọn ảnh đại diện cho Cơ thủ";

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    _selectedLocalImagePath = openFileDialog.FileName;
                    txtAvatarUrl.Text = Path.GetFileName(_selectedLocalImagePath);

                    byte[] imageBytes = File.ReadAllBytes(_selectedLocalImagePath);
                    SetAvatarImage(imageBytes);
                }
            }
        }

        private void SetAvatarImage(byte[]? imageBytes)
        {
            var oldImg = picAvatar.Image;
            if (imageBytes == null || imageBytes.Length == 0)
            {
                picAvatar.Image = null;
                oldImg?.Dispose();
                return;
            }

            using (var ms = new MemoryStream(imageBytes))
            {
                picAvatar.Image = new Bitmap(ms);
            }
            oldImg?.Dispose();
        }

        private async Task<string> UploadAvatarToSupabaseAsync(string? localFilePath)
        {
            if (string.IsNullOrEmpty(localFilePath) || !File.Exists(localFilePath))
                return txtAvatarUrl.Text.Trim();

            try
            {
                byte[] fileBytes = await File.ReadAllBytesAsync(localFilePath);
                string extension = Path.GetExtension(localFilePath);
                string fileName = $"avatar_{Guid.NewGuid()}{extension}";

                await SupabaseClient.Instance.Storage
                    .From("Avatar")
                    .Upload(fileBytes, fileName, new Supabase.Storage.FileOptions { Upsert = true });

                string publicUrl = SupabaseClient.Instance.Storage
                    .From("Avatar")
                    .GetPublicUrl(fileName);

                _avatarCache[publicUrl] = fileBytes;
                return publicUrl;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi Upload ảnh lên Storage: {ex.Message}", "Cảnh báo Storage", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return txtAvatarUrl.Text.Trim();
            }
        }

        private async Task LoadImageFromUrlAsync(string url, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                SetAvatarImage(null);
                return;
            }

            if (_avatarCache.TryGetValue(url, out byte[]? cachedBytes) && cachedBytes != null)
            {
                SetAvatarImage(cachedBytes);
                return;
            }

            try
            {
                byte[] imageBytes = await _httpClient.GetByteArrayAsync(url, token);
                if (token.IsCancellationRequested) return;

                _avatarCache[url] = imageBytes;
                SetAvatarImage(imageBytes);
            }
            catch (OperationCanceledException) { }
            catch
            {
                if (!token.IsCancellationRequested) SetAvatarImage(null);
            }
        }

        #endregion

        #region CRUD & Tìm kiếm dữ liệu Supabase

        private async Task LoadAllTournamentsCacheAsync()
        {
            if (SupabaseClient.Instance == null) return;
            var tourRes = await SupabaseClient.Instance.From<TournamentModel>().Get();
            _allTournamentsCache = tourRes.Models ?? new List<TournamentModel>();
        }

        private async Task LoadPlayerDataAsync(Guid? selectPlayerId = null)
        {
            try
            {
                if (SupabaseClient.Instance == null) return;

                var response = await SupabaseClient.Instance.From<PlayerModel>().Get();
                _allPlayersCache = response.Models ?? new List<PlayerModel>();

                ApplyPlayerFilter(selectPlayerId);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi tải danh sách cơ thủ: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void TxtSearch_TextChanged(object sender, EventArgs e)
        {
            ApplyPlayerFilter(_selectedPlayerId);
        }

        private void ApplyPlayerFilter(Guid? selectPlayerId = null)
        {
            string keyword = txtSearch?.Text?.Trim() ?? string.Empty;
            IEnumerable<PlayerModel> filtered = _allPlayersCache;

            if (!string.IsNullOrEmpty(keyword))
            {
                filtered = _allPlayersCache.Where(p =>
                    (!string.IsNullOrEmpty(p.FullName) && p.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(p.Phone) && p.Phone.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(p.Email) && p.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
            }

            var displayList = filtered.Select(p => new
            {
                p.Id,
                p.FullName,
                p.Phone,
                p.Email,
                p.RankLevel,
                p.Status,
                p.AvatarUrl
            }).ToList();

            _suppressSelectionChanged = true;
            dgvPlayers.SuspendLayout();
            dgvPlayers.DataSource = displayList;

            var idColumn = dgvPlayers.Columns["Id"];
            if (idColumn != null) idColumn.Visible = false;
            var avatarColumn = dgvPlayers.Columns["AvatarUrl"];
            if (avatarColumn != null) avatarColumn.Visible = false;
            var nameColumn = dgvPlayers.Columns["FullName"];
            if (nameColumn != null) nameColumn.HeaderText = "Họ và Tên";
            var phoneColumn = dgvPlayers.Columns["Phone"];
            if (phoneColumn != null) phoneColumn.HeaderText = "Số điện thoại";
            var emailColumn = dgvPlayers.Columns["Email"];
            if (emailColumn != null) emailColumn.HeaderText = "Email";
            var rankColumn = dgvPlayers.Columns["RankLevel"];
            if (rankColumn != null) rankColumn.HeaderText = "Hạng";
            var statusColumn = dgvPlayers.Columns["Status"];
            if (statusColumn != null) statusColumn.HeaderText = "Trạng thái";

            dgvPlayers.ClearSelection();
            dgvPlayers.ResumeLayout();
            _suppressSelectionChanged = false;

            if (selectPlayerId.HasValue)
            {
                foreach (DataGridViewRow row in dgvPlayers.Rows)
                {
                    if (row.Cells["Id"].Value is Guid id && id == selectPlayerId.Value)
                    {
                        row.Selected = true;
                        dgvPlayers.CurrentCell = row.Cells["FullName"];
                        return;
                    }
                }
            }
        }

        private async Task LoadPlayerTournamentsAsync(Guid playerId, CancellationToken token)
        {
            try
            {
                if (SupabaseClient.Instance == null) return;

                var partRes = await SupabaseClient.Instance
                    .From<TournamentParticipantModel>()
                    .Where(x => x.PlayerId == playerId)
                    .Get();

                if (token.IsCancellationRequested) return;

                var participantRecords = partRes.Models;
                if (participantRecords == null || participantRecords.Count == 0)
                {
                    dgvTournaments.DataSource = null;
                    lblTotalTournaments.Text = "Tổng số giải đã tham gia: 0";
                    return;
                }

                var tournamentIds = new HashSet<Guid>(participantRecords.Select(x => x.TournamentId));

                var matchingTournaments = _allTournamentsCache
                    .Where(t => tournamentIds.Contains(t.Id))
                    .OrderByDescending(t => t.Status == "ongoing")
                    .ThenByDescending(t => t.StartDate)
                    .ToList();

                dgvTournaments.SuspendLayout();
                dgvTournaments.DataSource = matchingTournaments.Select(t => new
                {
                    t.Title,
                    StartDate = t.StartDate.ToString("dd/MM/yyyy"),
                    EndDate = t.EndDate.ToString("dd/MM/yyyy"),
                    StatusText = GetStatusDisplay(t.Status)
                }).ToList();

                var titleColumn = dgvTournaments.Columns["Title"];
                if (titleColumn != null)
                {
                    titleColumn.HeaderText = "Tên giải đấu";
                    titleColumn.FillWeight = 200;
                }
                var startDateColumn = dgvTournaments.Columns["StartDate"];
                if (startDateColumn != null) startDateColumn.HeaderText = "Bắt đầu";
                var endDateColumn = dgvTournaments.Columns["EndDate"];
                if (endDateColumn != null) endDateColumn.HeaderText = "Kết thúc";
                var statusTextColumn = dgvTournaments.Columns["StatusText"];
                if (statusTextColumn != null) statusTextColumn.HeaderText = "Trạng thái";
                dgvTournaments.ResumeLayout();

                int ongoingCount = matchingTournaments.Count(t => t.Status == "ongoing");
                int completedCount = matchingTournaments.Count(t => t.Status == "completed");
                lblTotalTournaments.Text = $"Tổng số giải: {matchingTournaments.Count} (Đang đá: {ongoingCount} | Đã xong: {completedCount})";
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    MessageBox.Show($"Lỗi tải danh sách giải đấu: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string GetStatusDisplay(string status) => status switch
        {
            "ongoing" => "Đang diễn ra",
            "completed" => "Đã kết thúc",
            "draft" => "Sắp diễn ra",
            "cancelled" => "Đã hủy",
            _ => status
        };

        private async void BtnAdd_Click(object sender, EventArgs e)
        {
            if (!ValidateInputs(ignorePlayerId: null)) return;

            SetActionsEnabled(false);
            try
            {
                string avatarUrl = await UploadAvatarToSupabaseAsync(_selectedLocalImagePath);
                var newPlayer = new PlayerModel
                {
                    FullName = txtFullName.Text.Trim(),
                    Phone = txtPhone.Text.Trim(),
                    Email = txtEmail.Text.Trim().ToLowerInvariant(),
                    RankLevel = cbRankLevel.SelectedItem!.ToString()!,
                    Status = cbStatus.SelectedItem?.ToString() ?? "active",
                    AvatarUrl = avatarUrl,
                    CreatedAt = DateTime.UtcNow
                };

                var inserted = await SupabaseClient.Instance.From<PlayerModel>().Insert(newPlayer);
                Guid? createdId = inserted.Model?.Id;

                MessageBox.Show("Thêm cơ thủ mới thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadPlayerDataAsync(createdId);
                if (!createdId.HasValue) ClearForm();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi thêm cơ thủ: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetActionsEnabled(true);
            }
        }

        private async void BtnUpdate_Click(object sender, EventArgs e)
        {
            if (!_selectedPlayerId.HasValue)
            {
                MessageBox.Show("Vui lòng chọn cơ thủ cần cập nhật từ danh sách!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!ValidateInputs(ignorePlayerId: _selectedPlayerId.Value)) return;

            SetActionsEnabled(false);
            try
            {
                Guid targetId = _selectedPlayerId.Value;
                string avatarUrl = await UploadAvatarToSupabaseAsync(_selectedLocalImagePath);

                await SupabaseClient.Instance.From<PlayerModel>()
                    .Where(x => x.Id == targetId)
                    .Set(x => x.FullName, txtFullName.Text.Trim())
                    .Set(x => x.Phone, txtPhone.Text.Trim())
                    .Set(x => x.Email, txtEmail.Text.Trim().ToLowerInvariant())
                    .Set(x => x.RankLevel, cbRankLevel.SelectedItem!.ToString()!)
                    .Set(x => x.Status, cbStatus.SelectedItem?.ToString() ?? "active")
                    .Set(x => x.AvatarUrl, avatarUrl)
                    .Update();

                MessageBox.Show("Cập nhật thông tin cơ thủ thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadPlayerDataAsync(targetId);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi cập nhật cơ thủ: {ex.Message}", "Lỗi Supabase", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetActionsEnabled(true);
            }
        }

        private async void BtnDelete_Click(object sender, EventArgs e)
        {
            if (!_selectedPlayerId.HasValue)
            {
                MessageBox.Show("Vui lòng chọn cơ thủ cần xóa từ danh sách!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string playerName = txtFullName.Text.Trim();
            var confirm = MessageBox.Show(
                $"Bạn có chắc muốn xóa cơ thủ \"{playerName}\" khỏi hệ thống?\nThao tác này không thể hoàn tác.",
                "Xác nhận xóa",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            SetActionsEnabled(false);
            try
            {
                Guid targetId = _selectedPlayerId.Value;

                await SupabaseClient.Instance
                    .From<PlayerModel>()
                    .Where(x => x.Id == targetId)
                    .Delete();

                MessageBox.Show("Đã xóa cơ thủ thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ClearForm();
                await LoadPlayerDataAsync();
            }
            catch (Exception ex)
            {
                string msg = ex.Message.Contains("foreign key", StringComparison.OrdinalIgnoreCase) ||
                             ex.Message.Contains("23503", StringComparison.OrdinalIgnoreCase)
                    ? "Không thể xóa vì cơ thủ này đang có lịch sử tham gia giải đấu.\nHãy chuyển Trạng thái sang \"inactive\" thay vì xóa."
                    : $"Lỗi khi xóa cơ thủ: {ex.Message}";

                MessageBox.Show(msg, "Không thể xóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                SetActionsEnabled(true);
            }
        }

        #endregion

        #region Sự kiện chọn dòng (Debounce + Chạy song song)

        private async void DgvPlayers_SelectionChanged(object? sender, EventArgs e)
        {
            if (_suppressSelectionChanged) return;
            if (dgvPlayers.SelectedRows.Count == 0 || dgvPlayers.CurrentRow == null || dgvPlayers.CurrentRow.Cells["Id"].Value == null)
                return;

            _selectionCts?.Cancel();
            _selectionCts?.Dispose();
            _selectionCts = new CancellationTokenSource();
            var token = _selectionCts.Token;

            var row = dgvPlayers.CurrentRow;
            if (row.Cells["Id"].Value is Guid playerGuid) _selectedPlayerId = playerGuid;
            else if (Guid.TryParse(row.Cells["Id"].Value?.ToString(), out Guid parsedGuid)) _selectedPlayerId = parsedGuid;

            _selectedLocalImagePath = null;
            txtFullName.Text = row.Cells["FullName"].Value?.ToString() ?? string.Empty;
            txtPhone.Text = row.Cells["Phone"].Value?.ToString() ?? string.Empty;
            txtEmail.Text = row.Cells["Email"].Value?.ToString() ?? string.Empty;
            cbRankLevel.SelectedItem = row.Cells["RankLevel"].Value?.ToString();
            cbStatus.SelectedItem = row.Cells["Status"].Value?.ToString() ?? "active";

            string avatarUrl = row.Cells["AvatarUrl"].Value?.ToString() ?? string.Empty;
            txtAvatarUrl.Text = avatarUrl;

            try
            {
                await Task.Delay(150, token);

                var imgTask = LoadImageFromUrlAsync(avatarUrl, token);
                var tourTask = _selectedPlayerId.HasValue
                    ? LoadPlayerTournamentsAsync(_selectedPlayerId.Value, token)
                    : Task.CompletedTask;

                await Task.WhenAll(imgTask, tourTask);
            }
            catch (OperationCanceledException) { }
        }

        #endregion

        #region Trợ lý & Kiểm tra dữ liệu (Validation)

        private void TxtPhone_KeyPress(object? sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }
        }

        private void SetActionsEnabled(bool enabled)
        {
            btnAdd.Enabled = enabled;
            btnUpdate.Enabled = enabled;
            btnDelete.Enabled = enabled;
            btnClear.Enabled = enabled;
        }

        private void BtnClear_Click(object sender, EventArgs e) => ClearForm();

        private void ClearForm()
        {
            _selectionCts?.Cancel();
            _selectedPlayerId = null;
            _selectedLocalImagePath = null;

            _suppressSelectionChanged = true;
            dgvPlayers.ClearSelection();
            _suppressSelectionChanged = false;

            txtFullName.Clear();
            txtPhone.Clear();
            txtEmail.Clear();
            txtAvatarUrl.Clear();
            cbRankLevel.SelectedIndex = -1;
            cbStatus.SelectedIndex = 0;
            SetAvatarImage(null);
            dgvTournaments.DataSource = null;
            lblTotalTournaments.Text = "Tổng số giải đã tham gia: 0";
            txtFullName.Focus();
        }

        private bool ValidateInputs(Guid? ignorePlayerId)
        {
            // 1. Họ và tên
            string fullName = txtFullName.Text.Trim();
            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length < 2 || fullName.Length > 100)
            {
                MessageBox.Show("Họ và tên cơ thủ phải từ 2 đến 100 ký tự!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtFullName.Focus();
                return false;
            }
            if (fullName.Any(char.IsDigit))
            {
                MessageBox.Show("Họ và tên không được chứa chữ số!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtFullName.Focus();
                return false;
            }

            // 2. Số điện thoại: bắt đầu bằng 0 và đúng 10 chữ số
            string phone = txtPhone.Text.Trim();
            if (string.IsNullOrWhiteSpace(phone))
            {
                MessageBox.Show("Vui lòng nhập Số điện thoại!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPhone.Focus();
                return false;
            }
            if (!phone.StartsWith("0") || phone.Length != 10 || !PhoneRegex.IsMatch(phone))
            {
                MessageBox.Show("Số điện thoại phải bắt đầu bằng số 0 và gồm đúng 10 chữ số (ví dụ: 0912345678)!", "Sai định dạng SĐT", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPhone.Focus();
                txtPhone.SelectAll();
                return false;
            }
            if (_allPlayersCache.Any(p => p.Id != ignorePlayerId && string.Equals(p.Phone?.Trim(), phone, StringComparison.Ordinal)))
            {
                MessageBox.Show("Số điện thoại này đã được đăng ký cho cơ thủ khác!", "Trùng dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPhone.Focus();
                txtPhone.SelectAll();
                return false;
            }

            // 3. Email: bắt buộc @gmail.com, chặn ".." và mọi đuôi .vn, .com.com...
            string email = txtEmail.Text.Trim();
            if (string.IsNullOrWhiteSpace(email))
            {
                MessageBox.Show("Vui lòng nhập Email (@gmail.com)!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return false;
            }
            if (email.Any(char.IsWhiteSpace))
            {
                MessageBox.Show("Email không được chứa khoảng trắng!", "Sai định dạng Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }
            if (email.Contains(".."))
            {
                MessageBox.Show("Email không được chứa 2 dấu chấm liên tiếp (..)!", "Sai định dạng Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }
            if (!email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase) || email.Count(c => c == '@') != 1)
            {
                MessageBox.Show("Email bắt buộc phải có đuôi chính xác là @gmail.com (không chấp nhận .vn, .com.com hoặc tên miền khác)!", "Sai định dạng Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }
            if (!GmailRegex.IsMatch(email))
            {
                MessageBox.Show("Tên Email trước @gmail.com chỉ gồm chữ cái không dấu, số và dấu chấm đơn (không bắt đầu hoặc kết thúc bằng dấu chấm)!", "Sai định dạng Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }
            if (_allPlayersCache.Any(p => p.Id != ignorePlayerId && string.Equals(p.Email?.Trim(), email, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Email này đã được sử dụng bởi cơ thủ khác!", "Trùng dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                txtEmail.SelectAll();
                return false;
            }

            // 4. Hạng cơ thủ
            if (cbRankLevel.SelectedIndex < 0)
            {
                MessageBox.Show("Vui lòng chọn Hạng (Rank) cho cơ thủ!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cbRankLevel.Focus();
                return false;
            }

            return true;
        }

        #endregion
    }
}