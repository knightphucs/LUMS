using LUMS.Core.Dtos;
using LUMS.Core.Enums;

namespace LUMS.Web.Presentation;

public static class DisplayText
{
    public const string Ok = "badge--ok";
    public const string Warn = "badge--warn";
    public const string Danger = "badge--danger";
    public const string Neutral = "badge--neutral";

    public static string RoleName(Role role) => role switch
    {
        Role.DocGia => "Độc giả",
        Role.ThuThu => "Thủ thư",
        Role.Admin => "Quản trị",
        _ => role.ToString()
    };

    public static string RoleBadge(Role role) => role switch
    {
        Role.Admin => Danger,
        Role.ThuThu => Ok,
        _ => Neutral
    };

    public static string RoleName(string? role) =>
        Enum.TryParse<Role>(role, out var r) ? RoleName(r) : string.Empty;

    public static string RoleBadge(string? role) =>
        Enum.TryParse<Role>(role, out var r) ? RoleBadge(r) : Neutral;

    public static string AccountStatusName(AccountStatus status) => status switch
    {
        AccountStatus.HoatDong => "Hoạt động",
        AccountStatus.Khoa => "Đã khóa",
        AccountStatus.ChoXacNhan => "Chờ xác nhận",
        _ => status.ToString()
    };

    public static string AccountStatusBadge(AccountStatus status) => status switch
    {
        AccountStatus.HoatDong => Ok,
        AccountStatus.Khoa => Danger,
        _ => Warn
    };

    public static string AvailabilityName(AvailabilityLevel level) => level switch
    {
        AvailabilityLevel.Available => "Còn sách",
        AvailabilityLevel.Low => "Sắp hết",
        _ => "Hết sách"
    };

    public static string AvailabilityBadge(AvailabilityLevel level) => level switch
    {
        AvailabilityLevel.Available => Ok,
        AvailabilityLevel.Low => Warn,
        _ => Danger
    };

    public static string CopyStatusName(CopyStatus status) => status switch
    {
        CopyStatus.SanSang => "Sẵn sàng",
        CopyStatus.DangDuocMuon => "Đang được mượn",
        CopyStatus.DangGiuCho => "Đang giữ chỗ",
        CopyStatus.Hong => "Hỏng",
        CopyStatus.Mat => "Mất",
        _ => status.ToString()
    };

    public static string CopyStatusBadge(CopyStatus status) => status switch
    {
        CopyStatus.SanSang => Ok,
        CopyStatus.DangDuocMuon or CopyStatus.DangGiuCho => Warn,
        _ => Danger
    };

    public static string ReservationName(ReservationStatus status, int queuePosition) => status switch
    {
        ReservationStatus.DangCho => $"Đang chờ (hạng {queuePosition})",
        ReservationStatus.SanSangNhanSach => "Sẵn sàng nhận sách",
        ReservationStatus.DaHuy => "Đã hủy",
        _ => "Đã hoàn tất"
    };

    public static string ReservationBadge(ReservationStatus status) => status switch
    {
        ReservationStatus.SanSangNhanSach => Ok,
        ReservationStatus.DangCho => Warn,
        _ => Neutral
    };

    /// <summary>Nhãn trạng thái khoản mượn: đã trả / quá hạn (theo số ngày trễ tính từ hôm nay) / đang mượn.</summary>
    public static string LoanStateName(LoanStatus status, int overdueDays) =>
        status == LoanStatus.DaTra ? "Đã trả" : overdueDays > 0 ? $"Quá hạn {overdueDays} ngày" : "Đang mượn";

    public static string LoanStateBadge(LoanStatus status, int overdueDays) =>
        status == LoanStatus.DaTra ? Ok : overdueDays > 0 ? Danger : Warn;

    public static string LoanListStatusName(LoanListStatus status) => status switch
    {
        LoanListStatus.DangMuon => "Đang mượn (chưa trả)",
        LoanListStatus.QuaHan => "Quá hạn chưa trả",
        LoanListStatus.DaTra => "Đã trả",
        _ => "Tất cả"
    };

    public static string FineTypeName(FineType type) => type switch
    {
        FineType.TreHan => "Trễ hạn",
        FineType.Hong => "Hỏng",
        FineType.Mat => "Mất",
        _ => type.ToString()
    };

    public static string PaymentStatusName(PaymentStatus status) =>
        status == PaymentStatus.DaThanhToan ? "Đã thanh toán" : "Chưa thanh toán";

    public static string PaymentStatusBadge(PaymentStatus status) =>
        status == PaymentStatus.DaThanhToan ? Ok : Danger;

    public static string NotificationName(NotificationType type) => type switch
    {
        NotificationType.MuonSach => "Mượn sách",
        NotificationType.SapDenHan => "Sắp đến hạn",
        NotificationType.QuaHan => "Quá hạn",
        NotificationType.SachSanSang => "Sách sẵn sàng",
        NotificationType.HetHanGiuCho => "Hết hạn giữ chỗ",
        NotificationType.PhieuPhat => "Phiếu phạt",
        NotificationType.DaThanhToan => "Đã thanh toán",
        NotificationType.TaiKhoanCho => "Tài khoản chờ duyệt",
        NotificationType.TongHopQuaHan => "Tổng hợp quá hạn",
        NotificationType.SachHongMat => "Sách hỏng/mất",
        _ => type.ToString()
    };

    public static string NotificationBadge(NotificationType type) => type switch
    {
        NotificationType.QuaHan or NotificationType.PhieuPhat or NotificationType.SachHongMat => Danger,
        NotificationType.SapDenHan or NotificationType.HetHanGiuCho or NotificationType.TongHopQuaHan
            or NotificationType.TaiKhoanCho => Warn,
        NotificationType.SachSanSang or NotificationType.DaThanhToan or NotificationType.MuonSach => Ok,
        _ => Neutral
    };

    public static string Money(decimal amount) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:N0}", amount).Replace(',', '.') + "đ";

    /// <summary>Chữ viết tắt cho avatar: chữ đầu của họ và tên ("Nguyễn Văn A" → "NA").</summary>
    public static string Initials(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant()
        };
    }

    public static string Date(DateOnly date) => date.ToString("dd/MM/yyyy");

    public static string DateTimeText(DateTime value) => value.ToString("dd/MM/yyyy HH:mm");
}
