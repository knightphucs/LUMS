using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;
using LUMS.Core.Dtos;

namespace LUMS.Tests;

public class LoanServiceTests
{
    private const int ReaderId = 10;
    private const int BookId = 1;

    private readonly FakeLoanRepository _loans = new();
    private readonly FakeReservationRepository _reservations = new();
    private readonly FakePolicyRepository _policies = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 12, 9, 0, 0));

    private LoanService CreateSut() => new(_loans, _reservations, _policies, _logs, _uow, _clock);

    private Loan AddLoan(int id, int dueInDays, int readerId = ReaderId)
    {
        var loan = new Loan
        {
            Id = id,
            CopyId = $"LUMS-CS101-00{id}",
            ReaderId = readerId,
            BorrowedAt = _clock.Now.AddDays(dueInDays - 14),
            DueDate = _clock.Today.AddDays(dueInDays),
            Status = dueInDays < 0 ? LoanStatus.QuaHan : LoanStatus.DangMuon,
            Copy = new Copy
            {
                Id = $"LUMS-CS101-00{id}",
                BookTitleId = BookId,
                BookTitle = new BookTitle { Id = BookId, Title = "Lập trình C# Cơ bản" }
            }
        };
        _loans.Items.Add(loan);
        return loan;
    }

    [Fact]
    public async Task RenewAsync_Success_UsesPolicyDays_WritesLogAndSavesOnce()
    {
        _policies.Items.Add(new PolicyConfiguration { MaxLoanDays = 7, MaxBooksPerReader = 5, FinePerDay = 5000 });
        var loan = AddLoan(id: 1, dueInDays: 3);

        var result = await CreateSut().RenewAsync(1, ReaderId);

        Assert.Equal(_clock.Today.AddDays(3 + 7), result.NewDueDate);
        Assert.Equal(1, result.RenewalCount);
        Assert.Equal(result.NewDueDate, loan.DueDate);
        Assert.Single(_logs.Items);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task RenewAsync_WhenNoPolicyConfigured_FallsBackToDefault14Days()
    {
        AddLoan(id: 1, dueInDays: 0);

        var result = await CreateSut().RenewAsync(1, ReaderId);

        Assert.Equal(_clock.Today.AddDays(14), result.NewDueDate);
    }

    [Fact]
    public async Task RenewAsync_WhenAnotherReaderReserved_ThrowsAndDoesNotSave()
    {
        AddLoan(id: 1, dueInDays: 3);
        _reservations.Pending.Add((BookId, ReaderId: 99));

        await Assert.ThrowsAsync<DomainException>(() => CreateSut().RenewAsync(1, ReaderId));

        Assert.Equal(0, _uow.SaveCount);
        Assert.Empty(_logs.Items);
    }

    [Fact]
    public async Task RenewAsync_WhenOwnReservation_DoesNotBlock()
    {
        AddLoan(id: 1, dueInDays: 3);
        _reservations.Pending.Add((BookId, ReaderId: ReaderId));

        var result = await CreateSut().RenewAsync(1, ReaderId);

        Assert.Equal(1, result.RenewalCount);
    }

    [Fact]
    public async Task RenewAsync_WhenOverdue_Throws()
    {
        AddLoan(id: 1, dueInDays: -2);

        await Assert.ThrowsAsync<DomainException>(() => CreateSut().RenewAsync(1, ReaderId));
    }

    [Fact]
    public async Task RenewAsync_WhenLoanBelongsToSomeoneElse_ThrowsForbidden()
    {
        AddLoan(id: 1, dueInDays: 3, readerId: 77);

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateSut().RenewAsync(1, ReaderId));
    }

    [Fact]
    public async Task RenewAsync_WhenLoanMissing_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().RenewAsync(404, ReaderId));
    }

    [Fact]
    public async Task GetActiveLoansAsync_MarksRenewableBlockedAndOverdueRows()
    {
        _policies.Items.Add(new PolicyConfiguration { MaxLoanDays = 14, MaxBooksPerReader = 5, FinePerDay = 5000 });
        AddLoan(id: 1, dueInDays: 3);
        AddLoan(id: 2, dueInDays: -3);

        var rows = await CreateSut().GetActiveLoansAsync(ReaderId);

        var ok = rows.Single(r => r.Id == 1);
        var overdue = rows.Single(r => r.Id == 2);
        Assert.True(ok.CanRenew);
        Assert.False(overdue.CanRenew);
        Assert.True(overdue.IsOverdue);
        Assert.Equal(15000m, overdue.OverdueFine);
    }


    [Fact]
    public async Task RenewAsync_UsesUpdatedPolicyImmediately()
    {
        // Arrange: chính sách ban đầu là 7 ngày
        _policies.Items.Add(new PolicyConfiguration
        {
            MaxLoanDays = 7,
            MaxBooksPerReader = 5,
            MaxReservations = 3,
            FinePerDay = 5000m
        });

        // Admin cập nhật chính sách lên 12 ngày
        var policyService = new PolicyService(
            _policies, _logs, _uow, _clock);

        await policyService.UpdateAsync(
            new UpdatePolicyRequest(
                MaxLoanDays: 12,
                MaxBooksPerReader: 5,
                MaxReservations: 3,
                FinePerDay: 5000m),
            adminId: 99);

        // Tạo khoản mượn còn hạn 3 ngày
        AddLoan(id: 10, dueInDays: 3);

        // Act: gia hạn ngay sau khi cập nhật chính sách
        var result = await CreateSut().RenewAsync(10, ReaderId);

        // Assert: sử dụng 12 ngày mới, không phải 7 ngày cũ
        Assert.Equal(_clock.Today.AddDays(3 + 12), result.NewDueDate);
    }

    [Fact]
    public async Task GetActiveLoansAsync_UsesUpdatedFinePolicyImmediately()
    {
        // Arrange: mức phạt ban đầu là 5.000 đồng/ngày
        _policies.Items.Add(new PolicyConfiguration
        {
            MaxLoanDays = 14,
            MaxBooksPerReader = 5,
            MaxReservations = 3,
            FinePerDay = 5000m
        });

        // Admin cập nhật mức phạt lên 8.000 đồng/ngày
        var policyService = new PolicyService(
            _policies, _logs, _uow, _clock);

        await policyService.UpdateAsync(
            new UpdatePolicyRequest(
                MaxLoanDays: 14,
                MaxBooksPerReader: 5,
                MaxReservations: 3,
                FinePerDay: 8000m),
            adminId: 99);

        // Khoản mượn quá hạn 3 ngày
        AddLoan(id: 11, dueInDays: -3);

        // Act
        var rows = await CreateSut().GetActiveLoansAsync(ReaderId);

        // Assert: 3 ngày x 8.000 đồng = 24.000 đồng
        var overdue = Assert.Single(rows);
        Assert.True(overdue.IsOverdue);
        Assert.Equal(24000m, overdue.OverdueFine);
    }

}
