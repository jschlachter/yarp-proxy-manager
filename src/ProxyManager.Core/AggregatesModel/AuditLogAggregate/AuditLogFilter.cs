namespace West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;

/// <summary>
/// Optional filters for <see cref="IAuditLogRepository.QueryAsync"/>; a null field is not applied.
/// <paramref name="Actor"/> matches actor name or ID and <paramref name="Search"/> matches the resource
/// name, both as case-insensitive substrings.
/// </summary>
public sealed record AuditLogFilter(
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    AuditResourceType? ResourceType = null,
    AuditOperation? Operation = null,
    string? Actor = null,
    string? Search = null);
