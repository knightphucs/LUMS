
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

public class AccessLogServiceTests
{
    private const int AccountId = 10;

    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock = new(
        new DateTime(2026, 10, 12, 9, 30, 0));

    private AccessLogService CreateSut() =>
        new(_logs, _uow, _clock);

    [Fact]
    public async Task LogUnauthorizedAccessAsync_WritesCorrectLogAndSavesOnce()
    {
        var service = CreateSut();

        await service.LogUnauthorizedAccessAsync(
            AccountId, "/Admin/Dashboard");

        var log = Assert.Single(_logs.Items);

        Assert.Equal(AccountId, log.AccountId);
        Assert.Equal(
            "Truy cập trái phép: /Admin/Dashboard",
            log.Action);
        Assert.Equal("RBAC", log.RelatedObject);
        Assert.Equal(_clock.Now, log.Timestamp);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task LogUnauthorizedAccessAsync_WhenPathIsEmpty_UsesRootPath()
    {
        await CreateSut().LogUnauthorizedAccessAsync(AccountId, "");

        var log = Assert.Single(_logs.Items);

        Assert.Equal(
            "Truy cập trái phép: /",
            log.Action);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task LogUnauthorizedAccessAsync_WhenPathIsWhitespace_UsesRootPath()
    {
        await CreateSut().LogUnauthorizedAccessAsync(AccountId, "   ");

        var log = Assert.Single(_logs.Items);

        Assert.Equal(
            "Truy cập trái phép: /",
            log.Action);
    }

    [Fact]
    public async Task LogUnauthorizedAccessAsync_TrimsPathBeforeWriting()
    {
        await CreateSut().LogUnauthorizedAccessAsync(
            AccountId, "  /Admin/Dashboard  ");

        var log = Assert.Single(_logs.Items);

        Assert.Equal(
            "Truy cập trái phép: /Admin/Dashboard",
            log.Action);
    }

    [Fact]
    public async Task LogUnauthorizedAccessAsync_WhenActionExceeds255Characters_TruncatesIt()
    {
        var longPath = "/" + new string('A', 300);

        await CreateSut().LogUnauthorizedAccessAsync(
            AccountId, longPath);

        var log = Assert.Single(_logs.Items);

        Assert.Equal(255, log.Action.Length);
        Assert.EndsWith("…", log.Action);
        Assert.StartsWith(
            AccessLogService.ActionPrefix,
            log.Action);
    }

    [Fact]
    public async Task LogUnauthorizedAccessAsync_CanWriteMultipleLogs()
    {
        var service = CreateSut();

        await service.LogUnauthorizedAccessAsync(
            AccountId, "/Admin/Dashboard");

        await service.LogUnauthorizedAccessAsync(
            AccountId, "/Staff/Books");

        Assert.Equal(2, _logs.Items.Count);
        Assert.Equal(2, _uow.SaveCount);
    }
}
