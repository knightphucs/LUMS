using System.Security.Claims;
using System.Text.Json;
using LUMS.Core.Dtos;
using LUMS.Web.Models;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace LUMS.Web.Presentation;

internal static class CirculationReceiptStore
{
    private const string Key = "CirculationReceipt";
    public const string MissingMessage = "Không có biên lai giao dịch để xuất. Hãy xác nhận giao dịch trước khi in.";

    public static CirculationReceipt Save(ITempDataDictionary tempData, CirculationResultDto result, ClaimsPrincipal user)
    {
        var lines = result.CheckIns.Select(i => new CirculationReceiptLine(i.LoanId, i.CopyId, i.BookTitle,
            i.ReaderName, i.ReaderCode, CirculationItemType.Tra, i.ReturnedDate, i.FineAmount))
            .Concat(result.CheckOuts.Select(o => new CirculationReceiptLine(o.LoanId, o.CopyId, o.BookTitle,
                o.Reader.FullName, o.Reader.Code, CirculationItemType.Muon, o.DueDate, 0m)))
            .ToList();
        var receipt = new CirculationReceipt(Guid.NewGuid(), user.GetAccountId(), DateTime.Now, user.GetFullName(), lines);
        tempData[Key] = JsonSerializer.Serialize(receipt);
        return receipt;
    }

    public static CirculationReceipt? Find(ITempDataDictionary tempData, Guid? id, int librarianId)
    {
        if (id is null || tempData.Peek(Key) is not string json)
        {
            return null;
        }

        var receipt = JsonSerializer.Deserialize<CirculationReceipt>(json);
        return receipt?.Id == id && receipt.LibrarianId == librarianId && receipt.Lines.Count > 0 ? receipt : null;
    }
}
