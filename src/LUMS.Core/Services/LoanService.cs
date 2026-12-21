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
    private readonly INotificationRepository _notifications;

    public LoanService(
        ILoanRepository loans,
        IReservationRepository reservations,
        IPolicyRepository policies,
        ISystemLogRepository logs,
        IUnitOfWork uow,
        IClock clock,
        IAccountRepository accounts,
        IBookRepository books,
        IFineRepository fines,
        INotificationRepository notifications)
    {
        _notifications = notifications;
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
                    l.GetRenewBlockedReason(today, reserved.Contains(l.Copy.BookTitleId)),
                    l.Copy.BookTitle.CoverImage);
            })
            .ToList();
    }
    public Task<decimal> GetUnpaidFinesAsync(int readerId, CancellationToken ct = default)
    {
        return _fines.SumUnpaidByReaderAsync(readerId, ct);
    }

    public async Task<PagedResult<LoanHistoryItemDto>> GetHistoryAsync(
        int readerId, int page, int pageSize, CancellationToken ct = default)
    {
        var today = _clock.Today;
        var result = await _loans.GetByReaderAsync(readerId, Math.Max(1, page), Math.Clamp(pageSize, 1, 50), ct);
        var items = result.Items
            .Select(l => new LoanHistoryItemDto(
                l.Id,
                l.CopyId,
                l.Copy.BookTitleId,
                l.Copy.BookTitle.Title,
                l.Copy.BookTitle.CoverImage,
                l.BorrowedAt,
                l.DueDate,
                l.ReturnedDate,
                l.GetOverdueDays(today),
                l.Status))
            .ToList();
        return new PagedResult<LoanHistoryItemDto>(items, result.TotalCount, result.Page, result.PageSize);
    }

    public async Task<PagedResult<LoanListItemDto>> SearchLoansAsync(
        LoanListCriteria criteria, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(criteria.Status))
        {
            throw new DomainException("Trạng thái lọc khoản mượn không hợp lệ.");
        }

        if (criteria.Month is < 1 or > 12)
        {
            throw new DomainException("Tháng lọc phải từ 1 đến 12.");
        }

        var today = _clock.Today;
        var result = await _loans.SearchAsync(
            criteria.Status, criteria.Keyword?.Trim(), criteria.Year, criteria.Month, today,
            Math.Max(1, criteria.Page), Math.Clamp(criteria.PageSize, 1, 100), ct);

        var items = result.Items
            .Select(l => new LoanListItemDto(
                l.Id,
                l.CopyId,
                l.Copy.BookTitle.Title,
                l.Reader.FullName,
                l.Reader.Code,
                l.BorrowedAt,
                l.DueDate,
                l.ReturnedDate,
                l.GetOverdueDays(today),
                l.Status))
            .ToList();
        return new PagedResult<LoanListItemDto>(items, result.TotalCount, result.Page, result.PageSize);
    }

    public async Task<LoanDetailDto> GetLoanDetailAsync(int loanId, CancellationToken ct = default)
    {
        var loan = await _loans.GetDetailAsync(loanId, ct)
                   ?? throw new NotFoundException("Không tìm thấy khoản mượn.");

        var overdueDays = loan.GetOverdueDays(_clock.Today);
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        var book = loan.Copy.BookTitle;
        var fines = (await _fines.GetByLoanAsync(loanId, ct))
            .Select(f => new LoanFineDto(f.Id, f.Type, f.Amount, f.PaymentStatus, f.HandledAt, f.PaidAt, f.Note))
            .ToList();

        return new LoanDetailDto(
            loan.Id, loan.CopyId, loan.Copy.BookTitleId, book.Title, book.Author, book.Isbn, book.CoverImage,
            loan.ReaderId, loan.Reader.FullName, loan.Reader.Code, loan.Reader.Email,
            loan.Librarian?.FullName,
            loan.BorrowedAt, loan.DueDate, loan.ReturnedDate, loan.RenewalCount,
            overdueDays, overdueDays * policy.FinePerDay, loan.Status, fines);
    }

    public async Task<IReadOnlyList<CopyBorrowerDto>> GetBorrowersByBookAsync(int bookTitleId, CancellationToken ct = default)
    {
        var open = await _loans.GetOpenByBookAsync(bookTitleId, ct);
        var today = _clock.Today;
        return open
            .OrderBy(l => l.CopyId)
            .Select(l => new CopyBorrowerDto(l.CopyId, l.Id, l.Reader.FullName, l.Reader.Code, l.DueDate, l.DueDate < today))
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

    // ===================== Quầy Mượn/Trả (FR-02-01 / FR-02-02, Wireframe 04) =====================
    //
    // Thủ thư quét thẻ Độc giả rồi quét nhiều bản sao vào một danh sách chờ. Mỗi bản sao tự được xếp loại:
    // đang có khoản mượn mở → "Trả sách", ngược lại → "Mượn sách". BuildPlanAsync kiểm tra toàn bộ danh sách
    // (dùng chung cho xem trước và xác nhận); ProcessCirculationAsync thực hiện tất cả rồi lưu đúng 1 lần.

    public async Task<CirculationReaderDto> GetCirculationReaderAsync(string readerCode, CancellationToken ct = default)
    {
        var reader = await FindReaderAsync(readerCode, ct);
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        return await BuildReaderDtoAsync(reader, policy, ct);
    }

    public async Task<CirculationPreviewDto> PreviewCirculationAsync(
        string? readerCode, IReadOnlyList<string> copyIds, CancellationToken ct = default)
    {
        var plan = await BuildPlanAsync(readerCode, copyIds, requireReader: false, ct);
        return new CirculationPreviewDto(plan.ReaderInfo, plan.Items.Select(ToDto).ToList());
    }

    public async Task<CirculationResultDto> ProcessCirculationAsync(
        string? readerCode, IReadOnlyList<string> copyIds, int librarianId, CancellationToken ct = default)
    {
        var plan = await BuildPlanAsync(readerCode, copyIds, requireReader: false, ct);
        if (plan.Items.Count == 0)
        {
            throw new DomainException("Chưa quét bản sao nào.");
        }

        var blocked = plan.Items.FirstOrDefault(i => i.Problem is not null);
        if (blocked is not null)
        {
            throw new DomainException(blocked.Problem!);
        }

        return await ExecutePlanAsync(plan, librarianId, ct);
    }

    public async Task<CheckOutResult> CheckOutAsync(
        string readerCode, string copyId, int librarianId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(copyId))
        {
            throw new DomainException("Vui lòng quét hoặc nhập mã bản sao.");
        }

        var plan = await BuildPlanAsync(readerCode, new[] { copyId }, requireReader: true, ct);
        var item = plan.Items.Single();
        if (item.NotFound)
        {
            throw new NotFoundException(item.Problem!);
        }

        if (item.Type == CirculationItemType.Tra)
        {
            throw new DomainException($"Bản sao {item.CopyId} đang được mượn, chưa được trả.");
        }

        if (item.Problem is not null)
        {
            throw new DomainException(item.Problem);
        }

        var result = await ExecutePlanAsync(plan, librarianId, ct);
        return result.CheckOuts.Single();
    }

    public async Task<CheckInResult> CheckInAsync(string copyId, int librarianId, CancellationToken ct = default)
    {
        var code = copyId?.Trim() ?? string.Empty;
        if (code.Length == 0)
        {
            throw new DomainException("Vui lòng quét hoặc nhập mã bản sao.");
        }

        var loan = await _loans.GetOpenByCopyAsync(code, ct)
                   ?? throw new NotFoundException($"Bản sao \"{code}\" không có khoản mượn nào đang mở.");
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;

        var result = await CheckInCoreAsync(loan, policy, librarianId, ct);
        await _uow.SaveChangesAsync(ct);
        return result;
    }

    public async Task<CirculationStatsDto> GetCirculationStatsAsync(CancellationToken ct = default)
    {
        var today = _clock.Today;
        var start = today.ToDateTime(TimeOnly.MinValue);
        return new CirculationStatsDto(
            await _loans.CountTransactionsOnAsync(today, ct),
            await _loans.CountOverdueAsync(today, ct),
            await _fines.SumCollectedAsync(start, start.AddDays(1), ct));
    }

    /// <summary>
    /// FR-02-02 (Hảo): ghi nhận trả MỘT khoản mượn, KHÔNG gọi SaveChanges (người gọi lưu chung một lần).
    /// Cần làm: loan.Status = DaTra, loan.ReturnedDate = hôm nay; bản sao → DangGiuCho nếu đầu sách có người đặt trước
    /// (lượt đầu hàng chờ chuyển SanSangNhanSach), ngược lại SanSang; trễ hạn → _fines.AddAsync(Fine TreHan,
    /// Amount = số ngày trễ × FinePerDay, ChuaThanhToan); ghi SystemLog; trả về CheckInResult.
    /// Khi chưa hiện thực, quầy Mượn/Trả báo "chưa hỗ trợ" cho dòng "Trả sách" và không lưu gì.
    /// </summary>

    private async Task<CheckInResult> CheckInCoreAsync(
        Loan loan,
        PolicyConfiguration policy,
        int librarianId,
        CancellationToken ct)
    {
        var today = _clock.Today;

        // Tính số ngày trễ trước khi chuyển trạng thái khoản mượn.
        var overdueDays = loan.GetOverdueDays(today);
        var fineAmount = overdueDays * policy.FinePerDay;

        // Ghi nhận trả sách.
        loan.Status = LoanStatus.DaTra;
        loan.ReturnedDate = today;

        // Kiểm tra hàng đợi đặt trước của đầu sách: người đứng đầu chuyển "Sẵn sàng nhận sách",
        // các lượt còn lại được đánh lại hạng (FR-01-05).
        var nextReservation = await ReservationQueue.PromoteNextAsync(
            _reservations, loan.Copy.BookTitleId, today, ct, Audit());

        if (nextReservation is not null)
        {
            // Giữ bản sao cho độc giả đang đứng đầu hàng đợi.
            loan.Copy.Status = CopyStatus.DangGiuCho;
        }
        else
        {
            loan.Copy.Status = CopyStatus.SanSang;
        }

        // Tạo khoản phạt nếu trả sách quá hạn.
        if (overdueDays > 0)
        {
            await _fines.AddAsync(new Fine
            {
                LoanId = loan.Id,
                CopyId = loan.CopyId,
                ReaderId = loan.ReaderId,
                LibrarianId = librarianId,
                Type = FineType.TreHan,
                Amount = fineAmount,
                Note = $"Trả sách trễ {overdueDays} ngày.",
                HandledAt = _clock.Now,
                PaymentStatus = PaymentStatus.ChuaThanhToan
            }, ct);
            await _notifications.AddAsync(NotificationFactory.Create(
                loan.ReaderId, NotificationType.PhieuPhat,
                $"Bạn có phiếu phạt trả sách trễ {overdueDays} ngày: {NotificationFactory.Money(fineAmount)}. Vui lòng thanh toán tại quầy.",
                NotificationFactory.LoansUrl, _clock.Now), ct);
        }

        // Ghi nhật ký thao tác.
        await _logs.AddAsync(new SystemLog
        {
            AccountId = librarianId,
            Action = $"Xử lý trả sách {loan.CopyId}, độc giả {loan.Reader.Code}, trễ {overdueDays} ngày, tiền phạt {fineAmount:N0}đ",
            RelatedObject = $"Loan:{loan.Id}",
            Timestamp = _clock.Now
        }, ct);

        return new CheckInResult(
            LoanId: loan.Id,
            CopyId: loan.CopyId,
            BookTitle: loan.Copy.BookTitle.Title,
            ReaderName: loan.Reader.FullName,
            ReaderCode: loan.Reader.Code,
            DueDate: loan.DueDate,
            ReturnedDate: today,
            OverdueDays: overdueDays,
            FineAmount: fineAmount,
            NewCopyStatus: loan.Copy.Status);
    }


    private async Task<Plan> BuildPlanAsync(
        string? readerCode, IReadOnlyList<string> copyIds, bool requireReader, CancellationToken ct)
    {
        var reader = requireReader || !string.IsNullOrWhiteSpace(readerCode)
            ? await FindReaderAsync(readerCode ?? string.Empty, ct)
            : null;
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        var today = _clock.Today;

        var items = new List<PlanItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in copyIds)
        {
            var id = raw?.Trim() ?? string.Empty;
            if (id.Length == 0 || !seen.Add(id))
            {
                continue; // bỏ ô trống và mã quét trùng
            }

            var copy = await _books.GetCopyForUpdateAsync(id, ct);
            if (copy is null)
            {
                items.Add(new PlanItem
                {
                    CopyId = id, NotFound = true, Type = CirculationItemType.Muon,
                    Problem = $"Không tìm thấy bản sao có mã \"{id}\"."
                });
                continue;
            }

            var item = new PlanItem { CopyId = copy.Id, Copy = copy, BookTitle = copy.BookTitle?.Title ?? string.Empty };
            var openLoan = await _loans.GetOpenByCopyAsync(copy.Id, ct);
            if (openLoan is not null)
            {
                item.Type = CirculationItemType.Tra;
                item.OpenLoan = openLoan;
                item.DueDate = openLoan.DueDate;
                item.BorrowerName = openLoan.Reader?.FullName;
                item.OverdueDays = openLoan.GetOverdueDays(today);
                item.Fine = item.OverdueDays * policy.FinePerDay;
            }
            else
            {
                item.Type = CirculationItemType.Muon;
                item.DueDate = today.AddDays(policy.MaxLoanDays);
                if (reader is null)
                {
                    item.Problem = "Quét thẻ Độc giả trước khi cho mượn.";
                }
                else
                {
                    (item.Problem, item.Pickup) = await CheckCopyBorrowableAsync(copy, reader, ct);
                }
            }

            items.Add(item);
        }

        if (reader is not null)
        {
            await ApplySingleCopyPerTitleRuleAsync(items, reader, ct);
        }

        CirculationReaderDto? readerInfo = null;
        if (reader is not null)
        {
            readerInfo = await BuildReaderDtoAsync(reader, policy, ct);
            ApplyReaderRules(items, reader, readerInfo, policy);
        }

        return new Plan(reader, readerInfo, policy, items);
    }

    /// <summary>
    /// Mỗi Độc giả chỉ giữ một bản sao của mỗi đầu sách: chặn mượn bản thứ hai khi đang giữ sách đó, hoặc khi quét hai bản
    /// của cùng đầu sách trong một lần. Sách đang được trả trong cùng giao dịch không tính là đang giữ.
    /// </summary>
    private async Task ApplySingleCopyPerTitleRuleAsync(List<PlanItem> items, Account reader, CancellationToken ct)
    {
        var returningLoanIds = items
            .Where(i => i.Type == CirculationItemType.Tra && i.OpenLoan is not null)
            .Select(i => i.OpenLoan!.Id)
            .ToHashSet();
        var held = (await _loans.GetActiveByReaderAsync(reader.Id, ct))
            .Where(l => !returningLoanIds.Contains(l.Id))
            .Select(l => l.Copy.BookTitleId)
            .ToHashSet();

        foreach (var item in items.Where(i => i.Type == CirculationItemType.Muon && i.Problem is null && i.Copy is not null))
        {
            if (!held.Add(item.Copy!.BookTitleId))
            {
                item.Problem = $"Độc giả đã mượn một bản sao của \"{item.BookTitle}\" nên không thể mượn thêm bản thứ hai.";
            }
        }
    }

    /// <summary>Quy định theo Độc giả cho các dòng "Mượn sách" (trả sách trong cùng giao dịch được tính vào).</summary>
    private static void ApplyReaderRules(
        List<PlanItem> items, Account reader, CirculationReaderDto info, PolicyConfiguration policy)
    {
        var borrow = items.Where(i => i.Type == CirculationItemType.Muon && i.Problem is null).ToList();
        if (borrow.Count == 0)
        {
            return;
        }

        var ownReturns = items
            .Where(i => i.Type == CirculationItemType.Tra && i.OpenLoan!.ReaderId == reader.Id)
            .ToList();
        var newFines = ownReturns.Sum(i => i.Fine);
        var holding = info.ActiveLoanCount - ownReturns.Count;
        // info.UnpaidFines đã gồm phạt tạm tính của cả các sách đang được trả trong giao dịch này (= newFines);
        // phần còn lại là phiếu phạt cũ + sách quá hạn vẫn giữ lại.
        var otherFines = info.UnpaidFines - newFines;

        string? problem = reader.Status switch
        {
            AccountStatus.Khoa => "Tài khoản Độc giả đang bị khóa, không thể mượn sách.",
            AccountStatus.ChoXacNhan => "Tài khoản Độc giả chưa được xác nhận, không thể mượn sách.",
            _ when holding >= policy.MaxBooksPerReader =>
                $"Độc giả đã mượn tối đa {policy.MaxBooksPerReader} cuốn (đang mượn {holding}).",
            _ when otherFines > 0 =>
                $"Độc giả còn khoản phạt chưa thanh toán: {FormatMoney(info.UnpaidFines)}. Vui lòng thanh toán trước khi mượn.",
            _ when newFines > 0 =>
                $"Trả trễ hạn trong giao dịch này phát sinh phạt {FormatMoney(newFines)}. Vui lòng thanh toán trước khi mượn.",
            _ => null
        };

        if (problem is not null)
        {
            borrow.ForEach(i => i.Problem = problem);
            return;
        }

        var remaining = policy.MaxBooksPerReader - holding;
        foreach (var item in borrow.Skip(remaining))
        {
            item.Problem = $"Vượt số sách được mượn: Độc giả chỉ được mượn thêm {remaining} cuốn (tối đa {policy.MaxBooksPerReader}).";
        }
    }

    /// <summary>Bản sao phải "Sẵn sàng", hoặc "Đang giữ chỗ" cho chính Độc giả (kèm lượt đặt trước để hoàn tất).</summary>
    private async Task<(string? Problem, Reservation? Pickup)> CheckCopyBorrowableAsync(
        Copy copy, Account reader, CancellationToken ct)
    {
        switch (copy.Status)
        {
            case CopyStatus.SanSang:
                // Độc giả đang đặt trước chính đầu sách này thì lượt đó được hoàn tất khi mượn (FR-01-05).
                return (null, await _reservations.GetActiveForReaderAsync(reader.Id, copy.BookTitleId, ct));
            case CopyStatus.DangGiuCho:
                var pickup = await _reservations.GetReadyForPickupAsync(reader.Id, copy.BookTitleId, ct);
                return pickup is null
                    ? ($"Bản sao {copy.Id} đang được giữ chỗ cho Độc giả khác.", null)
                    : (null, pickup);
            case CopyStatus.DangDuocMuon:
                return ($"Bản sao {copy.Id} đang được mượn, chưa được trả.", null);
            case CopyStatus.Hong:
                return ($"Bản sao {copy.Id} đang ở trạng thái hỏng, không thể cho mượn.", null);
            case CopyStatus.Mat:
                return ($"Bản sao {copy.Id} đã được báo mất, không thể cho mượn.", null);
            default:
                return ($"Bản sao {copy.Id} không sẵn sàng để cho mượn.", null);
        }
    }

    /// <summary>Thực hiện kế hoạch đã hợp lệ: trả trước, mượn sau; SaveChanges đúng 1 lần (một giao dịch, NFR-04).</summary>
    private async Task<CirculationResultDto> ExecutePlanAsync(Plan plan, int librarianId, CancellationToken ct)
    {
        var checkIns = new List<CheckInResult>();
        foreach (var item in plan.Items.Where(i => i.Type == CirculationItemType.Tra))
        {
            checkIns.Add(await CheckInCoreAsync(item.OpenLoan!, plan.Policy, librarianId, ct));
        }

        var created = new List<(Loan Loan, PlanItem Item)>();
        foreach (var item in plan.Items.Where(i => i.Type == CirculationItemType.Muon))
        {
            var reader = plan.Reader!;
            var copy = item.Copy!;
            var loan = new Loan
            {
                CopyId = copy.Id,
                Copy = copy,
                ReaderId = reader.Id,
                LibrarianId = librarianId,
                BorrowedAt = _clock.Now,
                DueDate = item.DueDate!.Value,
                RenewalCount = 0,
                Status = LoanStatus.DangMuon
            };
            await _loans.AddAsync(loan, ct);

            var borrowedHeldCopy = copy.Status == CopyStatus.DangGiuCho;
            copy.Status = CopyStatus.DangDuocMuon;
            if (item.Pickup is not null)
            {
                await CompleteReservationAsync(item.Pickup, borrowedHeldCopy, ct);
            }

            await _logs.AddAsync(new SystemLog
            {
                AccountId = librarianId,
                Action = $"Cho Độc giả {reader.Code} mượn sách {copy.Id}, hạn trả {loan.DueDate:dd/MM/yyyy}",
                RelatedObject = $"Copy:{copy.Id}",
                Timestamp = _clock.Now
            }, ct);
            await _notifications.AddAsync(NotificationFactory.Create(
                reader.Id, NotificationType.MuonSach,
                $"Bạn đã mượn \"{item.BookTitle}\" ({copy.Id}). Hạn trả {loan.DueDate:dd/MM/yyyy}.",
                NotificationFactory.LoansUrl, _clock.Now), ct);
            created.Add((loan, item));
        }

        await _uow.SaveChangesAsync(ct);

        var readerAfter = plan.Reader is null ? null : await BuildReaderDtoAsync(plan.Reader, plan.Policy, ct);
        var checkOuts = created
            .Select(c => new CheckOutResult(c.Loan.Id, c.Item.CopyId, c.Item.BookTitle, c.Loan.DueDate, readerAfter!))
            .ToList();
        return new CirculationResultDto(readerAfter, checkOuts, checkIns);
    }

    /// <summary>
    /// Độc giả mượn sách mình đã đặt trước → lượt đặt trước "Đã hoàn tất" (FR-01-05). Nếu lượt đang chờ thì hàng chờ
    /// được đánh lại hạng; nếu lượt đang được giữ một bản sao khác (Độc giả mượn bản "Sẵn sàng" thay vì bản đang giữ)
    /// thì bản đang giữ được chuyển cho người kế tiếp hoặc trở lại "Sẵn sàng".
    /// </summary>
    private async Task CompleteReservationAsync(Reservation reservation, bool borrowedHeldCopy, CancellationToken ct)
    {
        var wasWaiting = reservation.Status == ReservationStatus.DangCho;
        var holdsAnotherCopy = reservation.Status == ReservationStatus.SanSangNhanSach && !borrowedHeldCopy;
        reservation.Status = ReservationStatus.DaHoanTat;

        if (holdsAnotherCopy)
        {
            await ReservationQueue.ReleaseHoldAsync(_reservations, _books, reservation.BookTitleId, _clock.Today, ct, Audit());
        }
        else if (wasWaiting)
        {
            await ReservationQueue.RenumberAsync(_reservations, reservation.BookTitleId, ct);
        }
    }

    private static CirculationItemDto ToDto(PlanItem i) => new(
        i.CopyId, i.BookTitle, i.Type, i.DueDate, i.BorrowerName, i.OverdueDays, i.Fine, i.Problem, !i.NotFound);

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

    /// <summary>Thông tin thẻ Độc giả; BlockedReason là lý do chung (chưa tính danh sách đang quét).</summary>
    private async Task<CirculationReaderDto> BuildReaderDtoAsync(
        Account reader, PolicyConfiguration policy, CancellationToken ct)
    {
        var loans = await _loans.GetActiveByReaderAsync(reader.Id, ct);
        var active = loans.Count;
        // Phạt chưa thanh toán = phiếu phạt đã lập + phạt tạm tính của sách đang giữ quá hạn (cùng cách tính với
        // trang "Sách đang mượn"). Phiếu phạt chỉ được lập khi trả sách, nên nếu chỉ đếm phiếu thì Độc giả giữ sách
        // quá hạn vẫn mượn thêm được.
        var today = _clock.Today;
        var accruing = loans.Sum(l => l.GetOverdueDays(today) * policy.FinePerDay);
        var unpaid = await _fines.SumUnpaidByReaderAsync(reader.Id, ct) + accruing;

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
            active, policy.MaxBooksPerReader, unpaid, blocked, reader.AvatarImage);
    }

    private QueueAudit Audit() => new(_logs, _notifications, _clock.Now);

    /// <summary>Định dạng tiền kiểu Việt Nam (12.000đ), không phụ thuộc culture của máy chủ.</summary>
    private static string FormatMoney(decimal amount) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:N0}", amount).Replace(',', '.') + "đ";

    private sealed record Plan(
        Account? Reader, CirculationReaderDto? ReaderInfo, PolicyConfiguration Policy, List<PlanItem> Items);

    private sealed class PlanItem
    {
        public string CopyId { get; init; } = string.Empty;
        public string BookTitle { get; init; } = string.Empty;
        public Copy? Copy { get; init; }
        public bool NotFound { get; init; }
        public CirculationItemType Type { get; set; }
        public Loan? OpenLoan { get; set; }
        public Reservation? Pickup { get; set; }
        public DateOnly? DueDate { get; set; }
        public string? BorrowerName { get; set; }
        public int OverdueDays { get; set; }
        public decimal Fine { get; set; }
        public string? Problem { get; set; }
    }
}
