using LUMS.Core.Interfaces.Common;

namespace LUMS.Tests.Fakes;

public sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password)
    {
        return $"FAKE_HASH:{password}";
    }

    public bool Verify(string passwordHash, string password)
    {
        return passwordHash == Hash(password);
    }
}