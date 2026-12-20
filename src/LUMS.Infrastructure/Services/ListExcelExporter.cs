using ClosedXML.Excel;
using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Services;

namespace LUMS.Infrastructure.Services;

/// <summary>Xuất các danh sách (lịch sử mượn, khoản quá hạn, nhật ký hệ thống) ra .xlsx bằng ClosedXML.</summary>
public class ListExcelExporter : IListExporter
{
    public ExportFile ExportLoanHistory(IReadOnlyList<LoanHistoryItemDto> items, DateTime generatedAt)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Lịch sử mượn");
        Header(sheet, "Mã bản sao", "Tên sách", "Ngày mượn", "Hạn trả", "Ngày trả", "Số ngày trễ", "Trạng thái");
        for (var i = 0; i < items.Count; i++)
        {
            var l = items[i];
            var row = i + 2;
            SetText(sheet.Cell(row, 1), l.CopyId);
            SetText(sheet.Cell(row, 2), l.BookTitle);
            SetDate(sheet.Cell(row, 3), l.BorrowedAt.ToString("dd/MM/yyyy HH:mm"));
            SetDate(sheet.Cell(row, 4), l.DueDate.ToString("dd/MM/yyyy"));
            SetDate(sheet.Cell(row, 5), l.ReturnedDate?.ToString("dd/MM/yyyy") ?? "");
            sheet.Cell(row, 6).Value = l.OverdueDays;
            SetText(sheet.Cell(row, 7), StatusName(l.Status));
        }

        Finish(sheet, items.Count);
        return Save(workbook, $"LichSuMuon_{generatedAt:yyyyMMdd_HHmm}.xlsx");
    }

    public ExportFile ExportOverdueLoans(IReadOnlyList<LoanListItemDto> items, DateOnly today)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Khoản quá hạn");
        Header(sheet, "Mã thẻ", "Độc giả", "Mã bản sao", "Tên sách", "Ngày mượn", "Hạn trả", "Số ngày trễ");
        for (var i = 0; i < items.Count; i++)
        {
            var l = items[i];
            var row = i + 2;
            SetText(sheet.Cell(row, 1), l.ReaderCode);
            SetText(sheet.Cell(row, 2), l.ReaderName);
            SetText(sheet.Cell(row, 3), l.CopyId);
            SetText(sheet.Cell(row, 4), l.BookTitle);
            SetDate(sheet.Cell(row, 5), l.BorrowedAt.ToString("dd/MM/yyyy"));
            SetDate(sheet.Cell(row, 6), l.DueDate.ToString("dd/MM/yyyy"));
            sheet.Cell(row, 7).Value = l.OverdueDays;
        }

        Finish(sheet, items.Count);
        return Save(workbook, $"QuaHan_{today:yyyy-MM-dd}.xlsx");
    }

    public ExportFile ExportSystemLog(IReadOnlyList<SystemLogDto> items, DateTime generatedAt)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Nhật ký hệ thống");
        Header(sheet, "Thời gian", "Tài khoản", "Vai trò", "Hành động");
        for (var i = 0; i < items.Count; i++)
        {
            var l = items[i];
            var row = i + 2;
            SetDate(sheet.Cell(row, 1), l.Timestamp.ToString("dd/MM/yyyy HH:mm:ss"));
            SetText(sheet.Cell(row, 2), l.AccountName);
            SetText(sheet.Cell(row, 3), l.AccountRole.ToString());
            SetText(sheet.Cell(row, 4), l.Action);
        }

        Finish(sheet, items.Count);
        return Save(workbook, $"NhatKy_{generatedAt:yyyyMMdd_HHmm}.xlsx");
    }

    private static string StatusName(LUMS.Core.Enums.LoanStatus status) => status switch
    {
        LUMS.Core.Enums.LoanStatus.DaTra => "Đã trả",
        LUMS.Core.Enums.LoanStatus.QuaHan => "Quá hạn",
        _ => "Đang mượn"
    };

    private static ExportFile Save(XLWorkbook workbook, string name)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new ExportFile(stream.ToArray(), name, BookInventoryExcelExporter.ContentType);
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

    // Ngày giờ ghi dạng văn bản đã định dạng sẵn dd/MM/yyyy để Excel không tự đổi theo vùng.
    private static void SetDate(IXLCell cell, string value)
    {
        cell.SetValue(value);
        cell.Style.NumberFormat.Format = "@";
    }
}
