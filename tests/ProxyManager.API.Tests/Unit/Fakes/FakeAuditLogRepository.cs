using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Infrastructure.Repositories;

namespace West94.ProxyManager.API.Tests.Unit.Fakes;

internal sealed class FakeAuditLogRepository : IAuditLogRepository
{
    public List<AuditLogEntry> Entries { get; } = [];

    /// <summary>When true, <see cref="AppendAsync"/> throws to simulate a failed audit write.</summary>
    public bool ThrowOnAppend { get; set; }

    public Task AppendAsync(AuditLogEntry entry, CancellationToken ct = default)
    {
        if (ThrowOnAppend)
            throw new InvalidOperationException("Simulated audit append failure.");

        Entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<AuditLogEntry> Items, int TotalCount)> QueryAsync(
        AuditLogFilter filter, int page, int pageSize, CancellationToken ct = default) =>
        Task.FromResult(InMemoryAuditLogRepository.Query(Entries, filter, page, pageSize));

    public Task<int> PurgeOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default) =>
        Task.FromResult(0);
}
