using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>FR-03-04: trang Nhật ký hệ thống đầy đủ của Admin.</summary>
public class SystemLogServiceTests
{
    private readonly FakeSystemLogRepository _logs = new();

    private SystemLogService CreateSut() => new(_logs);

    private void Add(int id, DateTime at, string action, string name = "Admin", Role role = Role.Admin) =>
        _logs.Items.Add(new SystemLog
        {
            Id = id,
            Timestamp = at,
            Action = action,
            Account = new Account { Id = id, FullName = name, Role = role }
        });

    [Fact]
    public async Task Search_ReturnsNewestFirstWithAccountInfo()
    {
        Add(1, new DateTime(2026, 12, 10, 8, 0, 0), "Cập nhật cấu hình quy định");
        Add(2, new DateTime(2026, 12, 12, 8, 0, 0), "Khóa tài khoản #5", "Trần Thị B", Role.ThuThu);

        var page = await CreateSut().SearchAsync(new SystemLogCriteria());

        Assert.Equal(new[] { "Khóa tài khoản #5", "Cập nhật cấu hình quy định" }, page.Items.Select(l => l.Action));
        Assert.Equal("Trần Thị B", page.Items[0].AccountName);
        Assert.Equal(Role.ThuThu, page.Items[0].AccountRole);
    }

    [Fact]
    public async Task Search_ToDateIsInclusiveOfWholeLastDay()
    {
        Add(1, new DateTime(2026, 12, 11, 23, 59, 0), "Cuối ngày 11");
        Add(2, new DateTime(2026, 12, 12, 0, 0, 0), "Đầu ngày 12");

        var page = await CreateSut().SearchAsync(new SystemLogCriteria
        {
            From = new DateOnly(2026, 12, 11),
            To = new DateOnly(2026, 12, 11)
        });

        Assert.Equal("Cuối ngày 11", Assert.Single(page.Items).Action);
    }

    [Fact]
    public async Task Search_KeywordMatchesActionOrAccountName()
    {
        Add(1, new DateTime(2026, 12, 10, 8, 0, 0), "Truy cập trái phép: /Admin/Dashboard", "Nguyễn Văn A", Role.DocGia);
        Add(2, new DateTime(2026, 12, 11, 8, 0, 0), "Thu tiền phiếu phạt #3", "Trần Thị B", Role.ThuThu);

        var sut = CreateSut();
        Assert.Equal(1, (await sut.SearchAsync(new SystemLogCriteria { Keyword = "trái phép" })).TotalCount);
        Assert.Equal(1, (await sut.SearchAsync(new SystemLogCriteria { Keyword = "trần thị" })).TotalCount);
    }

    [Fact]
    public async Task Search_ByAccountId_ReturnsOnlyThatAccountsLogs()
    {
        var a = new Account { Id = 7, FullName = "Nguyễn Văn A", Role = Role.DocGia };
        var b = new Account { Id = 8, FullName = "Trần Thị B", Role = Role.ThuThu };
        _logs.Items.Add(new SystemLog { Id = 1, Timestamp = new DateTime(2026, 12, 10), Action = "A1", AccountId = 7, Account = a });
        _logs.Items.Add(new SystemLog { Id = 2, Timestamp = new DateTime(2026, 12, 11), Action = "B1", AccountId = 8, Account = b });
        _logs.Items.Add(new SystemLog { Id = 3, Timestamp = new DateTime(2026, 12, 12), Action = "A2", AccountId = 7, Account = a });

        var page = await CreateSut().SearchAsync(new SystemLogCriteria { AccountId = 7 });

        Assert.Equal(new[] { "A2", "A1" }, page.Items.Select(l => l.Action));
    }

    [Fact]
    public async Task Search_FromAfterTo_ThrowsDomainException() =>
        await Assert.ThrowsAsync<DomainException>(() => CreateSut().SearchAsync(new SystemLogCriteria
        {
            From = new DateOnly(2026, 12, 12),
            To = new DateOnly(2026, 12, 1)
        }));

    [Fact]
    public async Task Search_Paginates()
    {
        for (var i = 1; i <= 5; i++)
        {
            Add(i, new DateTime(2026, 12, i, 8, 0, 0), $"Hành động {i}");
        }

        var page = await CreateSut().SearchAsync(new SystemLogCriteria { Page = 3, PageSize = 2 });

        Assert.Equal(5, page.TotalCount);
        Assert.Equal("Hành động 1", Assert.Single(page.Items).Action);
    }
}
