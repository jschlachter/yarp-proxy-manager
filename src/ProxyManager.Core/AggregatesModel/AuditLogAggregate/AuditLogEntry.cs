namespace West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;

public enum AuditOperation { Created, Updated, Deleted }

/// <summary>The kind of resource an audit entry describes (ADR 0006).</summary>
public enum AuditResourceType { ProxyHost, Certificate }

public sealed record AuditLogEntry
{
    public Guid Id { get; init; }
    public string ActorId { get; init; } = string.Empty;

    /// <summary>Human-readable actor (the token's <c>preferred_username</c>); null on entries written before ADR 0006.</summary>
    public string? ActorName { get; init; }
    public AuditOperation Operation { get; init; }
    public AuditResourceType ResourceType { get; init; }
    public Guid ResourceId { get; init; }

    /// <summary>Resource name captured at write time, so deleted resources stay identifiable.</summary>
    public string? ResourceName { get; init; }
    public string? PreviousState { get; init; }
    public string? NewState { get; init; }
    public DateTimeOffset OccurredAt { get; init; }

    private AuditLogEntry() { }

    /// <summary>Creates a new immutable audit log entry stamped with the current UTC time.</summary>
    public static AuditLogEntry Create(
        string actorId,
        string? actorName,
        AuditOperation operation,
        AuditResourceType resourceType,
        Guid resourceId,
        string? resourceName,
        string? previousState,
        string? newState)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);

        return new AuditLogEntry
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            ActorName = actorName,
            Operation = operation,
            ResourceType = resourceType,
            ResourceId = resourceId,
            ResourceName = resourceName,
            PreviousState = previousState,
            NewState = newState,
            OccurredAt = DateTimeOffset.UtcNow
        };
    }
}
