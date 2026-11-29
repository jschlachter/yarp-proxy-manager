using System.Text.Json;

using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.AggregatesModel.ProxyHostAggregate;
using West94.ProxyManager.Core.DTOs;
using West94.ProxyManager.Core.Exceptions;
using West94.ProxyManager.Core.Messages.Commands;
using West94.ProxyManager.Core.Messages.Events;
using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.API.Handlers;

public sealed class UpdateProxyHostHandler(
    IProxyHostRepository repository, IAuditLogRepository auditLog, IUnitOfWork unitOfWork)
{
    public async Task<(ProxyHostDto, ProxyHostUpdatedEvent)> Handle(UpdateProxyHostCommand command, CancellationToken ct)
    {
        var host = await repository.FindAsync(command.Id, ct)
            ?? throw new ProxyHostNotFoundException(command.Id);

        var previousState = JsonSerializer.Serialize(GetProxyHostsHandler.MapToDto(host));

        if (command.DomainNames is not null)
            host.UpdateDomainNames(command.DomainNames);

        if (command.DestinationUri is not null)
        {
            if (!Uri.TryCreate(command.DestinationUri, UriKind.Absolute, out var parsed)
                || (parsed.Scheme != "http" && parsed.Scheme != "https"))
                throw new ProxyHostValidationException(
                    $"'{command.DestinationUri}' must be a valid absolute http or https URI.");

            host.UpdateDestination(DestinationUri.Parse(command.DestinationUri));
        }

        if (command.IsEnabled.HasValue)
        {
            if (command.IsEnabled.Value) host.Enable();
            else host.Disable();
        }

        if (command.TlsMode is not null)
        {
            if (!Enum.TryParse<TlsMode>(command.TlsMode, ignoreCase: true, out var tlsMode))
                throw new ProxyHostValidationException(
                    $"'{command.TlsMode}' is not a valid TLS mode. Use 'Manual' or 'LetsEncrypt'.");

            host.SetTlsMode(tlsMode);
        }

        // Null leaves the settings unchanged; an object with both checks null clears them.
        if (command.HealthCheck is not null)
            host.ConfigureHealthCheck(HealthCheckMapper.ToDomain(command.HealthCheck));

        var dto = GetProxyHostsHandler.MapToDto(host);
        var entry = AuditLogEntry.Create(
            command.ActorId, command.ActorName, AuditOperation.Updated, AuditResourceType.ProxyHost,
            host.Id, host.DomainNames.FirstOrDefault(), previousState, JsonSerializer.Serialize(dto));

        // The change and its audit entry are saved together or not at all (ADR 0006).
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.UpdateAsync(host, token);
            await auditLog.AppendAsync(entry, token);
        }, ct);

        var @event = new ProxyHostUpdatedEvent(
            host.Id,
            host.DomainNames.ToList(),
            host.Destination.ToString(),
            host.IsEnabled,
            DateTimeOffset.UtcNow);

        return (dto, @event);
    }
}
