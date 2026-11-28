using System.Collections.Concurrent;

using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;

namespace West94.ProxyManager.Infrastructure.Repositories;

public sealed class InMemoryAuditLogRepository : IAuditLogRepository
{
    private readonly ConcurrentQueue<AuditLogEntry> _store = new();

    public Task AppendAsync(AuditLogEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _store.Enqueue(entry);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<(IReadOnlyList<AuditLogEntry> Items, int TotalCount)> QueryAsync(
        AuditLogFilter filter, int page, int pageSize, CancellationToken ct = default) =>
        Task.FromResult(Query(_store, filter, page, pageSize));

    public Task<int> PurgeOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default)
    {
        // In-memory implementation: no-op (data is ephemeral)
        return Task.FromResult(0);
    }

    /// <summary>In-memory equivalent of the Postgres query, shared with test fakes.</summary>
    public static (IReadOnlyList<AuditLogEntry> Items, int TotalCount) Query(
        IEnumerable<AuditLogEntry> entries, AuditLogFilter filter, int page, int pageSize)
    {
        var matches = entries
            .Where(e => filter.From is null || e.OccurredAt >= filter.From)
            .Where(e => filter.To is null || e.OccurredAt <= filter.To)
            .Where(e => filter.ResourceType is null || e.ResourceType == filter.ResourceType)
            .Where(e => filter.Operation is null || e.Operation == filter.Operation)
            .Where(e => string.IsNullOrWhiteSpace(filter.Actor)
                || Contains(e.ActorName, filter.Actor) || Contains(e.ActorId, filter.Actor))
            .Where(e => string.IsNullOrWhiteSpace(filter.Search) || Contains(e.ResourceName, filter.Search))
            .OrderByDescending(e => e.OccurredAt)
            .ToList();

        IReadOnlyList<AuditLogEntry> items = matches.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return (items, matches.Count);
    }

    private static bool Contains(string? value, string term) =>
        value?.Contains(term.Trim(), StringComparison.OrdinalIgnoreCase) == true;
}
