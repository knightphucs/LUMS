using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

public class PolicyService : IPolicyService
{
    private readonly IPolicyRepository _policies;
    private readonly ISystemLogRepository _logs;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;

    public PolicyService(IPolicyRepository policies, ISystemLogRepository logs, IUnitOfWork uow, IClock clock)
    {
        _policies = policies;
        _logs = logs;
        _uow = uow;
        _clock = clock;
    }

    public async Task<PolicyDto> GetCurrentAsync(CancellationToken ct = default)
    {
        var p = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        return new PolicyDto(p.MaxLoanDays, p.MaxBooksPerReader, p.MaxReservations, p.FinePerDay, p.DamageFee, p.LossFee);
    }


public async Task UpdateAsync(
    UpdatePolicyRequest request,
    int adminId,
    CancellationToken ct = default)
{
    var errors = new Dictionary<string, string>();

    if (request.MaxLoanDays < 1 || request.MaxLoanDays > 90)
        errors[nameof(request.MaxLoanDays)] =
            "Số ngày mượn tối đa phải từ 1 đến 90.";

    if (request.MaxBooksPerReader < 1 || request.MaxBooksPerReader > 20)
        errors[nameof(request.MaxBooksPerReader)] =
            "Số sách mượn cùng lúc phải từ 1 đến 20.";

    if (request.MaxReservations < 1 || request.MaxReservations > PolicyConfiguration.MaxReservationsLimit)
        errors[nameof(request.MaxReservations)] =
            $"Số lượt đặt trước tối đa phải từ 1 đến {PolicyConfiguration.MaxReservationsLimit}.";

    if (request.FinePerDay <= 0 || request.FinePerDay > 1_000_000)
        errors[nameof(request.FinePerDay)] =
            "Mức phạt mỗi ngày phải lớn hơn 0 và không vượt quá 1.000.000 đồng.";

    if (request.DamageFee is { } damage && (damage <= 0 || damage > PolicyConfiguration.MaxIncidentFee))
        errors[nameof(request.DamageFee)] =
            "Phí sách hỏng phải lớn hơn 0 và không vượt quá 10.000.000 đồng.";

    if (request.LossFee is { } loss && (loss <= 0 || loss > PolicyConfiguration.MaxIncidentFee))
        errors[nameof(request.LossFee)] =
            "Phí mất sách phải lớn hơn 0 và không vượt quá 10.000.000 đồng.";

    if (errors.Count > 0)
        throw new PolicyValidationException(errors);

    var now = _clock.Now;
    var current = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
    var damageFee = request.DamageFee ?? current.DamageFee;
    var lossFee = request.LossFee ?? current.LossFee;

    await _policies.AddAsync(new PolicyConfiguration
    {
        MaxLoanDays = request.MaxLoanDays,
        MaxBooksPerReader = request.MaxBooksPerReader,
        MaxReservations = request.MaxReservations,
        FinePerDay = request.FinePerDay,
        DamageFee = damageFee,
        LossFee = lossFee,
        UpdatedById = adminId,
        EffectiveFrom = now
    }, ct);

    await _logs.AddAsync(new SystemLog
    {
        AccountId = adminId,
        Action = $"Cập nhật cấu hình: Số ngày mượn tối đa = {request.MaxLoanDays}; Số sách mượn cùng lúc = {request.MaxBooksPerReader}; Số lượt đặt trước tối đa = {request.MaxReservations}; Mức phạt mỗi ngày = {request.FinePerDay}; Phí sách hỏng = {damageFee}; Phí mất sách = {lossFee}",
        RelatedObject = "PolicyConfiguration",
        Timestamp = now
    }, ct);

    await _uow.SaveChangesAsync(ct);
}
}
