namespace RepFinance.Domain.Exceptions;

/// <summary>
/// A business rule was violated (e.g. "the billing period is already published").
/// Invalid input values (null, negative, out of range) use guard clauses / ArgumentException instead.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }

    public DomainException(string message, Exception innerException) : base(message, innerException) { }
}
