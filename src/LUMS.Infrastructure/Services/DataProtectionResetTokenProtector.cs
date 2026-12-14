using System.Security.Cryptography;
using LUMS.Core.Interfaces.Common;
using Microsoft.AspNetCore.DataProtection;

namespace LUMS.Infrastructure.Services;

/// <summary>FR-00-03: token đặt lại mật khẩu được mã hóa + ký bằng ASP.NET Core Data Protection (khóa lưu theo cấu hình của host).</summary>
public class DataProtectionResetTokenProtector : IPasswordResetTokenProtector
{
    private readonly IDataProtector _protector;

    public DataProtectionResetTokenProtector(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector("LUMS.PasswordReset.v1");

    public string Protect(string payload) => _protector.Protect(payload);

    public string? Unprotect(string token)
    {
        try
        {
            return _protector.Unprotect(token);
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
