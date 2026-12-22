using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

/// <summary>Trang hàng chờ đặt trước của Thủ thư (FR-01-05).</summary>
public class ReservationsViewModel
{
    public string? Keyword { get; init; }

    public string? ReaderCode { get; init; }

    public required ReservationQueueListDto Result { get; init; }
}
