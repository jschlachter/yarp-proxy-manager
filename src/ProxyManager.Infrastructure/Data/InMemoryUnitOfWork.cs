using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.Infrastructure.Data;

/// <summary>Pairs with the in-memory repositories, which have no transactions: just runs the work.</summary>
public sealed class InMemoryUnitOfWork : IUnitOfWork
{
    /// <inheritdoc />
    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default) => work(ct);
}
