using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.API.Tests.Unit.Fakes;

/// <summary>Runs the work; when <see cref="ThrowOnCommit"/> is set, throws afterwards to simulate a failed commit.</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public bool ThrowOnCommit { get; set; }

    public int Executions { get; private set; }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default)
    {
        Executions++;
        await work(ct);

        if (ThrowOnCommit)
            throw new InvalidOperationException("Simulated commit failure.");
    }
}
