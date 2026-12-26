using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PoolTournament.Models;

namespace PoolTournament.Services
{
    public sealed class AuthResult
    {
        public bool Success { get; }
        public string Message { get; }
        public User? User { get; }

        private AuthResult(bool success, string message, User? user)
        {
            Success = success;
            Message = message;
            User = user;
        }

        public static AuthResult Ok(User user, string message = "") => new(true, message, user);
        public static AuthResult Fail(string message) => new(false, message, null);
    }

    public static class AuthService
    {
        private static Supabase.Client Db =>
            SupabaseClient.Instance
            ?? throw new InvalidOperationException("Supabase chưa được khởi tạo.");

        public static async Task<List<User>> GetAllUsersAsync()
        {
            await SupabaseClient.InitializeAsync();
            var res = await Db.From<User>().Get();
            return res.Models ?? new List<User>();
        }

        public static async Task<int> GetPendingUsersCountAsync()
        {
            var users = await GetAllUsersAsync();
            return users.Count(u => UserStatus.Normalize(u.Status) == UserStatus.Pending);
        }

        // Đăng nhập bằng Username hoặc Gmail (không phân biệt hoa/thường)
        public static async Task<AuthResult> LoginAsync(string identifier, string password)
        {
            string id = (identifier ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrEmpty(password))
                return AuthResult.Fail("Vui lòng nhập đầy đủ tên đăng nhập/Gmail và mật khẩu.");

            var users = await GetAllUsersAsync();
            var user = users.FirstOrDefault(u =>
                string.Equals(u.Username?.Trim(), id, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(u.Email) &&
                 string.Equals(u.Email.Trim(), id, StringComparison.OrdinalIgnoreCase)));

            if (user == null || !PasswordHasher.Verify(password, user.PasswordHash))
                return AuthResult.Fail("Tên đăng nhập/Gmail hoặc mật khẩu không đúng.");

            string status = UserStatus.Normalize(user.Status);
            if (status == UserStatus.Pending)
                return AuthResult.Fail("Tài khoản Trọng tài của bạn đang chờ Quản trị viên phê duyệt.");
            if (status == UserStatus.Locked)
                return AuthResult.Fail("Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Quản trị viên.");
            if (status == UserStatus.Rejected)
                return AuthResult.Fail("Yêu cầu đăng ký tài khoản của bạn đã bị từ chối.");

            // Tự động nâng cấp hash SHA-256 cũ lên PBKDF2
            if (PasswordHasher.NeedsRehash(user.PasswordHash))
            {
                string upgraded = PasswordHasher.Hash(password);
                await Db.From<User>()
                    .Where(u => u.Id == user.Id)
                    .Set(u => u.PasswordHash, upgraded)
                    .Update();
                user.PasswordHash = upgraded;
            }

            user.Role = UserRole.Normalize(user.Role);
            user.Status = status;
            return AuthResult.Ok(user);
        }

        // Đăng ký tài khoản Trọng tài (trạng thái chờ duyệt)
        public static async Task<AuthResult> RegisterRefereeAsync(
            string fullName,
            string username,
            string email,
            string password)
        {
            string cleanName = fullName.Trim();
            string cleanUser = username.Trim().ToLowerInvariant();
            string cleanEmail = email.Trim().ToLowerInvariant();

            string? pwdErr = PasswordHasher.ValidateStrength(password);
            if (pwdErr != null) return AuthResult.Fail(pwdErr);

            var users = await GetAllUsersAsync();
            if (users.Any(u => string.Equals(u.Username?.Trim(), cleanUser, StringComparison.OrdinalIgnoreCase)))
                return AuthResult.Fail("Tên đăng nhập đã tồn tại trong hệ thống.");

            if (users.Any(u =>
                string.Equals(u.Email?.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(u.Username?.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase)))
                return AuthResult.Fail("Email này đã được sử dụng cho tài khoản khác.");

            var newUser = new User
            {
                Username = cleanUser,
                Email = cleanEmail,
                PasswordHash = PasswordHasher.Hash(password),
                FullName = cleanName,
                Role = UserRole.Referee,
                Status = UserStatus.Pending,
                MustChangePassword = false,
                CreatedAt = DateTime.UtcNow
            };

            var res = await Db.From<User>().Insert(newUser);
            return AuthResult.Ok(
                res.Models.FirstOrDefault() ?? newUser,
                "Đăng ký thành công! Tài khoản Trọng tài của bạn đang chờ Quản trị viên phê duyệt trước khi đăng nhập.");
        }

        // Tìm tài khoản theo Email (dùng cho Quên mật khẩu)
        public static async Task<User?> FindByEmailAsync(string email)
        {
            string cleanEmail = (email ?? string.Empty).Trim();
            if (cleanEmail.Length == 0) return null;

            var users = await GetAllUsersAsync();
            return users.FirstOrDefault(u =>
                string.Equals(u.Email?.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(u.Username?.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase));
        }

        // Tìm tài khoản theo Username hoặc Email (dùng cho kiểm tra đăng nhập sai)
        public static async Task<User?> FindByIdentifierAsync(string identifier)
        {
            string id = (identifier ?? string.Empty).Trim();
            if (id.Length == 0) return null;

            var users = await GetAllUsersAsync();
            return users.FirstOrDefault(u =>
                string.Equals(u.Username?.Trim(), id, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(u.Email) &&
                 string.Equals(u.Email.Trim(), id, StringComparison.OrdinalIgnoreCase)));
        }

        // Khóa tạm tài khoản khi nhập sai mật khẩu quá nhiều lần
        public static async Task LockUserTemporaryAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return;
            await SupabaseClient.InitializeAsync();
            await Db.From<User>()
                .Where(u => u.Id == userId)
                .Set(u => u.Status, UserStatus.Locked)
                .Update();
        }

        // Đổi mật khẩu (hỗ trợ cả đổi lần đầu bắt buộc và tự đổi trong menu)
        public static async Task<AuthResult> ChangePasswordAsync(
            User user,
            string? currentPassword,
            string newPassword,
            bool isForced)
        {
            string? pwdErr = PasswordHasher.ValidateStrength(newPassword);
            if (pwdErr != null) return AuthResult.Fail(pwdErr);

            if (!isForced)
            {
                if (string.IsNullOrEmpty(currentPassword) || !PasswordHasher.Verify(currentPassword, user.PasswordHash))
                    return AuthResult.Fail("Mật khẩu hiện tại không chính xác.");
            }

            if (PasswordHasher.Verify(newPassword, user.PasswordHash))
                return AuthResult.Fail("Mật khẩu mới không được trùng với mật khẩu hiện tại.");

            string newHash = PasswordHasher.Hash(newPassword);
            await SupabaseClient.InitializeAsync();
            await Db.From<User>()
                .Where(u => u.Id == user.Id)
                .Set(u => u.PasswordHash, newHash)
                .Set(u => u.MustChangePassword, false)
                .Update();

            user.PasswordHash = newHash;
            user.MustChangePassword = false;
            return AuthResult.Ok(user, "Đổi mật khẩu thành công!");
        }

        // Cập nhật mật khẩu sau khi xác thực OTP Quên mật khẩu
        public static async Task ResetPasswordByOtpAsync(string userId, string newPassword)
        {
            string? pwdErr = PasswordHasher.ValidateStrength(newPassword);
            if (pwdErr != null) throw new InvalidOperationException(pwdErr);

            string newHash = PasswordHasher.Hash(newPassword);
            await SupabaseClient.InitializeAsync();
            await Db.From<User>()
                .Where(u => u.Id == userId)
                .Set(u => u.PasswordHash, newHash)
                .Set(u => u.MustChangePassword, false)
                .Update();
        }

        // Admin đặt lại mật khẩu cho người dùng khác (ép đổi mật khẩu ở lần đăng nhập kế tiếp)
        public static async Task AdminResetPasswordAsync(string userId, string tempPassword)
        {
            if (!AuthSession.IsAdmin)
                throw new UnauthorizedAccessException("Chỉ Quản trị viên mới có quyền đặt lại mật khẩu.");

            string? pwdErr = PasswordHasher.ValidateStrength(tempPassword);
            if (pwdErr != null) throw new InvalidOperationException(pwdErr);

            string newHash = PasswordHasher.Hash(tempPassword);
            await SupabaseClient.InitializeAsync();
            await Db.From<User>()
                .Where(u => u.Id == userId)
                .Set(u => u.PasswordHash, newHash)
                .Set(u => u.MustChangePassword, true)
                .Update();
        }

        // Kiểm tra trùng Gmail trên bảng users (dùng trong PlayerForm)
        public static async Task<bool> IsEmailTakenInUsersAsync(string email, Guid? ignorePlayerId = null)
        {
            string cleanEmail = email.Trim().ToLowerInvariant();
            var users = await GetAllUsersAsync();
            return users.Any(u =>
                (!ignorePlayerId.HasValue || u.PlayerId != ignorePlayerId.Value) &&
                (string.Equals(u.Email?.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(u.Username?.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase)));
        }

        // Tự động tạo tài khoản Cơ thủ: Username = Gmail, Mật khẩu ban đầu = SĐT (đã băm), ép đổi lần đầu
        public static async Task<User> CreatePlayerAccountAsync(
            Guid playerId,
            string fullName,
            string email,
            string phone,
            string playerStatus)
        {
            if (!AuthSession.IsAdmin)
                throw new UnauthorizedAccessException("Chỉ Quản trị viên mới có quyền tạo tài khoản cơ thủ.");

            string cleanEmail = email.Trim().ToLowerInvariant();
            string cleanPhone = phone.Trim();
            string userStatus = string.Equals(playerStatus, "active", StringComparison.OrdinalIgnoreCase)
                ? UserStatus.Active
                : UserStatus.Locked;

            var account = new User
            {
                Username = cleanEmail,
                Email = cleanEmail,
                PasswordHash = PasswordHasher.Hash(cleanPhone),
                FullName = fullName.Trim(),
                Role = UserRole.Player,
                Status = userStatus,
                MustChangePassword = true,
                PlayerId = playerId,
                CreatedAt = DateTime.UtcNow
            };

            await SupabaseClient.InitializeAsync();
            var res = await Db.From<User>().Insert(account);
            return res.Models.FirstOrDefault() ?? account;
        }

        // Đồng bộ tài khoản Cơ thủ khi sửa hồ sơ ở PlayerForm
        public static async Task SyncPlayerAccountAsync(
            Guid playerId,
            string fullName,
            string email,
            string phone,
            string playerStatus)
        {
            if (!AuthSession.IsAdmin) return;

            var users = await GetAllUsersAsync();
            string cleanEmail = email.Trim().ToLowerInvariant();
            string cleanPhone = phone.Trim();

            var linked = users.FirstOrDefault(u => u.PlayerId == playerId)
                ?? users.FirstOrDefault(u =>
                    !u.PlayerId.HasValue &&
                    !string.IsNullOrWhiteSpace(cleanEmail) &&
                    string.Equals(u.Email?.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase));

            if (linked == null)
            {
                if (!string.IsNullOrWhiteSpace(cleanEmail) && !string.IsNullOrWhiteSpace(cleanPhone))
                    await CreatePlayerAccountAsync(playerId, fullName, cleanEmail, cleanPhone, playerStatus);
                return;
            }

            string linkedRole = UserRole.Normalize(linked.Role);
            Guid? linkedPid = playerId;

            // Nếu tài khoản đang giữ vai trò Trọng tài hoặc Admin:
            // KHÔNG khóa theo players.status="inactive", KHÔNG đổi Username, KHÔNG ghi đè mật khẩu
            if (linkedRole == UserRole.Referee || linkedRole == UserRole.Admin)
            {
                string targetEmail = string.IsNullOrWhiteSpace(cleanEmail)
                    ? (linked.Email ?? string.Empty)
                    : cleanEmail;

                await Db.From<User>()
                    .Where(u => u.Id == linked.Id)
                    .Set(u => u.FullName, fullName.Trim())
                    .Set(u => u.Email, targetEmail)
                    .Set(u => u.PlayerId, linkedPid)
                    .Update();
                return;
            }

            string mappedStatus = string.Equals(playerStatus, "active", StringComparison.OrdinalIgnoreCase)
                ? UserStatus.Active
                : UserStatus.Locked;

            if (linked.MustChangePassword && !string.IsNullOrWhiteSpace(cleanPhone))
            {
                await Db.From<User>()
                    .Where(u => u.Id == linked.Id)
                    .Set(u => u.FullName, fullName.Trim())
                    .Set(u => u.Email, cleanEmail)
                    .Set(u => u.Username, cleanEmail)
                    .Set(u => u.Status, mappedStatus)
                    .Set(u => u.PlayerId, linkedPid)
                    .Set(u => u.PasswordHash, PasswordHasher.Hash(cleanPhone))
                    .Update();
            }
            else
            {
                await Db.From<User>()
                    .Where(u => u.Id == linked.Id)
                    .Set(u => u.FullName, fullName.Trim())
                    .Set(u => u.Email, cleanEmail)
                    .Set(u => u.Username, cleanEmail)
                    .Set(u => u.Status, mappedStatus)
                    .Set(u => u.PlayerId, linkedPid)
                    .Update();
            }
        }
        public static async Task<int> SyncMissingPlayerAccountsAsync()
        {
            if (!AuthSession.IsAdmin) return 0;

            await SupabaseClient.InitializeAsync();
            var playersRes = await Db.From<PlayerModel>().Get();
            var players = playersRes.Models ?? new List<PlayerModel>();
            var users = await GetAllUsersAsync();

            var existingPlayerIds = new HashSet<Guid>(
                users.Where(u => u.PlayerId.HasValue).Select(u => u.PlayerId!.Value));
            var usedEmails = new HashSet<string>(
                users.SelectMany(u => new[] { u.Email, u.Username })
                     .Where(s => !string.IsNullOrWhiteSpace(s))
                     .Select(s => s!.Trim().ToLowerInvariant()));

            int created = 0;
            foreach (var p in players)
            {
                if (existingPlayerIds.Contains(p.Id)) continue;

                string cleanEmail = (p.Email ?? string.Empty).Trim().ToLowerInvariant();
                string cleanPhone = (p.Phone ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(cleanEmail) || string.IsNullOrWhiteSpace(cleanPhone))
                    continue;
                if (usedEmails.Contains(cleanEmail))
                    continue;

                await CreatePlayerAccountAsync(p.Id, p.FullName ?? cleanEmail, cleanEmail, cleanPhone, p.Status ?? "active");
                usedEmails.Add(cleanEmail);
                created++;
            }

            return created;
        }
        // Xóa tài khoản liên kết khi xóa cơ thủ ở PlayerForm
        public static async Task DeletePlayerAccountAsync(Guid playerId)
        {
            if (!AuthSession.IsAdmin) return;

            var users = await GetAllUsersAsync();
            var linked = users.FirstOrDefault(u => u.PlayerId == playerId);
            if (linked == null) return;

            string role = UserRole.Normalize(linked.Role);
            if (role == UserRole.Referee || role == UserRole.Admin)
                throw new InvalidOperationException(
                    $"Không thể xóa tài khoản \"{linked.Username}\" vì đang giữ vai trò {UserRole.Display(role)}. " +
                    "Hãy đổi vai trò ở mục Quản lý người dùng trước.");

            await Db.From<User>()
                .Where(u => u.Id == linked.Id)
                .Delete();
        }

        // Cập nhật trạng thái tài khoản (Admin)
        public static async Task UpdateUserStatusAsync(string userId, string newStatus)
        {
            if (!AuthSession.IsAdmin)
                throw new UnauthorizedAccessException("Chỉ Quản trị viên mới có quyền thay đổi trạng thái tài khoản.");

            if (AuthSession.CurrentUser?.Id == userId)
                throw new InvalidOperationException("Bạn không thể tự khóa hoặc từ chối tài khoản của chính mình.");

            await SupabaseClient.InitializeAsync();
            await Db.From<User>()
                .Where(u => u.Id == userId)
                .Set(u => u.Status, UserStatus.Normalize(newStatus))
                .Update();
        }

        // Cập nhật vai trò tài khoản (Admin)
        public static async Task UpdateUserRoleAsync(string userId, string newRole)
        {
            if (!AuthSession.IsAdmin)
                throw new UnauthorizedAccessException("Chỉ Quản trị viên mới có quyền thay đổi vai trò.");

            if (AuthSession.CurrentUser?.Id == userId)
                throw new InvalidOperationException("Bạn không thể tự thay đổi vai trò của chính mình.");

            string targetRole = UserRole.Normalize(newRole);
            var users = await GetAllUsersAsync();
            var target = users.FirstOrDefault(u => u.Id == userId)
                ?? throw new InvalidOperationException("Không tìm thấy tài khoản cần đổi vai trò.");

            string oldRole = UserRole.Normalize(target.Role);
            if (oldRole == targetRole) return;

            var playersRes = await Db.From<PlayerModel>().Get();
            var players = playersRes.Models ?? new List<PlayerModel>();

            PlayerModel? linkedPlayer = target.PlayerId.HasValue
                ? players.FirstOrDefault(p => p.Id == target.PlayerId.Value)
                : null;

            if (linkedPlayer == null && !string.IsNullOrWhiteSpace(target.Email))
            {
                string cleanEmail = target.Email.Trim();
                linkedPlayer = players.FirstOrDefault(p =>
                    !string.IsNullOrWhiteSpace(p.Email) &&
                    string.Equals(p.Email.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase));
            }

            if (targetRole == UserRole.Player && linkedPlayer == null)
                throw new InvalidOperationException(
                    $"Tài khoản \"{target.FullName}\" ({target.Username}) không nằm trong danh sách cơ thủ (players) nên không thể chuyển sang vai trò Cơ thủ.");

            bool needLinkPlayerId = linkedPlayer != null && target.PlayerId != linkedPlayer.Id;
            if (needLinkPlayerId)
            {
                Guid? linkedPid = linkedPlayer!.Id;
                await Db.From<User>()
                    .Where(u => u.Id == userId)
                    .Set(u => u.Role, targetRole)
                    .Set(u => u.PlayerId, linkedPid)
                    .Update();
            }
            else
            {
                await Db.From<User>()
                    .Where(u => u.Id == userId)
                    .Set(u => u.Role, targetRole)
                    .Update();
            }

            string? targetPlayerStatus = null;
            if (oldRole == UserRole.Player && targetRole == UserRole.Referee)
                targetPlayerStatus = "inactive";
            else if (oldRole == UserRole.Referee && targetRole == UserRole.Player)
                targetPlayerStatus = "active";

            if (linkedPlayer != null && targetPlayerStatus != null &&
                !string.Equals(linkedPlayer.Status, targetPlayerStatus, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    await Db.From<PlayerModel>()
                        .Where(p => p.Id == linkedPlayer.Id)
                        .Set(p => p.Status, targetPlayerStatus)
                        .Update();
                }
                catch (Exception ex)
                {
                    // Hoàn tác role (và PlayerId cũ nếu vừa gán bù) khi đồng bộ players lỗi
                    try
                    {
                        var rollback = Db.From<User>()
                            .Where(u => u.Id == userId)
                            .Set(u => u.Role, oldRole);
                        if (needLinkPlayerId)
                            rollback = rollback.Set(u => u.PlayerId, target.PlayerId);
                        await rollback.Update();
                    }
                    catch { }

                    throw new InvalidOperationException(
                        $"Không thể đồng bộ trạng thái cơ thủ (đã hoàn tác vai trò): {ex.Message}", ex);
                }
            }
        }
    }
}