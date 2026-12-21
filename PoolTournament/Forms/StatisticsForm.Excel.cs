using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Windows.Forms;
using PoolTournament.Models;

namespace PoolTournament.Forms
{
    // =========================================================================
    // XUẤT EXCEL (.xlsx) CÓ ĐỊNH DẠNG & BẢN XEM TRƯỚC BẢNG EXCEL — không cần thư viện ngoài
    // =========================================================================
    public partial class StatisticsForm
    {
        // Chỉ số style, phải đúng thứ tự trong <cellXfs> của StylesXml
        private enum Xs
        {
            Default, OrgBold, Italic, Title, Section, Label, Value, Head,
            Center, Left, Percent, Decimal, TotalLabel, TotalNum, TotalDecimal, Note, Org
        }

        private sealed record ExcelCellData(int Row, int FromCol, int ToCol, object? Value, Xs Style);

        private sealed class XlsxSheet
        {
            private readonly SortedDictionary<int, SortedDictionary<int, string>> _cells = new();
            private readonly Dictionary<int, double> _heights = new();
            private readonly List<string> _merges = new();

            public List<ExcelCellData> PreviewCells { get; } = new();
            public IReadOnlyDictionary<int, double> RowHeights => _heights;
            public double[] Widths { get; set; } = Array.Empty<double>();
            public int Row { get; private set; } = 1;
            public int RowCount => Math.Max(0, Row - 1);

            private static string Col(int c) => ((char)('A' + c)).ToString();

            private static string Clean(string s)
            {
                var kept = new string(s.Where(ch => ch >= ' ' || ch == '\n' || ch == '\t').ToArray());
                return SecurityElement.Escape(kept) ?? "";
            }

            private void Put(int col, string xml)
            {
                if (!_cells.TryGetValue(Row, out var row)) _cells[Row] = row = new SortedDictionary<int, string>();
                row[col] = xml;
            }

            // Ghi một ô (hoặc vùng gộp từ cột "from" đến cột "to") trên dòng hiện tại
            public void Set(int from, int to, object? value, Xs style)
            {
                string r = Col(from) + Row;
                int s = (int)style;

                PreviewCells.Add(new ExcelCellData(Row, from, Math.Max(from, to), value, style));

                if (value is int or double)
                    Put(from, $"<c r=\"{r}\" s=\"{s}\"><v>{Convert.ToString(value, CultureInfo.InvariantCulture)}</v></c>");
                else
                    // inlineStr: Excel luôn hiểu là văn bản, không tự đổi thành ngày tháng hay công thức
                    Put(from, $"<c r=\"{r}\" s=\"{s}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Clean(value?.ToString() ?? "")}</t></is></c>");

                if (to <= from) return;
                for (int c = from + 1; c <= to; c++) Put(c, $"<c r=\"{Col(c)}{Row}\" s=\"{s}\"/>");
                _merges.Add($"{r}:{Col(to)}{Row}");
            }

            public void Next(double? height = null)
            {
                if (height.HasValue) _heights[Row] = height.Value;
                Row++;
            }

            public string ToXml()
            {
                var inv = CultureInfo.InvariantCulture;
                var sb = new StringBuilder();
                sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
                  .Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">")
                  .Append("<sheetPr><pageSetUpPr fitToPage=\"1\"/></sheetPr>")
                  .Append("<sheetViews><sheetView workbookViewId=\"0\" showGridLines=\"0\"/></sheetViews>")
                  .Append("<sheetFormatPr defaultRowHeight=\"16\"/><cols>");
                for (int i = 0; i < Widths.Length; i++)
                    sb.Append($"<col min=\"{i + 1}\" max=\"{i + 1}\" width=\"{Widths[i].ToString(inv)}\" customWidth=\"1\"/>");
                sb.Append("</cols><sheetData>");

                for (int row = 1; row < Row; row++)
                {
                    sb.Append($"<row r=\"{row}\"");
                    if (_heights.TryGetValue(row, out var h)) sb.Append($" ht=\"{h.ToString(inv)}\" customHeight=\"1\"");
                    sb.Append('>');
                    if (_cells.TryGetValue(row, out var cells))
                        foreach (var xml in cells.Values) sb.Append(xml);
                    sb.Append("</row>");
                }
                sb.Append("</sheetData>");

                if (_merges.Count > 0)
                {
                    sb.Append($"<mergeCells count=\"{_merges.Count}\">");
                    foreach (var m in _merges) sb.Append($"<mergeCell ref=\"{m}\"/>");
                    sb.Append("</mergeCells>");
                }

                sb.Append("<printOptions horizontalCentered=\"1\"/>")
                  .Append("<pageMargins left=\"0.4\" right=\"0.4\" top=\"0.5\" bottom=\"0.5\" header=\"0.2\" footer=\"0.2\"/>")
                  .Append("<pageSetup paperSize=\"9\" orientation=\"landscape\" fitToWidth=\"1\" fitToHeight=\"0\"/>")
                  .Append("</worksheet>");
                return sb.ToString();
            }
        }

        // Xây dựng nội dung sheet dùng chung cho cả Xem trước bảng Excel và Xuất file .xlsx
        private static XlsxSheet BuildExcelSheet(
            TournamentModel tour,
            TournamentSeverityReport r,
            List<PlayerTournamentStats> players,
            ReportDocumentMeta meta)
        {
            static string Or(string? v, string fallback) => string.IsNullOrWhiteSpace(v) ? fallback : v;

            var x = new XlsxSheet();
            string preparedBy = Or(meta.PreparedBy, "Ban Tổ chức giải đấu");
            string dateLine = $"{Or(meta.Locality, "TP. Hồ Chí Minh")}, ngày {meta.ReportDate:dd} tháng {meta.ReportDate:MM} năm {meta.ReportDate:yyyy}";
            const int last = 16; // cột Q

            // Quốc hiệu - Tiêu ngữ
            x.Set(0, 5, Or(meta.IssuingAuthority, "BAN TỔ CHỨC GIẢI ĐẤU BIDA POOL").ToUpperInvariant(), Xs.Org);
            x.Set(8, last, "CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM", Xs.OrgBold);
            x.Next();
            x.Set(0, 5, meta.SubUnit.ToUpperInvariant(), Xs.OrgBold);
            x.Set(8, last, "Độc lập - Tự do - Hạnh phúc", Xs.OrgBold);
            x.Next();
            x.Set(0, 5, $"Số: {Or(meta.DocumentNumber, "01/BC-BTC")}", Xs.Org);
            x.Set(8, last, dateLine, Xs.Italic);
            x.Next();
            x.Next();

            x.Set(0, last, "BÁO CÁO THỐNG KÊ TỔNG HỢP GIẢI ĐẤU & PHÂN TÍCH CƠ THỦ", Xs.Title);
            x.Next(28);
            x.Set(0, last, $"V/v Tổng kết số liệu chuyên môn, mức độ khắc nghiệt và xếp hạng phong độ giải: {tour.Title}", Xs.Italic);
            x.Next(20);
            x.Next();

            void Pair(string k1, string v1, string k2, string v2, double? height = null)
            {
                x.Set(0, 2, k1, Xs.Label);
                x.Set(3, 7, v1, Xs.Value);
                x.Set(8, 10, k2, Xs.Label);
                x.Set(11, last, v2, Xs.Value);
                x.Next(height);
            }

            void Wide(string k, string v, double height)
            {
                x.Set(0, 2, k, Xs.Label);
                x.Set(3, last, v, Xs.Value);
                x.Next(height);
            }

            x.Set(0, last, "THÔNG TIN NGUỒN TƯ LIỆU TRÍCH XUẤT", Xs.Section);
            x.Next(22);
            Wide("Nguồn tư liệu", Or(meta.DataSource, "Cơ sở dữ liệu Hệ thống Quản lý Giải đấu Bida Pool (Supabase Cloud)"), 20);
            Wide("Bảng dữ liệu truy xuất", meta.SourceTables, 20);
            Pair("Mã giải đấu (ID)", tour.Id.ToString(), "Trạng thái giải", StatusText(tour.Status), 20);
            Pair("Thời điểm trích xuất", meta.ExportTimestamp, "Người lập báo cáo", $"{preparedBy} ({meta.PreparedRole})", 30);
            x.Next();

            // Mục I
            double progress = r.TotalMatches > 0 ? r.CompletedMatches * 100.0 / r.TotalMatches : 0;
            x.Set(0, last, "I. THÔNG TIN CHUNG & CHỈ SỐ TỔNG QUAN GIẢI ĐẤU", Xs.Section);
            x.Next(22);
            Pair("Tên giải đấu", tour.Title, "Thời gian tổ chức", $"{tour.StartDate:dd/MM/yyyy} - {tour.EndDate:dd/MM/yyyy}", 30);
            Pair("Thể thức thi đấu", r.FormatName, "Nhà vô địch", Or(r.ChampionName, "Chưa xác định"), 20);
            Pair("Quy mô cơ thủ", $"{r.ParticipantCount} / {r.MaxParticipants} cơ thủ (Lấp đầy {r.FillRate:0.#}%)",
                 "Tiến độ trận đấu", $"{r.CompletedMatches} / {r.TotalMatches} trận ({progress:0.#}%, đang đấu {r.OngoingMatches})", 30);
            Pair("Tổng số ván", $"{r.TotalRacks} ván (TB {r.AvgRacksPerMatch:0.0} ván/trận)",
                 "Độ kịch tính", $"{r.HillHillMatches} trận Hill-Hill; {r.DominantMatches} trận áp đảo", 30);
            Pair("Mức độ khắc nghiệt", $"{r.SeverityLevel} ({r.SeverityScore}/100 điểm)",
                 "Xác suất VĐ lý thuyết", $"{r.BaseChampionChance:0.0}% (tối thiểu ~{r.MinWinsToChampion} trận thắng; trình độ cao {r.ProRatio:0.#}%)", 30);
            Wide("Nhận định chuyên môn", r.SeverityDescription, 34);
            x.Next();

            // Mục II
            x.Set(0, last, "II. XẾP HẠNG TOP 3 CƠ THỦ PHONG ĐỘ CAO NHẤT GIẢI", Xs.Section);
            x.Next(22);

            void Top(object rank, object name, object level, object group, object won, object lost,
                     object pct, object diff, object streak, object score, object badge, bool head)
            {
                Xs c = head ? Xs.Head : Xs.Center;
                x.Set(0, 1, rank, c);
                x.Set(2, 2, name, head ? Xs.Head : Xs.Left);
                x.Set(3, 3, level, c);
                x.Set(4, 4, group, c);
                x.Set(5, 5, won, c);
                x.Set(6, 6, lost, c);
                x.Set(7, 8, pct, head ? Xs.Head : Xs.Percent);
                x.Set(9, 10, diff, c);
                x.Set(11, 12, streak, c);
                x.Set(13, 14, score, head ? Xs.Head : Xs.Decimal);
                x.Set(15, last, badge, head ? Xs.Head : Xs.Left);
                x.Next(head ? 30 : 20);
            }

            Top("Hạng", "Họ và tên cơ thủ", "Trình độ", "Bảng / Vòng", "Thắng", "Thua",
                "% Thắng", "Hiệu số ván", "Chuỗi thắng", "Điểm PĐ", "Đánh giá", true);

            var top3 = players.Where(p => p.Played > 0).Take(3).ToList();
            for (int i = 0; i < top3.Count; i++)
            {
                var s = top3[i];
                Top($"#{i + 1}", s.Player.FullName, Or(s.Player.RankLevel, "—"), s.GroupRankText, s.Won, s.Lost,
                    s.WinRate / 100.0, s.RackDiff, s.CurrentWinStreak, s.FormScore, s.FormBadge, false);
            }
            if (top3.Count == 0)
            {
                x.Set(0, last, "Chưa có trận đấu hoàn thành để xếp hạng Top 3 phong độ.", Xs.Center);
                x.Next(20);
            }
            x.Set(0, last, "Ghi chú: Điểm phong độ (0-100) = 40% Tỉ lệ thắng trận + 25% Tỉ lệ thắng ván + 15% Hiệu số ván + 20% Chuỗi phong độ gần nhất.", Xs.Note);
            x.Next(20);
            x.Next();

            // Mục III
            x.Set(0, last, $"III. BẢNG THỐNG KÊ CHI TIẾT TOÀN BỘ CƠ THỦ ({players.Count} CƠ THỦ)", Xs.Section);
            x.Next(22);

            string[] headers =
            {
                "STT", "Hạng PĐ", "Họ và tên cơ thủ", "Trình độ", "Bảng / Vòng", "Trận", "Thắng", "Thua", "% Thắng trận",
                "Ván thắng", "Ván thua", "Hiệu số", "% Thắng ván", "Hill-Hill (thắng)", "Chuỗi thắng", "Điểm PĐ", "Đánh giá"
            };
            for (int c = 0; c < headers.Length; c++) x.Set(c, c, headers[c], Xs.Head);
            x.Next(32);

            for (int i = 0; i < players.Count; i++)
            {
                var s = players[i];
                bool p = s.Played > 0;
                x.Set(0, 0, i + 1, Xs.Center);
                x.Set(1, 1, p ? $"#{s.FormRank}" : "—", Xs.Center);
                x.Set(2, 2, s.Player.FullName, Xs.Left);
                x.Set(3, 3, Or(s.Player.RankLevel, "—"), Xs.Center);
                x.Set(4, 4, s.GroupRankText, Xs.Center);
                x.Set(5, 5, s.Played, Xs.Center);
                x.Set(6, 6, s.Won, Xs.Center);
                x.Set(7, 7, s.Lost, Xs.Center);
                x.Set(8, 8, p ? s.WinRate / 100.0 : "—", Xs.Percent);
                x.Set(9, 9, s.RacksWon, Xs.Center);
                x.Set(10, 10, s.RacksLost, Xs.Center);
                x.Set(11, 11, p ? s.RackDiff : "—", Xs.Center);
                x.Set(12, 12, p ? s.RackWinRate / 100.0 : "—", Xs.Percent);
                x.Set(13, 13, s.HillHillPlayed > 0 ? $"{s.HillHillWon} trên {s.HillHillPlayed}" : "0", Xs.Center);
                x.Set(14, 14, s.CurrentWinStreak, Xs.Center);
                x.Set(15, 15, p ? s.FormScore : "—", Xs.Decimal);
                x.Set(16, 16, s.FormBadge, Xs.Left);
                x.Next(20);
            }

            if (players.Count > 0)
            {
                var played = players.Where(p => p.Played > 0).ToList();
                x.Set(0, 4, $"TỔNG CỘNG ({players.Count} cơ thủ)", Xs.TotalLabel);
                x.Set(5, 5, players.Sum(p => p.Played), Xs.TotalNum);
                x.Set(6, 6, players.Sum(p => p.Won), Xs.TotalNum);
                x.Set(7, 7, players.Sum(p => p.Lost), Xs.TotalNum);
                x.Set(8, 8, "—", Xs.TotalNum);
                x.Set(9, 9, players.Sum(p => p.RacksWon), Xs.TotalNum);
                x.Set(10, 10, players.Sum(p => p.RacksLost), Xs.TotalNum);
                x.Set(11, 12, "—", Xs.TotalNum);
                x.Set(13, 13, $"{r.HillHillMatches} trận", Xs.TotalNum);
                x.Set(14, 14, "—", Xs.TotalNum);
                x.Set(15, 15, played.Count > 0 ? played.Average(p => p.FormScore) : "—", Xs.TotalDecimal);
                x.Set(16, 16, "TB giải", Xs.TotalLabel);
                x.Next(22);
            }
            x.Next();

            // Nơi nhận & chữ ký
            x.Set(0, 5, "Nơi nhận:", Xs.Default);
            x.Set(10, last, dateLine, Xs.Italic);
            x.Next();
            x.Set(0, 5, "• Ban Tổ chức giải đấu;", Xs.Default);
            x.Set(10, last, "NGƯỜI LẬP BÁO CÁO", Xs.OrgBold);
            x.Next();
            x.Set(0, 5, "• Tổ Trọng tài điều hành;", Xs.Default);
            x.Set(10, last, "(Ký, ghi rõ họ tên)", Xs.Italic);
            x.Next();
            x.Set(0, 5, "• Lưu: Văn thư, Hệ thống QL Bida Pool.", Xs.Default);
            x.Next();
            x.Next();
            x.Next();
            x.Next();
            x.Set(10, last, preparedBy, Xs.OrgBold);
            x.Next();
            x.Set(10, last, meta.PreparedRole, Xs.Italic);
            x.Next();

            x.Widths = new double[] { 6, 9, 28, 16, 16, 8, 8, 8, 12, 10, 10, 9, 12, 13, 11, 10, 22 };
            return x;
        }

        private static void ExportXlsx(
            string path,
            TournamentModel tour,
            TournamentSeverityReport r,
            List<PlayerTournamentStats> players,
            ReportDocumentMeta meta)
        {
            var sheet = BuildExcelSheet(tour, r, players, meta);
            SaveXlsx(path, sheet.ToXml());
        }

        // =========================================================================
        // BỀ MẶT XEM TRƯỚC BẢNG EXCEL (WYSIWYG: gộp ô thật, cột thoáng, không dí chữ)
        // =========================================================================
        private sealed class ExcelPreviewCanvas : BufferedPanel
        {
            private static readonly Color SheetBg = Color.White;
            private static readonly Color HeaderBg = Color.FromArgb(241, 245, 249);
            private static readonly Color HeaderBorder = Color.FromArgb(203, 213, 225);
            private static readonly Color HeaderText = Color.FromArgb(51, 65, 85);
            private static readonly Color FaintGrid = Color.FromArgb(226, 232, 240);
            private static readonly Color CellBorder = Color.FromArgb(148, 163, 184);

            private static readonly Color FillLabel = Color.FromArgb(238, 242, 247);
            private static readonly Color FillHead = Color.FromArgb(30, 58, 138);
            private static readonly Color FillTotal = Color.FromArgb(254, 243, 199);

            private static readonly Color InkDark = Color.FromArgb(17, 24, 39);
            private static readonly Color InkItalic = Color.FromArgb(55, 65, 81);
            private static readonly Color InkNavy = Color.FromArgb(18, 48, 107);

            private XlsxSheet? _sheet;
            private Dictionary<int, List<ExcelCellData>> _cellsByRow = new();
            private float[] _colLefts = Array.Empty<float>();
            private float[] _colWidths = Array.Empty<float>();
            private float[] _rowTops = Array.Empty<float>();
            private float[] _rowHeights = Array.Empty<float>();

            private readonly float _gutterW = S(42);
            private readonly float _colHeaderH = S(26);

            public ExcelPreviewCanvas()
            {
                BackColor = SheetBg;
            }

            private static Font SheetFont(float pt, FontStyle style) =>
                new("Times New Roman", pt * 96f / 72f * DpiScale, style, GraphicsUnit.Pixel);

            public void SetSheet(XlsxSheet sheet)
            {
                _sheet = sheet;
                _cellsByRow = sheet.PreviewCells
                    .GroupBy(c => c.Row)
                    .ToDictionary(g => g.Key, g => g.ToList());

                RecalculateLayout();
                Invalidate();
            }

            private void RecalculateLayout()
            {
                if (_sheet == null || _sheet.Widths.Length == 0)
                {
                    Size = new Size(S(800), S(400));
                    return;
                }

                int colCount = _sheet.Widths.Length;
                int rowCount = _sheet.RowCount;

                _colWidths = new float[colCount];
                _colLefts = new float[colCount];
                float x = _gutterW;
                for (int c = 0; c < colCount; c++)
                {
                    _colLefts[c] = x;
                    _colWidths[c] = Math.Max(S(46), (float)Math.Round(_sheet.Widths[c] * 8.6 * DpiScale));
                    x += _colWidths[c];
                }

                _rowTops = new float[rowCount + 1];
                _rowHeights = new float[rowCount + 1];

                using var bmp = new Bitmap(1, 1);
                using var g = Graphics.FromImage(bmp);
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                using var fNormal = SheetFont(10.5f, FontStyle.Regular);
                using var fBold = SheetFont(10.5f, FontStyle.Bold);
                using var fItalic = SheetFont(10.5f, FontStyle.Italic);
                using var fTitle = SheetFont(15f, FontStyle.Bold);
                using var fSection = SheetFont(11.5f, FontStyle.Bold);
                using var sfMeasure = new StringFormat(StringFormat.GenericDefault)
                {
                    Alignment = StringAlignment.Near,
                    LineAlignment = StringAlignment.Near
                };

                float y = _colHeaderH;
                for (int r = 1; r <= rowCount; r++)
                {
                    double basePt = _sheet.RowHeights.TryGetValue(r, out var ht) ? ht : 18.0;
                    float h = Math.Max(S(24), (float)Math.Ceiling(basePt * 1.45 * DpiScale));

                    if (_cellsByRow.TryGetValue(r, out var cells))
                    {
                        foreach (var cell in cells)
                        {
                            string text = FormatValue(cell.Value, cell.Style);
                            if (string.IsNullOrEmpty(text)) continue;

                            float spanW = SpanWidth(cell.FromCol, cell.ToCol) - S(12);
                            if (spanW < S(20)) spanW = S(20);

                            Font f = PickFont(cell.Style, fNormal, fBold, fItalic, fTitle, fSection);
                            float textH = g.MeasureString(text, f, (int)Math.Floor(spanW), sfMeasure).Height;
                            h = Math.Max(h, (float)Math.Ceiling(textH + S(10)));
                        }
                    }

                    _rowTops[r] = y;
                    _rowHeights[r] = h;
                    y += h;
                }

                Size = new Size((int)Math.Ceiling(x + 2), (int)Math.Ceiling(y + 2));
            }

            private float SpanWidth(int fromCol, int toCol)
            {
                int from = Math.Clamp(fromCol, 0, _colWidths.Length - 1);
                int to = Math.Clamp(toCol, from, _colWidths.Length - 1);
                float w = 0;
                for (int c = from; c <= to; c++) w += _colWidths[c];
                return w;
            }

            private static Font PickFont(Xs style, Font normal, Font bold, Font italic, Font title, Font section) => style switch
            {
                Xs.Title => title,
                Xs.Section => section,
                Xs.OrgBold or Xs.Label or Xs.Head or Xs.TotalLabel or Xs.TotalNum or Xs.TotalDecimal => bold,
                Xs.Italic or Xs.Note => italic,
                _ => normal
            };

            private static string FormatValue(object? value, Xs style)
            {
                if (value == null) return "";
                if (value is double d)
                {
                    if (style == Xs.Percent) return d.ToString("0.0%", CultureInfo.InvariantCulture);
                    if (style is Xs.Decimal or Xs.TotalDecimal) return d.ToString("0.0", CultureInfo.InvariantCulture);
                    return d.ToString(CultureInfo.InvariantCulture);
                }
                if (value is int i)
                    return i.ToString(CultureInfo.InvariantCulture);
                return value.ToString() ?? "";
            }

            private static bool HasBorder(Xs style) => style is
                Xs.Label or Xs.Value or Xs.Head or Xs.Center or Xs.Left or
                Xs.Percent or Xs.Decimal or Xs.TotalLabel or Xs.TotalNum or Xs.TotalDecimal;

            private static StringAlignment HorizontalAlign(Xs style) => style switch
            {
                Xs.Org or Xs.OrgBold or Xs.Italic or Xs.Title or Xs.Head or
                Xs.Center or Xs.Percent or Xs.Decimal or Xs.TotalNum or Xs.TotalDecimal => StringAlignment.Center,
                _ => StringAlignment.Near
            };

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.Default;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                using (var bg = new SolidBrush(SheetBg))
                    g.FillRectangle(bg, e.ClipRectangle);

                if (_sheet == null || _colWidths.Length == 0 || _sheet.RowCount == 0) return;

                int colCount = _colWidths.Length;
                int rowCount = _sheet.RowCount;
                float totalW = _colLefts[colCount - 1] + _colWidths[colCount - 1];
                float totalH = _rowTops[rowCount] + _rowHeights[rowCount];

                using var brHeader = new SolidBrush(HeaderBg);
                using var brHeaderText = new SolidBrush(HeaderText);
                using var penHeader = new Pen(HeaderBorder, 1f);
                using var penFaint = new Pen(FaintGrid, 1f);
                using var penCell = new Pen(CellBorder, 1f);

                using var fHdr = new Font("Segoe UI Semibold", 8.5f * 96f / 72f * DpiScale, FontStyle.Bold, GraphicsUnit.Pixel);
                using var fNormal = SheetFont(10.5f, FontStyle.Regular);
                using var fBold = SheetFont(10.5f, FontStyle.Bold);
                using var fItalic = SheetFont(10.5f, FontStyle.Italic);
                using var fTitle = SheetFont(15f, FontStyle.Bold);
                using var fSection = SheetFont(11.5f, FontStyle.Bold);

                using var brLabel = new SolidBrush(FillLabel);
                using var brHead = new SolidBrush(FillHead);
                using var brTotal = new SolidBrush(FillTotal);
                using var brWhite = new SolidBrush(SheetBg);

                using var brInkDark = new SolidBrush(InkDark);
                using var brInkItalic = new SolidBrush(InkItalic);
                using var brInkNavy = new SolidBrush(InkNavy);
                using var brInkWhite = new SolidBrush(Color.White);

                using var sfHdr = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
                using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

                Rectangle clip = e.ClipRectangle;

                // 1. Vẽ lưới Excel mờ cho vùng đang hiển thị
                for (int c = 0; c < colCount; c++)
                {
                    float lx = _colLefts[c] + _colWidths[c];
                    if (lx >= clip.Left - 1 && lx <= clip.Right + 1)
                        g.DrawLine(penFaint, lx, _colHeaderH, lx, totalH);
                }

                int firstRow = 1;
                while (firstRow <= rowCount && _rowTops[firstRow] + _rowHeights[firstRow] < clip.Top) firstRow++;
                int lastRow = firstRow;
                while (lastRow <= rowCount && _rowTops[lastRow] <= clip.Bottom) lastRow++;
                lastRow = Math.Min(rowCount, lastRow);

                for (int r = firstRow; r <= lastRow; r++)
                {
                    float ly = _rowTops[r] + _rowHeights[r];
                    g.DrawLine(penFaint, _gutterW, ly, totalW, ly);
                }

                // 2. Vẽ nội dung từng ô (bao gồm ô gộp) trong vùng hiển thị
                for (int r = firstRow; r <= lastRow; r++)
                {
                    if (!_cellsByRow.TryGetValue(r, out var cells)) continue;
                    float ry = _rowTops[r];
                    float rh = _rowHeights[r];

                    foreach (var cell in cells)
                    {
                        float rx = _colLefts[cell.FromCol];
                        float rw = SpanWidth(cell.FromCol, cell.ToCol);
                        if (rx + rw < clip.Left || rx > clip.Right) continue;

                        var rect = new RectangleF(rx, ry, rw, rh);

                        Brush fill = cell.Style switch
                        {
                            Xs.Label => brLabel,
                            Xs.Head => brHead,
                            Xs.TotalLabel or Xs.TotalNum or Xs.TotalDecimal => brTotal,
                            _ => brWhite
                        };
                        g.FillRectangle(fill, rect);

                        if (HasBorder(cell.Style))
                            g.DrawRectangle(penCell, rect.X, rect.Y, rect.Width, rect.Height);

                        string text = FormatValue(cell.Value, cell.Style);
                        if (!string.IsNullOrEmpty(text))
                        {
                            Font f = PickFont(cell.Style, fNormal, fBold, fItalic, fTitle, fSection);
                            Brush ink = cell.Style switch
                            {
                                Xs.Head => brInkWhite,
                                Xs.Title or Xs.Section => brInkNavy,
                                Xs.Italic or Xs.Note => brInkItalic,
                                _ => brInkDark
                            };
                            var textRect = new RectangleF(rect.X + S(6), rect.Y + S(2), Math.Max(4, rect.Width - S(12)), Math.Max(4, rect.Height - S(4)));
                            g.DrawString(text, f, ink, textRect, HorizontalAlign(cell.Style) == StringAlignment.Center ? sfCenter : sfLeft);
                        }
                    }
                }

                // 3. Vẽ thanh tiêu đề cột (A..Q)
                if (clip.Top <= _colHeaderH)
                {
                    g.FillRectangle(brHeader, 0, 0, totalW, _colHeaderH);
                    g.DrawRectangle(penHeader, 0, 0, _gutterW, _colHeaderH);
                    for (int c = 0; c < colCount; c++)
                    {
                        var cr = new RectangleF(_colLefts[c], 0, _colWidths[c], _colHeaderH);
                        g.DrawRectangle(penHeader, cr.X, cr.Y, cr.Width, cr.Height);
                        g.DrawString(((char)('A' + c)).ToString(), fHdr, brHeaderText, cr, sfHdr);
                    }
                }

                // 4. Vẽ thanh số dòng (1..N)
                if (clip.Left <= _gutterW)
                {
                    for (int r = firstRow; r <= lastRow; r++)
                    {
                        var rr = new RectangleF(0, _rowTops[r], _gutterW, _rowHeights[r]);
                        g.FillRectangle(brHeader, rr);
                        g.DrawRectangle(penHeader, rr.X, rr.Y, rr.Width, rr.Height);
                        g.DrawString(r.ToString(), fHdr, brHeaderText, rr, sfHdr);
                    }
                }

                g.DrawRectangle(penHeader, 0, 0, totalW, totalH);
            }
        }

        private static void SaveXlsx(string path, string sheetXml)
        {
            const string head = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";
            const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            const string pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
            const string ct = "application/vnd.openxmlformats-officedocument.spreadsheetml";

            using var fs = new FileStream(path, FileMode.Create);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Create);

            void Add(string name, string content)
            {
                using var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                w.Write(content);
            }

            Add("[Content_Types].xml", head +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                $"<Override PartName=\"/xl/workbook.xml\" ContentType=\"{ct}.sheet.main+xml\"/>" +
                $"<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"{ct}.worksheet+xml\"/>" +
                $"<Override PartName=\"/xl/styles.xml\" ContentType=\"{ct}.styles+xml\"/></Types>");
            Add("_rels/.rels", head +
                $"<Relationships xmlns=\"{pkg}\"><Relationship Id=\"rId1\" Type=\"{rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add("xl/workbook.xml", head +
                $"<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"{rel}\">" +
                "<sheets><sheet name=\"Báo cáo\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add("xl/_rels/workbook.xml.rels", head +
                $"<Relationships xmlns=\"{pkg}\">" +
                $"<Relationship Id=\"rId1\" Type=\"{rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                $"<Relationship Id=\"rId2\" Type=\"{rel}/styles\" Target=\"styles.xml\"/></Relationships>");
            Add("xl/styles.xml", head + StylesXml());
            Add("xl/worksheets/sheet1.xml", sheetXml);
        }

        private static string StylesXml()
        {
            static string Font(int size, string color, bool bold = false, bool italic = false) =>
                $"<font>{(bold ? "<b/>" : "")}{(italic ? "<i/>" : "")}<sz val=\"{size}\"/><color rgb=\"FF{color}\"/><name val=\"Times New Roman\"/></font>";

            static string Fill(string color) =>
                $"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF{color}\"/><bgColor indexed=\"64\"/></patternFill></fill>";

            static string Xf(int font, int fill, int border, string h, int numFmt = 0) =>
                $"<xf numFmtId=\"{numFmt}\" fontId=\"{font}\" fillId=\"{fill}\" borderId=\"{border}\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\">" +
                $"<alignment horizontal=\"{h}\" vertical=\"center\" wrapText=\"{(border == 1 || h == "justify" ? 1 : 0)}\"/></xf>";

            string side(string n) => $"<{n} style=\"thin\"><color rgb=\"FF94A3B8\"/></{n}>";

            string[] fonts =
            {
                Font(11, "111827"),                 // 0 thường
                Font(11, "111827", bold: true),     // 1 đậm
                Font(11, "374151", italic: true),   // 2 nghiêng
                Font(16, "12306B", bold: true),     // 3 tiêu đề
                Font(12, "12306B", bold: true),     // 4 mục
                Font(11, "FFFFFF", bold: true)      // 5 đầu bảng
            };
            string[] fills =
            {
                "<fill><patternFill patternType=\"none\"/></fill>",
                "<fill><patternFill patternType=\"gray125\"/></fill>",
                Fill("EEF2F7"), // 2 nhãn
                Fill("1E3A8A"), // 3 đầu bảng
                Fill("FEF3C7")  // 4 dòng tổng
            };

            // Thứ tự phải khớp enum Xs
            string[] xfs =
            {
                Xf(0, 0, 0, "general"),     // Default
                Xf(1, 0, 0, "center"),      // OrgBold
                Xf(2, 0, 0, "center"),      // Italic
                Xf(3, 0, 0, "center"),      // Title
                Xf(4, 0, 0, "left"),        // Section
                Xf(1, 2, 1, "left"),        // Label
                Xf(0, 0, 1, "left"),        // Value
                Xf(5, 3, 1, "center"),      // Head
                Xf(0, 0, 1, "center"),      // Center
                Xf(0, 0, 1, "left"),        // Left
                Xf(0, 0, 1, "center", 164), // Percent
                Xf(0, 0, 1, "center", 165), // Decimal
                Xf(1, 4, 1, "left"),        // TotalLabel
                Xf(1, 4, 1, "center"),      // TotalNum
                Xf(1, 4, 1, "center", 165), // TotalDecimal
                Xf(2, 0, 0, "left"),        // Note
                Xf(0, 0, 0, "center")       // Org
            };

            return "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                   "<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"0.0%\"/><numFmt numFmtId=\"165\" formatCode=\"0.0\"/></numFmts>" +
                   $"<fonts count=\"{fonts.Length}\">{string.Concat(fonts)}</fonts>" +
                   $"<fills count=\"{fills.Length}\">{string.Concat(fills)}</fills>" +
                   "<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>" +
                   $"<border>{side("left")}{side("right")}{side("top")}{side("bottom")}<diagonal/></border></borders>" +
                   "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                   $"<cellXfs count=\"{xfs.Length}\">{string.Concat(xfs)}</cellXfs>" +
                   "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                   "</styleSheet>";
        }
    }
}