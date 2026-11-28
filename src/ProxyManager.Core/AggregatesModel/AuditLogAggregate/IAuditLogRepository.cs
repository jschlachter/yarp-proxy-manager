namespace West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;

public interface IAuditLogRepository
{
    Task AppendAsync(AuditLogEntry entry, CancellationToken ct = default);

    /// <summary>Returns one page of entries matching <paramref name="filter"/>, newest first, plus the total match count.</summary>
    Task<(IReadOnlyList<AuditLogEntry> Items, int TotalCount)> QueryAsync(
        AuditLogFilter filter, int page, int pageSize, CancellationToken ct = default);

    /// <summary>Deletes all entries with OccurredAt before <paramref name="cutoff"/>. Returns the count of deleted rows.</summary>
    Task<int> PurgeOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default);
}
