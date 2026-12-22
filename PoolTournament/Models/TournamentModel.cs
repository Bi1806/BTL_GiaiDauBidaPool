using System;
using Newtonsoft.Json;
using Postgrest.Attributes;
using Postgrest.Models;

namespace PoolTournament.Models
{
    [Table("tournaments")]
    public class TournamentModel : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; }

        [Column("title")]
        public string Title { get; set; } = string.Empty;

        [Column("description")]
        public string Description { get; set; } = string.Empty;

        [Column("start_date")]
        public DateTime StartDate { get; set; }

        [Column("end_date")]
        public DateTime EndDate { get; set; }

        [Column("max_participants")]
        public int MaxParticipants { get; set; }

        [Column("status")]
        public string Status { get; set; } = string.Empty; // 'draft', 'ongoing', 'completed', 'cancelled'

        // Cấu hình lịch thi đấu (Giai đoạn 2)
        [Column("match_duration_minutes")]
        public int MatchDurationMinutes { get; set; } = 45;

        [Column("break_minutes")]
        public int BreakMinutes { get; set; } = 5;

        [Column("min_rest_minutes")]
        public int MinRestMinutes { get; set; } = 15;

        [Column("day_open_time")]
        public string DayOpenTime { get; set; } = "08:00";

        [Column("day_close_time")]
        public string DayCloseTime { get; set; } = "22:00";

        [Column("schedule_start_date")]
        public DateTime? ScheduleStartDate { get; set; }

        [Column("game_type")]
        public string GameType { get; set; } = "9-ball";

        [Column("venue", NullValueHandling.Include)]
        public string? Venue { get; set; }

        [Column("address", NullValueHandling.Include)]
        public string? Address { get; set; }

        [Column("organizer", NullValueHandling.Include)]
        public string? Organizer { get; set; }

        [Column("entry_fee", NullValueHandling.Include)]
        public decimal? EntryFee { get; set; }

        [Column("prize_pool", NullValueHandling.Include)]
        public decimal? PrizePool { get; set; }

        [Column("rules", NullValueHandling.Include)]
        public string? Rules { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }
}
