using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;

namespace West94.ProxyManager.Core.Messages.Queries;

/// <summary>Returns one page of audit entries matching the filters, newest first (ADR 0006). Null filters are not applied.</summary>
public sealed record GetAuditLogQuery(
    DateTimeOffset? From,
    DateTimeOffset? To,
    AuditResourceType? ResourceType,
    AuditOperation? Operation,
    string? Actor,
    string? Search,
    int Page = 1,
    int PageSize = 25);
