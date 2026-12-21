using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.IO;
using System.Linq;

namespace PoolTournament.Forms
{
    // =========================================================================
    // XUẤT PDF: in đúng tờ giấy đang xem trước ra máy in "Microsoft Print to PDF"
    // của Windows (chữ vector, chọn/copy được, không cần thư viện ngoài)
    // =========================================================================
    public partial class StatisticsForm
    {
        private const string PdfPrinterName = "Microsoft Print to PDF";

        private static void ExportPdf(string path, VietnamesePaperCanvas canvas)
        {
            using var doc = new PrintDocument();
            doc.PrinterSettings.PrinterName = PdfPrinterName;
            if (!doc.PrinterSettings.IsValid)
            {
                throw new InvalidOperationException(
                    $"Máy tính chưa có máy in \"{PdfPrinterName}\".\n" +
                    "Bật lại tại: Control Panel → Programs → Turn Windows features on or off.");
            }

            doc.PrinterSettings.PrintToFile = true;
            doc.PrinterSettings.PrintFileName = path;
            doc.PrintController = new StandardPrintController(); // không hiện hộp thoại "Đang in"
            doc.DocumentName = Path.GetFileNameWithoutExtension(path);

            var a4 = doc.PrinterSettings.PaperSizes.Cast<PaperSize>()
                .FirstOrDefault(p => p.Kind == PaperKind.A4);
            doc.DefaultPageSettings.PaperSize = a4 ?? new PaperSize("A4", 827, 1169);
            doc.DefaultPageSettings.Landscape = false;

            List<(float Start, float End)>? pages = null;
            int pageIndex = 0;

            doc.PrintPage += (_, e) =>
            {
                var g = e.Graphics!;
                g.PageUnit = GraphicsUnit.Display; // 1 đơn vị = 1/100 inch
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;

                const float margin = 30f; // lề ngoài 0.3 inch (tờ giấy đã có lề trong)
                const float footer = 28f;
                float pageW = e.PageBounds.Width;
                float pageH = e.PageBounds.Height;
                float scale = (pageW - margin * 2f) / canvas.Width;

                // Gốc toạ độ mặc định nằm ở mép vùng in được, bù lại để tính từ mép giấy
                g.TranslateTransform(-e.PageSettings.HardMarginX, -e.PageSettings.HardMarginY);

                pages ??= canvas.Paginate(g, (pageH - margin * 2f - footer) / scale);
                if (pages.Count == 0)
                {
                    e.HasMorePages = false;
                    return;
                }

                var page = pages[pageIndex];

                using (var f = new Font("Times New Roman", 12f, FontStyle.Italic, GraphicsUnit.World))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    g.DrawString($"Trang {pageIndex + 1}/{pages.Count}", f, Brushes.Black,
                        new RectangleF(0, pageH - margin - 18f, pageW, 18f), sf);
                }

                g.TranslateTransform(margin, margin);
                g.ScaleTransform(scale, scale);
                canvas.DrawPage(g, page.Start, page.End);

                pageIndex++;
                e.HasMorePages = pageIndex < pages.Count;
            };

            doc.Print();
        }
    }
}