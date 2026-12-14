using ClosedXML.Excel;
using LUMS.Core.Dtos;
using LUMS.Core.Enums;
using LUMS.Infrastructure.Services;

namespace LUMS.Tests;

/// <summary>FR-02-05: nội dung tệp Excel kiểm kê và chống formula injection (Chuyên đề 5).</summary>
public class BookInventoryExcelExporterTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 9, 0, 0);

    private static BookSummaryDto Book(int id, string title = "Giải tích", string author = "Nguyễn Văn A") =>
        new(id, title, author, "Toán", "A1", null, 2, 5, AvailabilityLevel.Low, "9786040000011");

    private static IXLWorksheet Open(ExportFile file) =>
        new XLWorkbook(new MemoryStream(file.Content)).Worksheet(1);

    [Fact]
    public void Export_WritesHeaderAndOneRowPerBook()
    {
        var file = new BookInventoryExcelExporter().Export(new[] { Book(1), Book(2, "Đại số") }, Now);

        var sheet = Open(file);
        Assert.Equal("Tên sách", sheet.Cell(1, 2).GetString());
        Assert.Equal(3, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal("Đại số", sheet.Cell(3, 2).GetString());
        Assert.Equal(5, sheet.Cell(2, 7).GetValue<int>());
        Assert.Equal(2, sheet.Cell(2, 8).GetValue<int>());
        Assert.Equal("Sắp hết", sheet.Cell(2, 9).GetString());
    }

    [Fact]
    public void Export_UsesSafeFileNameAndXlsxContentType()
    {
        var file = new BookInventoryExcelExporter().Export(new[] { Book(1) }, Now);

        Assert.Equal("DanhSachSach_2026-12-14.xlsx", file.FileName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.ContentType);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://evil\",\"x\")")]
    [InlineData("+1+1")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1:A2)")]
    public void Export_NeutralizesFormulaInjectionInEveryTextColumn(string payload)
    {
        var file = new BookInventoryExcelExporter().Export(new[] { Book(1, title: payload, author: payload) }, Now);

        var sheet = Open(file);
        foreach (var column in new[] { 2, 3 })
        {
            var cell = sheet.Cell(2, column);
            Assert.False(cell.HasFormula);
            Assert.Equal(XLDataType.Text, cell.DataType);
            // Dấu nháy đầu chuỗi được ClosedXML chuyển thành "quote prefix" của Excel: ô hiển thị nguyên văn, không tính công thức.
            Assert.Equal(payload, cell.GetString());
            Assert.True(cell.Style.IncludeQuotePrefix);
        }
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("Giải tích", "Giải tích")]
    [InlineData("1984", "1984")]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("\t=1+1", "'\t=1+1")]
    public void Neutralize_PrefixesOnlyDangerousStarts(string? input, string expected) =>
        Assert.Equal(expected, SpreadsheetText.Neutralize(input));
}
