namespace LUMS.Web.Models;

public record CirculationReceipt(
    Guid Id,
    int LibrarianId,
    DateTime Time,
    string Librarian,
    IReadOnlyList<CirculationReceiptLine> Lines);
