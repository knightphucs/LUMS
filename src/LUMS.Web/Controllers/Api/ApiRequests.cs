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

/// <summary>URL ảnh đại diện mới.</summary>
public record AvatarResult(string AvatarImage);

/// <summary>Đặt trước một đầu sách (FR-01-05).</summary>
/// <param name="BookTitleId">Id đầu sách đang hết bản sao sẵn sàng.</param>
public record CreateReservationRequest(int BookTitleId);
