using LUMS.Infrastructure.Services;
using Microsoft.AspNetCore.DataProtection;

namespace LUMS.Tests;

/// <summary>FR-00-03: token thật phải khứ hồi đúng và từ chối dữ liệu bị sửa/khác khóa.</summary>
public class DataProtectionResetTokenProtectorTests
{
    // Mỗi EphemeralDataProtectionProvider có vòng khóa riêng trong bộ nhớ.
    private static DataProtectionResetTokenProtector Create() => new(new EphemeralDataProtectionProvider());

    [Fact]
    public void Unprotect_ReturnsOriginalPayload()
    {
        var sut = Create();

        Assert.Equal("7|123|abc", sut.Unprotect(sut.Protect("7|123|abc")));
    }

    [Fact]
    public void Unprotect_TamperedToken_ReturnsNull()
    {
        var sut = Create();
        var token = sut.Protect("7|123|abc");
        var tampered = token[..^2] + (token[^2] == 'A' ? "B" : "A") + token[^1];

        Assert.Null(sut.Unprotect(tampered));
    }

    [Theory]
    [InlineData("")]
    [InlineData("không-phải-base64!!")]
    [InlineData("QUJD")]
    public void Unprotect_GarbageInput_ReturnsNullInsteadOfThrowing(string garbage) =>
        Assert.Null(Create().Unprotect(garbage));

    [Fact]
    public void Unprotect_TokenFromAnotherKeyRing_ReturnsNull() =>
        Assert.Null(Create().Unprotect(Create().Protect("7|123|abc")));

    [Fact]
    public void Protect_OutputIsUrlSafe()
    {
        var token = Create().Protect(new string('x', 200));

        Assert.DoesNotContain('+', token);
        Assert.DoesNotContain('/', token);
        Assert.DoesNotContain('=', token);
    }
}
