using System.Text;

namespace PoolTournament.Services
{
    /// <summary>
    /// Xuất lịch thi đấu sang CSV (Excel), HTML (in/chia sẻ) và ICS (Google/Outlook Calendar).
    /// </summary>
    public static class ScheduleExportService
    {
        private static string Csv(string? text)
        {
            string s = text ?? "";
            if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private static string Html(string? text) => System.Net.WebUtility.HtmlEncode(text ?? "");

        private static string IcsText(string? text) =>
            (text ?? "").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n");

        private static DateTime EndOf(ScheduleRow r) =>
            r.EndLocal ?? r.StartLocal!.Value.AddMinutes(r.Match.EstimatedMinutes > 0
                ? r.Match.EstimatedMinutes : TournamentService.DefaultMatchMinutes);

        private static string StatusText(ScheduleRow r) => r.Match.Status switch
        {
            MatchStatus.Pending => "Chờ",
            MatchStatus.Ongoing => "Đang đấu",
            MatchStatus.Completed => "Xong",
            _ => r.Match.Status
        };

        private static string Timestamp(DateTime dt) => dt.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");

        public static void ExportCsv(IEnumerable<ScheduleRow> rows, string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Ngày,Bắt đầu,Kết thúc,Phút,Bàn,Vòng,Trận,Cơ thủ 1,Cơ thủ 2,Trạng thái,Giải đấu");
            foreach (var r in rows.Where(x => x.StartLocal.HasValue).OrderBy(x => x.StartLocal))
            {
                var s = r.StartLocal!.Value;
                var e = EndOf(r);
                sb.AppendLine(string.Join(",", new[]
                {
                    Csv(s.ToString("dd/MM/yyyy")),
                    Csv(s.ToString("HH:mm")),
                    Csv(e.ToString("HH:mm")),
                    (int)(e - s).TotalMinutes > 0 ? ((int)(e - s).TotalMinutes).ToString() : TournamentService.DefaultMatchMinutes.ToString(),
                    Csv(r.TableName),
                    Csv(r.RoundDisplay),
                    Csv("#" + r.Match.MatchNumber),
                    Csv(r.Player1Name),
                    Csv(r.Player2Name),
                    Csv(StatusText(r)),
                    Csv(r.TournamentTitle)
                }));
            }
            // BOM để Excel mở đúng tiếng Việt
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        public static void ExportHtml(IEnumerable<ScheduleRow> rows, string path, string title, string? configNote = null)
        {
            var list = rows.Where(x => x.StartLocal.HasValue).OrderBy(x => x.StartLocal).ToList();
            var sb = new StringBuilder();
            sb.AppendLine("<!doctype html><html lang='vi'><head><meta charset='utf-8'>");
            sb.AppendLine($"<title>{Html(title)}</title><style>");
            sb.AppendLine("body{font-family:'Segoe UI',Arial,sans-serif;margin:24px;color:#1d2430}");
            sb.AppendLine("h1{margin:0 0 6px;font-size:20px}.meta{color:#666;font-size:12px;margin-bottom:16px}");
            sb.AppendLine("h2{font-size:14px;margin:18px 0 6px;border-bottom:2px solid #d4a017;padding-bottom:4px}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;font-size:12px}th,td{border:1px solid #dcdcdc;padding:6px 8px;text-align:left}");
            sb.AppendLine("th{background:#f4f1e8}tr:nth-child(even){background:#fafafa}.muted{color:#888}");
            sb.AppendLine("@media print{body{margin:10px}h2{page-break-after:avoid}}");
            sb.AppendLine("</style></head><body>");
            sb.AppendLine($"<h1>{Html(title)}</h1>");
            sb.AppendLine($"<div class='meta'>Xuất lúc {DateTime.Now:dd/MM/yyyy HH:mm} | Tổng {list.Count} trận đã xếp lịch" +
                          (configNote != null ? " | " + Html(configNote) : "") + "</div>");

            foreach (var group in list.GroupBy(x => x.StartLocal!.Value.Date))
            {
                sb.AppendLine($"<h2>{group.Key:dddd, dd/MM/yyyy}</h2>");
                sb.AppendLine("<table><thead><tr><th>Giờ</th><th>Bàn</th><th>Vòng</th><th>Trận</th><th>Cơ thủ 1</th><th>Cơ thủ 2</th><th>Trạng thái</th><th>Giải đấu</th></tr></thead><tbody>");
                foreach (var r in group)
                {
                    var s = r.StartLocal!.Value;
                    var e = EndOf(r);
                    sb.AppendLine("<tr>" + string.Join("", new[]
                    {
                        $"<td>{s:HH:mm}-{e:HH:mm}</td>",
                        $"<td>{Html(r.TableName)}</td>",
                        $"<td>{Html(r.RoundDisplay)}</td>",
                        $"<td>#{r.Match.MatchNumber}</td>",
                        $"<td>{Html(r.Player1Name)}</td>",
                        $"<td>{Html(r.Player2Name)}</td>",
                        $"<td>{Html(StatusText(r))}</td>",
                        $"<td>{Html(r.TournamentTitle)}</td>"
                    }) + "</tr>");
                }
                sb.AppendLine("</tbody></table>");
            }
            if (list.Count == 0) sb.AppendLine("<p class='muted'>Không có trận nào đã xếp lịch.</p>");
            sb.AppendLine("</body></html>");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        public static void ExportIcs(IEnumerable<ScheduleRow> rows, string path, string calendarName)
        {
            var sb = new StringBuilder();
            sb.AppendLine("BEGIN:VCALENDAR");
            sb.AppendLine("VERSION:2.0");
            sb.AppendLine("PRODID:-//PoolTournament//Schedule//VI");
            sb.AppendLine("CALSCALE:GREGORIAN");
            sb.AppendLine("METHOD:PUBLISH");
            sb.AppendLine("X-WR-CALNAME:" + IcsText(calendarName));
            string stamp = Timestamp(DateTime.UtcNow);
            foreach (var r in rows.Where(x => x.StartLocal.HasValue).OrderBy(x => x.StartLocal))
            {
                var s = r.StartLocal!.Value;
                var e = EndOf(r);
                sb.AppendLine("BEGIN:VEVENT");
                sb.AppendLine($"UID:{r.Match.Id}@pooltournament");
                sb.AppendLine($"DTSTAMP:{stamp}");
                sb.AppendLine($"DTSTART:{Timestamp(s)}");
                sb.AppendLine($"DTEND:{Timestamp(e)}");
                sb.AppendLine($"SUMMARY:{IcsText($"#{r.Match.MatchNumber} {r.Player1Name} vs {r.Player2Name} ({r.RoundDisplay})")}");
                sb.AppendLine($"LOCATION:{IcsText(r.TableName)}");
                sb.AppendLine($"DESCRIPTION:{IcsText($"Giải: {r.TournamentTitle} | Trạng thái: {StatusText(r)}")}");
                sb.AppendLine("END:VEVENT");
            }
            sb.AppendLine("END:VCALENDAR");
            File.WriteAllText(path, sb.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
        }
    }
}
