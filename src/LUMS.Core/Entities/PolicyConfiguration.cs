namespace LUMS.Core.Entities;

public class PolicyConfiguration
{
    public int Id { get; set; }
    public int MaxLoanDays { get; set; }
    public int MaxBooksPerReader { get; set; }
    public int MaxReservations { get; set; }

    public decimal FinePerDay { get; set; }

    /// <summary>Phí mặc định khi Độc giả làm hỏng sách (FR-02-04); Thủ thư có thể chỉnh khi lập phiếu.</summary>
    public decimal DamageFee { get; set; }

    /// <summary>Phí mặc định khi Độc giả làm mất sách (FR-02-04); Thủ thư có thể chỉnh khi lập phiếu.</summary>
    public decimal LossFee { get; set; }

    public int UpdatedById { get; set; }
    public Account UpdatedBy { get; set; } = null!;
    public DateTime EffectiveFrom { get; set; }

    public static PolicyConfiguration Default => new()
    {
        MaxLoanDays = 14,
        MaxBooksPerReader = 5,
        MaxReservations = 3,
        FinePerDay = 5000m,
        DamageFee = DefaultDamageFee,
        LossFee = DefaultLossFee
    };

    public const decimal DefaultDamageFee = 50_000m;
    public const decimal DefaultLossFee = 200_000m;
    public const decimal MaxIncidentFee = 10_000_000m;
    public const int MaxReservationsLimit = 10;
}
