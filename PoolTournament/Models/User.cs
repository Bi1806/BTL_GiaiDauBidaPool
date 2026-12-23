using Postgrest.Attributes;
using Postgrest.Models;
using System;
// Nếu project dùng gói cũ hơn thì đổi 2 dòng trên thành:
using Postgrest.Attributes;
using Postgrest.Models;

namespace PoolTournament.Models
{
    public static class UserRole
    {
        public const string Admin = "admin";
        public const string Referee = "referee";
        public const string Player = "player";

        public static string Normalize(string? role) => (role ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            Admin => Admin,
            Referee => Referee,
            Player => Player,
            _ => Player
        };

        public static string Display(string? role) => Normalize(role) switch
        {
            Admin => "Quản trị viên",
            Referee => "Trọng tài",
            Player => "Cơ thủ",
            _ => "Người dùng"
        };
    }

    public static class UserStatus
    {
        public const string Active = "active";
        public const string Pending = "pending";
        public const string Locked = "locked";
        public const string Rejected = "rejected";

        public static string Normalize(string? status) => (status ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            Active => Active,
            Pending => Pending,
            Locked => Locked,
            Rejected => Rejected,
            _ => Active
        };

        public static string Display(string? status) => Normalize(status) switch
        {
            Active => "Hoạt động",
            Pending => "Chờ duyệt",
            Locked => "Bị khóa",
            Rejected => "Từ chối",
            _ => status ?? ""
        };
    }

    [Table("users")]
    public class User : BaseModel
    {
        [PrimaryKey("id", false)]
        public string Id { get; set; } = string.Empty;

        [Column("username")]
        public string Username { get; set; } = string.Empty;

        [Column("email")]
        public string? Email { get; set; }

        [Column("password_hash")]
        public string PasswordHash { get; set; } = string.Empty;

        [Column("full_name")]
        public string FullName { get; set; } = string.Empty;

        [Column("role")]
        public string Role { get; set; } = UserRole.Referee;

        [Column("status")]
        public string Status { get; set; } = UserStatus.Active;

        [Column("must_change_password")]
        public bool MustChangePassword { get; set; }

        [Column("player_id")]
        public Guid? PlayerId { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}