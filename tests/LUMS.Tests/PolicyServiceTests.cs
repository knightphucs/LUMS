using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

public class PolicyServiceTests
{
    private readonly FakePolicyRepository _policies = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock =
    new(new DateTime(2026, 11, 29, 10, 0, 0));

    private PolicyService CreateSut()
        => new(_policies, _logs, _uow, _clock);

    [Fact]
    public async Task UpdateAsync_ValidRequest_SavesPolicyAndLogsAllValues()
    {
        // Arrange
        var sut = CreateSut();
        const int adminId = 10;

        var request = new UpdatePolicyRequest(
            MaxLoanDays: 21,
            MaxBooksPerReader: 6,
            MaxReservations: 4,
            FinePerDay: 7000m);

        // Act
        await sut.UpdateAsync(request, adminId);

        // Assert: policy
        var policy = Assert.Single(_policies.Items);

        Assert.Equal(21, policy.MaxLoanDays);
        Assert.Equal(6, policy.MaxBooksPerReader);
        Assert.Equal(4, policy.MaxReservations);
        Assert.Equal(7000m, policy.FinePerDay);
        Assert.Equal(adminId, policy.UpdatedById);
        Assert.Equal(_clock.Now, policy.EffectiveFrom);

        // Assert: system log
        var log = Assert.Single(_logs.Items);

        Assert.Equal(adminId, log.AccountId);
        Assert.Equal("PolicyConfiguration", log.RelatedObject);
        Assert.Equal(_clock.Now, log.Timestamp);

        Assert.Contains("21", log.Action);
        Assert.Contains("6", log.Action);
        Assert.Contains("4", log.Action);
        Assert.Contains("7000", log.Action);

        Assert.Equal(1, _uow.SaveCount);
    }

    [Theory]
    [InlineData(0, 5, 3, 5000, "MaxLoanDays")]
    [InlineData(91, 5, 3, 5000, "MaxLoanDays")]
    [InlineData(14, 0, 3, 5000, "MaxBooksPerReader")]
    [InlineData(14, 21, 3, 5000, "MaxBooksPerReader")]
    [InlineData(14, 5, 0, 5000, "MaxReservations")]
    [InlineData(14, 5, 11, 5000, "MaxReservations")]
    [InlineData(14, 5, 3, -1, "FinePerDay")]
    [InlineData(14, 5, 3, 1000001, "FinePerDay")]
    [InlineData(14, 5, 3, 0, "FinePerDay")]
    public async Task UpdateAsync_InvalidValue_ReturnsFieldErrorWithoutSaving(
        int maxLoanDays,
        int maxBooksPerReader,
        int maxReservations,
        decimal finePerDay,
        string expectedField)
    {
        // Arrange
        var sut = CreateSut();

        var request = new UpdatePolicyRequest(
            maxLoanDays,
            maxBooksPerReader,
            maxReservations,
            finePerDay);

        // Act
        var exception = await Assert.ThrowsAsync<PolicyValidationException>(
            () => sut.UpdateAsync(request, adminId: 10));

        // Assert
        Assert.Contains(expectedField, exception.Errors.Keys);
        Assert.Empty(_policies.Items);
        Assert.Empty(_logs.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_MultipleInvalidValues_ReturnsAllFieldErrors()
    {
        // Arrange
        var sut = CreateSut();

        var request = new UpdatePolicyRequest(
            MaxLoanDays: 0,
            MaxBooksPerReader: 0,
            MaxReservations: 0,
            FinePerDay: -1);

        // Act
        var exception = await Assert.ThrowsAsync<PolicyValidationException>(
            () => sut.UpdateAsync(request, adminId: 10));

        // Assert
        Assert.Equal(4, exception.Errors.Count);
        Assert.Contains("MaxLoanDays", exception.Errors.Keys);
        Assert.Contains("MaxBooksPerReader", exception.Errors.Keys);
        Assert.Contains("MaxReservations", exception.Errors.Keys);
        Assert.Contains("FinePerDay", exception.Errors.Keys);

        Assert.Empty(_policies.Items);
        Assert.Empty(_logs.Items);
        Assert.Equal(0, _uow.SaveCount);
    }
    [Fact]
public async Task GetCurrentAsync_WhenNoPolicyConfigured_ReturnsDefaultPolicy()
{
    // Arrange
    var sut = CreateSut();

    // Act
    var result = await sut.GetCurrentAsync();

    // Assert
    Assert.Equal(14, result.MaxLoanDays);
    Assert.Equal(5, result.MaxBooksPerReader);
    Assert.Equal(3, result.MaxReservations);
    Assert.Equal(5000m, result.FinePerDay);
}

    // ===== FR-02-04: phí sách Hỏng/Mất =====

    [Fact]
    public async Task UpdateAsync_WithIncidentFees_SavesAndLogsThem()
    {
        await CreateSut().UpdateAsync(new UpdatePolicyRequest(14, 5, 3, 5000m, DamageFee: 70_000m, LossFee: 300_000m), 10);

        var policy = Assert.Single(_policies.Items);
        Assert.Equal(70_000m, policy.DamageFee);
        Assert.Equal(300_000m, policy.LossFee);
        Assert.Contains("300000", _logs.Items.Single().Action);
    }

    [Fact]
    public async Task UpdateAsync_WithoutIncidentFees_KeepsCurrentValues()
    {
        _policies.Items.Add(new PolicyConfiguration
        {
            MaxLoanDays = 14, MaxBooksPerReader = 5, MaxReservations = 3, FinePerDay = 5000m,
            DamageFee = 80_000m, LossFee = 400_000m
        });

        await CreateSut().UpdateAsync(new UpdatePolicyRequest(21, 5, 3, 5000m), 10);

        var latest = _policies.Items.Last();
        Assert.Equal(21, latest.MaxLoanDays);
        Assert.Equal(80_000m, latest.DamageFee);
        Assert.Equal(400_000m, latest.LossFee);
    }

    [Fact]
    public async Task UpdateAsync_NoPolicyYet_WithoutIncidentFees_UsesDefaults()
    {
        await CreateSut().UpdateAsync(new UpdatePolicyRequest(14, 5, 3, 5000m), 10);

        var policy = Assert.Single(_policies.Items);
        Assert.Equal(PolicyConfiguration.DefaultDamageFee, policy.DamageFee);
        Assert.Equal(PolicyConfiguration.DefaultLossFee, policy.LossFee);
    }

    [Theory]
    [InlineData(0, 200000, "DamageFee")]
    [InlineData(50000, 10000001, "LossFee")]
    public async Task UpdateAsync_InvalidIncidentFee_ThrowsWithFieldError(int damage, int loss, string field)
    {
        var ex = await Assert.ThrowsAsync<PolicyValidationException>(() =>
            CreateSut().UpdateAsync(new UpdatePolicyRequest(14, 5, 3, 5000m, damage, loss), 10));

        Assert.True(ex.Errors.ContainsKey(field));
        Assert.Empty(_policies.Items);
        Assert.Equal(0, _uow.SaveCount);
    }
}
