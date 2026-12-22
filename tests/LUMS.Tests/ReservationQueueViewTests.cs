using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>FR-01-05 (phía Thủ thư): xem hàng chờ đặt trước theo từng đầu sách.</summary>
public class ReservationQueueViewTests
{
    private readonly FakeReservationRepository _reservations = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 15, 9, 0, 0));

    private ReservationService CreateSut() =>
        new(_reservations, new FakeBookRepository(), new FakeLoanRepository(), new FakePolicyRepository(),
            new FakeSystemLogRepository(), new FakeUnitOfWork(), _clock, new FakeNotificationRepository());

    private void Add(int id, int bookId, string title, string code, ReservationStatus status, int position, int minutesAgo) =>
        _reservations.Items.Add(new Reservation
        {
            Id = id,
            BookTitleId = bookId,
            BookTitle = new BookTitle { Id = bookId, Title = title },
            ReaderId = id,
            Reader = new Account { Id = id, Code = code, Email = $"{code}@sinhvien.edu.vn", FullName = $"Độc giả {code}" },
            Status = status,
            QueuePosition = position,
            ReservedAt = _clock.Now.AddMinutes(-minutesAgo)
        });

    [Fact]
    public async Task GetQueuesAsync_GroupsByBook_ReadyFirstThenByPosition_SkipsFinished()
    {
        Add(1, 2, "Mạng máy tính", "SV1", ReservationStatus.DangCho, 2, 10);
        Add(2, 2, "Mạng máy tính", "SV2", ReservationStatus.DangCho, 1, 20);
        Add(3, 2, "Mạng máy tính", "SV3", ReservationStatus.SanSangNhanSach, 1, 30);
        Add(4, 1, "Cơ sở dữ liệu", "SV4", ReservationStatus.DangCho, 1, 40);
        Add(5, 1, "Cơ sở dữ liệu", "SV5", ReservationStatus.DaHuy, 1, 50);

        var result = await CreateSut().GetQueuesAsync(null, null);

        Assert.False(result.IsTruncated);
        Assert.Equal(new[] { "Cơ sở dữ liệu", "Mạng máy tính" }, result.Queues.Select(q => q.BookTitle));
        Assert.Equal(new[] { "SV4" }, result.Queues[0].Entries.Select(e => e.ReaderCode));
        Assert.Equal(new[] { "SV3", "SV2", "SV1" }, result.Queues[1].Entries.Select(e => e.ReaderCode));
    }

    [Fact]
    public async Task GetQueuesAsync_FiltersByTitleAndReader_KeepingQueuePosition()
    {
        Add(1, 2, "Mạng máy tính", "SV1", ReservationStatus.DangCho, 1, 20);
        Add(2, 2, "Mạng máy tính", "SV2", ReservationStatus.DangCho, 2, 10);
        Add(3, 1, "Cơ sở dữ liệu", "SV2", ReservationStatus.DangCho, 1, 40);

        var result = await CreateSut().GetQueuesAsync("  mạng ", "SV2");

        var entry = Assert.Single(Assert.Single(result.Queues).Entries);
        Assert.Equal(("SV2", 2), (entry.ReaderCode, entry.QueuePosition));
    }

    [Fact]
    public async Task GetQueuesAsync_MoreThanLimit_IsTruncated()
    {
        for (var i = 1; i <= ReservationService.QueueViewLimit + 1; i++)
        {
            Add(i, 1, "Cơ sở dữ liệu", $"SV{i}", ReservationStatus.DangCho, i, 1);
        }

        var result = await CreateSut().GetQueuesAsync(null, null);

        Assert.True(result.IsTruncated);
        Assert.Equal(ReservationService.QueueViewLimit, result.Queues.Sum(q => q.Entries.Count));
    }
}
