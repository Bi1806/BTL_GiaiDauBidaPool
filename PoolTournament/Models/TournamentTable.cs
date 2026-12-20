using System;
using Newtonsoft.Json;
using Postgrest.Attributes;
using Postgrest.Models;

namespace PoolTournament.Models
{
    [Table("tables")]
    public class TournamentTable : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; }

        [Column("table_name")]
        public new string TableName { get; set; } = "";

        [Column("status")]
        public string Status { get; set; } = string.Empty;

        [Column("table_type")]
        public string TableType { get; set; } = string.Empty;

        [Column("location")]
        public string Location { get; set; } = string.Empty;

        [Column("sort_order")]
        public int SortOrder { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; }

        [Column("current_match_id", NullValueHandling = NullValueHandling.Include)]
        public Guid? CurrentMatchId { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }
    }
}