using LUMS.Core.Dtos;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>Bảng việc cần làm hôm nay của Thủ thư: chỉ đọc, gom từ khoản mượn, đặt trước và phiếu phạt hiện có.</summary>
public class StaffTaskService : IStaffTaskService
{
    public const int PreviewRows = 8;
    private const int ReservationScanLimit = 500;
    private const int FineScanLimit = 500;

    private readonly ILoanService _loans;
    private readonly IReservationRepository _reservations;
    private readonly IFineRepository _fines;
    private readonly IClock _clock;

    public StaffTaskService(ILoanService loans, IReservationRepository reservations, IFineRepository fines, IClock clock)
    {
        _loans = loans;
        _reservations = reservations;
        _fines = fines;
        _clock = clock;
    }

    public async Task<StaffTasksDto> GetAsync(CancellationToken ct = default)
    {
        var today = _clock.Today;

        var overdue = await _loans.SearchLoansAsync(
            new LoanListCriteria { Status = LoanListStatus.QuaHan, PageSize = PreviewRows }, ct);
        var overdueItems = overdue.Items
            .Select(l => new TaskOverdueItemDto(l.ReaderCode, l.ReaderName, l.BookTitle, l.CopyId, l.OverdueDays))
            .ToList();

        var active = await _reservations.SearchAsync(null, true, ReservationScanLimit, ct);
        var holds = active
            .Where(r => r.Status == ReservationStatus.SanSangNhanSach && r.HoldUntil is not null)
            .Select(r => new TaskHoldItemDto(
                r.Reader.Code, r.Reader.FullName, r.BookTitle.Title, r.HoldUntil!.Value,
                r.HoldUntil.Value.DayNumber - today.DayNumber))
            .OrderBy(h => h.HoldUntil)
            .ToList();

        var unpaid = (await _fines.SearchAsync(null, true, FineScanLimit, ct))
            .Where(f => f.PaymentStatus == PaymentStatus.ChuaThanhToan)
            .OrderBy(f => f.HandledAt)
            .ToList();

        return new StaffTasksDto(
            today,
            overdue.TotalCount,
            overdueItems,
            holds.Count,
            holds.Count(h => h.DaysLeft < 0),
            holds.Take(PreviewRows).ToList(),
            active.Count(r => r.Status == ReservationStatus.DangCho),
            unpaid.Count,
            unpaid.Sum(f => f.Amount),
            unpaid.Take(PreviewRows)
                .Select(f => new TaskFineItemDto(f.Reader.Code, f.Reader.FullName, f.Amount, f.Type, f.HandledAt))
                .ToList());
    }
}
