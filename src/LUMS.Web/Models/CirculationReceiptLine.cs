using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

public record CirculationReceiptLine(
    int LoanId,
    string CopyId,
    string BookTitle,
    string ReaderName,
    string ReaderCode,
    CirculationItemType Type,
    DateOnly Date,
    decimal Fine);
