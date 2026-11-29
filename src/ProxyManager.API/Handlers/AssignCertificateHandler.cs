using System.Text.Json;

using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.AggregatesModel.CertificateAggregate;
using West94.ProxyManager.Core.AggregatesModel.ProxyHostAggregate;
using West94.ProxyManager.Core.DTOs;
using West94.ProxyManager.Core.Exceptions;
using West94.ProxyManager.Core.Messages.Commands;
using West94.ProxyManager.Core.Messages.Events;
using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.API.Handlers;

public sealed class AssignCertificateHandler(
    IProxyHostRepository hostRepository,
    ICertificateRepository certRepository,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork)
{
    public async Task<(ProxyHostDto, ProxyHostUpdatedEvent)> Handle(AssignCertificateCommand command, CancellationToken ct)
    {
        var host = await hostRepository.FindAsync(command.ProxyHostId, ct)
            ?? throw new ProxyHostNotFoundException(command.ProxyHostId);

        if (command.CertificateId is not null)
        {
            _ = await certRepository.FindAsync(command.CertificateId.Value, ct)
                ?? throw new CertificateNotFoundException(command.CertificateId.Value);
        }

        var previousState = JsonSerializer.Serialize(GetProxyHostsHandler.MapToDto(host));
        host.AssignCertificate(command.CertificateId);
        var dto = GetProxyHostsHandler.MapToDto(host);

        // Assignment changes live TLS, so it is audited as an update to the host (ADR 0006).
        var entry = AuditLogEntry.Create(
            command.ActorId, command.ActorName, AuditOperation.Updated, AuditResourceType.ProxyHost,
            host.Id, host.DomainNames.FirstOrDefault(), previousState, JsonSerializer.Serialize(dto));

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await hostRepository.UpdateAsync(host, token);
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
