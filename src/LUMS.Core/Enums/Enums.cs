namespace LUMS.Core.Enums;

public enum Role
{
    DocGia,
    ThuThu,
    Admin
}

public enum ReaderType
{
    SinhVien,
    GiangVien
}

public enum AccountStatus
{
    ChoXacNhan,
    HoatDong,
    Khoa
}

public enum CopyStatus
{
    SanSang,
    DangDuocMuon,
    DangGiuCho,
    Hong,
    Mat
}

public enum LoanStatus
{
    DangMuon,
    DaTra,
    QuaHan
}

public enum ReservationStatus
{
    DangCho,
    SanSangNhanSach,
    DaHuy,
    DaHoanTat
}

public enum FineType
{
    TreHan,
    Hong,
    Mat
}

public enum PaymentStatus
{
    ChuaThanhToan,
    DaThanhToan
}

public enum NotificationType
{
    MuonSach,
    SapDenHan,
    QuaHan,
    SachSanSang,
    HetHanGiuCho,
    PhieuPhat,
    DaThanhToan,
    TaiKhoanCho,
    TongHopQuaHan,
    SachHongMat
}
