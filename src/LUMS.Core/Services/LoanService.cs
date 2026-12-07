using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

public class LoanService : ILoanService
{
    private readonly ILoanRepository _loans;
    private readonly IReservationRepository _reservations;
    private readonly IPolicyRepository _policies;
    private readonly ISystemLogRepository _logs;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAccountRepository _accounts;
    private readonly IBookRepository _books;
    private readonly IFineRepository _fines;

    public LoanService(
        ILoanRepository loans,
        IReservationRepository reservations,
        IPolicyRepository policies,
        ISystemLogRepository logs,
        IUnitOfWork uow,
        IClock clock,
        IAccountRepository accounts,
        IBookRepository books,
        IFineRepository fines)
    {
        _loans = loans;
        _reservations = reservations;
        _policies = policies;
        _logs = logs;
        _uow = uow;
        _clock = clock;
        _accounts = accounts;
        _books = books;
        _fines = fines;
    }

    public async Task<IReadOnlyList<LoanDto>> GetActiveLoansAsync(int readerId, CancellationToken ct = default)
    {
        var today = _clock.Today;
        var loans = await _loans.GetActiveByReaderAsync(readerId, ct);
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;

        var bookIds = loans.Select(l => l.Copy.BookTitleId).Distinct().ToList();
        var reserved = (await _reservations.GetBookIdsWithPendingReservationsAsync(bookIds, readerId, ct)).ToHashSet();

        return loans
            .Select(l =>
            {
                var overdueDays = l.GetOverdueDays(today);
                return new LoanDto(
                    l.Id,
                    l.CopyId,
                    l.Copy.BookTitle.Title,
                    DateOnly.FromDateTime(l.BorrowedAt),
                    l.DueDate,
                    l.RenewalCount,
                    overdueDays > 0,
                    overdueDays * policy.FinePerDay,
                    l.GetRenewBlockedReason(today, reserved.Contains(l.Copy.BookTitleId)));
            })
            .ToList();
    }

    public async Task<RenewLoanResult> RenewAsync(int loanId, int readerId, CancellationToken ct = default)
    {
        var loan = await _loans.GetByIdWithCopyAsync(loanId, ct)
                   ?? throw new NotFoundException("Không tìm thấy khoản mượn.");

        if (loan.ReaderId != readerId)
        {
            throw new ForbiddenException("Đây không phải khoản mượn của bạn.");
        }

        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        var pending = (await _reservations.GetBookIdsWithPendingReservationsAsync(
            new[] { loan.Copy.BookTitleId }, readerId, ct)).Count > 0;

        loan.Renew(_clock.Today, policy.MaxLoanDays, pending);

        await _logs.AddAsync(new SystemLog
        {
            AccountId = readerId,
            Action = $"Gia hạn sách {loan.CopyId} đến {loan.DueDate:dd/MM/yyyy}",
            RelatedObject = $"Loan:{loan.Id}",
            Timestamp = _clock.Now
        }, ct);

        await _uow.SaveChangesAsync(ct);

        return new RenewLoanResult(loan.Id, loan.DueDate, loan.RenewalCount);
    }

    public async Task<CirculationReaderDto> GetCirculationReaderAsync(string readerCode, CancellationToken ct = default)
    {
        var reader = await FindReaderAsync(readerCode, ct);
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        return await BuildReaderDtoAsync(reader, policy, ct);
    }

    public async Task<CheckOutResult> CheckOutAsync(
        string readerCode, string copyId, int librarianId, CancellationToken ct = default)
    {
        var normalizedCopyId = copyId?.Trim() ?? string.Empty;
        if (normalizedCopyId.Length == 0)
        {
            throw new DomainException("Vui lòng quét hoặc nhập mã bản sao.");
        }

        // 1. Độc giả: tồn tại, đang hoạt động, chưa mượn đủ, không nợ phạt.
        var reader = await FindReaderAsync(readerCode, ct);
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        var readerInfo = await BuildReaderDtoAsync(reader, policy, ct);
        if (readerInfo.BlockedReason is not null)
        {
            throw new DomainException(readerInfo.BlockedReason);
        }

        // 2. Bản sao: phải "Sẵn sàng", hoặc "Đang giữ chỗ" cho chính Độc giả này.
        var copy = await _books.GetCopyForUpdateAsync(normalizedCopyId, ct)
                   ?? throw new NotFoundException($"Không tìm thấy bản sao có mã \"{normalizedCopyId}\".");

        Reservation? pickup = null;
        switch (copy.Status)
        {
            case CopyStatus.SanSang:
                break;
            case CopyStatus.DangGiuCho:
                pickup = await _reservations.GetReadyForPickupAsync(reader.Id, copy.BookTitleId, ct)
                         ?? throw new DomainException($"Bản sao {copy.Id} đang được giữ chỗ cho Độc giả khác.");
                break;
            case CopyStatus.DangDuocMuon:
                throw new DomainException($"Bản sao {copy.Id} đang được mượn, chưa được trả.");
            case CopyStatus.Hong:
                throw new DomainException($"Bản sao {copy.Id} đang ở trạng thái hỏng, không thể cho mượn.");
            case CopyStatus.Mat:
                throw new DomainException($"Bản sao {copy.Id} đã được báo mất, không thể cho mượn.");
            default:
                throw new DomainException($"Bản sao {copy.Id} không sẵn sàng để cho mượn.");
        }

        // 3. Ghi nhận: tạo khoản mượn, cập nhật bản sao (+ đặt trước), ghi nhật ký — lưu 1 lần (một giao dịch, NFR-04).
        var loan = new Loan
        {
            CopyId = copy.Id,
            Copy = copy,
            ReaderId = reader.Id,
            LibrarianId = librarianId,
            BorrowedAt = _clock.Now,
            DueDate = _clock.Today.AddDays(policy.MaxLoanDays),
            RenewalCount = 0,
            Status = LoanStatus.DangMuon
        };
        await _loans.AddAsync(loan, ct);

        copy.Status = CopyStatus.DangDuocMuon;
        if (pickup is not null)
        {
            pickup.Status = ReservationStatus.DaHoanTat;
        }

        await _logs.AddAsync(new SystemLog
        {
            AccountId = librarianId,
            Action = $"Cho Độc giả {reader.Code} mượn sách {copy.Id}, hạn trả {loan.DueDate:dd/MM/yyyy}",
            RelatedObject = $"Copy:{copy.Id}",
            Timestamp = _clock.Now
        }, ct);

        await _uow.SaveChangesAsync(ct);

        return new CheckOutResult(
            loan.Id,
            copy.Id,
            copy.BookTitle?.Title ?? string.Empty,
            loan.DueDate,
            readerInfo with { ActiveLoanCount = readerInfo.ActiveLoanCount + 1 });
    }

    public Task<CheckInResult> CheckInAsync(string copyId, int librarianId, CancellationToken ct = default)
    {
        // FR-02-02 (Hảo): dùng _loans.GetOpenByCopyAsync(copyId) → loan.Status = DaTra, ReturnedDate = hôm nay;
        // bản sao → DangGiuCho nếu có người đặt trước, ngược lại SanSang; trễ hạn → _fines.AddAsync(Fine TreHan,
        // Amount = số ngày trễ × FinePerDay); ghi SystemLog; _uow.SaveChangesAsync đúng 1 lần.
        throw new NotImplementedException("Chức năng trả sách (FR-02-02) đang được phát triển.");
    }

    /// <summary>Tìm tài khoản Độc giả theo mã thẻ / email; không có hoặc không phải Độc giả → NotFound.</summary>
    private async Task<Account> FindReaderAsync(string readerCode, CancellationToken ct)
    {
        var code = readerCode?.Trim() ?? string.Empty;
        if (code.Length == 0)
        {
            throw new DomainException("Vui lòng quét hoặc nhập mã thẻ Độc giả.");
        }

        var reader = await _accounts.GetByLoginAsync(code, ct);
        if (reader is null || reader.Role != Role.DocGia)
        {
            throw new NotFoundException($"Không tìm thấy Độc giả có mã thẻ \"{code}\".");
        }

        return reader;
    }

    private async Task<CirculationReaderDto> BuildReaderDtoAsync(
        Account reader, PolicyConfiguration policy, CancellationToken ct)
    {
        var active = await _loans.CountActiveByReaderAsync(reader.Id, ct);
        var unpaid = await _fines.SumUnpaidByReaderAsync(reader.Id, ct);

        string? blocked = reader.Status switch
        {
            AccountStatus.Khoa => "Tài khoản Độc giả đang bị khóa, không thể mượn sách.",
            AccountStatus.ChoXacNhan => "Tài khoản Độc giả chưa được xác nhận, không thể mượn sách.",
            _ when active >= policy.MaxBooksPerReader =>
                $"Độc giả đã mượn tối đa {policy.MaxBooksPerReader} cuốn (đang mượn {active}).",
            _ when unpaid > 0 =>
                $"Độc giả còn khoản phạt chưa thanh toán: {FormatMoney(unpaid)}. Vui lòng thanh toán trước khi mượn.",
            _ => null
        };

        return new CirculationReaderDto(
            reader.Id, reader.Code, reader.FullName, reader.Email, reader.ReaderType, reader.Status,
            active, policy.MaxBooksPerReader, unpaid, blocked);
    }

    /// <summary>Định dạng tiền kiểu Việt Nam (12.000đ), không phụ thuộc culture của máy chủ.</summary>
    private static string FormatMoney(decimal amount) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:N0}", amount).Replace(',', '.') + "đ";
}
