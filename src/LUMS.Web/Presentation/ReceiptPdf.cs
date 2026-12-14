using LUMS.Core.Dtos;
using LUMS.Web.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LUMS.Web.Presentation;

internal static class ReceiptPdf
{
    public const string ContentType = "application/pdf";

    public static string FileName(CirculationReceipt receipt) => $"bien-lai-muon-tra-{receipt.Time:yyyyMMdd-HHmmss}.pdf";
    public static string FileName(FineDto fine) => $"bien-lai-phat-{fine.Id}.pdf";

    public static byte[] Render(CirculationReceipt receipt) => Render("BIÊN LAI MƯỢN / TRẢ SÁCH", column =>
    {
        Fact(column, "Thời điểm giao dịch", DisplayText.DateTimeText(receipt.Time));
        Fact(column, "Thủ thư", receipt.Librarian);

        column.Item().PaddingTop(10).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(2);
                columns.RelativeColumn(3);
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.3f);
            });

            table.Header(header =>
            {
                foreach (var label in new[] { "Giao dịch", "Sách / bản sao", "Độc giả", "Phạt phát sinh" })
                {
                    header.Cell().Background(Colors.Grey.Lighten3).Padding(7).Text(label).Bold();
                }
            });

            foreach (var line in receipt.Lines)
            {
                var returned = line.Type == CirculationItemType.Tra;
                var action = returned ? "Trả sách" : "Mượn sách";
                var dateLabel = returned ? "Ngày trả" : "Hạn trả";
                table.Cell().Element(Cell).Text($"{action} #{line.LoanId}\n{dateLabel} {DisplayText.Date(line.Date)}");
                table.Cell().Element(Cell).Text($"{line.BookTitle}\n{line.CopyId}");
                table.Cell().Element(Cell).Text($"{line.ReaderName}\n{line.ReaderCode}");
                table.Cell().Element(Cell).AlignRight().Text(line.Fine > 0 ? DisplayText.Money(line.Fine) : "-");
            }
        });
    });

    public static byte[] Render(FineDto fine) => Render("BIÊN LAI THU TIỀN PHẠT", column =>
    {
        Fact(column, "Số phiếu", $"#{fine.Id}");
        Fact(column, "Độc giả", $"{fine.ReaderName} ({fine.ReaderCode})");
        Fact(column, "Loại phạt", DisplayText.FineTypeName(fine.Type));
        if (fine.CopyId is not null)
        {
            Fact(column, "Sách / bản sao", fine.BookTitle is null ? fine.CopyId : $"{fine.BookTitle} ({fine.CopyId})");
        }

        Fact(column, "Ngày lập phiếu", DisplayText.DateTimeText(fine.HandledAt));
        Fact(column, "Ngày thanh toán", fine.PaidAt is { } paid ? DisplayText.DateTimeText(paid) : "Không có dữ liệu");
        if (!string.IsNullOrWhiteSpace(fine.Note))
        {
            Fact(column, "Ghi chú", fine.Note);
        }

        column.Item().PaddingTop(10).Background(Colors.Grey.Lighten3).Padding(10)
            .Text($"Số tiền đã thu: {DisplayText.Money(fine.Amount)}").Bold();
    });

    private static byte[] Render(string title, Action<ColumnDescriptor> content) =>
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(11));
            page.Header().PaddingBottom(16).BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Column(header =>
            {
                header.Spacing(6);
                header.Item().Text("THƯ VIỆN ĐẠI HỌC").FontSize(10).SemiBold();
                header.Item().Text(title).FontSize(20).Bold();
            });
            page.Content().PaddingTop(14).Column(column =>
            {
                column.Spacing(6);
                content(column);
            });
            page.Footer().PaddingTop(10).AlignRight().Text(text =>
            {
                text.Span("Trang ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        })).GeneratePdf();

    private static IContainer Cell(IContainer cell) =>
        cell.BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(7);

    private static void Fact(ColumnDescriptor column, string label, string value) =>
        column.Item().Row(row =>
        {
            row.ConstantItem(125).Text(label).SemiBold();
            row.RelativeItem().Text(value);
        });
}
