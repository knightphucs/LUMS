using LUMS.Core.Enums;

namespace LUMS.Web.Controllers.Api;

/// <summary>Thông tin đăng nhập qua API.</summary>
/// <param name="Identifier">Email hoặc mã thẻ/mã nhân viên.</param>
/// <param name="Password">Mật khẩu.</param>
/// <param name="RememberMe">Giữ đăng nhập sau khi đóng trình duyệt.</param>
public record LoginRequest(string Identifier, string Password, bool RememberMe = false);

/// <summary>Người dùng đang đăng nhập (lấy từ cookie phiên).</summary>
public record CurrentUserDto(int Id, string FullName, string Code, string Role, string? AvatarImage);

/// <summary>Danh sách bản sao đã quét ở quầy Mượn/Trả. <c>ReaderCode</c> có thể trống nếu chỉ trả sách.</summary>
public record CirculationRequest(string? ReaderCode, List<string> CopyIds);

/// <summary>Cho Độc giả mượn một bản sao.</summary>
public record CheckOutRequest(string ReaderCode, string CopyId);

/// <summary>Nhận trả một bản sao.</summary>
public record CheckInRequest(string CopyId);

/// <summary>Thêm bản sao cho đầu sách có sẵn.</summary>
public record AddCopiesRequest(int Count);

/// <summary>Id đầu sách vừa tạo.</summary>
public record CreatedBookResult(int Id);

/// <summary>Mã các bản sao vừa tạo.</summary>
public record AddCopiesResult(IReadOnlyList<string> CopyIds);

public record RestoreCopyResult(string Message);

/// <summary>URL ảnh đại diện mới.</summary>
public record AvatarResult(string AvatarImage);

/// <summary>Đặt trước một đầu sách (FR-01-05).</summary>
/// <param name="BookTitleId">Id đầu sách đang hết bản sao sẵn sàng.</param>
public record CreateReservationRequest(int BookTitleId);

/// <summary>Ghi nhận bản sao đang được mượn bị Hỏng / Mất (FR-02-04).</summary>
/// <param name="CopyId">Mã bản sao.</param>
/// <param name="Type"><c>Hong</c> hoặc <c>Mat</c>.</param>
/// <param name="Amount">Số tiền phạt (VND); bỏ trống = phí mặc định theo Quy định.</param>
/// <param name="Note">Ghi chú (tối đa 500 ký tự).</param>
public record RecordIncidentApiRequest(string CopyId, FineType Type, decimal? Amount = null, string? Note = null);

/// <summary>Đăng ký tài khoản Độc giả (FR-00-02). Tài khoản mới ở trạng thái "Chờ xác nhận" cho đến khi Admin duyệt.</summary>
/// <param name="FullName">Họ và tên (tối đa 100 ký tự).</param>
/// <param name="Code">MSSV / mã nhân viên (tối đa 20 ký tự).</param>
/// <param name="Email">Email (tối đa 100 ký tự).</param>
/// <param name="Password">Mật khẩu 8–100 ký tự.</param>
/// <param name="ConfirmPassword">Nhập lại mật khẩu, phải trùng <c>Password</c>.</param>
/// <param name="ReaderType"><c>SinhVien</c> hoặc <c>GiangVien</c>.</param>
public record RegisterApiRequest(
    string FullName, string Code, string Email, string Password, string ConfirmPassword, ReaderType ReaderType);

/// <summary>Kết quả đăng ký thành công.</summary>
public record RegisterApiResponse(string Message);

/// <summary>Tiền phạt của Độc giả (VND).</summary>
/// <param name="OverdueFines">Phạt quá hạn tạm tính của các sách đang mượn.</param>
/// <param name="UnpaidFines">Phiếu phạt đã ghi nhận nhưng chưa thanh toán.</param>
/// <param name="Total">Tổng hai khoản trên.</param>
public record MyFinesDto(decimal OverdueFines, decimal UnpaidFines, decimal Total);

/// <summary>Số lượt giữ chỗ quá hạn vừa được giải phóng.</summary>
public record ExpireHoldsResult(int Expired);

/// <summary>Yêu cầu liên kết đặt lại mật khẩu (FR-00-03).</summary>
/// <param name="Identifier">Email hoặc MSSV / Mã nhân viên.</param>
public record ForgotPasswordRequest(string Identifier);

/// <summary>Đặt mật khẩu mới bằng token từ liên kết đặt lại (FR-00-03).</summary>
public record ResetPasswordRequest(string Token, string NewPassword, string ConfirmPassword);

/// <summary>Phản hồi chung cho yêu cầu quên mật khẩu; <c>DemoLink</c> chỉ có khi bật PasswordReset:ShowDemoLink (bản demo chưa có email).</summary>
public record ForgotPasswordResponse(string Message, string? DemoLink);
