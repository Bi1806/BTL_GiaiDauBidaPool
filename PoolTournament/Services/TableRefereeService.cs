using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Postgrest.Attributes;
using Postgrest.Models;
using PoolTournament.Models;

namespace PoolTournament.Services
{
    [Table("tables")]
    public class TableRefereeRow : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; }

        [Column("status")]
        public string Status { get; set; } = string.Empty;

        [Column("assigned_referee_id")]
        public Guid? AssignedRefereeId { get; set; }
    }

    public sealed class RefereeTournamentConflict
    {
        public Guid TournamentId { get; init; }
        public string TournamentTitle { get; init; } = string.Empty;
        public string Reason { get; init; } = string.Empty;
    }

    public sealed class TableTournamentContext
    {
        // tableId -> giải đấu đang gắn với bàn
        public Dictionary<Guid, (Guid TournamentId, string Title)> TournamentByTable { get; } = new();

        // refereeUserId -> toàn bộ giải đấu trọng tài đó có tên (kể cả từ participants và matches)
        public Dictionary<Guid, Dictionary<Guid, string>> TournamentsByRefereeUser { get; } = new();

        // refereeUserId -> các giải chưa kết thúc/hủy (chỉ dùng để hiển thị lưu ý trên bàn trống)
        public Dictionary<Guid, Dictionary<Guid, string>> ActiveTournamentsByRefereeUser { get; } = new();

        public (Guid TournamentId, string Title)? GetTableTournament(Guid tableId) =>
            TournamentByTable.TryGetValue(tableId, out var t) ? t : null;

        public RefereeTournamentConflict? GetConflict(Guid tableId, Guid refereeUserId)
        {
            if (!TournamentByTable.TryGetValue(tableId, out var tableTour))
                return null;

            if (!TournamentsByRefereeUser.TryGetValue(refereeUserId, out var refTours))
                return null;

            if (!refTours.ContainsKey(tableTour.TournamentId))
                return null;

            return new RefereeTournamentConflict
            {
                TournamentId = tableTour.TournamentId,
                TournamentTitle = tableTour.Title,
                Reason = $"đang có tên trong giải \"{tableTour.Title}\""
            };
        }

        public List<string> GetActiveTournamentTitlesForReferee(Guid refereeUserId) =>
            ActiveTournamentsByRefereeUser.TryGetValue(refereeUserId, out var map)
                ? map.Values.OrderBy(v => v, StringComparer.OrdinalIgnoreCase).ToList()
                : new List<string>();
    }

    public static class TableRefereeService
    {
        private static Supabase.Client Db =>
            SupabaseClient.Instance
            ?? throw new InvalidOperationException("Supabase chưa được khởi tạo.");

        public static async Task<List<TableRefereeRow>> GetAllTableRowsAsync()
        {
            await SupabaseClient.InitializeAsync();
            var res = await Db.From<TableRefereeRow>().Get();
            return res.Models ?? new List<TableRefereeRow>();
        }

        public static async Task<TableRefereeRow?> GetTableRowAsync(Guid tableId)
        {
            await SupabaseClient.InitializeAsync();
            var res = await Db.From<TableRefereeRow>()
                .Where(x => x.Id == tableId)
                .Get();
            return res.Models?.FirstOrDefault();
        }

        public static async Task<Guid?> GetAssignedRefereeIdAsync(Guid tableId)
        {
            var row = await GetTableRowAsync(tableId);
            return row?.AssignedRefereeId;
        }

        public static async Task<List<User>> GetActiveRefereesAsync()
        {
            var users = await AuthService.GetAllUsersAsync();
            return users
                .Where(u =>
                    UserRole.Normalize(u.Role) == UserRole.Referee &&
                    UserStatus.Normalize(u.Status) == UserStatus.Active)
                .OrderBy(u => u.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// Xây dựng bản đồ xung đột giữa bàn đấu (giải đang thi đấu) và danh sách giải của từng trọng tài.
        /// throwOnMatchError = true dùng cho các thao tác kiểm tra bảo mật / ghi DB để chặn an toàn khi lỗi mạng.
        public static async Task<TableTournamentContext> BuildTournamentContextAsync(
            List<User>? users = null,
            List<TableRefereeRow>? tableRows = null,
            bool throwOnMatchError = false)
        {
            await SupabaseClient.InitializeAsync();

            var ctx = new TableTournamentContext();

            var usersTask = users != null ? Task.FromResult(users) : AuthService.GetAllUsersAsync();
            var rowsTask = tableRows != null ? Task.FromResult(tableRows) : GetAllTableRowsAsync();
            var playersTask = Db.From<PlayerModel>().Get();
            var toursTask = Db.From<TournamentModel>().Get();
            var partsTask = Db.From<TournamentParticipantModel>().Get();

            await Task.WhenAll(usersTask, rowsTask, playersTask, toursTask, partsTask);

            var allUsers = usersTask.Result;
            var allRows = rowsTask.Result;
            var players = playersTask.Result.Models ?? new List<PlayerModel>();
            var tournaments = toursTask.Result.Models ?? new List<TournamentModel>();
            var participants = partsTask.Result.Models ?? new List<TournamentParticipantModel>();

            var tourById = tournaments.ToDictionary(t => t.Id, t => t);
            string GetTourTitle(Guid tourId) =>
                tourById.TryGetValue(tourId, out var t) && !string.IsNullOrWhiteSpace(t.Title)
                    ? t.Title.Trim()
                    : "giải đấu";

            bool IsActiveTournament(Guid tourId) =>
                tourById.TryGetValue(tourId, out var t) &&
                !string.Equals(t.Status, "completed", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(t.Status, "cancelled", StringComparison.OrdinalIgnoreCase);

            // Ánh xạ email -> playerId cho tài khoản cũ chưa gắn PlayerId
            var playerIdByEmail = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in players)
            {
                if (!string.IsNullOrWhiteSpace(p.Email))
                    playerIdByEmail.TryAdd(p.Email.Trim(), p.Id);
            }

            // Ánh xạ userId trọng tài <-> playerId
            var refUserIdsByPlayerId = new Dictionary<Guid, List<Guid>>();
            void LinkRefToPlayer(Guid refUserId, Guid playerId)
            {
                if (!refUserIdsByPlayerId.TryGetValue(playerId, out var list))
                {
                    list = new List<Guid>();
                    refUserIdsByPlayerId[playerId] = list;
                }
                if (!list.Contains(refUserId))
                    list.Add(refUserId);
            }

            foreach (var u in allUsers)
            {
                if (UserRole.Normalize(u.Role) != UserRole.Referee) continue;
                if (!Guid.TryParse(u.Id, out Guid uid)) continue;

                if (u.PlayerId.HasValue)
                {
                    LinkRefToPlayer(uid, u.PlayerId.Value);
                }
                else if (!string.IsNullOrWhiteSpace(u.Email) &&
                         playerIdByEmail.TryGetValue(u.Email.Trim(), out Guid pid))
                {
                    LinkRefToPlayer(uid, pid);
                }
            }

            void RecordRefTournament(Guid refUserId, Guid tourId)
            {
                string title = GetTourTitle(tourId);
                if (!ctx.TournamentsByRefereeUser.TryGetValue(refUserId, out var allMap))
                {
                    allMap = new Dictionary<Guid, string>();
                    ctx.TournamentsByRefereeUser[refUserId] = allMap;
                }
                allMap[tourId] = title;

                if (IsActiveTournament(tourId))
                {
                    if (!ctx.ActiveTournamentsByRefereeUser.TryGetValue(refUserId, out var activeMap))
                    {
                        activeMap = new Dictionary<Guid, string>();
                        ctx.ActiveTournamentsByRefereeUser[refUserId] = activeMap;
                    }
                    activeMap[tourId] = title;
                }
            }

            // 1. Nạp từ bảng đăng ký tham gia giải (tournament_participants)
            foreach (var part in participants)
            {
                if (refUserIdsByPlayerId.TryGetValue(part.PlayerId, out var refUserIds))
                {
                    foreach (var refUid in refUserIds)
                        RecordRefTournament(refUid, part.TournamentId);
                }
            }

            // 2. Quét trận đấu của các giải chưa kết thúc/hủy để biết bàn nào thuộc giải nào
            //    (và bắt luôn nếu cơ thủ có tên trong lịch đấu dù thiếu dòng trong participants)
            var candidateTours = tournaments
                .Where(t => IsActiveTournament(t.Id))
                .ToList();

            var matchTasks = candidateTours.Select(async tour =>
            {
                try
                {
                    var matches = await TournamentService.GetMatchesAsync(tour.Id) ?? new List<MatchModel>();
                    return (Tour: tour, Matches: matches);
                }
                catch
                {
                    if (throwOnMatchError) throw;
                    return (Tour: tour, Matches: new List<MatchModel>());
                }
            }).ToList();

            var tourMatches = await Task.WhenAll(matchTasks);
            var inUseTableIds = new HashSet<Guid>(
                allRows
                    .Where(r => string.Equals(r.Status, TableStatus.InUse, StringComparison.OrdinalIgnoreCase))
                    .Select(r => r.Id));
            var pendingByTable = new Dictionary<Guid, (Guid TournamentId, string Title)>();

            foreach (var (tour, matches) in tourMatches)
            {
                string title = GetTourTitle(tour.Id);
                foreach (var m in matches)
                {
                    if (m.Player1Id.HasValue && refUserIdsByPlayerId.TryGetValue(m.Player1Id.Value, out var r1List))
                    {
                        foreach (var refUid in r1List) RecordRefTournament(refUid, tour.Id);
                    }
                    if (m.Player2Id.HasValue && refUserIdsByPlayerId.TryGetValue(m.Player2Id.Value, out var r2List))
                    {
                        foreach (var refUid in r2List) RecordRefTournament(refUid, tour.Id);
                    }

                    if (!m.TableId.HasValue) continue;
                    Guid tid = m.TableId.Value;

                    if (m.Status == MatchStatus.Ongoing)
                    {
                        ctx.TournamentByTable[tid] = (tour.Id, title);
                    }
                    else if (m.Status == MatchStatus.Pending && inUseTableIds.Contains(tid))
                    {
                        pendingByTable.TryAdd(tid, (tour.Id, title));
                    }
                }
            }

            foreach (var kv in pendingByTable)
                ctx.TournamentByTable.TryAdd(kv.Key, kv.Value);

            return ctx;
        }

        public static async Task<RefereeTournamentConflict?> GetTournamentConflictAsync(Guid tableId, Guid refereeUserId)
        {
            var row = await GetTableRowAsync(tableId);
            if (row == null) return null;

            var users = await AuthService.GetAllUsersAsync();
            var ctx = await BuildTournamentContextAsync(users, new List<TableRefereeRow> { row }, throwOnMatchError: true);
            return ctx.GetConflict(tableId, refereeUserId);
        }

        // Admin phân công (hoặc bỏ phân công khi refereeId == null) trọng tài vào bàn
        public static async Task AssignRefereeAsync(Guid tableId, Guid? refereeId)
        {
            if (!AuthSession.IsAdmin)
                throw new UnauthorizedAccessException("Chỉ Quản trị viên mới có quyền phân công trọng tài.");

            await SupabaseClient.InitializeAsync();

            if (refereeId.HasValue)
            {
                var rowsTask = GetAllTableRowsAsync();
                var usersTask = AuthService.GetAllUsersAsync();
                await Task.WhenAll(rowsTask, usersTask);

                var rows = rowsTask.Result;
                var users = usersTask.Result;

                bool busyElsewhere = rows.Any(r =>
                    r.Id != tableId &&
                    r.AssignedRefereeId.HasValue &&
                    r.AssignedRefereeId.Value == refereeId.Value);

                if (busyElsewhere)
                    throw new InvalidOperationException(
                        "Trọng tài này hiện đang được phân công ở bàn khác.\nHãy chờ hết trận hoặc gỡ phân công ở bàn đó trước!");

                var ctx = await BuildTournamentContextAsync(users, rows, throwOnMatchError: true);
                var conflict = ctx.GetConflict(tableId, refereeId.Value);
                if (conflict != null)
                    throw new InvalidOperationException(
                        $"Không thể phân công vì trọng tài này {conflict.Reason}.\nTrọng tài có tên trong giải đấu không được bắt bàn có trận của giải đó!");
            }

            try
            {
                await Db.From<TableRefereeRow>()
                    .Where(x => x.Id == tableId)
                    .Set(x => x.AssignedRefereeId, refereeId)
                    .Update();
            }
            catch (Exception ex) when (
                ex.Message.Contains("23505", StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("uq_tables_assigned_referee", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Trọng tài này vừa được phân công vào bàn khác. Vui lòng tải lại và chọn lại!", ex);
            }

            await SyncMatchRefereeNameAsync(tableId, refereeId);
        }

        public static async Task ClearRefereeAsync(Guid tableId)
        {
            await SupabaseClient.InitializeAsync();
            Guid? emptyRef = null;
            await Db.From<TableRefereeRow>()
                .Where(x => x.Id == tableId)
                .Set(x => x.AssignedRefereeId, emptyRef)
                .Update();

            await SyncMatchRefereeNameAsync(tableId, null);
        }

        // Đồng bộ tên trọng tài sang trận đang gắn với bàn (để trang Lịch thi đấu hiển thị)
        private static async Task SyncMatchRefereeNameAsync(Guid tableId, Guid? refereeId)
        {
            var table = await Db.From<TournamentTable>()
                .Where(x => x.Id == tableId)
                .Single();
            if (table?.CurrentMatchId == null) return;   // bàn chưa có trận
            Guid matchId = table.CurrentMatchId.Value;

            string? refereeName = null;
            if (refereeId.HasValue)
            {
                var users = await AuthService.GetAllUsersAsync();
                var u = users.FirstOrDefault(x => Guid.TryParse(x.Id, out var id) && id == refereeId.Value);
                refereeName = string.IsNullOrWhiteSpace(u?.FullName) ? u?.Username : u.FullName.Trim();
            }

#pragma warning disable CS8603
            await Db.From<MatchModel>()
                .Where(x => x.Id == matchId)
                .Where(x => x.Status != MatchStatus.Completed)   // giữ nguyên trận đã xong
                .Set(x => x.RefereeName, refereeName)
                .Update();
#pragma warning restore CS8603
        }

        public static async Task<bool> ReleaseRefereeIfTableFreeAsync(Guid tableId)
        {
            var row = await GetTableRowAsync(tableId);
            if (row == null || !row.AssignedRefereeId.HasValue)
                return false;

            if (!string.Equals(row.Status, TableStatus.InUse, StringComparison.OrdinalIgnoreCase))
            {
                await ClearRefereeAsync(tableId);
                return true;
            }
            return false;
        }
    }
}
