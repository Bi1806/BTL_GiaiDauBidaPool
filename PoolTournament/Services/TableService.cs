using PoolTournament.Models;

namespace PoolTournament.Services
{
    // ==========================================
    // DTO HIỂN THỊ BÀN ĐẤU
    // ==========================================
    public record TableSummary(
        int Total,
        int Available,
        int InUse,
        int Maintenance,
        int Inactive);

    public record ActiveMatchInfo(
        Guid MatchId,
        string TournamentTitle,
        string RoundDisplay,
        int MatchNumber,
        string Player1Name,
        string Player2Name,
        int Score1,
        int Score2,
        string MatchStatus,
        int RaceTo = 9);   // race theo loại bi của giải (8 bi = 8, 9 bi = 9, 10 bi = 10)

    public record TableOverview(
        TournamentTable Table,
        ActiveMatchInfo? CurrentMatch)
    {
        public string StatusDisplay => TableService.FormatStatus(Table.Status);
    }

    public record PendingMatchOption(
        Guid MatchId,
        Guid TournamentId,
        string TournamentTitle,
        string RoundDisplay,
        string RoundName,
        int MatchNumber,
        string Player1Name,
        string Player2Name,
        Guid? TableId,
        DateTime? ScheduledTimeUtc,
        int EstimatedMinutes)
    {
        public DateTime? ScheduledTimeLocal => ScheduledTimeUtc.HasValue
            ? TournamentService.FromDbLocal(ScheduledTimeUtc.Value)
            : null;

        public string DisplayText
        {
            get
            {
                string time = ScheduledTimeLocal.HasValue ? $" | Dự kiến: {ScheduledTimeLocal:dd/MM HH:mm}" : "";
                return $"[{TournamentTitle}] {RoundDisplay} - Trận #{MatchNumber}: {Player1Name} vs {Player2Name}{time}";
            }
        }
    }

    // ==========================================
    // SERVICE QUẢN LÝ BÀN ĐẤU
    // ==========================================
    public static class TableService
    {
        private static Supabase.Client Db =>
            SupabaseClient.Instance
            ?? throw new InvalidOperationException("Supabase chưa được khởi tạo.");

        public static string FormatStatus(string? status) => status switch
        {
            TableStatus.Available => "Trống",
            TableStatus.InUse => "Đang đấu",
            TableStatus.Maintenance => "Bảo trì",
            _ => status ?? ""
        };

        // ---------- ĐỌC DỮ LIỆU ----------

        public static async Task<List<TournamentTable>> GetAllTablesAsync()
        {
            var res = await Db.From<TournamentTable>().Get();
            return res.Models
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.TableName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static async Task<List<TableOverview>> GetTablesOverviewAsync(
            string? statusFilter = null,
            string? keyword = null)
        {
            var tables = await GetAllTablesAsync();

            var filtered = tables.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(statusFilter))
                filtered = filtered.Where(t => t.Status == statusFilter);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                string kw = keyword.Trim();
                filtered = filtered.Where(t =>
                    (t.TableName ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    (t.TableType ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    (t.Location ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase));
            }

            var list = filtered.ToList();
            var matchIds = list
                .Where(t => t.CurrentMatchId.HasValue)
                .Select(t => t.CurrentMatchId!.Value)
                .ToHashSet();

            var matchInfos = await LoadActiveMatchesAsync(matchIds);

            return list.Select(t =>
            {
                ActiveMatchInfo? info = null;
                if (t.CurrentMatchId.HasValue)
                    matchInfos.TryGetValue(t.CurrentMatchId.Value, out info);
                return new TableOverview(t, info);
            }).ToList();
        }

        public static async Task<TableSummary> GetSummaryAsync()
        {
            var tables = await GetAllTablesAsync();
            return new TableSummary(
                Total: tables.Count,
                Available: tables.Count(t => t.IsActive && t.Status == TableStatus.Available),
                InUse: tables.Count(t => t.IsActive && t.Status == TableStatus.InUse),
                Maintenance: tables.Count(t => t.IsActive && t.Status == TableStatus.Maintenance),
                Inactive: tables.Count(t => !t.IsActive));
        }

        private static async Task<Dictionary<Guid, ActiveMatchInfo>> LoadActiveMatchesAsync(HashSet<Guid> matchIds)
        {
            var result = new Dictionary<Guid, ActiveMatchInfo>();
            if (matchIds.Count == 0) return result;

            var matchRes = await Db.From<MatchModel>().Get();
            var matches = matchRes.Models.Where(m => matchIds.Contains(m.Id)).ToList();
            if (matches.Count == 0) return result;

            var tourRes = await Db.From<TournamentModel>().Get();
            var tours = tourRes.Models.ToDictionary(t => t.Id, t => t.Title ?? "");
            var races = tourRes.Models.ToDictionary(t => t.Id, t => TournamentService.RaceFor(t));

            var playerRes = await Db.From<PlayerModel>().Get();
            var players = playerRes.Models.ToDictionary(p => p.Id, p => p.FullName ?? "");

            foreach (var m in matches)
            {
                string tourTitle = tours.TryGetValue(m.TournamentId, out var tt) ? tt : "(Không rõ giải)";
                string p1 = m.Player1Id.HasValue && players.TryGetValue(m.Player1Id.Value, out var n1) ? n1 : "Chưa xác định";
                string p2 = m.Player2Id.HasValue && players.TryGetValue(m.Player2Id.Value, out var n2) ? n2 : "Chưa xác định";

                result[m.Id] = new ActiveMatchInfo(
                    MatchId: m.Id,
                    TournamentTitle: tourTitle,
                    RoundDisplay: RoundCode.Display(m.RoundName),
                    MatchNumber: m.MatchNumber,
                    Player1Name: p1,
                    Player2Name: p2,
                    Score1: m.ScorePlayer1,
                    Score2: m.ScorePlayer2,
                    MatchStatus: m.Status,
                    RaceTo: races.TryGetValue(m.TournamentId, out var race) ? race : 9);
            }

            return result;
        }

        public static async Task<List<PendingMatchOption>> GetPendingMatchesForAssignAsync(Guid? forTableId = null)
        {
            var tourRes = await Db.From<TournamentModel>()
                .Where(t => t.Status == TournamentStatus.Ongoing)
                .Get();
            var ongoingTours = tourRes.Models.ToDictionary(t => t.Id, t => t.Title ?? "");
            if (ongoingTours.Count == 0) return new List<PendingMatchOption>();

            var matchRes = await Db.From<MatchModel>()
                .Where(m => m.Status == MatchStatus.Pending)
                .Get();

            var occupiedMatchIds = (await Db.From<TournamentTable>()
                    .Where(t => t.Status == TableStatus.InUse)
                    .Get())
                .Models
                .Where(t => t.CurrentMatchId.HasValue)
                .Select(t => t.CurrentMatchId!.Value)
                .ToHashSet();

            var candidates = matchRes.Models
                .Where(m => ongoingTours.ContainsKey(m.TournamentId)
                            && m.Player1Id.HasValue
                            && m.Player2Id.HasValue
                            && !occupiedMatchIds.Contains(m.Id))
                .ToList();

            if (candidates.Count == 0) return new List<PendingMatchOption>();

            var playerRes = await Db.From<PlayerModel>().Get();
            var players = playerRes.Models.ToDictionary(p => p.Id, p => p.FullName ?? "");

            var options = candidates.Select(m => new PendingMatchOption(
                MatchId: m.Id,
                TournamentId: m.TournamentId,
                TournamentTitle: ongoingTours[m.TournamentId],
                RoundDisplay: RoundCode.Display(m.RoundName),
                RoundName: m.RoundName ?? string.Empty,
                MatchNumber: m.MatchNumber,
                Player1Name: players.TryGetValue(m.Player1Id!.Value, out var n1) ? n1 : "?",
                Player2Name: players.TryGetValue(m.Player2Id!.Value, out var n2) ? n2 : "?",
                TableId: m.TableId,
                ScheduledTimeUtc: m.ScheduledTime,
                EstimatedMinutes: m.EstimatedMinutes
            )).ToList();

            DateTime now = DateTime.Now;
            int GroupOf(PendingMatchOption x)
            {
                bool thisTable = forTableId.HasValue && x.TableId == forTableId.Value && x.ScheduledTimeUtc.HasValue;
                if (thisTable) return 0; // đủ điều kiện + đã xếp cho chính bàn này
                if (x.ScheduledTimeUtc.HasValue) return 1; // đã có lịch (bàn khác hoặc chưa gán bàn)
                return 2; // đủ điều kiện còn lại
            }

            DateTime SortTime(PendingMatchOption x)
            {
                var local = x.ScheduledTimeLocal;
                if (!local.HasValue) return DateTime.MaxValue;
                // Ưu tiên trận sắp tới; trận quá giờ đưa xuống cuối trong cùng nhóm thời gian
                return local.Value >= now ? local.Value : local.Value.AddYears(100);
            }

            return options
                .OrderBy(GroupOf)
                .ThenBy(SortTime)
                .ThenBy(x => x.TournamentTitle, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x => string.Equals(x.RoundName, RoundCode.Group, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(x => x.MatchNumber)
                .ToList();
        }

        // ---------- THÊM / SỬA / XÓA ----------

        public static async Task<TournamentTable> CreateTableAsync(
            string tableName,
            string? tableType,
            string? location,
            int sortOrder,
            bool isActive = true)
        {
            string name = ValidateTableFields(tableName, sortOrder);

            var existing = await GetAllTablesAsync();
            if (existing.Any(t => string.Equals(t.TableName?.Trim(), name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"Bàn \"{name}\" đã tồn tại.");

            var now = DateTime.UtcNow;
            var model = new TournamentTable
            {
                Id = Guid.NewGuid(),
                TableName = name,
                TableType = (tableType ?? "").Trim(),
                Location = (location ?? "").Trim(),
                SortOrder = sortOrder,
                IsActive = isActive,
                Status = TableStatus.Available,
                CurrentMatchId = null,
                CreatedAt = now,
                UpdatedAt = now
            };

            var res = await Db.From<TournamentTable>().Insert(model);
            return res.Models.FirstOrDefault() ?? model;
        }

        public static async Task<TournamentTable> UpdateTableAsync(
            Guid tableId,
            string tableName,
            string? tableType,
            string? location,
            int sortOrder,
            bool isActive)
        {
            string name = ValidateTableFields(tableName, sortOrder);

            var tables = await GetAllTablesAsync();
            var current = tables.FirstOrDefault(t => t.Id == tableId)
                ?? throw new InvalidOperationException("Không tìm thấy bàn đấu.");

            if (tables.Any(t => t.Id != tableId &&
                string.Equals(t.TableName?.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Tên bàn \"{name}\" đã được sử dụng.");
            }

            if (!isActive && (current.Status == TableStatus.InUse || current.CurrentMatchId.HasValue))
                throw new InvalidOperationException("Bàn đang có trận thi đấu, không thể tạm ngưng hoạt động.");

            current.TableName = name;
            current.TableType = (tableType ?? "").Trim();
            current.Location = (location ?? "").Trim();
            current.SortOrder = sortOrder;
            current.IsActive = isActive;
            current.UpdatedAt = DateTime.UtcNow;

            var res = await Db.From<TournamentTable>().Update(current);
            return res.Models.FirstOrDefault() ?? current;
        }

        public static async Task DeleteTableAsync(Guid tableId)
        {
            var table = await Db.From<TournamentTable>()
                .Where(x => x.Id == tableId)
                .Single()
                ?? throw new InvalidOperationException("Không tìm thấy bàn đấu.");

            if (table.Status == TableStatus.InUse || table.CurrentMatchId.HasValue)
                throw new InvalidOperationException("Bàn đang có trận thi đấu, không thể xóa.");

            // Gỡ liên kết table_id ở các trận cũ (nếu có) để tránh lỗi khóa ngoại
            var matchRes = await Db.From<MatchModel>()
                .Where(x => x.TableId == tableId)
                .Get();

            if (matchRes.Models.Any(m => m.Status == MatchStatus.Ongoing))
                throw new InvalidOperationException("Vẫn còn trận đấu đang diễn ra gắn với bàn này.");

            foreach (var m in matchRes.Models)
            {
                Guid mid = m.Id;
#pragma warning disable CS8603
                await Db.From<MatchModel>()
                    .Where(x => x.Id == mid)
                    .Set(x => x.TableId, (Guid?)null)
                    .Update();
#pragma warning restore CS8603
            }

            await Db.From<TournamentTable>()
                .Where(x => x.Id == tableId)
                .Delete();
        }

        // ---------- TRẠNG THÁI & GIẢI PHÓNG BÀN ----------

        public static async Task SetMaintenanceAsync(Guid tableId, bool maintenance)
        {
            var table = await Db.From<TournamentTable>()
                .Where(x => x.Id == tableId)
                .Single()
                ?? throw new InvalidOperationException("Không tìm thấy bàn đấu.");

            if (table.Status == TableStatus.InUse || table.CurrentMatchId.HasValue)
                throw new InvalidOperationException(
                    "Bàn đang có trận thi đấu. Hãy hoàn tất hoặc giải phóng bàn trước khi chuyển trạng thái bảo trì.");

            if (!table.IsActive)
                throw new InvalidOperationException(
                    "Bàn đang ngừng hoạt động. Hãy kích hoạt lại bàn trước khi đổi trạng thái.");

            table.Status = maintenance ? TableStatus.Maintenance : TableStatus.Available;
            table.UpdatedAt = DateTime.UtcNow;
            await Db.From<TournamentTable>().Update(table);
        }

        public static async Task ForceReleaseTableAsync(Guid tableId)
        {
            var table = await Db.From<TournamentTable>()
                .Where(x => x.Id == tableId)
                .Single()
                ?? throw new InvalidOperationException("Không tìm thấy bàn đấu.");

            if (table.CurrentMatchId.HasValue)
            {
                Guid matchId = table.CurrentMatchId.Value;
                var match = await Db.From<MatchModel>()
                    .Where(x => x.Id == matchId)
                    .Single();

                if (match != null && match.Status != MatchStatus.Completed)
                {
#pragma warning disable CS8603
                    await Db.From<MatchModel>()
                        .Where(x => x.Id == matchId)
                        .Set(x => x.TableId, (Guid?)null)
                        .Set(x => x.Status, MatchStatus.Pending)
                        .Update();
#pragma warning restore CS8603
                }
            }

            await TournamentService.ReleaseTableAsync(tableId);
        }

        // ---------- HELPER ----------

        private static string ValidateTableFields(string tableName, int sortOrder)
        {
            string name = (tableName ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Tên bàn không được để trống.");

            if (sortOrder < 0)
                throw new ArgumentException("Thứ tự hiển thị phải lớn hơn hoặc bằng 0.");

            return name;
        }
    }
}
