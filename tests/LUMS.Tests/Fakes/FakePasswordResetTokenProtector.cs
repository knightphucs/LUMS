using LUMS.Core.Interfaces.Common;

namespace LUMS.Tests.Fakes;

/// <summary>Protector đảo ngược được, đủ cho unit test của PasswordResetService (không dùng Data Protection thật).</summary>
public sealed class FakePasswordResetTokenProtector : IPasswordResetTokenProtector
{
    private const string Prefix = "fake:";

    public string Protect(string payload) => Prefix + payload;

    public string? Unprotect(string token) =>
        token.StartsWith(Prefix, StringComparison.Ordinal) ? token[Prefix.Length..] : null;
}
