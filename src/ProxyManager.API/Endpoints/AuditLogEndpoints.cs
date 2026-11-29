using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

using West94.ProxyManager.API.Options;
using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.DTOs;
using West94.ProxyManager.Core.Messages.Queries;

namespace West94.ProxyManager.Endpoints;

public static class AuditLogEndpoints
{
    private const int MaxPageSize = 100;

    /// <summary>Maps <c>GET /api/audit-log</c>, readable by administrators only (ADR 0006).</summary>
    public static IEndpointRouteBuilder MapAuditLogEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/audit-log")
            .WithTags("AuditLog")
            .RequireAuthorization(AdminAuthorizationOptions.PolicyName);

        group.MapGet("/", async Task<Results<Ok<PagedResult<AuditLogEntryDto>>, ProblemHttpResult>> (
            IMessageBus bus,
            DateTimeOffset? from,
            DateTimeOffset? to,
            string? resourceType,
            string? operation,
            string? actor,
            string? search,
            int page = 1,
            int pageSize = 25,
            CancellationToken ct = default) =>
        {
            if (page < 1)
                return Invalid("'page' must be at least 1.");
            if (pageSize is < 1 or > MaxPageSize)
                return Invalid($"'pageSize' must be between 1 and {MaxPageSize}.");
            if (from > to)
                return Invalid("'from' must not be later than 'to'.");
            if (!TryParseOptional<AuditResourceType>(resourceType, out var parsedType))
                return Invalid($"'resourceType' must be one of: {string.Join(", ", Enum.GetNames<AuditResourceType>())}.");
            if (!TryParseOptional<AuditOperation>(operation, out var parsedOperation))
                return Invalid($"'operation' must be one of: {string.Join(", ", Enum.GetNames<AuditOperation>())}.");

            var query = new GetAuditLogQuery(from, to, parsedType, parsedOperation, actor, search, page, pageSize);
            var result = await bus.InvokeAsync<PagedResult<AuditLogEntryDto>>(query, ct);
            return TypedResults.Ok(result);
        });

        return app;
    }

    private static ProblemHttpResult Invalid(string detail) =>
        TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Validation error", detail: detail);

    /// <summary>Parses an enum name ignoring case; empty input is "not set". Numeric strings are rejected.</summary>
    private static bool TryParseOptional<TEnum>(string? value, out TEnum? parsed) where TEnum : struct, Enum
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;
        if (!Enum.TryParse<TEnum>(value, ignoreCase: true, out var result) || !Enum.IsDefined(result) || char.IsDigit(value.Trim()[0]))
            return false;

        parsed = result;
        return true;
    }
}
