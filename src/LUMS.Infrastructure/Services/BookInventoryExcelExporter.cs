using ClosedXML.Excel;
using LUMS.Core.Dtos;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Common;

namespace LUMS.Infrastructure.Services;

/// <summary>FR-02-05: tạo tệp .xlsx kiểm kê kho sách bằng ClosedXML (thư viện đã chọn ở Chuyên đề 5, giấy phép MIT).</summary>
public class BookInventoryExcelExporter : IBookInventoryExporter
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static readonly string[] Headers =
    {
        "Mã đầu sách", "Tên sách", "Tác giả", "Thể loại", "Mã ISBN", "Vị trí kệ",
        "Tổng bản sao", "Bản sao sẵn sàng", "Tình trạng"
    };

    public ExportFile Export(IReadOnlyList<BookSummaryDto> books, DateTime generatedAt)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Kiểm kê kho sách");

        for (var c = 0; c < Headers.Length; c++)
        {
            sheet.Cell(1, c + 1).Value = Headers[c];
        }

        var header = sheet.Range(1, 1, 1, Headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.LightGray;

        for (var i = 0; i < books.Count; i++)
        {
            var b = books[i];
            var row = i + 2;
            sheet.Cell(row, 1).Value = b.Id;
            SetText(sheet.Cell(row, 2), b.Title);
            SetText(sheet.Cell(row, 3), b.Author);
            SetText(sheet.Cell(row, 4), b.Category);
            SetText(sheet.Cell(row, 5), b.Isbn);
            SetText(sheet.Cell(row, 6), b.Shelf);
            sheet.Cell(row, 7).Value = b.TotalCopies;
            sheet.Cell(row, 8).Value = b.AvailableCopies;
            sheet.Cell(row, 9).Value = AvailabilityName(b.Availability);
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(1, Math.Min(books.Count + 1, 200));

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new ExportFile(stream.ToArray(), $"DanhSachSach_{generatedAt:yyyy-MM-dd}.xlsx", ContentType);
    }

    // Luôn ghi dạng văn bản đã vô hiệu hóa công thức: không dùng Value=string vì thư viện có thể diễn giải chuỗi bắt đầu bằng "=".
    private static void SetText(IXLCell cell, string? value)
    {
        cell.SetValue(SpreadsheetText.Neutralize(value));
        cell.Style.NumberFormat.Format = "@";
    }

    private static string AvailabilityName(AvailabilityLevel level) => level switch
    {
        AvailabilityLevel.Available => "Còn sách",
        AvailabilityLevel.Low => "Sắp hết",
        _ => "Hết sách"
    };
}
