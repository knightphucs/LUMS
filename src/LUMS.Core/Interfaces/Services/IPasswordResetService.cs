namespace LUMS.Core.Interfaces.Services;

public interface IPasswordResetService
{
    /// <summary>
    /// Tạo liên kết đặt lại mật khẩu cho Email/MSSV (FR-00-03). LUÔN trả về một token, kể cả khi tài khoản không
    /// tồn tại hoặc không hoạt động (token giả, sẽ bị từ chối khi dùng) — để phản hồi không lộ tài khoản có tồn tại hay không.
    /// </summary>
    Task<string> RequestResetAsync(string identifier, CancellationToken ct = default);

    /// <summary>Token còn hợp lệ (đúng chữ ký, chưa hết hạn, chưa dùng) và tài khoản vẫn hoạt động.</summary>
    Task<bool> IsTokenValidAsync(string token, CancellationToken ct = default);

    /// <summary>Đặt mật khẩu mới bằng token. Sai/hết hạn/đã dùng token hoặc mật khẩu không hợp lệ → DomainException.</summary>
    Task ResetPasswordAsync(string token, string newPassword, string confirmPassword, CancellationToken ct = default);
}
