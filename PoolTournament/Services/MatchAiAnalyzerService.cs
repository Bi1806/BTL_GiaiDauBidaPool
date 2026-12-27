using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Postgrest.Attributes;
using Postgrest.Models;
using PoolTournament.Models;

namespace PoolTournament.Services
{
    [Table("app_settings")]
    public class AppSettingRow : BaseModel
    {
        [PrimaryKey("key", true)]
        public string Key { get; set; } = string.Empty;

        [Column("value")]
        public string Value { get; set; } = string.Empty;
    }

    public sealed class ScoreProbability
    {
        public string ScoreText { get; init; } = string.Empty;
        public double ProbabilityPct { get; init; }
    }

    public sealed class QuickWinPreview
    {
        public string Player1Name { get; init; } = string.Empty;
        public string Player2Name { get; init; } = string.Empty;
        public double Player1WinPct { get; init; }
        public double Player2WinPct => Math.Round(100.0 - Player1WinPct, 1);
        public double HillHillPct { get; init; }
        public int RaceTo { get; init; }
        public bool IsOngoing { get; init; }
        public int CurrentScore1 { get; init; }
        public int CurrentScore2 { get; init; }
        public string Player1Brief { get; init; } = string.Empty;
        public string Player2Brief { get; init; } = string.Empty;
        public string H2HBrief { get; init; } = string.Empty;
    }

    public sealed class PlayerCareerStats
    {
        public Guid PlayerId { get; init; }
        public string FullName { get; init; } = string.Empty;

        public int TournamentsPlayed { get; set; }
        public int MatchesPlayed { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int RacksWon { get; set; }
        public int RacksLost { get; set; }

        public int HillHillPlayed { get; set; }
        public int HillHillWins { get; set; }

        public int CurrentTourWins { get; set; }
        public int CurrentTourLosses { get; set; }

        // Chỉ số chuyên sâu cho AI phân tích kèo
        public double EloRating { get; set; } = 1500.0;
        public double OpponentAvgElo { get; set; } = 1500.0;
        public int KnockoutPlayed { get; set; }
        public int KnockoutWins { get; set; }
        public int BlowoutWins { get; set; }
        public int CloseMatchesPlayed { get; set; }
        public int CloseMatchesWins { get; set; }
        public int CurrentStreak { get; set; } // dương: chuỗi thắng, âm: chuỗi thua
        public double WeightedFormScore { get; set; } = 0.5;

        public List<string> RecentForm { get; } = new();

        public double MatchWinRate => MatchesPlayed > 0 ? (double)Wins / MatchesPlayed : 0.5;
        public double RackWinRate => (RacksWon + RacksLost) > 0 ? (double)RacksWon / (RacksWon + RacksLost) : 0.5;
        public double HillHillWinRate => HillHillPlayed > 0 ? (double)HillHillWins / HillHillPlayed : 0.5;
        public double HillHillFrequency => MatchesPlayed > 0 ? (double)HillHillPlayed / MatchesPlayed : 0.0;
        public double KnockoutWinRate => KnockoutPlayed > 0 ? (double)KnockoutWins / KnockoutPlayed : MatchWinRate;
        public double AvgRackDiff => MatchesPlayed > 0 ? (double)(RacksWon - RacksLost) / MatchesPlayed : 0.0;
        public string StreakText => CurrentStreak > 0
            ? $"{CurrentStreak}T liên tiếp"
            : CurrentStreak < 0 ? $"{Math.Abs(CurrentStreak)}B liên tiếp" : "—";
    }

    public sealed class HeadToHeadStats
    {
        public int TotalMatches { get; set; }
        public int Player1Wins { get; set; }
        public int Player2Wins { get; set; }
        public int HillHillMatches { get; set; }
        public int Player1Racks { get; set; }
        public int Player2Racks { get; set; }
    }

    public sealed class MatchAnalysisResult
    {
        public PlayerCareerStats Player1 { get; init; } = null!;
        public PlayerCareerStats Player2 { get; init; } = null!;
        public HeadToHeadStats H2H { get; init; } = new();

        public int RaceTo { get; init; }
        public int CurrentScore1 { get; init; }
        public int CurrentScore2 { get; init; }
        public bool IsOngoing { get; init; }
        public bool IsCompleted { get; init; }

        public double MathPlayer1WinPct { get; init; }
        public double MathHillHillPct { get; init; }

        // Dữ liệu phân tích chuyên sâu bổ sung
        public double QuickPlayer1WinPct { get; init; }
        public double ExpectedTotalRacks { get; init; }
        public double P1SpreadMinus15Pct { get; init; }
        public double P2SpreadMinus15Pct { get; init; }
        public List<ScoreProbability> TopScores { get; init; } = new();
        public int DataConfidencePct { get; init; }
        public string DataConfidenceLabel { get; init; } = "Trung bình";
        public string ModelSummaryLine { get; init; } = string.Empty;

        public double Player1WinPct { get; set; }
        public double Player2WinPct => Math.Round(100.0 - Player1WinPct, 1);
        public double HillHillPct { get; set; }
        public string PredictedScore { get; set; } = string.Empty;
        public string VerdictTitle { get; set; } = string.Empty;
        public string Analysis { get; set; } = string.Empty;
        public List<string> KeyFactors { get; set; } = new();
        public string FunTip { get; set; } = string.Empty;

        public bool UsedAi { get; set; }
        public string SourceNote { get; set; } = string.Empty;
    }

    public static class MatchAiAnalyzerService
    {
        private const string SettingKeyApiKey = "gemini_api_key";
        private const string SettingKeyModel = "gemini_model";
        private const string DefaultModel = "gemini-3.5-flash";

        // Thứ tự ưu tiên theo kết quả kiểm tra thực tế
        private static readonly string[] PreferredModels =
        {
            "gemini-3.5-flash",
            "gemini-3.1-flash-lite",
            "gemini-3.5-flash-lite",
            "gemini-3-flash-preview",
            "gemini-3.1-flash-lite-preview",
            "gemini-flash-lite-latest"
        };

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        };

        private static readonly HttpClient HttpDefault = CreateHttpClient(forceIpv4Direct: false);
        private static readonly HttpClient HttpIpv4 = CreateHttpClient(forceIpv4Direct: true);
        private static bool _preferIpv4Client;
        private static bool _transportConfirmed;

        private static string? _cachedSharedApiKey;
        private static string? _cachedSharedModel;

        // Cache lịch sử các giải đấu trong 25s để mở thanh tỉ lệ nhanh tức thì
        private static readonly SemaphoreSlim CacheLock = new(1, 1);
        private static DateTime _cacheExpiresUtc = DateTime.MinValue;
        private static List<TournamentModel>? _cachedTournaments;
        private static List<(TournamentModel Tour, List<MatchModel> Matches)>? _cachedTourMatches;

        private sealed class AiConfig
        {
            public string ApiKey { get; set; } = string.Empty;
            public string Model { get; set; } = DefaultModel;
        }

        private sealed class AiJsonResponse
        {
            [JsonPropertyName("player1_win_pct")]
            public double Player1WinPct { get; set; }

            [JsonPropertyName("hill_hill_pct")]
            public double HillHillPct { get; set; }

            [JsonPropertyName("predicted_score")]
            public string? PredictedScore { get; set; }

            [JsonPropertyName("verdict_title")]
            public string? VerdictTitle { get; set; }

            [JsonPropertyName("analysis")]
            public string? Analysis { get; set; }

            [JsonPropertyName("key_factors")]
            public List<string>? KeyFactors { get; set; }

            [JsonPropertyName("fun_tip")]
            public string? FunTip { get; set; }
        }

        public static void InvalidateCache()
        {
            _cacheExpiresUtc = DateTime.MinValue;
        }

        private static async Task<(List<TournamentModel> Tournaments, List<(TournamentModel Tour, List<MatchModel> Matches)> AllMatches)> LoadAllHistoryAsync(
            CancellationToken ct)
        {
            await CacheLock.WaitAsync(ct);
            try
            {
                if (_cachedTournaments != null && _cachedTourMatches != null && DateTime.UtcNow < _cacheExpiresUtc)
                    return (_cachedTournaments, _cachedTourMatches);

                await SupabaseClient.InitializeAsync();
                var db = SupabaseClient.Instance!;

                var toursRes = await db.From<TournamentModel>().Get();
                var tournaments = (toursRes.Models ?? new List<TournamentModel>())
                    .Where(t => t.Status != TournamentStatus.Cancelled)
                    .OrderByDescending(t => t.StartDate)
                    .ToList();

                var matchTasks = tournaments.Select(async tour =>
                {
                    try
                    {
                        var list = await TournamentService.GetMatchesAsync(tour.Id) ?? new List<MatchModel>();
                        return (Tour: tour, Matches: list);
                    }
                    catch
                    {
                        return (Tour: tour, Matches: new List<MatchModel>());
                    }
                }).ToList();

                var allTourMatches = (await Task.WhenAll(matchTasks)).ToList();

                _cachedTournaments = tournaments;
                _cachedTourMatches = allTourMatches;
                _cacheExpiresUtc = DateTime.UtcNow.AddSeconds(25);

                return (tournaments, allTourMatches);
            }
            finally
            {
                CacheLock.Release();
            }
        }

        private static HttpClient CreateHttpClient(bool forceIpv4Direct)
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(3),
                ConnectTimeout = TimeSpan.FromSeconds(10),
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                UseProxy = !forceIpv4Direct
            };

            if (forceIpv4Direct)
            {
                handler.ConnectCallback = async (context, ct) =>
                {
                    var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
                    var ordered = addresses
                        .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1)
                        .ToArray();

                    Exception? lastEx = null;
                    foreach (var ip in ordered)
                    {
                        var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
                        {
                            NoDelay = true
                        };
                        try
                        {
                            using var singleCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                            singleCts.CancelAfter(TimeSpan.FromSeconds(5));
                            await socket.ConnectAsync(ip, context.DnsEndPoint.Port, singleCts.Token);
                            return new NetworkStream(socket, ownsSocket: true);
                        }
                        catch (Exception ex)
                        {
                            socket.Dispose();
                            lastEx = ex;
                        }
                    }

                    throw lastEx ?? new SocketException((int)SocketError.HostNotFound);
                };
            }

            var client = new HttpClient(handler)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            client.DefaultRequestHeaders.ExpectContinue = false;
            return client;
        }

        private static string ConfigPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PoolTournament",
            "ai_config.json");

        private static string SanitizeApiKey(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var sb = new StringBuilder(raw.Length);
            foreach (char ch in raw)
            {
                if (!char.IsWhiteSpace(ch) && ch != '"' && ch != '\'' && ch != '\u200B')
                    sb.Append(ch);
            }
            return sb.ToString();
        }

        private static string NormalizeModelName(string? raw)
        {
            string m = (raw ?? string.Empty).Trim();
            if (m.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
                m = m["models/".Length..];
            return m.Trim();
        }

        private static bool ShouldTryDisableThinking(string model) =>
            model.Contains("2.5", StringComparison.OrdinalIgnoreCase) ||
            model.Contains("3.", StringComparison.OrdinalIgnoreCase) ||
            model.Contains("3-", StringComparison.OrdinalIgnoreCase) ||
            model.Contains("4-", StringComparison.OrdinalIgnoreCase) ||
            model.Contains("flash", StringComparison.OrdinalIgnoreCase);

        private static int ModelPriority(string model)
        {
            int idx = Array.FindIndex(PreferredModels,
                p => string.Equals(p, model, StringComparison.OrdinalIgnoreCase));
            return idx >= 0 ? idx : PreferredModels.Length + 100;
        }

        // Đọc cấu hình dùng chung từ Supabase (ưu tiên), nếu chưa có thì lấy cục bộ
        public static async Task<(string ApiKey, string Model, bool FromSharedDb)> LoadConfigAsync()
        {
            string localKey = SanitizeApiKey(GetLocalApiKey());
            string localModel = GetLocalModel();

            try
            {
                await SupabaseClient.InitializeAsync();
                var db = SupabaseClient.Instance!;
                var res = await db.From<AppSettingRow>().Get();
                var rows = res.Models ?? new List<AppSettingRow>();

                string dbKey = SanitizeApiKey(rows.FirstOrDefault(r => r.Key == SettingKeyApiKey)?.Value);
                string dbModel = NormalizeModelName(rows.FirstOrDefault(r => r.Key == SettingKeyModel)?.Value);

                if (!string.IsNullOrWhiteSpace(dbKey))
                {
                    _cachedSharedApiKey = dbKey;
                    _cachedSharedModel = string.IsNullOrWhiteSpace(dbModel) ? DefaultModel : dbModel;
                    return (_cachedSharedApiKey, _cachedSharedModel, true);
                }
            }
            catch { }

            if (!string.IsNullOrWhiteSpace(_cachedSharedApiKey))
                return (_cachedSharedApiKey, _cachedSharedModel ?? DefaultModel, true);

            return (localKey, localModel, false);
        }

        public static async Task<(bool SavedToSharedDb, string Message)> SaveConfigAsync(string apiKey, string model)
        {
            string cleanKey = SanitizeApiKey(apiKey);
            string cleanModel = NormalizeModelName(model);
            if (string.IsNullOrWhiteSpace(cleanModel)) cleanModel = DefaultModel;

            SaveLocalConfig(cleanKey, cleanModel);

            try
            {
                await SupabaseClient.InitializeAsync();
                await UpsertSettingAsync(SettingKeyApiKey, cleanKey);
                await UpsertSettingAsync(SettingKeyModel, cleanModel);

                _cachedSharedApiKey = cleanKey;
                _cachedSharedModel = cleanModel;
                return (true, "Đã lưu Gemini Key dùng chung trên hệ thống (mọi người dùng đều tự động dùng được).");
            }
            catch (Exception ex)
            {
                return (false, $"Đã lưu trên máy này, nhưng chưa lưu chung lên Supabase ({DescribeException(ex)}). Hãy chạy SQL tạo bảng app_settings.");
            }
        }

        private static async Task UpsertSettingAsync(string key, string value)
        {
            var db = SupabaseClient.Instance!;
            var existing = (await db.From<AppSettingRow>().Where(r => r.Key == key).Get()).Models?.FirstOrDefault();
            if (existing != null)
            {
                await db.From<AppSettingRow>()
                    .Where(r => r.Key == key)
                    .Set(r => r.Value, value)
                    .Update();
            }
            else
            {
                await db.From<AppSettingRow>().Insert(new AppSettingRow
                {
                    Key = key,
                    Value = value
                });
            }
        }

        public static string GetLocalApiKey()
        {
            string? envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var cfg = JsonSerializer.Deserialize<AiConfig>(File.ReadAllText(ConfigPath));
                    if (!string.IsNullOrWhiteSpace(cfg?.ApiKey))
                        return SanitizeApiKey(cfg.ApiKey);
                }
            }
            catch { }

            return SanitizeApiKey(envKey);
        }

        public static string GetLocalModel()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var cfg = JsonSerializer.Deserialize<AiConfig>(File.ReadAllText(ConfigPath));
                    string norm = NormalizeModelName(cfg?.Model);
                    if (!string.IsNullOrWhiteSpace(norm)) return norm;
                }
            }
            catch { }

            return DefaultModel;
        }

        private static void SaveLocalConfig(string apiKey, string model)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
                var cfg = new AiConfig { ApiKey = apiKey, Model = model };
                File.WriteAllText(ConfigPath, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        // ==========================================
        // TẦNG 1: TỈ LỆ CƠ BẢN NHANH (hiển thị ngay dưới khung Tứ kết, không gọi AI)
        // ==========================================
        public static async Task<QuickWinPreview> ComputeQuickPreviewAsync(
            TournamentModel currentTournament,
            MatchModel targetMatch,
            Dictionary<Guid, PlayerModel> playersMap,
            CancellationToken ct = default)
        {
            if (targetMatch.Status != MatchStatus.Pending && targetMatch.Status != MatchStatus.Ongoing)
                throw new InvalidOperationException("Trận đấu đã kết thúc — chỉ phân tích trận chưa đấu hoặc đang đấu.");
            if (!targetMatch.Player1Id.HasValue || !targetMatch.Player2Id.HasValue)
                throw new InvalidOperationException("Trận đấu chưa đủ 2 cơ thủ.");

            var (_, allTourMatches) = await LoadAllHistoryAsync(ct);

            Guid p1Id = targetMatch.Player1Id.Value;
            Guid p2Id = targetMatch.Player2Id.Value;
            string p1Name = playersMap.TryGetValue(p1Id, out var pm1) ? pm1.FullName : "Cơ thủ 1";
            string p2Name = playersMap.TryGetValue(p2Id, out var pm2) ? pm2.FullName : "Cơ thủ 2";

            int raceTo = TournamentService.RaceFor(currentTournament);
            if (raceTo <= 0) raceTo = 7;

            var (curS1, curS2) = ReadScores(targetMatch);
            bool isOngoing = targetMatch.Status == MatchStatus.Ongoing;
            int evalS1 = isOngoing ? Math.Min(curS1, raceTo - 1) : 0;
            int evalS2 = isOngoing ? Math.Min(curS2, raceTo - 1) : 0;

            int p1W = 0, p1L = 0, p1Rw = 0, p1Rl = 0;
            int p2W = 0, p2L = 0, p2Rw = 0, p2Rl = 0;
            int h2hTotal = 0, h2hP1W = 0, h2hP2W = 0;

            foreach (var (_, matches) in allTourMatches)
            {
                foreach (var m in matches)
                {
                    if (m.Id == targetMatch.Id || TournamentService.IsBye(m)) continue;
                    if (m.Status != MatchStatus.Completed || !m.WinnerId.HasValue) continue;

                    bool hasP1 = m.Player1Id == p1Id || m.Player2Id == p1Id;
                    bool hasP2 = m.Player1Id == p2Id || m.Player2Id == p2Id;
                    if (!hasP1 && !hasP2) continue;

                    var (ms1, ms2) = ReadScores(m);
                    if (hasP1)
                    {
                        if (m.WinnerId.Value == p1Id) p1W++; else p1L++;
                        p1Rw += m.Player1Id == p1Id ? ms1 : ms2;
                        p1Rl += m.Player1Id == p1Id ? ms2 : ms1;
                    }
                    if (hasP2)
                    {
                        if (m.WinnerId.Value == p2Id) p2W++; else p2L++;
                        p2Rw += m.Player1Id == p2Id ? ms1 : ms2;
                        p2Rl += m.Player1Id == p2Id ? ms2 : ms1;
                    }
                    if (hasP1 && hasP2)
                    {
                        h2hTotal++;
                        if (m.WinnerId.Value == p1Id) h2hP1W++;
                        else if (m.WinnerId.Value == p2Id) h2hP2W++;
                    }
                }
            }

            double rackProbP1 = EstimateBasicRackWinProb(p1W, p1L, p1Rw, p1Rl, p2W, p2L, p2Rw, p2Rl, h2hTotal, h2hP1W);
            double winP1 = Math.Round(Math.Clamp(ComputeMatchWinProbability(rackProbP1, raceTo, evalS1, evalS2) * 100.0, 3.0, 97.0), 1);
            double hhPct = Math.Round(Math.Clamp(ComputeHillHillProbability(rackProbP1, raceTo, evalS1, evalS2) * 100.0, 1.0, 100.0), 1);

            return new QuickWinPreview
            {
                Player1Name = p1Name,
                Player2Name = p2Name,
                Player1WinPct = winP1,
                HillHillPct = hhPct,
                RaceTo = raceTo,
                IsOngoing = isOngoing,
                CurrentScore1 = curS1,
                CurrentScore2 = curS2,
                Player1Brief = (p1W + p1L) > 0 ? $"{p1W}T-{p1L}B" : "Chưa có trận",
                Player2Brief = (p2W + p2L) > 0 ? $"{p2W}T-{p2L}B" : "Chưa có trận",
                H2HBrief = h2hTotal > 0 ? $"H2H {h2hP1W}-{h2hP2W}" : "Lần đầu gặp"
            };
        }

        // ==========================================
        // TẦNG 2: PHÂN TÍCH CHUYÊN SÂU (Elo động + SOS + Knockout + DP tỉ số + Gemini AI)
        // ==========================================
        public static async Task<MatchAnalysisResult> AnalyzeMatchAsync(
            TournamentModel currentTournament,
            MatchModel targetMatch,
            Dictionary<Guid, PlayerModel> playersMap,
            CancellationToken ct = default)
        {
            if (targetMatch.Status != MatchStatus.Pending && targetMatch.Status != MatchStatus.Ongoing)
                throw new InvalidOperationException("Trận đấu đã kết thúc — chỉ phân tích trận chưa đấu hoặc đang đấu.");
            if (!targetMatch.Player1Id.HasValue || !targetMatch.Player2Id.HasValue)
                throw new InvalidOperationException("Trận đấu chưa đủ 2 cơ thủ để phân tích.");

            var (tournaments, allTourMatches) = await LoadAllHistoryAsync(ct);

            Guid p1Id = targetMatch.Player1Id.Value;
            Guid p2Id = targetMatch.Player2Id.Value;
            string p1Name = playersMap.TryGetValue(p1Id, out var pm1) ? pm1.FullName : "Cơ thủ 1";
            string p2Name = playersMap.TryGetValue(p2Id, out var pm2) ? pm2.FullName : "Cơ thủ 2";

            int raceTo = TournamentService.RaceFor(currentTournament);
            if (raceTo <= 0) raceTo = 7;

            var (curS1, curS2) = ReadScores(targetMatch);
            bool isOngoing = targetMatch.Status == MatchStatus.Ongoing;
            bool isCompleted = targetMatch.Status == MatchStatus.Completed;
            int evalS1 = isOngoing ? Math.Min(curS1, raceTo - 1) : 0;
            int evalS2 = isOngoing ? Math.Min(curS2, raceTo - 1) : 0;

            var (stats1, stats2, h2h) = BuildDeepStats(
                currentTournament, targetMatch, allTourMatches, p1Id, p1Name, p2Id, p2Name);

            // Tỉ lệ cơ bản để đối chiếu
            double basicRackP1 = EstimateBasicRackWinProb(
                stats1.Wins, stats1.Losses, stats1.RacksWon, stats1.RacksLost,
                stats2.Wins, stats2.Losses, stats2.RacksWon, stats2.RacksLost,
                h2h.TotalMatches, h2h.Player1Wins);
            double quickWinP1 = Math.Round(Math.Clamp(ComputeMatchWinProbability(basicRackP1, raceTo, evalS1, evalS2) * 100.0, 3.0, 97.0), 1);

            // Mô hình chuyên sâu: Elo + SOS + Weighted Form + Knockout + Clutch Hill-Hill
            bool isKnockoutMatch = RoundCode.IsKnockout(targetMatch.RoundName);
            var (deepRackP1, clutchRackP1) = EstimateDeepRackWinProb(stats1, stats2, h2h, isKnockoutMatch);
            var dist = ComputeScoreDistribution(deepRackP1, clutchRackP1, raceTo, evalS1, evalS2);

            double avgHhFreq = (stats1.HillHillFrequency + stats2.HillHillFrequency) / 2.0;
            double deepHillHill = dist.HillHillPct;
            if (stats1.MatchesPlayed + stats2.MatchesPlayed >= 6 && !(isOngoing && evalS1 == raceTo - 1 && evalS2 == raceTo - 1))
                deepHillHill = Math.Clamp(deepHillHill * 0.80 + (avgHhFreq * 100.0) * 0.20, 2.0, 95.0);

            double mathWinP1 = Math.Round(Math.Clamp(dist.P1WinPct, 3.0, 97.0), 1);
            deepHillHill = Math.Round(Math.Clamp(deepHillHill, 1.0, 100.0), 1);

            var (confPct, confLabel) = ComputeConfidence(stats1, stats2, h2h);
            string topScoreStr = dist.TopScores.Count > 0 ? dist.TopScores[0].ScoreText : BuildDefaultPredictedScore(mathWinP1, raceTo, curS1, curS2, isOngoing);
            string modelSummary = $"Elo {stats1.EloRating:0} vs {stats2.EloRating:0} • Tổng ván kỳ vọng: {dist.ExpectedTotalRacks:0.1} • Độ tin cậy: {confLabel} ({confPct}%)";

            var result = new MatchAnalysisResult
            {
                Player1 = stats1,
                Player2 = stats2,
                H2H = h2h,
                RaceTo = raceTo,
                CurrentScore1 = curS1,
                CurrentScore2 = curS2,
                IsOngoing = isOngoing,
                IsCompleted = isCompleted,
                MathPlayer1WinPct = mathWinP1,
                MathHillHillPct = deepHillHill,
                QuickPlayer1WinPct = quickWinP1,
                ExpectedTotalRacks = Math.Round(dist.ExpectedTotalRacks, 1),
                P1SpreadMinus15Pct = Math.Round(dist.P1SpreadMinus15Pct, 1),
                P2SpreadMinus15Pct = Math.Round(dist.P2SpreadMinus15Pct, 1),
                TopScores = dist.TopScores,
                DataConfidencePct = confPct,
                DataConfidenceLabel = confLabel,
                ModelSummaryLine = modelSummary,
                Player1WinPct = mathWinP1,
                HillHillPct = deepHillHill,
                PredictedScore = topScoreStr
            };

            // Đọc Gemini API Key dùng chung (Supabase) hoặc cục bộ và gọi AI
            var (apiKey, model, fromSharedDb) = await LoadConfigAsync();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                FillLocalFallback(result, AuthSession.IsAdmin
                    ? "Chưa cấu hình Gemini API Key chung — đang hiển thị mô hình Elo/DP nội bộ."
                    : "Admin chưa cấu hình Gemini AI — đang hiển thị mô hình Elo/DP nội bộ.");
                return result;
            }

            try
            {
                var (ai, usedModel) = await CallGeminiWithAutoFallbackAsync(apiKey, model, currentTournament, targetMatch, result, ct);
                ApplyAiResponse(result, ai);
                result.UsedAi = true;

                if (!string.Equals(usedModel, model, StringComparison.OrdinalIgnoreCase))
                {
                    _cachedSharedModel = usedModel;
                    SaveLocalConfig(apiKey, usedModel);
                    if (fromSharedDb)
                    {
                        try { await UpsertSettingAsync(SettingKeyModel, usedModel); } catch { }
                    }
                }

                string scope = fromSharedDb ? "key dùng chung" : "key cục bộ";
                result.SourceNote = $"✨ Gemini AI ({usedModel}, {scope}) • {modelSummary} • {tournaments.Count} giải.";
            }
            catch (Exception ex)
            {
                FillLocalFallback(result, $"Không gọi được Gemini AI ({DescribeException(ex)}) — hiển thị mô hình Elo/DP nội bộ.");
            }

            return result;
        }

        // ==========================================
        // TÍNH TOÁN THỐNG KÊ CHUYÊN SÂU (Elo động + SOS + Trọng số thời gian + Knockout)
        // ==========================================
        private static (PlayerCareerStats S1, PlayerCareerStats S2, HeadToHeadStats H2H) BuildDeepStats(
            TournamentModel currentTournament,
            MatchModel targetMatch,
            List<(TournamentModel Tour, List<MatchModel> Matches)> allTourMatches,
            Guid p1Id,
            string p1Name,
            Guid p2Id,
            string p2Name)
        {
            var stats1 = new PlayerCareerStats { PlayerId = p1Id, FullName = p1Name };
            var stats2 = new PlayerCareerStats { PlayerId = p2Id, FullName = p2Name };
            var h2h = new HeadToHeadStats();

            var p1TourIds = new HashSet<Guid> { currentTournament.Id };
            var p2TourIds = new HashSet<Guid> { currentTournament.Id };

            var elos = new Dictionary<Guid, double>();
            var p1OppElos = new List<double>();
            var p2OppElos = new List<double>();
            var p1Timeline = new List<bool>();
            var p2Timeline = new List<bool>();

            var completedMatches = new List<(TournamentModel Tour, MatchModel Match)>();

            foreach (var (tour, matches) in allTourMatches)
            {
                foreach (var m in matches)
                {
                    if (m.Id == targetMatch.Id || TournamentService.IsBye(m)) continue;

                    bool hasP1 = m.Player1Id == p1Id || m.Player2Id == p1Id;
                    bool hasP2 = m.Player1Id == p2Id || m.Player2Id == p2Id;
                    if (hasP1) p1TourIds.Add(tour.Id);
                    if (hasP2) p2TourIds.Add(tour.Id);

                    if (m.Status != MatchStatus.Completed || !m.WinnerId.HasValue) continue;
                    if (!m.Player1Id.HasValue || !m.Player2Id.HasValue) continue;

                    completedMatches.Add((tour, m));
                }
            }

            // Sắp xếp từ cũ -> mới để cập nhật Elo chính xác theo dòng thời gian
            foreach (var (tour, m) in completedMatches
                         .OrderBy(x => x.Tour.StartDate)
                         .ThenBy(x => x.Match.MatchNumber))
            {
                Guid aId = m.Player1Id!.Value;
                Guid bId = m.Player2Id!.Value;
                Guid winnerId = m.WinnerId!.Value;
                if (winnerId != aId && winnerId != bId) continue;

                double eloA = elos.TryGetValue(aId, out var ea) ? ea : 1500.0;
                double eloB = elos.TryGetValue(bId, out var eb) ? eb : 1500.0;

                var (ms1, ms2) = ReadScores(m);
                int winScore = Math.Max(ms1, ms2);
                int loseScore = Math.Min(ms1, ms2);
                int tourRace = TournamentService.RaceFor(tour);
                if (tourRace <= 0) tourRace = 7;

                bool isKo = RoundCode.IsKnockout(m.RoundName);
                bool isHillHill = winScore > 0 && winScore - loseScore == 1 && (loseScore >= tourRace - 1 || winScore >= 3);
                bool isBlowout = winScore >= 3 && (winScore - loseScore) >= Math.Max(3, (int)Math.Ceiling(tourRace * 0.45));
                bool isClose = winScore > 0 && (winScore - loseScore) <= 2 && loseScore >= Math.Max(1, tourRace - 3);

                // Cập nhật thống kê chi tiết cho 2 cơ thủ đang soi
                if (aId == p1Id || bId == p1Id)
                {
                    bool won = winnerId == p1Id;
                    int myScore = aId == p1Id ? ms1 : ms2;
                    int oppScore = aId == p1Id ? ms2 : ms1;
                    double oppElo = aId == p1Id ? eloB : eloA;

                    p1OppElos.Add(oppElo);
                    p1Timeline.Add(won);
                    stats1.MatchesPlayed++;
                    if (won) stats1.Wins++; else stats1.Losses++;
                    stats1.RacksWon += myScore;
                    stats1.RacksLost += oppScore;
                    if (isKo) { stats1.KnockoutPlayed++; if (won) stats1.KnockoutWins++; }
                    if (isHillHill) { stats1.HillHillPlayed++; if (won) stats1.HillHillWins++; }
                    if (won && isBlowout) stats1.BlowoutWins++;
                    if (isClose) { stats1.CloseMatchesPlayed++; if (won) stats1.CloseMatchesWins++; }
                    if (tour.Id == currentTournament.Id)
                    {
                        if (won) stats1.CurrentTourWins++; else stats1.CurrentTourLosses++;
                    }
                }

                if (aId == p2Id || bId == p2Id)
                {
                    bool won = winnerId == p2Id;
                    int myScore = aId == p2Id ? ms1 : ms2;
                    int oppScore = aId == p2Id ? ms2 : ms1;
                    double oppElo = aId == p2Id ? eloB : eloA;

                    p2OppElos.Add(oppElo);
                    p2Timeline.Add(won);
                    stats2.MatchesPlayed++;
                    if (won) stats2.Wins++; else stats2.Losses++;
                    stats2.RacksWon += myScore;
                    stats2.RacksLost += oppScore;
                    if (isKo) { stats2.KnockoutPlayed++; if (won) stats2.KnockoutWins++; }
                    if (isHillHill) { stats2.HillHillPlayed++; if (won) stats2.HillHillWins++; }
                    if (won && isBlowout) stats2.BlowoutWins++;
                    if (isClose) { stats2.CloseMatchesPlayed++; if (won) stats2.CloseMatchesWins++; }
                    if (tour.Id == currentTournament.Id)
                    {
                        if (won) stats2.CurrentTourWins++; else stats2.CurrentTourLosses++;
                    }
                }

                if ((aId == p1Id && bId == p2Id) || (aId == p2Id && bId == p1Id))
                {
                    h2h.TotalMatches++;
                    if (winnerId == p1Id) h2h.Player1Wins++; else h2h.Player2Wins++;
                    if (isHillHill) h2h.HillHillMatches++;
                    h2h.Player1Racks += aId == p1Id ? ms1 : ms2;
                    h2h.Player2Racks += aId == p2Id ? ms1 : ms2;
                }

                // Cập nhật Elo cho TẤT CẢ cơ thủ trong hệ thống (kèm hệ số chênh ván & Knockout)
                double movMult = (winScore > 0)
                    ? Math.Clamp(Math.Log(winScore - loseScore + 1.0) * 0.65 + 0.70, 0.80, 1.65)
                    : 1.0;
                double stageMult = isKo ? 1.15 : 1.0;
                double k = 32.0 * movMult * stageMult;

                double expectedA = 1.0 / (1.0 + Math.Pow(10.0, (eloB - eloA) / 400.0));
                double actualA = winnerId == aId ? 1.0 : 0.0;
                double delta = k * (actualA - expectedA);

                elos[aId] = eloA + delta;
                elos[bId] = eloB - delta;
            }

            stats1.TournamentsPlayed = p1TourIds.Count;
            stats2.TournamentsPlayed = p2TourIds.Count;
            stats1.EloRating = Math.Round(elos.TryGetValue(p1Id, out var finalE1) ? finalE1 : 1500.0, 0);
            stats2.EloRating = Math.Round(elos.TryGetValue(p2Id, out var finalE2) ? finalE2 : 1500.0, 0);
            stats1.OpponentAvgElo = p1OppElos.Count > 0 ? Math.Round(p1OppElos.Average(), 0) : 1500.0;
            stats2.OpponentAvgElo = p2OppElos.Count > 0 ? Math.Round(p2OppElos.Average(), 0) : 1500.0;

            PopulateTimelineMetrics(stats1, p1Timeline);
            PopulateTimelineMetrics(stats2, p2Timeline);

            return (stats1, stats2, h2h);
        }

        private static void PopulateTimelineMetrics(PlayerCareerStats stats, List<bool> chronologicalWins)
        {
            if (chronologicalWins.Count == 0)
            {
                stats.CurrentStreak = 0;
                stats.WeightedFormScore = 0.5;
                return;
            }

            var newestFirst = Enumerable.Reverse(chronologicalWins).ToList();
            stats.RecentForm.AddRange(newestFirst.Take(5).Select(w => w ? "W" : "L"));

            bool lastResult = newestFirst[0];
            int streak = 0;
            foreach (bool w in newestFirst)
            {
                if (w == lastResult) streak++;
                else break;
            }
            stats.CurrentStreak = lastResult ? streak : -streak;

            double num = 0.0, den = 0.0;
            for (int i = 0; i < newestFirst.Count && i < 12; i++)
            {
                double weight = Math.Pow(0.82, i);
                den += weight;
                if (newestFirst[i]) num += weight;
            }
            // Bayesian smoothing để mẫu nhỏ không bị vọt lên 100% hoặc 0%
            stats.WeightedFormScore = (num + 1.5) / (den + 3.0);
        }

        private static double EstimateBasicRackWinProb(
            int p1W, int p1L, int p1Rw, int p1Rl,
            int p2W, int p2L, int p2Rw, int p2Rl,
            int h2hTotal, int h2hP1W)
        {
            static double BasicStrength(int w, int l, int rw, int rl)
            {
                double mRate = (w + 2.0) / (w + l + 4.0);
                bool hasRacks = (rw + rl) > 0;
                if (!hasRacks) return mRate;
                double rRate = (rw + 10.0) / (rw + rl + 20.0);
                return 0.55 * rRate + 0.45 * mRate;
            }

            double s1 = BasicStrength(p1W, p1L, p1Rw, p1Rl);
            double s2 = BasicStrength(p2W, p2L, p2Rw, p2Rl);
            double pRack = s1 / (s1 + s2);

            if (h2hTotal > 0)
            {
                double h2hRate = (h2hP1W + 1.0) / (h2hTotal + 2.0);
                double w = Math.Min(0.16, h2hTotal * 0.05);
                pRack = pRack * (1.0 - w) + h2hRate * w;
            }

            return Math.Clamp(pRack, 0.28, 0.72);
        }

        private static (double RackProbP1, double ClutchRackProbP1) EstimateDeepRackWinProb(
            PlayerCareerStats p1,
            PlayerCareerStats p2,
            HeadToHeadStats h2h,
            bool isKnockoutMatch)
        {
            // Chuyển chênh lệch Elo sang xác suất từng ván (dùng thang 1100 để không bị phóng đại ở kèo chạm dài)
            double eloRackP1 = 1.0 / (1.0 + Math.Pow(10.0, -(p1.EloRating - p2.EloRating) / 1100.0));

            double sr1 = (p1.RacksWon + 12.0) / (p1.RacksWon + p1.RacksLost + 24.0);
            double sr2 = (p2.RacksWon + 12.0) / (p2.RacksWon + p2.RacksLost + 24.0);
            double rackEdgeP1 = sr1 / (sr1 + sr2);

            double formEdgeP1 = p1.WeightedFormScore / (p1.WeightedFormScore + p2.WeightedFormScore);

            double ko1 = (p1.KnockoutWins + 2.0) / (p1.KnockoutPlayed + 4.0);
            double ko2 = (p2.KnockoutWins + 2.0) / (p2.KnockoutPlayed + 4.0);
            double koEdgeP1 = ko1 / (ko1 + ko2);

            double t1 = (p1.CurrentTourWins + 1.5) / (p1.CurrentTourWins + p1.CurrentTourLosses + 3.0);
            double t2 = (p2.CurrentTourWins + 1.5) / (p2.CurrentTourWins + p2.CurrentTourLosses + 3.0);
            double tourEdgeP1 = t1 / (t1 + t2);

            bool hasRackData = (p1.RacksWon + p1.RacksLost + p2.RacksWon + p2.RacksLost) > 0;
            double pRack;
            if (hasRackData)
            {
                pRack = isKnockoutMatch
                    ? 0.34 * eloRackP1 + 0.26 * rackEdgeP1 + 0.18 * formEdgeP1 + 0.10 * koEdgeP1 + 0.12 * tourEdgeP1
                    : 0.38 * eloRackP1 + 0.28 * rackEdgeP1 + 0.20 * formEdgeP1 + 0.14 * tourEdgeP1;
            }
            else
            {
                pRack = isKnockoutMatch
                    ? 0.46 * eloRackP1 + 0.24 * formEdgeP1 + 0.14 * koEdgeP1 + 0.16 * tourEdgeP1
                    : 0.52 * eloRackP1 + 0.28 * formEdgeP1 + 0.20 * tourEdgeP1;
            }

            if (h2h.TotalMatches > 0)
            {
                double h2hMatchRate = (h2h.Player1Wins + 1.0) / (h2h.TotalMatches + 2.0);
                double h2hRate = (h2h.Player1Racks + h2h.Player2Racks) > 0
                    ? 0.5 * h2hMatchRate + 0.5 * ((h2h.Player1Racks + 4.0) / (h2h.Player1Racks + h2h.Player2Racks + 8.0))
                    : h2hMatchRate;
                double w = Math.Min(0.20, h2h.TotalMatches * 0.06);
                pRack = pRack * (1.0 - w) + h2hRate * w;
            }

            pRack = Math.Clamp(pRack, 0.24, 0.76);

            // Bản lĩnh rack quyết định (Hill-Hill)
            double c1 = (p1.HillHillWins + 2.0) / (p1.HillHillPlayed + 4.0);
            double c2 = (p2.HillHillWins + 2.0) / (p2.HillHillPlayed + 4.0);
            double clutchEdgeP1 = c1 / (c1 + c2);
            double clutchWeight = Math.Min(0.28, (p1.HillHillPlayed + p2.HillHillPlayed) * 0.05);
            double pClutch = Math.Clamp(pRack * (1.0 - clutchWeight) + clutchEdgeP1 * clutchWeight, 0.22, 0.78);

            return (pRack, pClutch);
        }

        // Quy hoạch động chính xác để lấy phân bố toàn bộ tỉ số có thể xảy ra
        private static (double P1WinPct, double HillHillPct, double ExpectedTotalRacks, double P1SpreadMinus15Pct, double P2SpreadMinus15Pct, List<ScoreProbability> TopScores) ComputeScoreDistribution(
            double pRack,
            double pClutch,
            int raceTo,
            int s1,
            int s2)
        {
            double[,] dp = new double[raceTo + 1, raceTo + 1];
            dp[s1, s2] = 1.0;

            for (int a = s1; a < raceTo; a++)
            {
                for (int b = s2; b < raceTo; b++)
                {
                    double cur = dp[a, b];
                    if (cur <= 0.0) continue;

                    double p = (a == raceTo - 1 && b == raceTo - 1) ? pClutch : pRack;
                    dp[a + 1, b] += cur * p;
                    dp[a, b + 1] += cur * (1.0 - p);
                }
            }

            double p1Win = 0.0, expectedRacks = 0.0, p1Minus15 = 0.0, p2Minus15 = 0.0;
            var allScores = new List<(string Score, double Prob)>();

            for (int b = s2; b < raceTo; b++)
            {
                double prob = dp[raceTo, b];
                p1Win += prob;
                expectedRacks += (raceTo + b) * prob;
                if (raceTo - b >= 2) p1Minus15 += prob;
                allScores.Add(($"{raceTo} - {b}", prob * 100.0));
            }
            for (int a = s1; a < raceTo; a++)
            {
                double prob = dp[a, raceTo];
                expectedRacks += (a + raceTo) * prob;
                if (raceTo - a >= 2) p2Minus15 += prob;
                allScores.Add(($"{a} - {raceTo}", prob * 100.0));
            }

            var topScores = allScores
                .OrderByDescending(x => x.Prob)
                .Take(3)
                .Select(x => new ScoreProbability { ScoreText = x.Score, ProbabilityPct = Math.Round(x.Prob, 1) })
                .ToList();

            double hillHill = dp[raceTo - 1, raceTo - 1] * 100.0;
            return (p1Win * 100.0, hillHill, expectedRacks, p1Minus15 * 100.0, p2Minus15 * 100.0, topScores);
        }

        private static (int Pct, string Label) ComputeConfidence(PlayerCareerStats p1, PlayerCareerStats p2, HeadToHeadStats h2h)
        {
            double sample = Math.Min(1.0, (p1.MatchesPlayed + p2.MatchesPlayed) / 20.0);
            double balance = Math.Min(1.0, Math.Min(p1.MatchesPlayed, p2.MatchesPlayed) / 6.0);
            double h2hBonus = Math.Min(0.15, h2h.TotalMatches * 0.04);
            double rackBonus = ((p1.RacksWon + p1.RacksLost) > 0 && (p2.RacksWon + p2.RacksLost) > 0) ? 0.12 : 0.0;

            int pct = (int)Math.Round(Math.Clamp(18.0 + sample * 38.0 + balance * 17.0 + (h2hBonus + rackBonus) * 100.0, 15.0, 96.0));
            string label = pct >= 78 ? "Cao" : pct >= 58 ? "Khá cao" : pct >= 38 ? "Trung bình" : "Thấp";
            return (pct, label);
        }

        private static double ComputeMatchWinProbability(double p, int raceTo, int s1, int s2)
        {
            int need1 = raceTo - s1;
            int need2 = raceTo - s2;
            if (need1 <= 0) return 1.0;
            if (need2 <= 0) return 0.0;

            double q = 1.0 - p;
            double sum = 0.0;
            for (int k = 0; k < need2; k++)
                sum += Binomial(need1 - 1 + k, k) * Math.Pow(p, need1) * Math.Pow(q, k);
            return Math.Clamp(sum, 0.0, 1.0);
        }

        private static double ComputeHillHillProbability(double p, int raceTo, int s1, int s2)
        {
            int target = raceTo - 1;
            if (s1 > target || s2 > target) return 0.0;
            int r1 = target - s1;
            int r2 = target - s2;
            if (r1 == 0 && r2 == 0) return 1.0;
            return Math.Clamp(Binomial(r1 + r2, r1) * Math.Pow(p, r1) * Math.Pow(1.0 - p, r2), 0.0, 1.0);
        }

        private static double Binomial(int n, int k)
        {
            if (k < 0 || k > n) return 0;
            if (k == 0 || k == n) return 1;
            k = Math.Min(k, n - k);
            double res = 1.0;
            for (int i = 1; i <= k; i++) res = res * (n - k + i) / i;
            return res;
        }

        // ==========================================
        // CHẨN ĐOÁN KẾT NỐI TỪNG BƯỚC (DNS -> GET /models -> POST)
        // ==========================================
        public static async Task<(bool Ok, string WorkingModel, string Message, List<string> AvailableModels)> TestConnectionAsync(
            string apiKey,
            string preferredModel,
            CancellationToken ct = default)
        {
            _transportConfirmed = false;
            var log = new StringBuilder();

            string cleanKey = SanitizeApiKey(apiKey);
            if (string.IsNullOrWhiteSpace(cleanKey))
                return (false, preferredModel, "Vui lòng nhập Gemini API Key trước.", new List<string>());

            if (!cleanKey.StartsWith("AIza", StringComparison.Ordinal))
                log.AppendLine("⚠ Lưu ý: Key không bắt đầu bằng 'AIza' (kiểm tra lại có copy thiếu/nhầm không).");

            log.AppendLine($"• Độ dài key: {cleanKey.Length} ký tự");

            var swDns = Stopwatch.StartNew();
            try
            {
                using var dnsCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                dnsCts.CancelAfter(TimeSpan.FromSeconds(5));
                var addrs = await Dns.GetHostAddressesAsync("generativelanguage.googleapis.com", dnsCts.Token);
                swDns.Stop();
                int v4 = addrs.Count(a => a.AddressFamily == AddressFamily.InterNetwork);
                int v6 = addrs.Count(a => a.AddressFamily == AddressFamily.InterNetworkV6);
                log.AppendLine($"• DNS: OK ({swDns.ElapsedMilliseconds} ms, {v4} IPv4 / {v6} IPv6)");
            }
            catch (Exception ex)
            {
                swDns.Stop();
                log.AppendLine($"✖ DNS lỗi ({swDns.ElapsedMilliseconds} ms): {DescribeException(ex)}");
                return (false, preferredModel, log.ToString().TrimEnd(), new List<string>());
            }

            var disc = await DiscoverModelsDetailedAsync(cleanKey, ct);
            if (disc.Ok)
            {
                log.AppendLine($"• GET /models [{disc.UsedTransport}]: HTTP 200 ({disc.ElapsedMs} ms, {disc.Models.Count} model text)");
                if (disc.Models.Count > 0)
                    log.AppendLine($"  Gợi ý: {string.Join(", ", disc.Models.Take(6))}");
            }
            else
            {
                string st = disc.StatusCode.HasValue ? $"HTTP {(int)disc.StatusCode.Value}" : "Timeout/Mạng";
                log.AppendLine($"✖ GET /models [{disc.UsedTransport}]: {st} ({disc.ElapsedMs} ms) — {disc.Error}");

                if (disc.StatusCode == HttpStatusCode.BadRequest ||
                    disc.StatusCode == HttpStatusCode.Unauthorized ||
                    disc.StatusCode == HttpStatusCode.Forbidden)
                {
                    return (false, preferredModel, log.ToString().TrimEnd(), disc.Models);
                }
            }

            var candidates = BuildCandidateList(preferredModel, disc.Models);
            foreach (var model in candidates.Take(6))
            {
                var swPing = Stopwatch.StartNew();
                var ping = await TryPingModelAsync(cleanKey, model, TimeSpan.FromSeconds(8), ct);
                swPing.Stop();

                if (ping.Ok)
                {
                    log.AppendLine($"✓ POST {model} [{ping.UsedTransport}]: OK ({swPing.ElapsedMilliseconds} ms)");
                    return (true, model, log.ToString().TrimEnd(), disc.Models);
                }

                string st = ping.StatusCode.HasValue ? $"HTTP {(int)ping.StatusCode.Value}" : "Timeout/Mạng";
                log.AppendLine($"✖ POST {model} [{ping.UsedTransport}]: {st} ({swPing.ElapsedMilliseconds} ms) — {ping.Error}");

                if (ping.StatusCode == HttpStatusCode.Unauthorized || ping.StatusCode == HttpStatusCode.Forbidden)
                    break;
            }

            return (false, NormalizeModelName(preferredModel), log.ToString().TrimEnd(), disc.Models);
        }

        private static List<string> BuildCandidateList(string? preferredModel, IEnumerable<string>? discovered)
        {
            var list = new List<string>();
            void Add(string? m)
            {
                string norm = NormalizeModelName(m);
                if (!string.IsNullOrWhiteSpace(norm) && !list.Contains(norm, StringComparer.OrdinalIgnoreCase))
                    list.Add(norm);
            }

            Add(preferredModel);
            foreach (var p in PreferredModels) Add(p);
            if (discovered != null)
                foreach (var d in discovered) Add(d);

            return list;
        }

        private static async Task<(bool Ok, HttpStatusCode? StatusCode, string UsedTransport, long ElapsedMs, List<string> Models, string Error)> DiscoverModelsDetailedAsync(
            string apiKey,
            CancellationToken ct)
        {
            var found = new List<string>();
            string url = $"https://generativelanguage.googleapis.com/v1beta/models?key={Uri.EscapeDataString(apiKey)}";

            var sw = Stopwatch.StartNew();
            var (resp, transport, netErr) = await SendWithTransportAsync(
                () => new HttpRequestMessage(HttpMethod.Get, url),
                TimeSpan.FromSeconds(8),
                ct);

            using (resp)
            {
                if (resp == null)
                {
                    sw.Stop();
                    return (false, null, transport, sw.ElapsedMilliseconds, found, netErr ?? "Lỗi kết nối");
                }

                string body = await resp.Content.ReadAsStringAsync(ct);
                sw.Stop();

                if (!resp.IsSuccessStatusCode)
                    return (false, resp.StatusCode, transport, sw.ElapsedMilliseconds, found, ExtractApiErrorMessage(body));

                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("models", out var modelsArr))
                    {
                        string[] excluded =
                        {
                            "embedding", "tts", "image", "imagen", "veo", "audio", "live",
                            "native", "robotics", "computer-use", "deep-research", "dialog",
                            "transcribe", "aqa", "learnlm", "omni", "nano-banana", "lyria",
                            "antigravity"
                        };

                        foreach (var item in modelsArr.EnumerateArray())
                        {
                            string name = NormalizeModelName(item.TryGetProperty("name", out var nEl) ? nEl.GetString() : "");
                            if (string.IsNullOrWhiteSpace(name)) continue;

                            bool supportsGen = false;
                            if (item.TryGetProperty("supportedGenerationMethods", out var methods))
                            {
                                foreach (var m in methods.EnumerateArray())
                                {
                                    if (string.Equals(m.GetString(), "generateContent", StringComparison.OrdinalIgnoreCase))
                                    {
                                        supportsGen = true;
                                        break;
                                    }
                                }
                            }

                            if (!supportsGen) continue;
                            if (!name.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase) &&
                                !name.StartsWith("gemma-", StringComparison.OrdinalIgnoreCase)) continue;
                            if (excluded.Any(ex => name.Contains(ex, StringComparison.OrdinalIgnoreCase))) continue;

                            found.Add(name);
                        }
                    }
                }
                catch (Exception ex)
                {
                    return (false, resp.StatusCode, transport, sw.ElapsedMilliseconds, found, $"Không đọc được JSON /models: {DescribeException(ex)}");
                }

                var sorted = found
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(ModelPriority)
                    .ThenByDescending(m => m.Contains("flash-lite", StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(m => m.Contains("flash", StringComparison.OrdinalIgnoreCase))
                    .ThenBy(m => m.Contains("preview", StringComparison.OrdinalIgnoreCase))
                    .ThenBy(m => m, StringComparer.OrdinalIgnoreCase)
                    .Take(15)
                    .ToList();

                return (true, resp.StatusCode, transport, sw.ElapsedMilliseconds, sorted, string.Empty);
            }
        }

        private static async Task<(bool Ok, HttpStatusCode? StatusCode, string UsedTransport, string Error)> TryPingModelAsync(
            string apiKey,
            string model,
            TimeSpan timeout,
            CancellationToken ct)
        {
            string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey)}";
            bool disableThinking = ShouldTryDisableThinking(model);

            var first = await SendPingOnceAsync(url, disableThinking, timeout, ct);
            if (!first.Ok && disableThinking && first.StatusCode == HttpStatusCode.BadRequest)
                return await SendPingOnceAsync(url, disableThinking: false, timeout, ct);

            return first;
        }

        private static async Task<(bool Ok, HttpStatusCode? StatusCode, string UsedTransport, string Error)> SendPingOnceAsync(
            string url,
            bool disableThinking,
            TimeSpan timeout,
            CancellationToken ct)
        {
            object genConfig = disableThinking
                ? new { maxOutputTokens = 256, thinkingConfig = new { thinkingBudget = 0 } }
                : new { maxOutputTokens = 256 };

            string json = JsonSerializer.Serialize(new
            {
                contents = new[] { new { parts = new[] { new { text = "Trả lời đúng 1 từ: OK" } } } },
                generationConfig = genConfig
            });

            var (resp, transport, netErr) = await SendWithTransportAsync(
                () => new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                },
                timeout,
                ct);

            using (resp)
            {
                if (resp == null)
                    return (false, null, transport, netErr ?? "Lỗi kết nối");

                string body = await resp.Content.ReadAsStringAsync(ct);
                if (resp.IsSuccessStatusCode)
                    return (true, resp.StatusCode, transport, string.Empty);

                return (false, resp.StatusCode, transport, ExtractApiErrorMessage(body));
            }
        }

        private static async Task<(AiJsonResponse Response, string UsedModel)> CallGeminiWithAutoFallbackAsync(
            string apiKey,
            string preferredModel,
            TournamentModel tour,
            MatchModel match,
            MatchAnalysisResult baseData,
            CancellationToken ct)
        {
            string prompt = BuildPrompt(tour, match, baseData);
            var candidates = BuildCandidateList(preferredModel, null);

            HttpStatusCode? lastCode = null;
            string lastModel = candidates[0];
            string lastErr = string.Empty;

            foreach (var model in candidates)
            {
                var attempt = await TryCallModelAsync(apiKey, model, prompt, TimeSpan.FromSeconds(15), ct);
                if (attempt.Ok && attempt.Parsed != null)
                    return (attempt.Parsed, model);

                lastCode = attempt.StatusCode;
                lastModel = model;
                lastErr = attempt.ErrorDetail;

                if (attempt.StatusCode == HttpStatusCode.Unauthorized || attempt.StatusCode == HttpStatusCode.Forbidden)
                    break;
            }

            string st = lastCode.HasValue ? $"HTTP {(int)lastCode.Value}" : "Timeout/Mạng";
            throw new InvalidOperationException($"{st} ({lastModel}): {lastErr}");
        }

        private static async Task<(bool Ok, HttpStatusCode? StatusCode, string ErrorDetail, AiJsonResponse? Parsed)> TryCallModelAsync(
            string apiKey,
            string model,
            string prompt,
            TimeSpan timeout,
            CancellationToken ct)
        {
            bool useNoThinking = ShouldTryDisableThinking(model);

            var first = await SendGenerateContentAsync(apiKey, model, prompt, useNoThinking, timeout, ct);
            if (!first.Ok && useNoThinking && first.StatusCode == HttpStatusCode.BadRequest)
                return await SendGenerateContentAsync(apiKey, model, prompt, disableThinking: false, timeout, ct);

            return first;
        }

        private static async Task<(bool Ok, HttpStatusCode? StatusCode, string ErrorDetail, AiJsonResponse? Parsed)> SendGenerateContentAsync(
            string apiKey,
            string model,
            string prompt,
            bool disableThinking,
            TimeSpan timeout,
            CancellationToken ct)
        {
            string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey)}";

            object genConfig = disableThinking
                ? new
                {
                    temperature = 0.72,
                    maxOutputTokens = 2048,
                    responseMimeType = "application/json",
                    thinkingConfig = new { thinkingBudget = 0 }
                }
                : new
                {
                    temperature = 0.72,
                    maxOutputTokens = 2048,
                    responseMimeType = "application/json"
                };

            string jsonPayload = JsonSerializer.Serialize(new
            {
                contents = new[] { new { parts = new[] { new { text = prompt } } } },
                generationConfig = genConfig
            });

            var (resp, _, netErr) = await SendWithTransportAsync(
                () => new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
                },
                timeout,
                ct);

            using (resp)
            {
                if (resp == null)
                    return (false, null, netErr ?? "Lỗi kết nối", null);

                string body = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode)
                    return (false, resp.StatusCode, ExtractApiErrorMessage(body), null);

                string? text = ExtractResponseText(body);
                if (string.IsNullOrWhiteSpace(text))
                    return (false, resp.StatusCode, "Gemini trả về nội dung rỗng.", null);

                text = text.Trim();
                if (text.StartsWith("```"))
                {
                    int firstNl = text.IndexOf('\n');
                    if (firstNl >= 0) text = text[(firstNl + 1)..];
                    if (text.EndsWith("```")) text = text[..^3];
                    text = text.Trim();
                }

                int start = text.IndexOf('{');
                int end = text.LastIndexOf('}');
                if (start >= 0 && end > start)
                    text = text[start..(end + 1)];

                try
                {
                    var parsed = JsonSerializer.Deserialize<AiJsonResponse>(text, JsonOpts);
                    if (parsed == null)
                        return (false, resp.StatusCode, "Không đọc được JSON từ Gemini.", null);

                    return (true, resp.StatusCode, string.Empty, parsed);
                }
                catch (JsonException jex)
                {
                    return (false, resp.StatusCode, $"JSON từ Gemini không hợp lệ: {FlattenError(jex.Message)}", null);
                }
            }
        }

        private static async Task<(HttpResponseMessage? Response, string UsedTransport, string? Error)> SendWithTransportAsync(
            Func<HttpRequestMessage> buildRequest,
            TimeSpan timeout,
            CancellationToken ct)
        {
            var firstClient = _preferIpv4Client ? HttpIpv4 : HttpDefault;
            string firstName = _preferIpv4Client ? "IPv4/HTTP1.1" : "Windows/HTTP1.1";

            var first = await SendOnceAsync(firstClient, firstName, buildRequest, timeout, ct);
            if (first.Response != null)
            {
                _transportConfirmed = true;
                return (first.Response, first.UsedTransport, null);
            }

            if (!_transportConfirmed && !ct.IsCancellationRequested)
            {
                var secondClient = _preferIpv4Client ? HttpDefault : HttpIpv4;
                string secondName = _preferIpv4Client ? "Windows/HTTP1.1" : "IPv4/HTTP1.1";

                var second = await SendOnceAsync(secondClient, secondName, buildRequest, timeout, ct);
                if (second.Response != null)
                {
                    _preferIpv4Client = !_preferIpv4Client;
                    _transportConfirmed = true;
                    return (second.Response, second.UsedTransport, null);
                }

                return (null, $"{first.UsedTransport} & {second.UsedTransport}", $"{first.Error} | {second.Error}");
            }

            return (null, first.UsedTransport, first.Error);
        }

        private static async Task<(HttpResponseMessage? Response, string UsedTransport, string? Error)> SendOnceAsync(
            HttpClient client,
            string transportName,
            Func<HttpRequestMessage> buildRequest,
            TimeSpan timeout,
            CancellationToken ct)
        {
            using var reqCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            reqCts.CancelAfter(timeout);

            using var req = buildRequest();
            req.Version = HttpVersion.Version11;
            req.VersionPolicy = HttpVersionPolicy.RequestVersionExact;
            req.Headers.ExpectContinue = false;

            try
            {
                var resp = await client.SendAsync(req, HttpCompletionOption.ResponseContentRead, reqCts.Token);
                return (resp, transportName, null);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return (null, transportName, $"Timeout sau {timeout.TotalSeconds:0}s");
            }
            catch (Exception ex)
            {
                return (null, transportName, DescribeException(ex));
            }
        }

        private static string? ExtractResponseText(string body)
        {
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("candidates", out var cands) || cands.GetArrayLength() == 0)
                return null;
            if (!cands[0].TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts))
                return null;

            string? fallback = null;
            foreach (var part in parts.EnumerateArray())
            {
                if (!part.TryGetProperty("text", out var tEl)) continue;
                string? val = tEl.GetString();
                if (string.IsNullOrWhiteSpace(val)) continue;

                bool isThought = part.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True;
                if (!isThought) return val;
                fallback ??= val;
            }
            return fallback;
        }

        private static string ExtractApiErrorMessage(string rawBody)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                if (doc.RootElement.TryGetProperty("error", out var err) &&
                    err.TryGetProperty("message", out var msg))
                {
                    return FlattenError(msg.GetString() ?? rawBody);
                }
            }
            catch { }
            return FlattenError(rawBody);
        }

        private static string DescribeException(Exception ex)
        {
            string msg = ex.Message;
            if (ex.InnerException != null && !msg.Contains(ex.InnerException.Message, StringComparison.Ordinal))
                msg += " -> " + ex.InnerException.Message;
            return FlattenError(msg);
        }

        private static string FlattenError(string s)
        {
            string clean = (s ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            return clean.Length > 180 ? clean[..180] + "..." : clean;
        }

        private static string BuildPrompt(TournamentModel tour, MatchModel match, MatchAnalysisResult d)
        {
            string statusDesc = d.IsOngoing
                ? $"Đang thi đấu, tỉ số hiện tại {d.CurrentScore1} - {d.CurrentScore2}"
                : (d.IsCompleted
                    ? $"Đã kết thúc với tỉ số {d.CurrentScore1} - {d.CurrentScore2}"
                    : "Chưa bắt đầu");

            string topScoresStr = d.TopScores.Count > 0
                ? string.Join(", ", d.TopScores.Select(s => $"{s.ScoreText} ({s.ProbabilityPct:0.0}%)"))
                : d.PredictedScore;

            var p1 = d.Player1;
            var p2 = d.Player2;
            var h2h = d.H2H;

            return $@"
Bạn là chuyên gia & bình luận viên bida Pool Việt Nam sắc bén, dí dỏm, am hiểu chiến thuật (phá bi, chạy đạn, tâm lý rack quyết định).
Hãy phân tích CHUYÊN SÂU kèo đấu từ mô hình Elo động + Quy hoạch động (DP) dưới đây và trả về ĐÚNG 1 đối tượng JSON hợp lệ.

TRẬN ĐẤU: {tour.Title} ({RoundCode.Display(match.RoundName)}, Trận #{match.MatchNumber}) | Chạm {d.RaceTo} | {statusDesc}

CƠ THỦ 1: {p1.FullName}
- Elo động: {p1.EloRating:0} (Elo TB đối thủ đã gặp: {p1.OpponentAvgElo:0})
- Số giải: {p1.TournamentsPlayed} | Trận: {p1.Wins}T-{p1.Losses}B ({p1.MatchWinRate:P1}) | Ván: {p1.RacksWon}-{p1.RacksLost} ({p1.RackWinRate:P1}, chênh {p1.AvgRackDiff:+0.0;-0.0;0.0}/trận)
- Knockout: {p1.KnockoutWins}/{p1.KnockoutPlayed} ({p1.KnockoutWinRate:P0}) | Thắng áp đảo: {p1.BlowoutWins} | Trận sát nút: {p1.CloseMatchesWins}/{p1.CloseMatchesPlayed}
- Chuỗi hiện tại: {p1.StreakText} | 5 trận gần nhất: {(p1.RecentForm.Count > 0 ? string.Join("-", p1.RecentForm) : "Chưa có")} | Giải này: {p1.CurrentTourWins}T-{p1.CurrentTourLosses}B
- Hill-Hill: {p1.HillHillWins}/{p1.HillHillPlayed}

CƠ THỦ 2: {p2.FullName}
- Elo động: {p2.EloRating:0} (Elo TB đối thủ đã gặp: {p2.OpponentAvgElo:0})
- Số giải: {p2.TournamentsPlayed} | Trận: {p2.Wins}T-{p2.Losses}B ({p2.MatchWinRate:P1}) | Ván: {p2.RacksWon}-{p2.RacksLost} ({p2.RackWinRate:P1}, chênh {p2.AvgRackDiff:+0.0;-0.0;0.0}/trận)
- Knockout: {p2.KnockoutWins}/{p2.KnockoutPlayed} ({p2.KnockoutWinRate:P0}) | Thắng áp đảo: {p2.BlowoutWins} | Trận sát nút: {p2.CloseMatchesWins}/{p2.CloseMatchesPlayed}
- Chuỗi hiện tại: {p2.StreakText} | 5 trận gần nhất: {(p2.RecentForm.Count > 0 ? string.Join("-", p2.RecentForm) : "Chưa có")} | Giải này: {p2.CurrentTourWins}T-{p2.CurrentTourLosses}B
- Hill-Hill: {p2.HillHillWins}/{p2.HillHillPlayed}

ĐỐI ĐẦU H2H: {h2h.TotalMatches} trận ({p1.FullName} {h2h.Player1Wins} - {h2h.Player2Wins} {p2.FullName}; ván {h2h.Player1Racks}-{h2h.Player2Racks}; {h2h.HillHillMatches} trận hill-hill).

KẾT QUẢ MÔ HÌNH TOÁN HỌC CHUYÊN SÂU:
- Tỉ lệ cơ bản (ngoài bảng): {p1.FullName} {d.QuickPlayer1WinPct:0.0}%
- Tỉ lệ chuyên sâu (Elo/SOS/DP): {p1.FullName} {d.MathPlayer1WinPct:0.0}% | {p2.FullName} {100.0 - d.MathPlayer1WinPct:0.0}%
- Xác suất nổ Hill-Hill ({d.RaceTo - 1}-{d.RaceTo - 1}): {d.MathHillHillPct:0.0}%
- Tổng số ván kỳ vọng: {d.ExpectedTotalRacks:0.1} ván
- Kèo chấp cách biệt >=2 ván: {p1.FullName} (-1.5) = {d.P1SpreadMinus15Pct:0.0}% | {p2.FullName} (-1.5) = {d.P2SpreadMinus15Pct:0.0}%
- Top 3 tỉ số có xác suất cao nhất: {topScoresStr}
- Độ tin cậy dữ liệu: {d.DataConfidenceLabel} ({d.DataConfidencePct}%)

JSON OUTPUT:
{{
  ""player1_win_pct"": <số thực 5..95 hiệu chỉnh tối đa +-4% quanh mốc chuyên sâu {d.MathPlayer1WinPct:0.0}>,
  ""hill_hill_pct"": <số thực 1..100 quanh {d.MathHillHillPct:0.0}>,
  ""predicted_score"": ""<tỉ số dự đoán chạm {d.RaceTo}, tham khảo Top 3 ở trên>"",
  ""verdict_title"": ""<tiêu đề kèo sắc bén, dí dỏm tối đa 12 từ>"",
  ""analysis"": ""<4-5 câu bình luận tiếng Việt chuyên sâu nhưng vui vẻ: giải thích chênh lệch so với tỉ lệ cơ bản (nhờ Elo, chất lượng đối thủ, phong độ gần đây, bản lĩnh Knockout/Hill-Hill) và kịch bản trận đấu>"",
  ""key_factors"": [
    ""<Elo & độ khó đối thủ (SOS)>"",
    ""<Phong độ gần đây, hiệu số ván & kèo chấp -1.5>"",
    ""<Top 3 tỉ số & tổng ván kỳ vọng ({d.ExpectedTotalRacks:0.1} ván)>"",
    ""<Bản lĩnh Hill-Hill / Knockout / H2H>""
  ],
  ""fun_tip"": ""<1 câu dự đoán vui kiểu BLV bida kèm góc nhìn tổng ván hoặc tỉ số>""
}}";
        }

        private static void ApplyAiResponse(MatchAnalysisResult result, AiJsonResponse ai)
        {
            double p1Pct = ai.Player1WinPct > 0 && ai.Player1WinPct < 100
                ? ai.Player1WinPct
                : result.MathPlayer1WinPct;
            result.Player1WinPct = Math.Round(Math.Clamp(p1Pct, 3.0, 97.0), 1);

            bool alreadyHillHill = result.IsOngoing &&
                                   result.CurrentScore1 == result.RaceTo - 1 &&
                                   result.CurrentScore2 == result.RaceTo - 1;
            double hhPct = alreadyHillHill
                ? 100.0
                : (ai.HillHillPct > 0 && ai.HillHillPct <= 100 ? ai.HillHillPct : result.MathHillHillPct);
            result.HillHillPct = Math.Round(Math.Clamp(hhPct, 1.0, 100.0), 1);

            if (!string.IsNullOrWhiteSpace(ai.PredictedScore))
                result.PredictedScore = ai.PredictedScore.Trim();

            result.VerdictTitle = string.IsNullOrWhiteSpace(ai.VerdictTitle)
                ? "Kèo đấu đáng chờ đợi!"
                : ai.VerdictTitle.Trim();

            result.Analysis = string.IsNullOrWhiteSpace(ai.Analysis)
                ? "Hai cơ thủ hứa hẹn mang tới màn so cơ căng thẳng."
                : ai.Analysis.Trim();

            result.KeyFactors = (ai.KeyFactors ?? new List<string>())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Take(4)
                .ToList();

            result.FunTip = string.IsNullOrWhiteSpace(ai.FunTip)
                ? "Chuẩn bị sẵn lơ và giữ cái đầu lạnh ở các rack cuối!"
                : ai.FunTip.Trim();
        }

        private static void FillLocalFallback(MatchAnalysisResult r, string note)
        {
            r.UsedAi = false;
            r.SourceNote = note;

            double diff = Math.Abs(r.Player1WinPct - 50.0);
            string fav = r.Player1WinPct >= 50.0 ? r.Player1.FullName : r.Player2.FullName;
            string dog = r.Player1WinPct >= 50.0 ? r.Player2.FullName : r.Player1.FullName;
            double favSpread = r.Player1WinPct >= 50.0 ? r.P1SpreadMinus15Pct : r.P2SpreadMinus15Pct;
            string topStr = r.TopScores.Count > 0
                ? string.Join(", ", r.TopScores.Select(s => $"{s.ScoreText} ({s.ProbabilityPct:0.0}%)"))
                : r.PredictedScore;

            if (r.Player1.MatchesPlayed == 0 && r.Player2.MatchesPlayed == 0)
            {
                r.VerdictTitle = "Kèo ẩn số 50-50, ai phá bi đỏ hơn người đó ăn!";
                r.Analysis = $"Cả {r.Player1.FullName} và {r.Player2.FullName} đều chưa có dữ liệu trận chính thức trên hệ thống (độ tin cậy {r.DataConfidencePct}%). " +
                             $"Kèo chạm {r.RaceTo} chia đều 50-50 với tổng số ván kỳ vọng {r.ExpectedTotalRacks:0.1} và khả năng nổ Hill-Hill {r.HillHillPct:0.0}%.";
            }
            else if (diff < 6.0)
            {
                r.VerdictTitle = "Kèo cân não theo Elo, rất dễ nổ Hill-Hill!";
                r.Analysis = $"Mô hình Elo/DP đánh giá {r.Player1.FullName} (Elo {r.Player1.EloRating:0}) và {r.Player2.FullName} (Elo {r.Player2.EloRating:0}) " +
                             $"gần như ngang cơ. So với tỉ lệ cơ bản ({r.QuickPlayer1WinPct:0.0}%), phân tích chuyên sâu điều chỉnh sang {r.Player1WinPct:0.0}% " +
                             $"với tổng số ván kỳ vọng {r.ExpectedTotalRacks:0.1} và xác suất Hill-Hill {r.HillHillPct:0.0}%.";
            }
            else
            {
                r.VerdictTitle = $"{fav} nhỉnh hơn theo Elo, coi chừng kèo dưới bám đuổi!";
                r.Analysis = $"Theo mô hình chuyên sâu (Elo, chất lượng đối thủ và trọng số phong độ), {fav} nắm lợi thế rõ rệt (kèo chấp -1.5 đạt {favSpread:0.0}%). " +
                             $"Tỉ lệ cơ bản ngoài bảng là {r.QuickPlayer1WinPct:0.0}%, sau khi xét sâu hệ số Elo ({r.Player1.EloRating:0} vs {r.Player2.EloRating:0}) được hiệu chỉnh thành {r.Player1WinPct:0.0}%. " +
                             $"Nếu {dog} giữ vững nhịp phá bi, khả năng kéo chạm {r.RaceTo} sang Hill-Hill là {r.HillHillPct:0.0}%.";
            }

            r.KeyFactors = new List<string>
            {
                $"Elo & độ khó đối thủ (SOS): {r.Player1.FullName} {r.Player1.EloRating:0} (đối thủ TB {r.Player1.OpponentAvgElo:0}) vs {r.Player2.FullName} {r.Player2.EloRating:0} (đối thủ TB {r.Player2.OpponentAvgElo:0}).",
                $"Phong độ & Knockout: {r.Player1.FullName} ({r.Player1.StreakText}, KO {r.Player1.KnockoutWins}/{r.Player1.KnockoutPlayed}) vs {r.Player2.FullName} ({r.Player2.StreakText}, KO {r.Player2.KnockoutWins}/{r.Player2.KnockoutPlayed}).",
                $"Top 3 tỉ số khả dĩ: {topStr} • Tổng ván kỳ vọng: {r.ExpectedTotalRacks:0.1} ván.",
                $"Kèo chấp -1.5 ván: {r.Player1.FullName} {r.P1SpreadMinus15Pct:0.0}% | {r.Player2.FullName} {r.P2SpreadMinus15Pct:0.0}% • Độ tin cậy: {r.DataConfidenceLabel} ({r.DataConfidencePct}%)."
            };

            r.FunTip = r.HillHillPct >= 22
                ? $"Góc vui: Tổng ván kỳ vọng tận {r.ExpectedTotalRacks:0.1} ván, mùi Hill-Hill {r.RaceTo - 1}-{r.RaceTo - 1} rất đậm!"
                : $"Góc vui: Kịch bản sáng nhất là {r.PredictedScore} (chấp -1.5 cho {fav} đang ở mức {favSpread:0.0}%).";
        }

        private static string BuildDefaultPredictedScore(double p1WinPct, int raceTo, int curS1, int curS2, bool isOngoing)
        {
            double favPct = Math.Max(p1WinPct, 100.0 - p1WinPct) / 100.0;
            int loserScore = (int)Math.Round(raceTo * ((1.0 - favPct) / Math.Max(0.35, favPct)));
            loserScore = Math.Clamp(loserScore, Math.Min(curS1, curS2), raceTo - 1);

            if (isOngoing)
            {
                if (p1WinPct >= 50)
                    return $"{raceTo} - {Math.Clamp(Math.Max(curS2, loserScore), 0, raceTo - 1)}";
                return $"{Math.Clamp(Math.Max(curS1, loserScore), 0, raceTo - 1)} - {raceTo}";
            }

            return p1WinPct >= 50
                ? $"{raceTo} - {loserScore}"
                : $"{loserScore} - {raceTo}";
        }

        private static (int S1, int S2) ReadScores(MatchModel match)
        {
            int? s1 = ReadIntProp(match, "Score1", "Player1Score", "ScorePlayer1", "ScoreP1", "P1Score", "Rack1", "Racks1", "ScoreA");
            int? s2 = ReadIntProp(match, "Score2", "Player2Score", "ScorePlayer2", "ScoreP2", "P2Score", "Rack2", "Racks2", "ScoreB");

            if (!s1.HasValue || !s2.HasValue)
            {
                var props = match.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
                foreach (var p in props)
                {
                    var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                    if (t != typeof(int) && t != typeof(long) && t != typeof(short)) continue;

                    string name = p.Name.ToLowerInvariant();
                    bool isScoreLike = name.Contains("score") || name.Contains("rack") || name.Contains("point") || name.Contains("win");
                    if (!isScoreLike) continue;

                    if (!s1.HasValue && (name.Contains("1") || name.EndsWith("a")))
                        s1 = TryToInt(p.GetValue(match));
                    else if (!s2.HasValue && (name.Contains("2") || name.EndsWith("b")))
                        s2 = TryToInt(p.GetValue(match));
                }
            }

            return (Math.Max(0, s1 ?? 0), Math.Max(0, s2 ?? 0));
        }

        private static int? ReadIntProp(object obj, params string[] names)
        {
            var type = obj.GetType();
            foreach (var name in names)
            {
                var prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (prop == null) continue;
                int? val = TryToInt(prop.GetValue(obj));
                if (val.HasValue) return val;
            }
            return null;
        }

        private static int? TryToInt(object? val)
        {
            if (val == null) return null;
            if (val is int i) return i;
            if (val is long l) return (int)l;
            if (val is short s) return s;
            return int.TryParse(val.ToString(), out int parsed) ? parsed : null;
        }
    }
}