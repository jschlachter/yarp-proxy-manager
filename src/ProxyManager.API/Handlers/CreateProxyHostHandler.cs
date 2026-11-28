using System.Text.Json;

using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.AggregatesModel.ProxyHostAggregate;
using West94.ProxyManager.Core.DTOs;
using West94.ProxyManager.Core.Exceptions;
using West94.ProxyManager.Core.Messages.Commands;
using West94.ProxyManager.Core.Messages.Events;
using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.API.Handlers;

public sealed class CreateProxyHostHandler(
    IProxyHostRepository repository, IAuditLogRepository auditLog, IUnitOfWork unitOfWork)
{
    public async Task<(ProxyHostDto, ProxyHostCreatedEvent)> Handle(CreateProxyHostCommand command, CancellationToken ct)
    {
        var domains = command.DomainNames.ToList();

        if (domains.Count == 0)
            throw new ProxyHostValidationException("At least one domain name is required.");

        if (!Uri.TryCreate(command.DestinationUri, UriKind.Absolute, out var parsed)
            || (parsed.Scheme != "http" && parsed.Scheme != "https"))
            throw new ProxyHostValidationException(
                $"'{command.DestinationUri}' must be a valid absolute http or https URI.");

        var all = await repository.GetAllAsync(ct);
        var conflicting = all
            .SelectMany(h => h.DomainNames)
            .FirstOrDefault(d => domains.Contains(d, StringComparer.OrdinalIgnoreCase));

        if (conflicting is not null)
            throw new ProxyHostConflictException(conflicting);

        var tlsMode = TlsMode.Manual;
        if (!string.IsNullOrWhiteSpace(command.TlsMode) && !Enum.TryParse(command.TlsMode, ignoreCase: true, out tlsMode))
            throw new ProxyHostValidationException(
                $"'{command.TlsMode}' is not a valid TLS mode. Use 'Manual' or 'LetsEncrypt'.");

        var healthCheck = HealthCheckMapper.ToDomain(command.HealthCheck);
        var destination = DestinationUri.Parse(command.DestinationUri);
        var host = ProxyHost.Create(domains, destination, tlsMode: tlsMode, healthCheck: healthCheck);
        var dto = GetProxyHostsHandler.MapToDto(host);
        var entry = AuditLogEntry.Create(
            command.ActorId, command.ActorName, AuditOperation.Created, AuditResourceType.ProxyHost,
            host.Id, host.DomainNames.FirstOrDefault(), null, JsonSerializer.Serialize(dto));

        // The host and its audit entry are saved together or not at all (ADR 0006).
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.AddAsync(host, token);
            await auditLog.AppendAsync(entry, token);
        }, ct);

        var @event = new ProxyHostCreatedEvent(
            host.Id,
            host.DomainNames.ToList(),
            host.Destination.ToString(),
            host.IsEnabled,
            DateTimeOffset.UtcNow);

        return (dto, @event);
    }
}
