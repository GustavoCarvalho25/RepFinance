namespace RepFinance.Application.Common;

/// <summary>The requested resource does not exist. The API translates it to HTTP 404.</summary>
public sealed class NotFoundException(string message) : Exception(message);
