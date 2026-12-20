using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>
/// Xử lý phạt và sách Hỏng/Mất (UC-02-04 / FR-02-04, Wireframe 07). Chỉ ghi nhận cho bản sao đang được mượn để phiếu
/// phạt luôn gắn với người mượn; phí mặc định lấy từ Quy định (PhiSachHong / PhiMatSach), Thủ thư được chỉnh.
/// </summary>
public class FineService : IFineService
{
    /// <summary>Số phiếu tối đa hiển thị trong danh sách thu phạt.</summary>
    public const int ListLimit = 100;

    private readonly IFineRepository _fines;
    private readonly ILoanRepository _loans;
    private readonly IBookRepository _books;
    private readonly IPolicyRepository _policies;
    private readonly ISystemLogRepository _logs;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly INotificationRepository _notifications;
    private readonly IAccountRepository _accounts;

    public FineService(
        IFineRepository fines,
        ILoanRepository loans,
        IBookRepository books,
        IPolicyRepository policies,
        ISystemLogRepository logs,
        IUnitOfWork uow,
        IClock clock,
        INotificationRepository notifications,
        IAccountRepository accounts)
    {
        _notifications = notifications;
        _accounts = accounts;
        _fines = fines;
        _loans = loans;
        _books = books;
        _policies = policies;
        _logs = logs;
        _uow = uow;
        _clock = clock;
    }

    public async Task<IncidentPreviewDto> GetIncidentPreviewAsync(string copyId, CancellationToken ct = default)
    {
        var (loan, policy) = await FindOpenLoanAsync(copyId, ct);
        return ToPreview(loan, policy);
    }

    public async Task<IncidentResultDto> RecordIncidentAsync(
        RecordIncidentRequest request, int librarianId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Type is not (FineType.Hong or FineType.Mat))
        {
            throw new DomainException("Loại sự cố phải là \"Hỏng\" hoặc \"Mất\".");
        }

        if (request.Amount <= 0 || request.Amount > PolicyConfiguration.MaxIncidentFee)
        {
            throw new DomainException("Số tiền phạt phải lớn hơn 0 và không vượt quá 10.000.000đ.");
        }

        if (request.Amount != decimal.Truncate(request.Amount))
        {
            throw new DomainException("Số tiền phạt phải là số nguyên (đồng).");
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > RecordIncidentRequest.NoteMaxLength })
        {
            throw new DomainException($"Ghi chú tối đa {RecordIncidentRequest.NoteMaxLength} ký tự.");
        }

        var (loan, policy) = await FindOpenLoanAsync(request.CopyId, ct);
        var preview = ToPreview(loan, policy);
        var today = _clock.Today;
        var now = _clock.Now;

        // Đóng khoản mượn: sách hỏng được nộp lại / sách mất được báo — Độc giả không còn giữ bản sao này.
        loan.Status = LoanStatus.DaTra;
        loan.ReturnedDate = today;
        loan.Copy.Status = request.Type == FineType.Mat ? CopyStatus.Mat : CopyStatus.Hong;

        var fine = new Fine
        {
            LoanId = loan.Id,
            CopyId = loan.CopyId,
            ReaderId = loan.ReaderId,
            LibrarianId = librarianId,
            Type = request.Type,
            Amount = request.Amount,
            Note = note,
            HandledAt = now,
            PaymentStatus = PaymentStatus.ChuaThanhToan
        };
        await _fines.AddAsync(fine, ct);

        if (preview.OverdueDays > 0)
        {
            await _fines.AddAsync(new Fine
            {
                LoanId = loan.Id,
                CopyId = loan.CopyId,
                ReaderId = loan.ReaderId,
                LibrarianId = librarianId,
                Type = FineType.TreHan,
                Amount = preview.OverdueFine,
                Note = $"Trễ hạn {preview.OverdueDays} ngày trước khi ghi nhận {TypeName(request.Type).ToLowerInvariant()}.",
                HandledAt = now,
                PaymentStatus = PaymentStatus.ChuaThanhToan
            }, ct);
        }

        var totalFine = request.Amount + (preview.OverdueDays > 0 ? preview.OverdueFine : 0m);
        await _notifications.AddAsync(NotificationFactory.Create(
            loan.ReaderId, NotificationType.PhieuPhat,
            $"Bạn có phiếu phạt sách {TypeName(request.Type).ToLowerInvariant()} \"{preview.BookTitle}\": {FormatMoney(totalFine)}. Vui lòng thanh toán tại quầy.",
            NotificationFactory.LoansUrl, now), ct);

        await NotificationFactory.AddForRolesAsync(
            _accounts, _notifications, NotificationFactory.AdminRoles, NotificationType.SachHongMat,
            $"Ghi nhận sách {TypeName(request.Type).ToLowerInvariant()}: \"{preview.BookTitle}\" ({loan.CopyId}), " +
            $"Độc giả {preview.ReaderName} ({preview.ReaderCode}), phạt {FormatMoney(totalFine)}.",
            "/Staff/Fines", now, excludeAccountId: librarianId, ct: ct);

        var defaultFee = preview.DefaultFee(request.Type);
        var adjusted = request.Amount == defaultFee ? string.Empty : $" (phí mặc định {FormatMoney(defaultFee)})";
        await _logs.AddAsync(new SystemLog
        {
            AccountId = librarianId,
            Action = $"Ghi nhận sách {TypeName(request.Type).ToLowerInvariant()}: bản sao {loan.CopyId}, Độc giả {loan.Reader.Code}, " +
                     $"phạt {FormatMoney(request.Amount)}{adjusted}" +
                     (preview.OverdueDays > 0 ? $", kèm phạt trễ hạn {FormatMoney(preview.OverdueFine)}" : string.Empty),
            RelatedObject = $"Copy:{loan.CopyId}",
            Timestamp = now
        }, ct);

        await _uow.SaveChangesAsync(ct);

        return new IncidentResultDto(
            fine.Id, loan.CopyId, preview.BookTitle, preview.ReaderCode, preview.ReaderName,
            request.Type, request.Amount, preview.OverdueDays > 0 ? preview.OverdueFine : 0m, loan.Copy.Status);
    }

    public async Task<IReadOnlyList<FineDto>> GetFinesAsync(
        string? readerCode, bool unpaidOnly, CancellationToken ct = default)
    {
        var items = await _fines.SearchAsync(readerCode, unpaidOnly, ListLimit, ct);
        return items.Select(ToDto).ToList();
    }

    public async Task<FineDto> GetPaidFineAsync(int id, CancellationToken ct = default)
    {
        var fine = await _fines.GetByIdWithDetailsAsync(id, ct)
                   ?? throw new NotFoundException("Không tìm thấy phiếu phạt để xuất biên lai.");
        if (fine.PaymentStatus != PaymentStatus.DaThanhToan)
        {
            throw new DomainException("Phiếu phạt chưa thanh toán nên chưa có biên lai để xuất.");
        }

        return ToDto(fine);
    }

    private static FineDto ToDto(Fine f) => new(
        f.Id, f.Reader.Code, f.Reader.FullName, f.Type, f.Amount, f.CopyId, f.Copy?.BookTitle?.Title,
        f.Note, f.HandledAt, f.PaymentStatus, f.PaidAt);

    public async Task MarkPaidAsync(int fineId, int librarianId, CancellationToken ct = default)
    {
        var fine = await _fines.GetForUpdateAsync(fineId, ct)
                   ?? throw new NotFoundException("Không tìm thấy phiếu phạt.");

        if (fine.PaymentStatus == PaymentStatus.DaThanhToan)
        {
            throw new DomainException($"Phiếu phạt #{fine.Id} đã được thanh toán trước đó.");
        }

        var now = _clock.Now;
        fine.PaymentStatus = PaymentStatus.DaThanhToan;
        fine.PaidAt = now;

        await _logs.AddAsync(new SystemLog
        {
            AccountId = librarianId,
            Action = $"Thu tiền phạt phiếu #{fine.Id} ({TypeName(fine.Type)}), Độc giả {fine.Reader.Code}, {FormatMoney(fine.Amount)}",
            RelatedObject = $"Fine:{fine.Id}",
            Timestamp = now
        }, ct);
        await _notifications.AddAsync(NotificationFactory.Create(
            fine.ReaderId, NotificationType.DaThanhToan,
            $"Đã ghi nhận bạn thanh toán phiếu phạt #{fine.Id} ({FormatMoney(fine.Amount)}).",
            null, now), ct);

        await _uow.SaveChangesAsync(ct);
    }

    /// <summary>Khoản mượn đang mở của bản sao (CÓ tracking, kèm Copy → BookTitle và Reader) cùng Quy định hiện hành.</summary>
    private async Task<(Loan Loan, PolicyConfiguration Policy)> FindOpenLoanAsync(string copyId, CancellationToken ct)
    {
        var code = copyId?.Trim() ?? string.Empty;
        if (code.Length == 0)
        {
            throw new DomainException("Vui lòng quét hoặc nhập mã bản sao.");
        }

        var loan = await _loans.GetOpenByCopyAsync(code, ct);
        if (loan is null)
        {
            var copy = await _books.GetCopyForUpdateAsync(code, ct)
                       ?? throw new NotFoundException($"Không tìm thấy bản sao có mã \"{code}\".");
            throw new DomainException(
                $"Bản sao {copy.Id} không có ai đang mượn (trạng thái hiện tại: {CopyStatusName(copy.Status)}). " +
                "Chỉ ghi nhận Hỏng/Mất cho bản sao đang được mượn để lập phiếu phạt cho người mượn.");
        }

        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        return (loan, policy);
    }

    private IncidentPreviewDto ToPreview(Loan loan, PolicyConfiguration policy)
    {
        var overdueDays = loan.GetOverdueDays(_clock.Today);
        return new IncidentPreviewDto(
            loan.CopyId,
            loan.Copy.BookTitle?.Title ?? string.Empty,
            loan.Id,
            loan.Reader.Code,
            loan.Reader.FullName,
            loan.DueDate,
            overdueDays,
            overdueDays * policy.FinePerDay,
            policy.DamageFee,
            policy.LossFee);
    }

    private static string TypeName(FineType type) => type switch
    {
        FineType.Hong => "Hỏng",
        FineType.Mat => "Mất",
        _ => "Trễ hạn"
    };

    private static string CopyStatusName(CopyStatus status) => status switch
    {
        CopyStatus.SanSang => "Sẵn sàng",
        CopyStatus.DangGiuCho => "Đang giữ chỗ",
        CopyStatus.Hong => "Hỏng",
        CopyStatus.Mat => "Mất",
        _ => "Đang được mượn"
    };

    /// <summary>Định dạng tiền kiểu Việt Nam (12.000đ), không phụ thuộc culture của máy chủ.</summary>
    private static string FormatMoney(decimal amount) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:N0}", amount).Replace(',', '.') + "đ";
}
