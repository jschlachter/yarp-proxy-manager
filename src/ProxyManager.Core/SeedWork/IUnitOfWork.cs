namespace West94.ProxyManager.Core.SeedWork;

/// <summary>
/// Runs repository writes as one atomic unit (ADR 0006): a change and its audit entry are both
/// saved, or neither is.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Runs <paramref name="work"/> in a transaction, committing only if it completes without throwing.</summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default);
}
