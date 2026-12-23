using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PoolTournament.Models;

namespace PoolTournament.Services
{
    public static class AuthSession
    {
        public static User? CurrentUser { get; private set; }

        public static bool IsAuthenticated => CurrentUser != null;
        public static string Role => UserRole.Normalize(CurrentUser?.Role);

        public static bool IsAdmin => IsAuthenticated && Role == UserRole.Admin;
        public static bool IsReferee => IsAuthenticated && Role == UserRole.Referee;
        public static bool IsPlayer => IsAuthenticated && Role == UserRole.Player;

        // Quyền theo từng phân hệ
        public static bool CanManageUsers => IsAdmin;
        public static bool CanManageTournaments => IsAdmin;
        public static bool CanManagePlayers => IsAdmin;
        public static bool CanManageDraw => IsAdmin;
        public static bool CanManageTables => IsAdmin;           // Thêm/sửa/xóa/bảo trì bàn
        public static bool CanManageSchedule => IsAdmin;         // Xếp/bỏ/tự động/cấu hình lịch
        public static bool CanUpdateMatchScore => IsAdmin || IsReferee; // Gán bàn & nhập tỉ số trận
        public static bool CanViewBracket => IsAuthenticated;
        public static bool CanViewSchedule => IsAuthenticated;
        public static bool CanViewTables => IsAuthenticated;
        public static bool CanViewStatistics => IsAuthenticated;

        public static string DisplayName =>
            string.IsNullOrWhiteSpace(CurrentUser?.FullName)
                ? (CurrentUser?.Username ?? "Khách")
                : CurrentUser!.FullName;

        public static string RoleDisplayName => UserRole.Display(CurrentUser?.Role);

        public static void Login(User user)
        {
            user.Role = UserRole.Normalize(user.Role);
            user.Status = UserStatus.Normalize(user.Status);
            CurrentUser = user;
        }

        public static void Logout() => CurrentUser = null;

        public static Color GetRoleColor(string? role) => UserRole.Normalize(role) switch
        {
            UserRole.Admin => Color.FromArgb(244, 196, 72),    // Vàng Gold
            UserRole.Referee => Color.FromArgb(56, 189, 248),  // Xanh Cyan
            UserRole.Player => Color.FromArgb(52, 211, 153),   // Xanh Ngọc
            _ => Color.FromArgb(148, 163, 184)
        };

        public static string GetInitials(string? fullName, string? fallback)
        {
            string src = string.IsNullOrWhiteSpace(fullName) ? (fallback ?? "U") : fullName.Trim();
            var parts = src.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
            return parts.Length == 1 && parts[0].Length > 0
                ? char.ToUpperInvariant(parts[0][0]).ToString()
                : "U";
        }

        // Chặn quyền ở tầng handler (phòng trường hợp gọi tắt hoặc bypass UI)
        public static bool EnsurePermission(bool allowed, string actionDescription, IWin32Window? owner = null)
        {
            if (allowed) return true;
            MessageBox.Show(
                owner,
                $"Bạn không có quyền thực hiện thao tác: {actionDescription}.\nVai trò hiện tại: {RoleDisplayName}.",
                "Không đủ quyền truy cập",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }
    }
}