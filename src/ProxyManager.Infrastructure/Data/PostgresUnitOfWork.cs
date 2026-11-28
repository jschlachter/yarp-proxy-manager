using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.Infrastructure.Data;

/// <summary>
/// Opens a database transaction on the scoped <see cref="ProxyManagerDbContext"/>. The repositories
/// share that context, so their own <c>SaveChangesAsync</c> calls join the transaction.
/// </summary>
public sealed class PostgresUnitOfWork(ProxyManagerDbContext db) : IUnitOfWork
{
    /// <inheritdoc />
    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default)
    {
        // An exception skips CommitAsync; disposing the uncommitted transaction rolls it back.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await work(ct);
        await tx.CommitAsync(ct);
    }
}
