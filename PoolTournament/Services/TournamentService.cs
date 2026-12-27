using PoolTournament.Models;

namespace PoolTournament.Services
{
    // ==========================================
    // HẰNG SỐ
    // ==========================================
    public static class MatchStatus
    {
        public const string Pending = "pending";
        public const string Ongoing = "ongoing";
        public const string Completed = "completed";
    }

    public static class TableStatus
    {
        // Sửa lại cho khớp giá trị bạn đang dùng trong bảng "tables"
        public const string Available = "available";
        public const string InUse = "in_use";
        public const string Maintenance = "maintenance";
    }

    public static class TournamentStatus
    {
        public const string Draft = "draft";
        public const string Ongoing = "ongoing";
        public const string Completed = "completed";
        public const string Cancelled = "cancelled";
    }

    public static class RoundCode
    {
        public const string Group = "GROUP";

        public static string Knockout(int players) => $"KO_{players}";

        public static bool IsKnockout(string? round) =>
            round != null && round.StartsWith("KO_", StringComparison.Ordinal);

        public static int KnockoutSize(string round) => int.Parse(round.Substring(3));

        public static string Display(string? round)
        {
            if (round == Group) return "Vòng bảng";
            if (!IsKnockout(round)) return round ?? "";

            return KnockoutSize(round!) switch
            {
                2 => "Chung kết",
                4 => "Bán kết",
                8 => "Tứ kết",
                var n => $"Vòng 1/{n / 2}"
            };
        }
    }

    // ==========================================
    // DTO BẢNG XẾP HẠNG
    // ==========================================
    public record StandingRow(
        PlayerModel Player, int Played, int Won, int Lost,
        int Points, int ScoreDiff, int Rank);

    public record GroupStanding(GroupModel Group, List<StandingRow> Rows);

    // Kết quả xếp bàn tự động: số trận đã lên bàn, số trận còn chờ bàn, số bàn trống còn lại
    public record AutoAssignResult(int Assigned, int Waiting, int FreeTablesLeft);

    // Kết quả ghi tỉ số trực tiếp: Finished = true khi đã có người chạm race (theo loại bi) và trận được chốt
    public record LiveScoreResult(int Score1, int Score2, bool Finished, Guid? WinnerId, string WinnerName);

    // DTO cho màn hình Lịch thi đấu (Giai đoạn 1 & 2)
    public record ScheduleSlotInput(DateTime StartLocal, int DurationMinutes, Guid? TableId);
    public record ScheduleConflict(string Code, string Message);
    public record AutoScheduleResult(int Scheduled, int Skipped, List<ScheduleConflict> Conflicts);
    public record SuggestedSlot(DateTime StartLocal, int DurationMinutes, Guid TableId, string Reason);
    public record TableAvailability(Guid TableId, string TableName, bool Feasible, string Reason);
        public record ScheduleRow(
        MatchModel Match,
        string TournamentTitle,
        string Player1Name,
        string Player2Name,
        string TableName,
        string RefereeName,
        int RaceTo = 9)
    {
        public string RoundDisplay => RoundCode.Display(Match.RoundName);
        public DateTime? StartLocal => Match.ScheduledTime.HasValue ? TournamentService.FromDbLocal(Match.ScheduledTime.Value) : null;
        public DateTime? EndLocal => Match.ScheduledEndTime.HasValue ? TournamentService.FromDbLocal(Match.ScheduledEndTime.Value) : null;
        public DateTime? ActualStartLocal => Match.ActualStartTime.HasValue ? TournamentService.FromDbLocal(Match.ActualStartTime.Value) : null;
        public DateTime? ActualEndLocal => Match.ActualEndTime.HasValue ? TournamentService.FromDbLocal(Match.ActualEndTime.Value) : null;
    }

public record ScheduleConfig(
        int DurationMinutes,
        int BreakMinutes,
        int MinRestMinutes,
        TimeSpan DayOpen,
        TimeSpan DayClose,
        DateTime StartLocal);

    // ==========================================
    // SERVICE
    // ==========================================
    public static class TournamentService
    {
        // Luật thi đấu: race (số ván cần thắng) phụ thuộc loại bi của giải:
        // 8 bi đua tới 8, 9 bi đua tới 9, 10 bi đua tới 10. Ai chạm race trước thì thắng trận.
        public static int RaceFor(string? gameType) => gameType switch
        {
            "8-ball" => 8,
            "10-ball" => 10,
            _ => 9
        };

        public static int RaceFor(TournamentModel? tournament) => RaceFor(tournament?.GameType);
        public const int PointsPerWin = 3;
        public const int DefaultMatchMinutes = 45;
        public const int MinMatchMinutes = 15;
        public const int MaxMatchMinutes = 300;

        private static Supabase.Client Db =>
            SupabaseClient.Instance
            ?? throw new InvalidOperationException("Supabase chưa được khởi tạo.");

        // Trận miễn đấu: được chốt sẵn khi bốc thăm vì chỉ có 1 cơ thủ
        public static bool IsBye(MatchModel m) =>
            m.Status == MatchStatus.Completed && (m.Player1Id.HasValue ^ m.Player2Id.HasValue);

        // ---------- ĐỌC DỮ LIỆU ----------

        public static async Task<TournamentModel> GetTournamentAsync(Guid tournamentId)
        {
            var t = await Db.From<TournamentModel>()
                .Where(x => x.Id == tournamentId)
                .Single();

            return t ?? throw new InvalidOperationException("Không tìm thấy giải đấu.");
        }

        public static async Task<List<MatchModel>> GetMatchesAsync(Guid tournamentId)
        {
            var res = await Db.From<MatchModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Get();

            return res.Models
                .OrderBy(m => m.RoundName == RoundCode.Group ? 0 : 1)
                .ThenByDescending(m => RoundCode.IsKnockout(m.RoundName)
                    ? RoundCode.KnockoutSize(m.RoundName) : 0)
                .ThenBy(m => m.MatchNumber)
                .ToList();
        }

        public static async Task<bool> HasDrawAsync(Guid tournamentId)
        {
            var matches = await Db.From<MatchModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Get();
            if (matches.Models.Count > 0) return true;

            var groups = await Db.From<GroupModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Get();
            return groups.Models.Count > 0;
        }

        public static async Task<List<PlayerModel>> GetParticipantsAsync(Guid tournamentId)
        {
            var parts = await Db.From<TournamentParticipantModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Get();

            var ids = parts.Models
                .Select(participant => participant.PlayerId)
                .ToHashSet();
            var players = await Db.From<PlayerModel>().Get();

            return players.Models.Where(p => ids.Contains(p.Id)).ToList();
        }

        // ---------- NHÁNH LOẠI TRỰC TIẾP ----------

        /// <summary>
        /// Thể thức duy nhất: loại trực tiếp. Xáo ngẫu nhiên rồi xếp thẳng vào nhánh.
        /// </summary>
        public static async Task DrawKnockoutOnlyAsync(Guid tournamentId)
        {
            var tournament = await GetTournamentAsync(tournamentId);
            EnsureNotClosed(tournament);

            if (await HasDrawAsync(tournamentId))
                throw new InvalidOperationException(
                    "Giải đã được bốc thăm. Hãy hủy bốc thăm trước khi bốc lại.");

            var players = await GetParticipantsAsync(tournamentId);
            if (players.Count < 2)
                throw new InvalidOperationException("Cần ít nhất 2 cơ thủ để bốc thăm.");

            Shuffle(players);

            var matches = BuildKnockout(tournamentId, players);
            await Db.From<MatchModel>().Insert(matches);
            await SetTournamentStatusAsync(tournamentId, StatusFromDates(tournament)); // theo ngày, không ép Đang diễn ra
        }

        private static List<MatchModel> BuildKnockout(Guid tournamentId, List<PlayerModel> seeded)
        {
            int q = seeded.Count;
            int size = 1;
            while (size < q) size *= 2;

            var order = SeedOrder(size);

            var rounds = new List<List<MatchModel>>();
            for (int n = size; n >= 2; n /= 2)
            {
                var list = new List<MatchModel>();
                for (int i = 0; i < n / 2; i++)
                {
                    list.Add(new MatchModel
                    {
                        TournamentId = tournamentId,
                        RoundName = RoundCode.Knockout(n),
                        MatchNumber = i + 1,
                        Status = MatchStatus.Pending
                    });
                }
                rounds.Add(list);
            }

            var first = rounds[0];
            for (int i = 0; i < first.Count; i++)
            {
                int s1 = order[2 * i];
                int s2 = order[2 * i + 1];
                first[i].Player1Id = s1 <= q ? seeded[s1 - 1].Id : null;
                first[i].Player2Id = s2 <= q ? seeded[s2 - 1].Id : null;
            }

            // BYE: cơ thủ không có đối thủ đi thẳng vào vòng sau
            if (rounds.Count > 1)
            {
                for (int i = 0; i < first.Count; i++)
                {
                    var m = first[i];
                    bool hasP1 = m.Player1Id.HasValue;
                    bool hasP2 = m.Player2Id.HasValue;
                    if (hasP1 == hasP2) continue;

                    Guid winner = hasP1 ? m.Player1Id!.Value : m.Player2Id!.Value;
                    m.WinnerId = winner;
                    m.Status = MatchStatus.Completed;
                    PutInSlot(rounds[1][i / 2], m.MatchNumber, winner);
                }
            }

            return rounds.SelectMany(r => r).ToList();
        }

        // Thứ tự hạt giống trong nhánh chuẩn: 1v8, 4v5, 2v7, 3v6 ...
        private static List<int> SeedOrder(int size)
        {
            var order = new List<int> { 1 };
            while (order.Count < size)
            {
                int next = order.Count * 2;
                order = order.SelectMany(s => new[] { s, next + 1 - s }).ToList();
            }
            return order;
        }

        private static void PutInSlot(MatchModel next, int fromMatchNumber, Guid playerId)
        {
            if (fromMatchNumber % 2 == 1) next.Player1Id = playerId;
            else next.Player2Id = playerId;
        }

        // ---------- KẾT QUẢ TRẬN ĐẤU ----------

        public static async Task UpdateMatchResultAsync(Guid matchId, int score1, int score2)
        {
            var match = await Db.From<MatchModel>()
                .Where(x => x.Id == matchId)
                .Single()
                ?? throw new InvalidOperationException("Không tìm thấy trận đấu.");

            if (!match.Player1Id.HasValue || !match.Player2Id.HasValue)
                throw new InvalidOperationException("Trận đấu chưa đủ 2 cơ thủ.");

            if (score1 < 0 || score2 < 0)
                throw new ArgumentException("Tỉ số không được âm.");

            if (score1 == score2)
                throw new ArgumentException("Trận Pool không có kết quả hòa.");

            var tournament = await GetTournamentAsync(match.TournamentId);
            int raceTo = RaceFor(tournament);

            // Race theo loại bi: người thắng phải chạm đúng race, người còn lại dưới race
            if (Math.Max(score1, score2) != raceTo || Math.Min(score1, score2) >= raceTo)
                throw new ArgumentException(
                    $"Trận đấu đua tới {raceTo}: người thắng phải đạt đúng {raceTo} ván, người còn lại dưới {raceTo}.");

            if (tournament.Status != TournamentStatus.Ongoing)
                throw new InvalidOperationException("Giải đấu không ở trạng thái đang diễn ra.");

            Guid winner = score1 > score2 ? match.Player1Id.Value : match.Player2Id.Value;
            bool isKnockout = RoundCode.IsKnockout(match.RoundName);

            // Đã có nhánh loại trực tiếp thì không cho sửa kết quả vòng bảng (vì nhánh đã dựng từ kết quả đó)
            if (match.RoundName == RoundCode.Group)
            {
                var existing = await GetMatchesAsync(match.TournamentId);
                if (existing.Any(m => RoundCode.IsKnockout(m.RoundName)))
                    throw new InvalidOperationException(
                        "Đã tạo nhánh loại trực tiếp, không thể sửa kết quả vòng bảng.");
            }

            // Tìm trận vòng sau (nếu có) và chặn sửa nếu vòng sau đã bắt đầu
            MatchModel? next = null;
            int size = isKnockout ? RoundCode.KnockoutSize(match.RoundName) : 0;
            if (isKnockout && size > 2)
            {
                var all = await GetMatchesAsync(match.TournamentId);
                string nextRound = RoundCode.Knockout(size / 2);
                int nextNumber = (match.MatchNumber + 1) / 2;
                next = all.FirstOrDefault(m => m.RoundName == nextRound && m.MatchNumber == nextNumber);

                if (next != null && next.Status != MatchStatus.Pending)
                    throw new InvalidOperationException(
                        "Trận vòng sau đã bắt đầu, không thể sửa kết quả trận này.");
            }

            // PostgREST requires object-valued selectors; nullable columns can box to null intentionally.
#pragma warning disable CS8603
            // 1. Lưu kết quả (nếu chưa có thời gian thì suy từ thời điểm chốt trận)
            int dur = match.EstimatedMinutes >= MinMatchMinutes && match.EstimatedMinutes <= MaxMatchMinutes
                ? match.EstimatedMinutes : DefaultMatchMinutes;
            // Giữ mốc bắt đầu thực tế đầu tiên (kể cả khi đã giải phóng bàn giữa chừng),
            // ghi nhận thời điểm kết thúc thực tế khi chốt tỉ số.
            DateTime nowUtc = DateTime.UtcNow;
            DateTime actualStartUtc = match.ActualStartTime.HasValue
                ? ToDbUtc(match.ActualStartTime.Value)
                : nowUtc;
            var q = Db.From<MatchModel>()
                .Where(x => x.Id == matchId)
                .Set(x => x.ScorePlayer1, score1)
                .Set(x => x.ScorePlayer2, score2)
                .Set(x => x.WinnerId, (Guid?)winner)
                .Set(x => x.Status, MatchStatus.Completed)
                .Set(x => x.ActualStartTime, (DateTime?)actualStartUtc)
                .Set(x => x.ActualEndTime, (DateTime?)nowUtc);
            if (!match.ScheduledTime.HasValue)
            {
                var (startUtc, endUtc) = await LiveInferredSlotAsync(match, dur, startNow: false);
                q = q.Set(x => x.ScheduledTime, (DateTime?)startUtc)
                     .Set(x => x.ScheduledEndTime, (DateTime?)endUtc)
                     .Set(x => x.EstimatedMinutes, dur);
            }
            await q.Update();

            // 2. Trả bàn
            if (match.TableId.HasValue)
                await ReleaseTableAsync(match.TableId.Value);

            // 3. Hệ quả theo loại trận
            if (match.RoundName == RoundCode.Group && match.GroupId.HasValue)
            {
                await SyncGroupStatsAsync(match.TournamentId, match.GroupId.Value);
            }
            else if (next != null)
            {
                Guid nextId = next.Id;
                if (match.MatchNumber % 2 == 1)
                    await Db.From<MatchModel>().Where(x => x.Id == nextId)
                        .Set(x => x.Player1Id, (Guid?)winner).Update();
                else
                    await Db.From<MatchModel>().Where(x => x.Id == nextId)
                        .Set(x => x.Player2Id, (Guid?)winner).Update();
            }
            else if (isKnockout && size == 2)
            {
                // Chung kết xong -> giải kết thúc
                await SetTournamentStatusAsync(match.TournamentId, TournamentStatus.Completed);
            }
#pragma warning restore CS8603
        }

        /// <summary>
        /// Ghi tỉ số khi trận đang diễn ra (race to 9).
        /// Chưa ai chạm 9: chỉ lưu tỉ số, trận vẫn đang đấu.
        /// Có người chạm 9: chốt ngay người thắng, trả bàn, cập nhật điểm bảng xếp hạng
        /// (hoặc đưa người thắng vào vòng sau / kết thúc giải nếu là chung kết).
        /// </summary>
        public static async Task<LiveScoreResult> UpdateLiveScoreAsync(Guid matchId, int score1, int score2)
        {
            var match = await Db.From<MatchModel>()
                .Where(x => x.Id == matchId)
                .Single()
                ?? throw new InvalidOperationException("Không tìm thấy trận đấu.");

            if (!match.Player1Id.HasValue || !match.Player2Id.HasValue)
                throw new InvalidOperationException("Trận đấu chưa đủ 2 cơ thủ.");

            if (match.Status == MatchStatus.Completed)
                throw new InvalidOperationException("Trận đấu đã kết thúc, không thể ghi thêm tỉ số.");

            if (score1 < 0 || score2 < 0)
                throw new ArgumentException("Tỉ số không được âm.");

            var tournament = await GetTournamentAsync(match.TournamentId);
            int raceTo = RaceFor(tournament);

            if (score1 > raceTo || score2 > raceTo || (score1 == raceTo && score2 == raceTo))
                throw new ArgumentException($"Tỉ số tối đa là {raceTo} (đua tới {raceTo} ván).");

            if (tournament.Status != TournamentStatus.Ongoing)
                throw new InvalidOperationException("Giải đấu không ở trạng thái đang diễn ra.");

            // Có người chạm race -> chốt kết quả luôn
            if (score1 == raceTo || score2 == raceTo)
            {
                await UpdateMatchResultAsync(matchId, score1, score2);

                Guid winnerId = score1 == raceTo ? match.Player1Id.Value : match.Player2Id.Value;
                var winner = await Db.From<PlayerModel>()
                    .Where(x => x.Id == winnerId)
                    .Single();

                return new LiveScoreResult(score1, score2, true, winnerId, winner?.FullName ?? "");
            }

#pragma warning disable CS8603
            await Db.From<MatchModel>()
                .Where(x => x.Id == matchId)
                .Set(x => x.ScorePlayer1, score1)
                .Set(x => x.ScorePlayer2, score2)
                .Update();
#pragma warning restore CS8603

            return new LiveScoreResult(score1, score2, false, null, "");
        }

        // ---------- BẢNG XẾP HẠNG ----------

        public static async Task<List<GroupStanding>> GetStandingsAsync(Guid tournamentId)
        {
            var groupRes = await Db.From<GroupModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Get();
            var groups = groupRes.Models.OrderBy(g => g.GroupName).ToList();

            var matches = await GetMatchesAsync(tournamentId);
            var playerRes = await Db.From<PlayerModel>().Get();
            var players = playerRes.Models.ToDictionary(p => p.Id);

            var result = new List<GroupStanding>();

            foreach (var g in groups)
            {
                var gpRes = await Db.From<GroupPlayerModel>()
                    .Where(x => x.GroupId == g.Id)
                    .Get();

                var done = matches
                    .Where(m => m.GroupId == g.Id && m.Status == MatchStatus.Completed)
                    .ToList();

                var rows = new List<StandingRow>();
                foreach (var gp in gpRes.Models)
                {
                    if (!players.TryGetValue(gp.PlayerId, out var player)) continue;

                    var games = done
                        .Where(m => m.Player1Id == gp.PlayerId || m.Player2Id == gp.PlayerId)
                        .ToList();

                    int won = games.Count(m => m.WinnerId == gp.PlayerId);
                    int diff = games.Sum(m => m.Player1Id == gp.PlayerId
                        ? m.ScorePlayer1 - m.ScorePlayer2
                        : m.ScorePlayer2 - m.ScorePlayer1);

                    rows.Add(new StandingRow(player, games.Count, won, games.Count - won,
                        won * PointsPerWin, diff, 0));
                }

                // Điểm -> hiệu số -> số trận thắng -> tên
                var ranked = rows
                    .OrderByDescending(r => r.Points)
                    .ThenByDescending(r => r.ScoreDiff)
                    .ThenByDescending(r => r.Won)
                    .ThenBy(r => r.Player.FullName)
                    .Select((r, i) => r with { Rank = i + 1 })
                    .ToList();

                result.Add(new GroupStanding(g, ranked));
            }

            return result;
        }

        // Đồng bộ cột thống kê trong group_players theo kết quả thực tế
        private static async Task SyncGroupStatsAsync(Guid tournamentId, Guid groupId)
        {
            var standings = await GetStandingsAsync(tournamentId);
            var gs = standings.FirstOrDefault(s => s.Group.Id == groupId);
            if (gs == null) return;

            var gpRes = await Db.From<GroupPlayerModel>()
                .Where(x => x.GroupId == groupId)
                .Get();

            foreach (var gp in gpRes.Models)
            {
                var row = gs.Rows.FirstOrDefault(r => r.Player.Id == gp.PlayerId);
                if (row == null) continue;

                Guid id = gp.Id;
                await Db.From<GroupPlayerModel>()
                    .Where(x => x.Id == id)
                    .Set(x => x.MatchesPlayed, row.Played)
                    .Set(x => x.MatchesWon, row.Won)
                    .Set(x => x.MatchesLost, row.Lost)
                    .Set(x => x.Points, row.Points)
                    .Update();
            }
        }

        // ---------- BÀN BIDA ----------

        public static async Task AssignTableAsync(Guid matchId, Guid tableId)
        {
            var match = await Db.From<MatchModel>()
                .Where(x => x.Id == matchId)
                .Single()
                ?? throw new InvalidOperationException("Không tìm thấy trận đấu.");

            if (match.Status == MatchStatus.Completed)
                throw new InvalidOperationException("Trận đấu đã kết thúc.");

            if (!match.Player1Id.HasValue || !match.Player2Id.HasValue)
                throw new InvalidOperationException("Trận đấu chưa đủ 2 cơ thủ.");

            var table = await Db.From<TournamentTable>()
                .Where(x => x.Id == tableId)
                .Single()
                ?? throw new InvalidOperationException("Không tìm thấy bàn.");

            if (!table.IsActive)
                throw new InvalidOperationException("Bàn này đang ngưng hoạt động.");

            bool sameTable = match.TableId == tableId;
            if (!sameTable && table.Status != TableStatus.Available)
                throw new InvalidOperationException($"Bàn \"{table.TableName}\" đang không trống.");

            // Một cơ thủ không thể đấu 2 trận cùng lúc (kể cả ở giải khác)
            var ongoing = await Db.From<MatchModel>()
                .Where(x => x.Status == MatchStatus.Ongoing)
                .Get();

            bool playerBusy = ongoing.Models.Any(o =>
                o.Id != matchId &&
                (o.Player1Id == match.Player1Id || o.Player2Id == match.Player1Id ||
                 o.Player1Id == match.Player2Id || o.Player2Id == match.Player2Id));

            if (playerBusy)
                throw new InvalidOperationException(
                    "Một trong hai cơ thủ đang thi đấu ở trận khác nên chưa thể xếp bàn.");

            // Đổi bàn: trả bàn cũ
            if (match.TableId.HasValue && !sameTable)
                await ReleaseTableAsync(match.TableId.Value);

            Guid? previousMatchId = table.CurrentMatchId;
            string previousStatus = table.Status;
            DateTime previousUpdatedAt = table.UpdatedAt;

            table.Status = TableStatus.InUse;
            table.CurrentMatchId = matchId;
            table.UpdatedAt = DateTime.UtcNow;
            await Db.From<TournamentTable>().Update(table);

            try
            {
                // Gán bàn/bắt đầu: giữ mốc bắt đầu thực tế đầu tiên (không reset khi đã từng giải phóng bàn giữa chừng).
                int dur = match.EstimatedMinutes >= MinMatchMinutes && match.EstimatedMinutes <= MaxMatchMinutes
                    ? match.EstimatedMinutes : DefaultMatchMinutes;
                DateTime actualStartUtc = match.ActualStartTime.HasValue
                    ? ToDbUtc(match.ActualStartTime.Value)
                    : DateTime.UtcNow;
                string? refereeName = null;
                try
                {
                    var refId = await TableRefereeService.GetAssignedRefereeIdAsync(tableId);
                    if (refId.HasValue)
                    {
                        var u = await Db.From<User>().Where(x => x.Id == refId.Value.ToString()).Single();
                        refereeName = u?.FullName;
                    }
                }
                catch { /* không chặn gán bàn nếu không đọc được trọng tài */ }
#pragma warning disable CS8603
                var q = Db.From<MatchModel>()
                    .Where(x => x.Id == matchId)
                    .Set(x => x.TableId, (Guid?)tableId)
                    .Set(x => x.Status, MatchStatus.Ongoing)
                    .Set(x => x.ActualStartTime, (DateTime?)actualStartUtc);
                if (!string.IsNullOrWhiteSpace(refereeName))
                    q = q.Set(x => x.RefereeName, refereeName);
                if (!match.ScheduledTime.HasValue)
                {
                    var (startUtc, endUtc) = await LiveInferredSlotAsync(match, dur, startNow: true);
                    q = q.Set(x => x.ScheduledTime, (DateTime?)startUtc)
                         .Set(x => x.ScheduledEndTime, (DateTime?)endUtc)
                         .Set(x => x.EstimatedMinutes, dur);
                }
                await q.Update();
#pragma warning restore CS8603
            }
            catch
            {
                // Bù trừ: tránh để bàn "in_use/current_match_id" còn trận thì chưa ongoing/table_id (gán nửa chừng).
                try
                {
                    table.Status = previousStatus;
                    table.CurrentMatchId = previousMatchId;
                    table.UpdatedAt = previousUpdatedAt;
                    await Db.From<TournamentTable>().Update(table);
                }
                catch { /* giữ lỗi gốc */ }
                throw;
            }
        }

        public static async Task ReleaseTableAsync(Guid tableId)
        {
            var table = await Db.From<TournamentTable>()
                .Where(x => x.Id == tableId)
                .Single();
            if (table == null) return;

            table.Status = TableStatus.Available;
            table.CurrentMatchId = null; // cần NullValueHandling.Include trên model (xem hướng dẫn)
            table.UpdatedAt = DateTime.UtcNow;
            await Db.From<TournamentTable>().Update(table);
        }

        /// <summary>
        /// Xếp bàn tự động: đưa các trận đã đủ 2 cơ thủ (chờ đấu, chưa có bàn) lên các bàn đang trống.
        /// Ưu tiên vòng bảng trước, rồi nhánh loại trực tiếp từ vòng sớm đến chung kết.
        /// Cơ thủ đang đấu ở trận khác sẽ được bỏ qua để trận sau không bị trùng người.
        /// Truyền tournamentId để chỉ xếp cho một giải; bỏ trống để xếp cho mọi giải đang diễn ra.
        /// </summary>
        public static async Task<AutoAssignResult> AutoAssignTablesAsync(Guid? tournamentId = null)
        {
            var tourRes = await Db.From<TournamentModel>()
                .Where(t => t.Status == TournamentStatus.Ongoing)
                .Get();

            var ongoingIds = tourRes.Models.Select(t => t.Id).ToHashSet();
            if (tournamentId.HasValue)
                ongoingIds.RemoveWhere(id => id != tournamentId.Value);

            if (ongoingIds.Count == 0)
                return new AutoAssignResult(0, 0, 0);

            var matchRes = await Db.From<MatchModel>().Get();
            var allMatches = matchRes.Models;

            // Cơ thủ đang bận (đang đấu ở bất kỳ giải nào)
            var busy = new HashSet<Guid>();
            foreach (var m in allMatches.Where(m => m.Status == MatchStatus.Ongoing))
            {
                if (m.Player1Id.HasValue) busy.Add(m.Player1Id.Value);
                if (m.Player2Id.HasValue) busy.Add(m.Player2Id.Value);
            }

            var candidates = allMatches
                .Where(m => ongoingIds.Contains(m.TournamentId)
                            && m.Status == MatchStatus.Pending
                            && !m.TableId.HasValue
                            && m.Player1Id.HasValue
                            && m.Player2Id.HasValue)
                .OrderBy(m => m.TournamentId)
                .ThenBy(m => m.RoundName == RoundCode.Group ? 0 : 1)
                .ThenByDescending(m => RoundCode.IsKnockout(m.RoundName)
                    ? RoundCode.KnockoutSize(m.RoundName) : 0)
                .ThenBy(m => m.MatchNumber)
                .ToList();

            var tableRes = await Db.From<TournamentTable>().Get();
            var freeTables = new Queue<TournamentTable>(tableRes.Models
                .Where(t => t.IsActive
                            && t.Status == TableStatus.Available
                            && !t.CurrentMatchId.HasValue)
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.TableName, StringComparer.OrdinalIgnoreCase));

            int assigned = 0;

            foreach (var m in candidates)
            {
                if (freeTables.Count == 0) break;

                Guid p1 = m.Player1Id!.Value;
                Guid p2 = m.Player2Id!.Value;
                if (busy.Contains(p1) || busy.Contains(p2)) continue;

                var table = freeTables.Dequeue();

                try
                {
                    await AssignTableAsync(m.Id, table.Id);
                }
                catch (InvalidOperationException)
                {
                    // Bàn/trận vừa bị thay đổi ở nơi khác: bỏ qua trận này, thử trận kế tiếp
                    continue;
                }

                busy.Add(p1);
                busy.Add(p2);
                assigned++;
            }

            return new AutoAssignResult(assigned, candidates.Count - assigned, freeTables.Count);
        }

        // ---------- HỦY BỐC THĂM / XÓA GIẢI ----------

        public static async Task ResetDrawAsync(Guid tournamentId)
        {
            var matches = await GetMatchesAsync(tournamentId);

            // Trả các bàn đang gắn với trận của giải này (tránh vướng khóa ngoại)
            var matchIds = matches.Select(m => m.Id).ToHashSet();
            var tablesRes = await Db.From<TournamentTable>().Get();
            foreach (var t in tablesRes.Models)
            {
                if (t.CurrentMatchId.HasValue && matchIds.Contains(t.CurrentMatchId.Value))
                    await ReleaseTableAsync(t.Id);
            }

            await Db.From<MatchModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Delete();

            var groups = await Db.From<GroupModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Get();

            foreach (var g in groups.Models)
            {
                Guid gid = g.Id;
                await Db.From<GroupPlayerModel>().Where(x => x.GroupId == gid).Delete();
            }

            await Db.From<GroupModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Delete();

            await SetTournamentStatusAsync(tournamentId, TournamentStatus.Draft);
        }

        public static async Task DeleteTournamentAsync(Guid tournamentId)
        {
            await ResetDrawAsync(tournamentId);

            await Db.From<TournamentParticipantModel>()
                .Where(x => x.TournamentId == tournamentId)
                .Delete();

            await Db.From<TournamentModel>()
                .Where(x => x.Id == tournamentId)
                .Delete();
        }

        // ---------- LỊCH THI ĐẤU (GIAI ĐOẠN 1 & 2) ----------

        public static async Task<List<ScheduleRow>> GetScheduleRowsAsync(Guid? tournamentId = null)
        {
            var tours = await Db.From<TournamentModel>().Get();
            var tourMap = tours.Models.ToDictionary(t => t.Id, t => t.Title ?? "(Giải đấu)");
            var raceMap = tours.Models.ToDictionary(t => t.Id, t => RaceFor(t));

            var matchRes = await Db.From<MatchModel>().Get();
            IEnumerable<MatchModel> matches = matchRes.Models;
            if (tournamentId.HasValue)
                matches = matches.Where(m => m.TournamentId == tournamentId.Value);

            var list = matches.ToList();
            var playersRes = await Db.From<PlayerModel>().Get();
            var players = playersRes.Models.ToDictionary(p => p.Id, p => p.FullName ?? "?");

            var tablesRes = await Db.From<TournamentTable>().Get();
            var tables = tablesRes.Models.ToDictionary(t => t.Id, t => t.TableName ?? "");

            string P(Guid? id) => id.HasValue && players.TryGetValue(id.Value, out var n) ? n : "Chưa xác định";
            string Tn(Guid? id) => id.HasValue && tables.TryGetValue(id.Value, out var n) ? n : "(Chưa gán bàn)";

            return list
                .OrderBy(m => m.ScheduledTime ?? DateTime.MaxValue)
                .ThenBy(m => m.TournamentId)
                .ThenBy(m => m.RoundName == RoundCode.Group ? 0 : 1)
                .ThenByDescending(m => RoundCode.IsKnockout(m.RoundName) ? RoundCode.KnockoutSize(m.RoundName) : 0)
                .ThenBy(m => m.MatchNumber)
                .Select(m => new ScheduleRow(
                    m,
                    tourMap.TryGetValue(m.TournamentId, out var tt) ? tt : "(Giải đấu)",
                    P(m.Player1Id),
                    P(m.Player2Id),
                    Tn(m.TableId),
                    m.RefereeName ?? "",
                    raceMap.TryGetValue(m.TournamentId, out var rc) ? rc : 9))
                .ToList();
        }

        // ---------- HỖ TRỢ TÌM SLOT HỢP LỆ (THỦ CÔNG / BỔ SUNG / CHUẨN HÓA) ----------

        /// <summary>
        /// PostgREST (DateTimeStyles.AdjustToUniversal) trả về DateTimeKind.Unspecified
        /// nhưng giá trị đã là giờ địa phương (+07). Gắn Kind=Local để các phép
        /// ToUniversalTime/ToLocalTime không bị lệch thêm 7 tiếng.
        /// </summary>
        public static DateTime FromDbLocal(DateTime dt) =>
            dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime()
            : dt.Kind == DateTimeKind.Local ? dt
            : DateTime.SpecifyKind(dt, DateTimeKind.Local);

        private static DateTime ToDbUtc(DateTime dt) =>
            FromDbLocal(dt).ToUniversalTime();

        private static DateTime EndOfMatch(MatchModel m)
        {
            var s = ToDbUtc(m.ScheduledTime!.Value);
            if (m.ScheduledEndTime.HasValue) return ToDbUtc(m.ScheduledEndTime.Value);
            int mins = m.EstimatedMinutes > 0 ? m.EstimatedMinutes : DefaultMatchMinutes;
            return s.AddMinutes(mins);
        }

        /// <summary>
        /// Khoảng bận thực tế của một trận (đang diễn ra / đã lên bàn):
        /// bắt đầu = actual_start_time ?? scheduled_time ?? now,
        /// kết thúc = scheduled_end_time ?? (start + estimated_minutes), tối thiểu tới now + fallbackMinutes.
        /// </summary>
        private static (DateTime StartUtc, DateTime EndUtc) LiveMatchWindowUtc(MatchModel m, int fallbackMinutes)
        {
            int mins = fallbackMinutes > 0 ? fallbackMinutes
                : (m.EstimatedMinutes > 0 ? m.EstimatedMinutes : DefaultMatchMinutes);
            int est = m.EstimatedMinutes > 0 ? m.EstimatedMinutes : mins;
            DateTime start = m.ActualStartTime.HasValue ? ToDbUtc(m.ActualStartTime.Value)
                : m.ScheduledTime.HasValue ? ToDbUtc(m.ScheduledTime.Value)
                : DateTime.UtcNow;
            DateTime end = m.ScheduledEndTime.HasValue ? ToDbUtc(m.ScheduledEndTime.Value)
                : m.ActualEndTime.HasValue ? ToDbUtc(m.ActualEndTime.Value)
                : start.AddMinutes(est);
            if (end < start.AddMinutes(est)) end = start.AddMinutes(est);
            var minEnd = DateTime.UtcNow.AddMinutes(mins);
            if (end < minEnd) end = minEnd;
            return (start, end);
        }

        private static bool SlotsOverlap(DateTime s1, DateTime e1, DateTime s2, DateTime e2) => s1 < e2 && s2 < e1;

        private static DateTime ScheduleStartDate(TournamentModel tour, ScheduleConfig cfg)
        {
            var d = cfg.StartLocal.Date;
            var tourStart = FromDbLocal(tour.StartDate).Date;
            return d < tourStart ? tourStart : d;
        }

        private static DateTime RoundUp5(DateTime dt) =>
            new DateTime(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, 0, DateTimeKind.Unspecified)
                .AddMinutes(5 - dt.Minute % 5);

        private static DateTime RoundDown5(DateTime dt) =>
            new DateTime(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, 0, DateTimeKind.Unspecified)
                .AddMinutes(-(dt.Minute % 5));

        /// <summary>Suy thời gian thực tế khi lên bàn/chốt tỉ số, luôn kẹt trong khung giờ & ngày của giải.</summary>
        private static async Task<(DateTime StartUtc, DateTime EndUtc)> LiveInferredSlotAsync(MatchModel match, int dur, bool startNow)
        {
            var tour = await GetTournamentAsync(match.TournamentId);
            var cfg = await GetScheduleConfigAsync(match.TournamentId);
            var s = startNow ? DateTime.Now : DateTime.Now.AddMinutes(-dur);
            var open = s.Date.Add(cfg.DayOpen);
            var close = s.Date.Add(cfg.DayClose);
            if (s < open) s = open;
            if (s.AddMinutes(dur) > close) s = close.AddMinutes(-dur);
            var startDay = ScheduleStartDate(tour, cfg);
            var endDay = FromDbLocal(tour.EndDate).Date;
            if (s.Date < startDay) s = startDay.Add(cfg.DayOpen);
            if (s.Date > endDay) s = endDay.Add(cfg.DayClose).AddMinutes(-dur);
            var su = s.ToUniversalTime();
            return (su, su.AddMinutes(dur));
        }

        private static List<string> WindowViolations(DateTime startUtc, DateTime endUtc, TournamentModel tour, ScheduleConfig cfg)
        {
            var s = startUtc.ToLocalTime();
            var e = endUtc.ToLocalTime();
            var open = s.Date.Add(cfg.DayOpen);
            var close = s.Date.Add(cfg.DayClose);
            var list = new List<string>();
            if (s < open || e > close)
                list.Add($"Nằm ngoài khung giờ thi đấu của giải ({FormatClock(cfg.DayOpen)}-{FormatClock(cfg.DayClose)}).");
            if (s.Date < ScheduleStartDate(tour, cfg))
                list.Add($"Sớm hơn ngày bắt đầu xếp lịch ({ScheduleStartDate(tour, cfg):dd/MM/yyyy}).");
            if (s.Date < FromDbLocal(tour.StartDate).Date)
                list.Add($"Sớm hơn ngày bắt đầu giải ({FromDbLocal(tour.StartDate):dd/MM/yyyy}).");
            if (e.Date > FromDbLocal(tour.EndDate).Date)
                list.Add($"Vượt quá ngày kết thúc giải ({FromDbLocal(tour.EndDate):dd/MM/yyyy}).");
            return list.Distinct().ToList();
        }

        private sealed class ScheduleSlotFinder
        {
            private readonly MatchModel _m;
            private readonly List<MatchModel> _all;
            private readonly List<MatchModel> _others;
            private readonly IReadOnlyList<TournamentTable> _tables;
            private readonly DateTime _nowUtc = DateTime.UtcNow;

            public readonly ScheduleConfig Cfg;
            public readonly TournamentModel Tour;
            public readonly int Duration;
            public readonly int TableGap;
            public readonly int PlayerRest;
            public readonly DateTime StartDay;
            public readonly DateTime EndDay;

            public ScheduleSlotFinder(
                MatchModel m, ScheduleConfig cfg, TournamentModel tour,
                List<MatchModel> all, IReadOnlyList<TournamentTable> tables)
            {
                _m = m; Cfg = cfg; Tour = tour; _tables = tables; _all = all;
                _others = all.Where(x => x.Id != m.Id
                                         && (x.ScheduledTime.HasValue || x.Status == MatchStatus.Ongoing)).ToList();
                Duration = cfg.DurationMinutes;
                TableGap = Math.Max(cfg.BreakMinutes, 7);          // nghỉ bàn tối thiểu 7 phút khi đề xuất thủ công
                PlayerRest = Math.Max(cfg.MinRestMinutes, Duration); // không xếp 2 trận liên tiếp / thiếu thời gian nghỉ
                StartDay = ScheduleStartDate(tour, cfg);
                EndDay = FromDbLocal(tour.EndDate).Date;
            }

            public bool IsFree(DateTime startUtc, Guid tableId, TournamentTable table, out string reason)
            {
                reason = "";
                var endUtc = startUtc.AddMinutes(Duration);
                var win = WindowViolations(startUtc, endUtc, Tour, Cfg);
                if (win.Count > 0) { reason = string.Join(" ", win); return false; }
                if (!table.IsActive || table.Status == TableStatus.Maintenance)
                { reason = "Bàn không hoạt động"; return false; }
                if (table.Status == TableStatus.InUse && table.CurrentMatchId != _m.Id)
                {
                    var live = table.CurrentMatchId.HasValue
                        ? _all.FirstOrDefault(x => x.Id == table.CurrentMatchId.Value)
                        : null;
                    (DateTime StartUtc, DateTime EndUtc) busy = live != null
                        ? LiveMatchWindowUtc(live, Duration)
                        : (_nowUtc, _nowUtc.AddMinutes(Duration));
                    if (SlotsOverlap(startUtc, endUtc, busy.StartUtc, busy.EndUtc))
                    { reason = "Bàn đang có trận diễn ra"; return false; }
                }

                var mp = new[] { _m.Player1Id, _m.Player2Id }.Where(x => x.HasValue).Select(x => x!.Value).ToHashSet();
                foreach (var o in _others)
                {
                    (DateTime os, DateTime oe) = o.ScheduledTime.HasValue
                        ? (ToDbUtc(o.ScheduledTime.Value), EndOfMatch(o))
                        : LiveMatchWindowUtc(o, Duration);
                    if ((o.TableId == tableId || table.CurrentMatchId == o.Id) &&
                        SlotsOverlap(startUtc - TimeSpan.FromMinutes(TableGap), endUtc + TimeSpan.FromMinutes(TableGap), os, oe))
                    { reason = "Bàn đã có trận quá gần"; return false; }

                    var op = new[] { o.Player1Id, o.Player2Id }.Where(x => x.HasValue).Select(x => x!.Value).ToHashSet();
                    if (mp.Overlaps(op) &&
                        SlotsOverlap(startUtc - TimeSpan.FromMinutes(PlayerRest), endUtc + TimeSpan.FromMinutes(PlayerRest), os, oe))
                    { reason = "Cơ thủ chưa có đủ thời gian nghỉ"; return false; }
                }
                return true;
            }

            private bool TryTable(DateTime cursor, Guid? preferredTable, out Guid tableId)
            {
                tableId = Guid.Empty;
                if (preferredTable.HasValue)
                {
                    var pt = _tables.FirstOrDefault(t => t.Id == preferredTable.Value);
                    if (pt != null && IsFree(cursor.ToUniversalTime(), pt.Id, pt, out _))
                    { tableId = pt.Id; return true; }
                    return false;
                }
                foreach (var t in _tables.Where(t => t.IsActive && t.Status != TableStatus.Maintenance)
                             .OrderBy(t => t.SortOrder).ThenBy(t => t.TableName))
                {
                    if (IsFree(cursor.ToUniversalTime(), t.Id, t, out _))
                    { tableId = t.Id; return true; }
                }
                return false;
            }

            public (DateTime StartLocal, Guid TableId)? FindFirst(Guid? preferredTable, DateTime fromLocal)
            {
                var from = RoundUp5(fromLocal);
                var firstDay = from.Date < StartDay ? StartDay : from.Date;
                for (var day = firstDay; day <= EndDay; day = day.AddDays(1))
                {
                    var open = day.Add(Cfg.DayOpen);
                    var close = day.Add(Cfg.DayClose);
                    var cursor = day == firstDay && from > open ? from : open;
                    while (cursor.AddMinutes(Duration) <= close)
                    {
                        if (TryTable(cursor, preferredTable, out var tid)) return (cursor, tid);
                        cursor = cursor.AddMinutes(5);
                    }
                }
                return null;
            }

            public (DateTime StartLocal, Guid TableId)? FindLatestBefore(Guid? preferredTable, DateTime untilLocal)
            {
                var lastDay = untilLocal.Date < EndDay ? untilLocal.Date : EndDay;
                for (var day = lastDay; day >= StartDay; day = day.AddDays(-1))
                {
                    var cursor = RoundDown5(day.Add(Cfg.DayClose).AddMinutes(-Duration));
                    while (cursor >= day.Add(Cfg.DayOpen))
                    {
                        if (cursor.AddMinutes(Duration) <= untilLocal && TryTable(cursor, preferredTable, out var tid))
                            return (cursor, tid);
                        cursor = cursor.AddMinutes(-5);
                    }
                }
                return null;
            }
        }

        /// <summary>Đề xuất giờ gần nhất khả thi cho 1 bàn đã chọn (kể cả ràng buộc liên giải).</summary>
        public static async Task<SuggestedSlot?> SuggestSlotForTableAsync(Guid matchId, Guid tableId, DateTime? fromLocal = null)
        {
            var all = (await Db.From<MatchModel>().Get()).Models;
            var match = all.FirstOrDefault(x => x.Id == matchId)
                ?? throw new InvalidOperationException("Không tìm thấy trận đấu.");
            var tour = await GetTournamentAsync(match.TournamentId);
            var cfg = await GetScheduleConfigAsync(match.TournamentId);
            var tables = (await Db.From<TournamentTable>().Get()).Models;
            var table = tables.FirstOrDefault(t => t.Id == tableId);
            if (table == null) return null;

            var finder = new ScheduleSlotFinder(match, cfg, tour, all, tables);
            var slot = finder.FindFirst(tableId, fromLocal ?? DateTime.Now);
            if (!slot.HasValue) return null;

            return new SuggestedSlot(slot.Value.StartLocal, finder.Duration, slot.Value.TableId,
                $"Đề xuất {slot.Value.StartLocal:dd/MM/yyyy HH:mm}-{slot.Value.StartLocal.AddMinutes(finder.Duration):HH:mm}: " +
                $"trong {FormatClock(cfg.DayOpen)}-{FormatClock(cfg.DayClose)}, " +
                $"cách trận khác trên bàn ≥ {finder.TableGap} phút, nghỉ cơ thủ ≥ {finder.PlayerRest} phút (kể cả liên giải).");
        }

        /// <summary>Tìm danh sách bàn khả thi cho một khung giờ đã chọn.</summary>
        public static async Task<List<TableAvailability>> FindFeasibleTablesAsync(Guid matchId, DateTime startLocal, int durationMinutes)
        {
            var all = (await Db.From<MatchModel>().Get()).Models;
            var match = all.FirstOrDefault(x => x.Id == matchId)
                ?? throw new InvalidOperationException("Không tìm thấy trận đấu.");
            var tour = await GetTournamentAsync(match.TournamentId);
            var cfg = await GetScheduleConfigAsync(match.TournamentId);
            var tables = (await Db.From<TournamentTable>().Get()).Models
                .Where(t => t.IsActive).OrderBy(t => t.SortOrder).ThenBy(t => t.TableName).ToList();

            DateTime startUtc = startLocal.Kind == DateTimeKind.Utc ? startLocal : startLocal.ToUniversalTime();
            DateTime endUtc = startUtc.AddMinutes(durationMinutes);
            var win = WindowViolations(startUtc, endUtc, tour, cfg);
            var mp = new[] { match.Player1Id, match.Player2Id }.Where(x => x.HasValue).Select(x => x!.Value).ToHashSet();
            (DateTime s, DateTime e) BusyOf(MatchModel o) => o.ScheduledTime.HasValue
                ? new ValueTuple<DateTime, DateTime>(ToDbUtc(o.ScheduledTime.Value), EndOfMatch(o))
                : LiveMatchWindowUtc(o, durationMinutes);
            var busyOthers = all.Where(o => o.Id != matchId
                                            && (o.ScheduledTime.HasValue || o.Status == MatchStatus.Ongoing)).ToList();
            var playerClash = busyOthers.Any(o =>
            {
                var (bs, be) = BusyOf(o);
                return SlotsOverlap(startUtc, endUtc, bs, be)
                       && mp.Overlaps(new[] { o.Player1Id, o.Player2Id }.Where(x => x.HasValue).Select(x => x!.Value));
            });

            var result = new List<TableAvailability>();
            foreach (var t in tables)
            {
                string reason = "";
                if (win.Count > 0) reason = string.Join(" ", win);
                else if (playerClash) reason = "Cơ thủ bị trùng lịch tại thời điểm này";
                else if (t.Status == TableStatus.Maintenance) reason = "Bàn đang bảo trì";
                else if (t.Status == TableStatus.InUse && t.CurrentMatchId != matchId)
                {
                    var live = t.CurrentMatchId.HasValue
                        ? all.FirstOrDefault(x => x.Id == t.CurrentMatchId.Value)
                        : null;
                    (DateTime s, DateTime e) busy = live != null
                        ? BusyOf(live)
                        : (DateTime.UtcNow, DateTime.UtcNow.AddMinutes(durationMinutes));
                    if (SlotsOverlap(startUtc, endUtc, busy.s, busy.e))
                        reason = "Bàn đang có trận diễn ra";
                }
                else if (busyOthers.Any(o => (o.TableId == t.Id || t.CurrentMatchId == o.Id)
                         && SlotsOverlap(startUtc, endUtc, BusyOf(o).s, BusyOf(o).e)))
                    reason = "Bàn đã có trận vào giờ này";

                result.Add(new TableAvailability(t.Id, t.TableName ?? "Bàn", reason.Length == 0,
                    reason.Length == 0 ? "Khả thi" : reason));
            }
            return result.OrderByDescending(x => x.Feasible).ThenBy(x => x.TableName).ToList();
        }

        /// <summary>
        /// Chuẩn hóa lại các trận đã có lịch nhưng nằm ngoài khung giờ / ngày của giải:
        /// đưa về slot gần nhất hợp lệ, không trùng bàn/cơ thủ (kể cả liên giải).
        /// </summary>
        public static async Task<int> NormalizeScheduleWindowAsync()
        {
            var all = (await Db.From<MatchModel>().Get()).Models;
            var tours = (await Db.From<TournamentModel>().Get()).Models.ToDictionary(t => t.Id);
            var tables = (await Db.From<TournamentTable>().Get()).Models;
            int fixedCount = 0;

            foreach (var m in all.Where(x => x.ScheduledTime.HasValue
                                             && x.Player1Id.HasValue && x.Player2Id.HasValue).ToList())
            {
                if (!tours.TryGetValue(m.TournamentId, out var tour)) continue;
                var cfg = await GetScheduleConfigAsync(m.TournamentId);
                var sUtc = ToDbUtc(m.ScheduledTime!.Value);
                var eUtc = m.ScheduledEndTime.HasValue
                    ? ToDbUtc(m.ScheduledEndTime.Value)
                    : sUtc.AddMinutes(m.EstimatedMinutes > 0 ? m.EstimatedMinutes : cfg.DurationMinutes);
                if (WindowViolations(sUtc, eUtc, tour, cfg).Count == 0) continue;

                var finder = new ScheduleSlotFinder(m, cfg, tour, all, tables);
                var slot = finder.FindFirst(m.TableId, sUtc.ToLocalTime())
                           ?? finder.FindFirst(null, sUtc.ToLocalTime());
                if (!slot.HasValue) continue;

                DateTime startUtc = slot.Value.StartLocal.ToUniversalTime();
#pragma warning disable CS8603
                await Db.From<MatchModel>()
                    .Where(x => x.Id == m.Id)
                    .Set(x => x.ScheduledTime, (DateTime?)startUtc)
                    .Set(x => x.ScheduledEndTime, (DateTime?)startUtc.AddMinutes(finder.Duration))
                    .Set(x => x.EstimatedMinutes, finder.Duration)
                    .Set(x => x.TableId, (Guid?)slot.Value.TableId)
                    .Update();
#pragma warning restore CS8603
                m.ScheduledTime = startUtc;
                m.ScheduledEndTime = startUtc.AddMinutes(finder.Duration);
                m.EstimatedMinutes = finder.Duration;
                m.TableId = slot.Value.TableId;
                fixedCount++;
            }
            return fixedCount;
        }

        public static async Task<List<ScheduleConflict>> ValidateScheduleAsync(Guid matchId, ScheduleSlotInput input)
        {
            var conflicts = new List<ScheduleConflict>();
            var match = await Db.From<MatchModel>().Where(x => x.Id == matchId).Single()
                ?? throw new InvalidOperationException("Không tìm thấy trận đấu.");

            if (match.Status == MatchStatus.Completed)
                throw new InvalidOperationException("Trận đấu đã kết thúc, không thể xếp lịch.");

            if (!match.Player1Id.HasValue || !match.Player2Id.HasValue)
                throw new InvalidOperationException("Trận đấu chưa đủ 2 cơ thủ, không thể xếp lịch.");

            if (input.DurationMinutes < MinMatchMinutes || input.DurationMinutes > MaxMatchMinutes)
                throw new ArgumentException($"Thời lượng trận phải từ {MinMatchMinutes} đến {MaxMatchMinutes} phút.");

            DateTime startUtc = input.StartLocal.Kind == DateTimeKind.Utc
                ? input.StartLocal
                : input.StartLocal.ToUniversalTime();
            DateTime endUtc = startUtc.AddMinutes(input.DurationMinutes);
            if (endUtc <= startUtc)
                throw new ArgumentException("Thời gian kết thúc phải lớn hơn thời gian bắt đầu.");

            var all = (await Db.From<MatchModel>().Get()).Models;
            var others = all.Where(m => m.Id != matchId && m.ScheduledTime.HasValue).ToList();
            var tour = await GetTournamentAsync(match.TournamentId);
            var cfg = await GetScheduleConfigAsync(match.TournamentId);

            // Ràng buộc cứng: khung giờ & ngày thi đấu của giải
            foreach (var msg in WindowViolations(startUtc, endUtc, tour, cfg))
                conflicts.Add(new ScheduleConflict("WINDOW", msg));

            // Ràng buộc cứng: bàn đang hoạt động / đang có trận
            if (input.TableId.HasValue)
            {
                var tableRes = await Db.From<TournamentTable>().Get();
                var table = tableRes.Models.FirstOrDefault(t => t.Id == input.TableId.Value);
                if (table != null)
                {
                    if (!table.IsActive || table.Status == TableStatus.Maintenance)
                        conflicts.Add(new ScheduleConflict("TABLE_STATUS", $"Bàn '{table.TableName}' đang không hoạt động."));
                    else if (table.Status == TableStatus.InUse && table.CurrentMatchId != matchId)
                        conflicts.Add(new ScheduleConflict("TABLE_STATUS", $"Bàn '{table.TableName}' đang có trận diễn ra."));
                }
            }

            var playerRes = await Db.From<PlayerModel>().Get();
            var players = playerRes.Models.ToDictionary(p => p.Id, p => p.FullName ?? "?");
            string P(Guid id) => players.TryGetValue(id, out var n) ? n : "Cơ thủ";

            var tableRes2 = await Db.From<TournamentTable>().Get();
            var tables = tableRes2.Models.ToDictionary(t => t.Id, t => t.TableName ?? "Bàn");

            int tableGap = Math.Max(cfg.BreakMinutes, 7);
            int playerRest = Math.Max(cfg.MinRestMinutes, input.DurationMinutes);
            var mp = new[] { match.Player1Id, match.Player2Id }.Where(x => x.HasValue).Select(x => x!.Value).ToHashSet();

            foreach (var o in others)
            {
                var os = ToDbUtc(o.ScheduledTime!.Value);
                var oe = EndOfMatch(o);
                string oLabel = $"#{o.MatchNumber} ({RoundCode.Display(o.RoundName)}) lúc {os.ToLocalTime():dd/MM HH:mm}-{oe.ToLocalTime():HH:mm}";
                var op = new[] { o.Player1Id, o.Player2Id }.Where(x => x.HasValue).Select(x => x!.Value).ToHashSet();

                if (SlotsOverlap(startUtc, endUtc, os, oe))
                {
                    // Xung đột cứng: trùng bàn / trùng cơ thủ (xét mọi giải)
                    if (input.TableId.HasValue && o.TableId.HasValue && o.TableId.Value == input.TableId.Value)
                    {
                        string tname = tables.TryGetValue(input.TableId.Value, out var tn) ? tn : "Bàn";
                        conflicts.Add(new ScheduleConflict("TABLE", $"Trùng bàn '{tname}' với trận {oLabel}."));
                    }
                    foreach (var pid in mp.Intersect(op))
                        conflicts.Add(new ScheduleConflict("PLAYER", $"Cơ thủ '{P(pid)}' bị trùng lịch với trận {oLabel}."));
                    continue;
                }

                // Cảnh báo mềm: không có thời gian nghỉ / 2 trận liên tiếp (kể cả liên giải)
                if (input.TableId.HasValue && o.TableId.HasValue && o.TableId.Value == input.TableId.Value)
                {
                    double gap = oe <= startUtc ? (startUtc - oe).TotalMinutes : (os - endUtc).TotalMinutes;
                    if (gap < tableGap)
                    {
                        string tname = tables.TryGetValue(input.TableId.Value, out var tn) ? tn : "Bàn";
                        conflicts.Add(new ScheduleConflict("TABLE_REST_WARN",
                            $"Bàn '{tname}' cách trận {oLabel} chỉ {gap:F0} phút (nên ≥ {tableGap} phút nghỉ giữa 2 trận)."));
                    }
                }
                foreach (var pid in mp.Intersect(op))
                {
                    double gap = oe <= startUtc ? (startUtc - oe).TotalMinutes : (os - endUtc).TotalMinutes;
                    if (gap < playerRest)
                        conflicts.Add(new ScheduleConflict("REST_WARN",
                            $"Cơ thủ '{P(pid)}' chỉ có {gap:F0} phút giữa trận {oLabel} và trận này " +
                            $"(cần ≥ {playerRest} phút, tránh xếp 2 trận liên tiếp, kể cả liên giải)."));
                }
            }

            // Cảnh báo thứ tự vòng đấu (KO sau vòng bảng / vòng trước) - chỉ cảnh báo, không chặn
            if (RoundCode.IsKnockout(match.RoundName))
            {
                int size = RoundCode.KnockoutSize(match.RoundName);
                var sameTour = all.Where(m => m.TournamentId == match.TournamentId).ToList();
                var groupUnfinished = sameTour.Where(m => m.RoundName == RoundCode.Group && m.Status != MatchStatus.Completed).ToList();
                if (groupUnfinished.Count > 0)
                    conflicts.Add(new ScheduleConflict("ORDER_WARN", $"Lưu ý: còn {groupUnfinished.Count} trận vòng bảng chưa hoàn tất (nên xếp KO sau vòng bảng)."));

                int prev = size * 2;
                string prevRound = RoundCode.Knockout(prev);
                var prevMatches = sameTour.Where(m => m.RoundName == prevRound).ToList();
                if (prevMatches.Count > 0 && prevMatches.Any(pm =>
                    pm.Status != MatchStatus.Completed &&
                    (!pm.ScheduledTime.HasValue || EndOfMatch(pm) > startUtc)))
                {
                    conflicts.Add(new ScheduleConflict("ORDER_WARN", $"Lưu ý: vòng trước ({RoundCode.Display(prevRound)}) chưa hoàn tất/xếp lịch xong trước thời điểm này."));
                }
            }

            return conflicts
                .GroupBy(c => c.Code + "|" + c.Message)
                .Select(g => g.First())
                .ToList();
        }

        public static async Task ScheduleMatchAsync(Guid matchId, DateTime startLocal, int durationMinutes, Guid? tableId)
        {
            var input = new ScheduleSlotInput(startLocal, durationMinutes, tableId);
            var conflicts = await ValidateScheduleAsync(matchId, input);
            var hard = conflicts.Where(c => !c.Code.EndsWith("_WARN", StringComparison.Ordinal)).ToList();
            if (hard.Count > 0)
                throw new InvalidOperationException(string.Join("\n", hard.Select(c => "- " + c.Message)));

            var match = await Db.From<MatchModel>().Where(x => x.Id == matchId).Single()
                ?? throw new InvalidOperationException("Không tìm thấy trận đấu.");

            if (match.Status == MatchStatus.Ongoing)
                throw new InvalidOperationException("Trận đang diễn ra, không thay đổi lịch trên màn hình này (hãy dùng màn hình Bàn đấu để điều chỉnh bàn/kết quả).");

            if (tableId.HasValue)
            {
                var table = await Db.From<TournamentTable>().Where(x => x.Id == tableId).Single()
                    ?? throw new InvalidOperationException("Không tìm thấy bàn.");
                if (!table.IsActive) throw new InvalidOperationException("Bàn đang ngưng hoạt động.");
                if (table.Status == TableStatus.InUse && table.CurrentMatchId != matchId)
                    throw new InvalidOperationException($"Bàn \"{table.TableName}\" đang có trận diễn ra.");
            }

            DateTime startUtc = startLocal.Kind == DateTimeKind.Utc ? startLocal : startLocal.ToUniversalTime();
            DateTime endUtc = startUtc.AddMinutes(durationMinutes);

#pragma warning disable CS8603
            await Db.From<MatchModel>()
                .Where(x => x.Id == matchId)
                .Set(x => x.ScheduledTime, (DateTime?)startUtc)
                .Set(x => x.ScheduledEndTime, (DateTime?)endUtc)
                .Set(x => x.EstimatedMinutes, durationMinutes)
                .Set(x => x.TableId, (Guid?)tableId)
                .Update();
#pragma warning restore CS8603
        }

        public static async Task ClearScheduleAsync(Guid matchId)
        {
            var match = await Db.From<MatchModel>().Where(x => x.Id == matchId).Single()
                ?? throw new InvalidOperationException("Không tìm thấy trận đấu.");
            if (match.Status == MatchStatus.Ongoing)
                throw new InvalidOperationException("Trận đang diễn ra, hãy giải phóng/kết thúc trận trước khi bỏ lịch.");

#pragma warning disable CS8603
            await Db.From<MatchModel>()
                .Where(x => x.Id == matchId)
                .Set(x => x.ScheduledTime, (DateTime?)null)
                .Set(x => x.ScheduledEndTime, (DateTime?)null)
                .Update();
#pragma warning restore CS8603
        }

        /// <summary>
        /// Bổ sung thời gian cho các trận đã có đủ 2 cơ thủ + bàn + trạng thái Đang đấu/Xong
        /// nhưng bị thiếu scheduled_time (dữ liệu cũ trước khi có tính năng lịch).
        /// Không còn dựng giờ tùy tiện ngoài khung: mọi slot đều nằm trong ngày/khung giờ của giải,
        /// có nghỉ bàn, nghỉ cơ thủ và không trùng lịch (kể cả liên giải).
        /// </summary>
        public static async Task<int> BackfillPlayedMatchTimesAsync()
        {
            var all = (await Db.From<MatchModel>().Get()).Models;
            var tours = (await Db.From<TournamentModel>().Get()).Models.ToDictionary(t => t.Id);
            var tables = (await Db.From<TournamentTable>().Get()).Models;

            var targets = all.Where(m => !m.ScheduledTime.HasValue
                                         && (m.Status == MatchStatus.Ongoing || m.Status == MatchStatus.Completed)
                                         && m.Player1Id.HasValue && m.Player2Id.HasValue
                                         && m.TableId.HasValue).ToList();
            if (targets.Count == 0) return 0;

            int updated = 0;
            foreach (var m in targets)
            {
                if (!tours.TryGetValue(m.TournamentId, out var tour)) continue;
                var cfg = await GetScheduleConfigAsync(m.TournamentId);
                var finder = new ScheduleSlotFinder(m, cfg, tour, all, tables);
                var preferredTable = m.TableId;
                var table = tables.FirstOrDefault(t => t.Id == preferredTable);

                (DateTime StartLocal, Guid TableId)? slot = null;
                if (m.Status == MatchStatus.Ongoing && table != null)
                {
                    DateTime updatedLocal = FromDbLocal(table.UpdatedAt);
                    DateTime actual = table.CurrentMatchId == m.Id
                        && updatedLocal >= DateTime.Now.AddHours(-24)
                        && updatedLocal <= DateTime.Now.AddMinutes(5)
                        ? updatedLocal : DateTime.Now;
                    var candidate = RoundUp5(actual);
                    if (finder.IsFree(candidate.ToUniversalTime(), table.Id, table, out _))
                        slot = (candidate, table.Id);
                }
                slot ??= finder.FindLatestBefore(preferredTable, DateTime.Now)
                      ?? finder.FindFirst(preferredTable, DateTime.Now)
                      ?? finder.FindLatestBefore(null, DateTime.Now)
                      ?? finder.FindFirst(null, DateTime.Now);
                if (!slot.HasValue) continue;

                DateTime startUtc = slot.Value.StartLocal.ToUniversalTime();
#pragma warning disable CS8603
                await Db.From<MatchModel>()
                    .Where(x => x.Id == m.Id)
                    .Set(x => x.ScheduledTime, (DateTime?)startUtc)
                    .Set(x => x.ScheduledEndTime, (DateTime?)startUtc.AddMinutes(finder.Duration))
                    .Set(x => x.EstimatedMinutes, finder.Duration)
                    .Set(x => x.TableId, (Guid?)slot.Value.TableId)
                    .Update();
#pragma warning restore CS8603
                m.ScheduledTime = startUtc;
                m.ScheduledEndTime = startUtc.AddMinutes(finder.Duration);
                m.EstimatedMinutes = finder.Duration;
                m.TableId = slot.Value.TableId;
                updated++;
            }
            return updated;
        }

        // ---------- CẤU HÌNH LỊCH THEO GIẢI (GIAI ĐOẠN 2) ----------

        public static TimeSpan ParseClock(string? text, TimeSpan fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            var parts = text.Trim().Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], out int h) && int.TryParse(parts[1], out int m)
                && h >= 0 && h <= 23 && m >= 0 && m <= 59)
                return new TimeSpan(h, m, 0);
            return fallback;
        }

        public static string FormatClock(TimeSpan t) => $"{t.Hours:00}:{t.Minutes:00}";

        public static void ValidateConfig(ScheduleConfig cfg)
        {
            if (cfg.DurationMinutes < MinMatchMinutes || cfg.DurationMinutes > MaxMatchMinutes)
                throw new ArgumentException($"Thời lượng trận phải từ {MinMatchMinutes} đến {MaxMatchMinutes} phút.");
            if (cfg.BreakMinutes < 0 || cfg.BreakMinutes > 120)
                throw new ArgumentException("Thời gian nghỉ giữa 2 trận trên cùng bàn phải từ 0 đến 120 phút.");
            if (cfg.MinRestMinutes < 0 || cfg.MinRestMinutes > 240)
                throw new ArgumentException("Thời gian nghỉ tối thiểu của cơ thủ phải từ 0 đến 240 phút.");
            if (cfg.DayClose <= cfg.DayOpen)
                throw new ArgumentException("Giờ đóng cửa phải sau giờ mở cửa.");
            if (cfg.StartLocal.Date.Add(cfg.DayClose) - cfg.StartLocal.Date.Add(cfg.DayOpen) < TimeSpan.FromMinutes(cfg.DurationMinutes))
                throw new ArgumentException("Thời lượng trận vượt quá khung giờ thi đấu trong ngày.");
        }

        public static async Task<ScheduleConfig> GetScheduleConfigAsync(Guid tournamentId, DateTime? startOverride = null)
        {
            var tour = await GetTournamentAsync(tournamentId);
            DateTime startLocal = startOverride
                ?? (tour.ScheduleStartDate.HasValue ? FromDbLocal(tour.ScheduleStartDate.Value) : FromDbLocal(tour.StartDate));
            var day = ParseClock(tour.DayOpenTime, new TimeSpan(8, 0, 0));
            var open = startLocal.Date.Add(day);
            if (startLocal.TimeOfDay < day) startLocal = open;

            var cfg = new ScheduleConfig(
                tour.MatchDurationMinutes > 0 ? tour.MatchDurationMinutes : DefaultMatchMinutes,
                tour.BreakMinutes,
                tour.MinRestMinutes,
                day,
                ParseClock(tour.DayCloseTime, new TimeSpan(22, 0, 0)),
                startLocal);
            ValidateConfig(cfg);
            return cfg;
        }

        public static async Task SaveScheduleConfigAsync(Guid tournamentId, ScheduleConfig cfg, bool useCustomStartDate = true)
        {
            ValidateConfig(cfg);
#pragma warning disable CS8603
            var q = Db.From<TournamentModel>()
                .Where(x => x.Id == tournamentId)
                .Set(x => x.MatchDurationMinutes, cfg.DurationMinutes)
                .Set(x => x.BreakMinutes, cfg.BreakMinutes)
                .Set(x => x.MinRestMinutes, cfg.MinRestMinutes)
                .Set(x => x.DayOpenTime, FormatClock(cfg.DayOpen))
                .Set(x => x.DayCloseTime, FormatClock(cfg.DayClose));
            if (useCustomStartDate)
                await q.Set(x => x.ScheduleStartDate, (DateTime?)cfg.StartLocal.Date).Update();
            else
                await q.Set(x => x.ScheduleStartDate, (DateTime?)null).Update();
#pragma warning restore CS8603
        }

        // Giữ tương thích giai đoạn 1 - CHỈ dùng nội bộ/kiểm thử có kiểm soát (bỏ qua khung giờ & ngày kết thúc);
        // luồng UI luôn gọi AutoScheduleAsync(Guid) để áp cấu hình lịch của giải.
        [Obsolete("Chỉ dùng nội bộ có kiểm soát; luồng UI phải gọi AutoScheduleAsync(Guid).", false)]
        public static Task<AutoScheduleResult> AutoScheduleAsync(Guid tournamentId, DateTime startLocal, int durationMinutes, int gapMinutes = 5)
        {
            var cfg = new ScheduleConfig(
                durationMinutes,
                gapMinutes,
                0,
                new TimeSpan(0, 0, 0),
                new TimeSpan(23, 59, 0),
                startLocal);
            return AutoScheduleCoreAsync(tournamentId, cfg, ignoreDailyWindow: true, ignoreEndDate: true);
        }

        // Giai đoạn 2: dùng cấu hình lưu trên giải đấu
        public static async Task<AutoScheduleResult> AutoScheduleAsync(Guid tournamentId)
        {
            var cfg = await GetScheduleConfigAsync(tournamentId);
            return await AutoScheduleCoreAsync(tournamentId, cfg);
        }

        public static async Task<AutoScheduleResult> AutoScheduleCoreAsync(
            Guid tournamentId, ScheduleConfig cfg, bool ignoreDailyWindow = false, bool ignoreEndDate = false)
        {
            ValidateConfig(cfg);

            var tournament = await GetTournamentAsync(tournamentId);
            var matches = await GetMatchesAsync(tournamentId);
            var allMatches = (await Db.From<MatchModel>().Get()).Models;

            // Trận chờ mà lịch dự kiến nằm ở ngày đã qua (bị giải phóng bàn / thực tế lệch) cũng là ứng viên xếp lại.
            bool IsStale(MatchModel m) => m.ScheduledTime.HasValue
                && FromDbLocal(m.ScheduledTime.Value).Date < DateTime.Today;
            var candidates = matches
                .Where(m => m.Status == MatchStatus.Pending
                            && (!m.ScheduledTime.HasValue || IsStale(m))
                            && m.Player1Id.HasValue
                            && m.Player2Id.HasValue)
                .OrderBy(m => m.RoundName == RoundCode.Group ? 0 : 1)
                .ThenByDescending(m => RoundCode.IsKnockout(m.RoundName) ? RoundCode.KnockoutSize(m.RoundName) : 0)
                .ThenBy(m => m.MatchNumber)
                .ToList();

            var allTables = (await Db.From<TournamentTable>().Get()).Models;
            // Chỉ xếp vào bàn thực sự rảnh: không lấy bàn đang InUse / đang giữ trận / bảo trì.
            var tables = allTables
                .Where(t => t.IsActive
                            && t.Status != TableStatus.Maintenance
                            && t.Status != TableStatus.InUse
                            && !t.CurrentMatchId.HasValue)
                .OrderBy(t => t.SortOrder).ThenBy(t => t.TableName)
                .ToList();

            var conflicts = new List<ScheduleConflict>();
            if (tables.Count == 0)
                return new AutoScheduleResult(0, candidates.Count,
                    new List<ScheduleConflict> { new("NO_TABLE", "Không có bàn nào đang rảnh/hoạt động để xếp lịch.") });

            DateTime EndOf(MatchModel m) => EndOfMatch(m);

            bool Overlap(DateTime s1, DateTime e1, DateTime s2, DateTime e2) => s1 < e2 && s2 < e1;

            // Lịch bận của bàn & cơ thủ trên TẤT CẢ giải (tránh đụng liên giải), có đánh dấu nguồn trận
            // để có thể bỏ khung lịch cũ của trận quá hạn trước khi xếp lại.
            var tableBusy = allTables.ToDictionary(t => t.Id, _ => new List<(Guid MatchId, DateTime s, DateTime e)>());
            var playerBusy = new Dictionary<Guid, List<(Guid MatchId, DateTime s, DateTime e)>>();
            int duration = cfg.DurationMinutes;

            void AddBusy(Dictionary<Guid, List<(Guid MatchId, DateTime s, DateTime e)>> dict, Guid id, (Guid MatchId, DateTime s, DateTime e) slot)
            {
                if (!dict.TryGetValue(id, out var l)) { l = new List<(Guid MatchId, DateTime s, DateTime e)>(); dict[id] = l; }
                l.Add(slot);
            }
            void AddBusyForMatch(MatchModel m, DateTime s, DateTime e, Guid? overrideTableId = null)
            {
                var slot = (m.Id, s, e);
                var tid = overrideTableId ?? m.TableId;
                if (tid.HasValue && tableBusy.ContainsKey(tid.Value)) tableBusy[tid.Value].Add(slot);
                if (m.Player1Id.HasValue) AddBusy(playerBusy, m.Player1Id.Value, slot);
                if (m.Player2Id.HasValue) AddBusy(playerBusy, m.Player2Id.Value, slot);
            }
            void RemoveBusy(Guid matchId)
            {
                foreach (var list in tableBusy.Values) list.RemoveAll(x => x.MatchId == matchId);
                foreach (var list in playerBusy.Values) list.RemoveAll(x => x.MatchId == matchId);
            }

            foreach (var m in allMatches.Where(x => x.Status != MatchStatus.Completed))
            {
                if (m.Status == MatchStatus.Ongoing)
                {
                    // Trận đang diễn ra: chặn bàn thực tế + 2 cơ thủ theo thời gian thực tế (kể cả không có lịch).
                    var win = LiveMatchWindowUtc(m, duration);
                    var liveTableIds = allTables
                        .Where(t => t.Status == TableStatus.InUse && t.CurrentMatchId == m.Id)
                        .Select(t => t.Id).ToList();
                    if (m.TableId.HasValue && !liveTableIds.Contains(m.TableId.Value)) liveTableIds.Add(m.TableId.Value);
                    foreach (var tid in liveTableIds)
                        if (tableBusy.ContainsKey(tid)) tableBusy[tid].Add((m.Id, win.StartUtc, win.EndUtc));
                    if (m.Player1Id.HasValue) AddBusy(playerBusy, m.Player1Id.Value, (m.Id, win.StartUtc, win.EndUtc));
                    if (m.Player2Id.HasValue) AddBusy(playerBusy, m.Player2Id.Value, (m.Id, win.StartUtc, win.EndUtc));
                    continue;
                }
                if (m.ScheduledTime.HasValue)
                    AddBusyForMatch(m, ToDbUtc(m.ScheduledTime.Value), EndOf(m));
            }

            DateTime baseUtc = cfg.StartLocal.Kind == DateTimeKind.Utc ? cfg.StartLocal : cfg.StartLocal.ToUniversalTime();
            // Không xếp lịch vào quá khứ khi giải đã bắt đầu từ trước hôm nay (đặc biệt với trận quá hạn xếp lại).
            if (!ignoreDailyWindow && baseUtc < DateTime.UtcNow)
            {
                var nowUtc = DateTime.UtcNow;
                baseUtc = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, 0, DateTimeKind.Utc)
                    .AddMinutes(5);
            }
            var tableCursor = tables.ToDictionary(t => t.Id, _ => baseUtc);
            int rest = cfg.MinRestMinutes;
            int brk = cfg.BreakMinutes;

            // Đưa startTime về đúng khung giờ trong ngày (UTC)
            DateTime AlignToWindow(DateTime utc, out DateTime nextDayOpenUtc)
            {
                var local = utc.ToLocalTime();
                var openLocal = local.Date.Add(cfg.DayOpen);
                var closeLocal = local.Date.Add(cfg.DayClose);
                nextDayOpenUtc = openLocal.AddDays(1).ToUniversalTime();
                if (ignoreDailyWindow) return utc;
                if (local < openLocal) return openLocal.ToUniversalTime();
                if (local.AddMinutes(duration) > closeLocal) return nextDayOpenUtc;
                return utc;
            }

            int scheduled = 0;
            foreach (var m in candidates)
            {
                // Knockout: chỉ xếp khi cặp đấu đã xác định (2 cơ thủ có nghĩa vòng trước đã xong / bye)
                // và không sớm hơn thời điểm kết thúc của các trận vòng trước chưa completed
                DateTime koMinStartUtc = baseUtc;
                if (RoundCode.IsKnockout(m.RoundName))
                {
                    int prevSize = RoundCode.KnockoutSize(m.RoundName) * 2;
                    var prev = matches.Where(x => x.RoundName == RoundCode.Knockout(prevSize)
                                                  && x.Status != MatchStatus.Completed
                                                  && x.ScheduledTime.HasValue).ToList();
                    if (prev.Count > 0)
                        koMinStartUtc = prev.Max(EndOf);
                }

                // Trận quá hạn: tháo khung lịch cũ ra khỏi map bận để chính nó không tự chặn khi xếp lại.
                bool removedOldBusy = m.ScheduledTime.HasValue && IsStale(m);
                if (removedOldBusy) RemoveBusy(m.Id);

                bool placed = false;
                DateTime bestStart = DateTime.MaxValue;
                Guid bestTable = Guid.Empty;

                foreach (var t in tables)
                {
                    DateTime start = AlignToWindow(new[] { tableCursor[t.Id], baseUtc, koMinStartUtc }.Max(), out _);
                    bool ok = false;

                    for (int guard = 0; guard < 400; guard++)
                    {
                        var aligned = AlignToWindow(start, out var nextDayOpen);
                        if (aligned != start) { start = aligned; continue; }
                        DateTime end = start.AddMinutes(duration);
                        var endLocal = end.ToLocalTime();

                        if (!ignoreEndDate && endLocal.Date > tournament.EndDate.Date)
                            break; // vượt quá ngày kết thúc giải -> bỏ qua bàn/ngày này

                        DateTime next = start.AddMinutes(5);

                        bool clash = tableBusy[t.Id].Any(x => Overlap(start, end, x.s, x.e));
                        foreach (var x in tableBusy[t.Id].Where(x => Overlap(start, end, x.s, x.e)))
                            if (x.e + TimeSpan.FromMinutes(brk) > next) next = x.e + TimeSpan.FromMinutes(brk);

                        foreach (var pid in new[] { m.Player1Id, m.Player2Id }.Where(x => x.HasValue).Select(x => x!.Value))
                        {
                            if (!playerBusy.TryGetValue(pid, out var list)) continue;
                            foreach (var x in list)
                            {
                                // Cơ thủ cần nghỉ tối thiểu 'rest' phút sau trận trước / trước trận sau
                                var blockerStart = x.s - TimeSpan.FromMinutes(rest);
                                var blockerEnd = x.e + TimeSpan.FromMinutes(rest);
                                if (Overlap(start, end, blockerStart, blockerEnd))
                                {
                                    clash = true;
                                    if (blockerEnd > next) next = blockerEnd;
                                }
                            }
                        }

                        if (!clash) { ok = true; break; }
                        start = next > start ? next : start.AddMinutes(5);
                    }

                    if (!ok) continue;
                    if (start < bestStart) { bestStart = start; bestTable = t.Id; placed = true; }
                }

                void RestoreOldBusy()
                {
                    if (removedOldBusy && m.ScheduledTime.HasValue)
                        AddBusyForMatch(m, ToDbUtc(m.ScheduledTime.Value), EndOf(m));
                }

                if (!placed)
                {
                    RestoreOldBusy();
                    conflicts.Add(new ScheduleConflict("SKIP",
                        $"Không tìm được slot hợp lệ cho trận #{m.MatchNumber} ({RoundCode.Display(m.RoundName)}) trong khung giờ/ngày của giải."));
                    continue;
                }

                DateTime bestEnd = bestStart.AddMinutes(duration);

                // Revalidate bằng dữ liệu mới nhất trước khi ghi (giảm stale/race giữa các lượt xếp).
                try
                {
                    var fresh = await Db.From<MatchModel>().Where(x => x.Id == m.Id).Single();
                    if (fresh == null || fresh.Status != MatchStatus.Pending
                        || !fresh.Player1Id.HasValue || !fresh.Player2Id.HasValue
                        || (fresh.ScheduledTime.HasValue && !IsStale(fresh)))
                    {
                        RestoreOldBusy();
                        conflicts.Add(new ScheduleConflict("RECHECK",
                            $"Bỏ qua trận #{m.MatchNumber}: trạng thái/lịch đã thay đổi khi đang xếp."));
                        continue;
                    }

                    var freshTables = (await Db.From<TournamentTable>().Get()).Models.ToDictionary(t => t.Id);
                    if (!freshTables.TryGetValue(bestTable, out var freshTable)
                        || !freshTable.IsActive || freshTable.Status != TableStatus.Available
                        || freshTable.CurrentMatchId.HasValue)
                    {
                        RestoreOldBusy();
                        var tname = freshTables.TryGetValue(bestTable, out var ft) ? ft.TableName : "Bàn";
                        conflicts.Add(new ScheduleConflict("RECHECK",
                            $"Bỏ qua trận #{m.MatchNumber}: '{tname}' không còn rảnh khi đang xếp."));
                        continue;
                    }

                    var recheck = await ValidateScheduleAsync(m.Id, new ScheduleSlotInput(bestStart.ToLocalTime(), duration, bestTable));
                    var hard = recheck.Where(c => !c.Code.EndsWith("_WARN", StringComparison.Ordinal)).ToList();
                    var mp = new[] { fresh.Player1Id, fresh.Player2Id }.Select(x => x!.Value).ToHashSet();
                    var freshAll = (await Db.From<MatchModel>().Get()).Models;
                    var ongoingClash = freshAll.Any(x => x.Id != fresh.Id && x.Status == MatchStatus.Ongoing
                        && mp.Overlaps(new[] { x.Player1Id, x.Player2Id }.Where(v => v.HasValue).Select(v => v!.Value))
                        && Overlap(bestStart, bestEnd, LiveMatchWindowUtc(x, duration).StartUtc, LiveMatchWindowUtc(x, duration).EndUtc));
                    if (hard.Count > 0 || ongoingClash)
                    {
                        RestoreOldBusy();
                        string detail = hard.Count > 0 ? string.Join("; ", hard.Select(c => c.Message)) : "cơ thủ đang thi đấu trận khác";
                        conflicts.Add(new ScheduleConflict("RECHECK",
                            $"Bỏ qua trận #{m.MatchNumber} do xung đột khi kiểm tra lại: {detail}"));
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    RestoreOldBusy();
                    conflicts.Add(new ScheduleConflict("RECHECK",
                        $"Bỏ qua trận #{m.MatchNumber}: lỗi kiểm tra lại lịch ({ex.Message})."));
                    continue;
                }

#pragma warning disable CS8603
                await Db.From<MatchModel>()
                    .Where(x => x.Id == m.Id)
                    .Set(x => x.ScheduledTime, (DateTime?)bestStart)
                    .Set(x => x.ScheduledEndTime, (DateTime?)bestEnd)
                    .Set(x => x.EstimatedMinutes, duration)
                    .Set(x => x.TableId, (Guid?)bestTable)
                    .Update();
#pragma warning restore CS8603

                var slot = (m.Id, bestStart, bestEnd);
                tableBusy[bestTable].Add(slot);
                if (m.Player1Id.HasValue) AddBusy(playerBusy, m.Player1Id.Value, slot);
                if (m.Player2Id.HasValue) AddBusy(playerBusy, m.Player2Id.Value, slot);
                tableCursor[bestTable] = bestEnd.AddMinutes(brk);
                scheduled++;
            }

            return new AutoScheduleResult(scheduled, candidates.Count - scheduled, conflicts);
        }

        // ---------- TỰ CẬP NHẬT TRẠNG THÁI THEO NGÀY ----------

        /// <summary>
        /// Trạng thái theo ngày cho giải chưa kết thúc/chưa hủy:
        /// qua ngày kết thúc -> completed; đến/qua ngày bắt đầu -> ongoing; còn lại -> draft.
        /// </summary>
        public static string StatusFromDates(TournamentModel t)
        {
            DateTime today = DateTime.Today;
            if (t.EndDate.Date < today) return TournamentStatus.Completed;
            if (t.StartDate.Date <= today) return TournamentStatus.Ongoing;
            return TournamentStatus.Draft;
        }

        /// <summary>
        /// Đồng bộ trạng thái các giải "Sắp diễn ra"/"Đang diễn ra" theo ngày (hai chiều):
        /// chưa đến ngày bắt đầu -> Sắp diễn ra; đang trong khoảng ngày -> Đang diễn ra;
        /// qua ngày kết thúc -> Đã kết thúc. Giải đã kết thúc hoặc đã hủy không bị đổi.
        /// Trả về số giải được cập nhật.
        /// </summary>
        public static async Task<int> SyncStatusByDateAsync()
        {
            var res = await Db.From<TournamentModel>().Get();
            int changed = 0;

            foreach (var t in res.Models)
            {
                if (t.Status != TournamentStatus.Draft && t.Status != TournamentStatus.Ongoing)
                    continue;

                string target = StatusFromDates(t);
                if (target == t.Status) continue;

                await SetTournamentStatusAsync(t.Id, target);
                changed++;
            }

            return changed;
        }

        // ---------- HELPER ----------

        private static async Task SetTournamentStatusAsync(Guid tournamentId, string status)
        {
            await Db.From<TournamentModel>()
                .Where(x => x.Id == tournamentId)
                .Set(x => x.Status, status)
                .Update();
        }

        private static void EnsureNotClosed(TournamentModel t)
        {
            if (t.Status == TournamentStatus.Completed || t.Status == TournamentStatus.Cancelled)
                throw new InvalidOperationException("Giải đấu đã kết thúc hoặc đã hủy.");
        }

        private static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Shared.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}