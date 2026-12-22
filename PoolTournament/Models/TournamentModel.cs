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