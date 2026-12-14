namespace LUMS.Core.Exceptions;

public sealed class AccountValidationException : DomainException
{
    public AccountValidationException(IReadOnlyDictionary<string, string> errors)
        : base(string.Join(" ", errors.Values))
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string> Errors { get; }
}
