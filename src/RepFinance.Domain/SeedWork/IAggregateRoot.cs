namespace RepFinance.Domain.SeedWork;

/// <summary>
/// Marks the entry point of a consistency boundary. Repositories exist only for aggregate roots,
/// and children (e.g. an Expense) are only changed through their root (the BillingPeriod).
/// </summary>
public interface IAggregateRoot { }
