using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

public class NotificationServiceTests
{
    private const int Me = 10;
    private const int Other = 20;

    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 21, 9, 0, 0));

    private NotificationService CreateSut() => new(_notifications, _uow, _clock);

    private Notification Add(int accountId, int minutesAgo = 0, string? url = "/Reader/MyLoans", bool read = false)
    {
        var n = NotificationFactory.Create(
            accountId, NotificationType.SapDenHan, "Nội dung", url, _clock.Now.AddMinutes(-minutesAgo));
        n.ReadAt = read ? _clock.Now : null;
        _notifications.AddAsync(n);
        return n;
    }

    [Fact]
    public async Task GetMineAsync_ReturnsOnlyMyNotifications_NewestFirst()
    {
        var older = Add(Me, minutesAgo: 30);
        var newer = Add(Me, minutesAgo: 5);
        Add(Other);

        var page = await CreateSut().GetMineAsync(Me, 1, 10);

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(new[] { newer.Id, older.Id }, page.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task CountUnreadAsync_IgnoresReadAndOthers()
    {
        Add(Me);
        Add(Me, read: true);
        Add(Other);

        Assert.Equal(1, await CreateSut().CountUnreadAsync(Me));
    }

    [Fact]
    public async Task OpenAsync_MarksReadAndReturnsUrl()
    {
        var n = Add(Me, url: "/Reader/Reservations");

        var url = await CreateSut().OpenAsync(n.Id, Me);

        Assert.Equal("/Reader/Reservations", url);
        Assert.Equal(_clock.Now, n.ReadAt);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task OpenAsync_AlreadyRead_KeepsOriginalReadTimeAndDoesNotSave()
    {
        var n = Add(Me, read: true);
        var firstRead = n.ReadAt;
        _clock.Now = _clock.Now.AddHours(1);

        await CreateSut().OpenAsync(n.Id, Me);

        Assert.Equal(firstRead, n.ReadAt);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task OpenAsync_OtherReadersNotification_ThrowsForbiddenAndStaysUnread()
    {
        var n = Add(Other);

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateSut().OpenAsync(n.Id, Me));
        Assert.Null(n.ReadAt);
    }

    [Fact]
    public async Task OpenAsync_Unknown_ThrowsNotFound() =>
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().OpenAsync(999, Me));

    [Fact]
    public async Task MarkAllReadAsync_MarksOnlyMyUnread()
    {
        var mine1 = Add(Me);
        var mine2 = Add(Me);
        var theirs = Add(Other);

        var count = await CreateSut().MarkAllReadAsync(Me);

        Assert.Equal(2, count);
        Assert.NotNull(mine1.ReadAt);
        Assert.NotNull(mine2.ReadAt);
        Assert.Null(theirs.ReadAt);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task MarkAllReadAsync_NothingUnread_DoesNotSave()
    {
        Assert.Equal(0, await CreateSut().MarkAllReadAsync(Me));
        Assert.Equal(0, _uow.SaveCount);
    }
}
