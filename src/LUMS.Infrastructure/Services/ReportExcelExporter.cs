using ClosedXML.Excel;
using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Common;

namespace LUMS.Infrastructure.Services;

/// <summary>Báo cáo hoạt động thư viện dạng .xlsx (ClosedXML), mỗi nhóm số liệu một trang tính.</summary>
public class ReportExcelExporter : IReportExporter
{
    private const string MoneyFormat = "#,##0\"đ\"";

    public ExportFile Export(ReportDto report)
    {
        using var workbook = new XLWorkbook();
        WriteSummary(workbook.Worksheets.Add("Tổng quan"), report);
        WriteTopBooks(workbook.Worksheets.Add("Sách mượn nhiều"), report);
        WriteOverdue(workbook.Worksheets.Add("Độc giả quá hạn"), report);
        WriteMonths(workbook.Worksheets.Add("Theo tháng"), report);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var name = $"BaoCao_{report.From:yyyy-MM-dd}_{report.To:yyyy-MM-dd}.xlsx";
        return new ExportFile(stream.ToArray(), name, BookInventoryExcelExporter.ContentType);
    }

    private static void WriteSummary(IXLWorksheet sheet, ReportDto r)
    {
        sheet.Cell(1, 1).Value = "Báo cáo hoạt động thư viện";
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(2, 1).Value = $"Từ {r.From:dd/MM/yyyy} đến {r.To:dd/MM/yyyy} (lập lúc {r.GeneratedAt:dd/MM/yyyy HH:mm})";

        var rows = new (string Label, object Value, string? Format)[]
        {
            ("Lượt mượn trong kỳ", r.Summary.Borrowed, null),
            ("Lượt trả trong kỳ", r.Summary.Returned, null),
            ("Tiền phạt lập trong kỳ", r.Summary.FinesIssued, MoneyFormat),
            ("Tiền phạt đã thu trong kỳ", r.Summary.FinesCollected, MoneyFormat),
            ("Khoản mượn đang quá hạn (hiện tại)", r.Summary.OverdueNow, null)
        };
        for (var i = 0; i < rows.Length; i++)
        {
            sheet.Cell(4 + i, 1).Value = rows[i].Label;
            var cell = sheet.Cell(4 + i, 2);
            cell.Value = rows[i].Value switch { int n => n, decimal d => d, _ => 0 };
            if (rows[i].Format is { } format)
            {
                cell.Style.NumberFormat.Format = format;
            }
        }

        sheet.Columns().AdjustToContents();
    }

    private static void WriteTopBooks(IXLWorksheet sheet, ReportDto r)
    {
        Header(sheet, "Hạng", "Mã đầu sách", "Tên sách", "Tác giả", "Số lượt mượn");
        for (var i = 0; i < r.TopBooks.Count; i++)
        {
            var b = r.TopBooks[i];
            var row = i + 2;
            sheet.Cell(row, 1).Value = i + 1;
            sheet.Cell(row, 2).Value = b.BookTitleId;
            SetText(sheet.Cell(row, 3), b.Title);
            SetText(sheet.Cell(row, 4), b.Author);
            sheet.Cell(row, 5).Value = b.Count;
        }

        Finish(sheet, r.TopBooks.Count);
    }

    private static void WriteOverdue(IXLWorksheet sheet, ReportDto r)
    {
        Header(sheet, "Mã độc giả", "Họ tên", "Số khoản quá hạn", "Số ngày trễ lớn nhất", "Phạt tạm tính");
        for (var i = 0; i < r.OverdueReaders.Count; i++)
        {
            var o = r.OverdueReaders[i];
            var row = i + 2;
            SetText(sheet.Cell(row, 1), o.ReaderCode);
            SetText(sheet.Cell(row, 2), o.ReaderName);
            sheet.Cell(row, 3).Value = o.OverdueLoans;
            sheet.Cell(row, 4).Value = o.MaxOverdueDays;
            sheet.Cell(row, 5).Value = o.AccruedFine;
            sheet.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
        }

        Finish(sheet, r.OverdueReaders.Count);
    }

    private static void WriteMonths(IXLWorksheet sheet, ReportDto r)
    {
        Header(sheet, "Tháng", "Lượt mượn (cả tháng)", "Tiền phạt đã thu (trong kỳ)");
        for (var i = 0; i < r.Months.Count; i++)
        {
            var m = r.Months[i];
            var row = i + 2;
            sheet.Cell(row, 1).Value = $"{m.Month:00}/{m.Year}";
            sheet.Cell(row, 2).Value = m.Borrowed;
            sheet.Cell(row, 3).Value = m.FinesCollected;
            sheet.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        }

        Finish(sheet, r.Months.Count);
    }

    private static void Header(IXLWorksheet sheet, params string[] headers)
    {
        for (var c = 0; c < headers.Length; c++)
        {
            sheet.Cell(1, c + 1).Value = headers[c];
        }

        var range = sheet.Range(1, 1, 1, headers.Length);
        range.Style.Font.Bold = true;
        range.Style.Fill.BackgroundColor = XLColor.LightGray;
    }

    private static void Finish(IXLWorksheet sheet, int rows)
    {
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(1, Math.Min(rows + 1, 200));
    }

    // Dữ liệu người dùng luôn ghi dạng văn bản đã vô hiệu hóa công thức (như xuất kiểm kê).
    private static void SetText(IXLCell cell, string? value)
    {
        cell.SetValue(SpreadsheetText.Neutralize(value));
        cell.Style.NumberFormat.Format = "@";
    }
}
