using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.DTOs;
using West94.ProxyManager.Core.Messages.Queries;

namespace West94.ProxyManager.API.Handlers;

public sealed class GetAuditLogHandler(IAuditLogRepository repository)
{
    /// <summary>Maps the query to a repository filter and returns the requested page with its total count.</summary>
    public async Task<PagedResult<AuditLogEntryDto>> Handle(GetAuditLogQuery query, CancellationToken ct)
    {
        var filter = new AuditLogFilter(query.From, query.To, query.ResourceType, query.Operation, query.Actor, query.Search);
        var (items, total) = await repository.QueryAsync(filter, query.Page, query.PageSize, ct);

        return new PagedResult<AuditLogEntryDto>(items.Select(MapToDto).ToList(), total, query.Page, query.PageSize);
    }

    internal static AuditLogEntryDto MapToDto(AuditLogEntry e) => new(
        e.Id, e.OccurredAt, e.ActorId, e.ActorName, e.Operation.ToString(), e.ResourceType.ToString(),
        e.ResourceId, e.ResourceName, e.PreviousState, e.NewState);
}
