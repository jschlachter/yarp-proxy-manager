using Microsoft.EntityFrameworkCore;
using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Infrastructure.Data;

namespace West94.ProxyManager.Infrastructure.Repositories;

/// <summary>PostgreSQL-backed repository for AuditLogEntry records.</summary>
public sealed class PostgresAuditLogRepository(ProxyManagerDbContext db) : IAuditLogRepository
{
    public async Task AppendAsync(AuditLogEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        db.AuditLogEntries.Add(entry);
        await db.SaveChangesAsync(ct);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<AuditLogEntry> Items, int TotalCount)> QueryAsync(
        AuditLogFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        IQueryable<AuditLogEntry> query = db.AuditLogEntries.AsNoTracking();

        if (filter.From is { } from)
            query = query.Where(e => e.OccurredAt >= from);
        if (filter.To is { } to)
            query = query.Where(e => e.OccurredAt <= to);
        if (filter.ResourceType is { } resourceType)
            query = query.Where(e => e.ResourceType == resourceType);
        if (filter.Operation is { } operation)
            query = query.Where(e => e.Operation == operation);
        if (!string.IsNullOrWhiteSpace(filter.Actor))
        {
            var pattern = ContainsPattern(filter.Actor);
            query = query.Where(e =>
                EF.Functions.ILike(e.ActorName!, pattern, @"\") || EF.Functions.ILike(e.ActorId, pattern, @"\"));
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = ContainsPattern(filter.Search);
            query = query.Where(e => EF.Functions.ILike(e.ResourceName!, pattern, @"\"));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.OccurredAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<int> PurgeOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default) =>
        await db.AuditLogEntries
            .Where(e => e.OccurredAt < cutoff)
            .ExecuteDeleteAsync(ct);

    /// <summary>Wraps user input in <c>%…%</c>, escaping LIKE wildcards so they match literally.</summary>
    private static string ContainsPattern(string value) =>
        "%" + value.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
}
