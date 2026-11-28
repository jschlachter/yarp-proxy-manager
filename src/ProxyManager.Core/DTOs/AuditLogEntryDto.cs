namespace West94.ProxyManager.Core.DTOs;

/// <summary>
/// Read model for an audit entry. <c>Operation</c> and <c>ResourceType</c> are enum names;
/// <c>PreviousState</c> and <c>NewState</c> are the stored JSON strings, passed through unparsed.
/// </summary>
public sealed record AuditLogEntryDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string ActorId,
    string? ActorName,
    string Operation,
    string ResourceType,
    Guid ResourceId,
    string? ResourceName,
    string? PreviousState,
    string? NewState);
