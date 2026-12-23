using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PoolTournament.Models;

namespace PoolTournament.Services
{
    public static class PlayerRoleSyncService
    {
        private static Supabase.Client Db =>
            SupabaseClient.Instance
            ?? throw new InvalidOperationException("Supabase chưa được khởi tạo.");

        /// Tìm hồ sơ cơ thủ gắn với user (ưu tiên PlayerId, dự phòng theo Email).
        public static async Task<PlayerModel?> FindLinkedPlayerAsync(User user)
        {
            await SupabaseClient.InitializeAsync();
            var allPlayersRes = await Db.From<PlayerModel>().Get();
            var players = allPlayersRes.Models ?? new List<PlayerModel>();

            if (user.PlayerId.HasValue)
            {
                var byId = players.FirstOrDefault(p => p.Id == user.PlayerId.Value);
                if (byId != null) return byId;
            }

            string email = (user.Email ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(email))
                return null;

            return players.FirstOrDefault(p =>
                !string.IsNullOrWhiteSpace(p.Email) &&
                string.Equals(p.Email.Trim(), email, StringComparison.OrdinalIgnoreCase));
        }

        /// Tìm tài khoản user gắn với cơ thủ (ưu tiên PlayerId, dự phòng theo Email khi PlayerId trống).
        public static async Task<User?> FindUserByPlayerAsync(Guid playerId, string? email)
        {
            var users = await AuthService.GetAllUsersAsync();

            var byPid = users.FirstOrDefault(u => u.PlayerId == playerId);
            if (byPid != null) return byPid;

            string trimmedEmail = (email ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmedEmail))
                return null;

            return users.FirstOrDefault(u =>
                !u.PlayerId.HasValue &&
                !string.IsNullOrWhiteSpace(u.Email) &&
                string.Equals(u.Email.Trim(), trimmedEmail, StringComparison.OrdinalIgnoreCase));
        }

        /// Cập nhật trạng thái cơ thủ ("active" / "inactive").
        public static async Task UpdatePlayerStatusAsync(Guid playerId, string status)
        {
            await SupabaseClient.InitializeAsync();
            await Db.From<PlayerModel>()
                .Where(x => x.Id == playerId)
                .Set(x => x.Status, status)
                .Update();
        }
    }
}