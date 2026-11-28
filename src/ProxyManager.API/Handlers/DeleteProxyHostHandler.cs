using System.Text.Json;

using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.AggregatesModel.ProxyHostAggregate;
using West94.ProxyManager.Core.Exceptions;
using West94.ProxyManager.Core.Messages.Commands;
using West94.ProxyManager.Core.Messages.Events;
using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.API.Handlers;

public sealed class DeleteProxyHostHandler(
    IProxyHostRepository repository, IAuditLogRepository auditLog, IUnitOfWork unitOfWork)
{
    public async Task<ProxyHostDeletedEvent> Handle(DeleteProxyHostCommand command, CancellationToken ct)
    {
        var host = await repository.FindAsync(command.Id, ct)
            ?? throw new ProxyHostNotFoundException(command.Id);

        var previousState = JsonSerializer.Serialize(GetProxyHostsHandler.MapToDto(host));
        var domainNames = host.DomainNames.ToList();

        var entry = AuditLogEntry.Create(
            command.ActorId, command.ActorName, AuditOperation.Deleted, AuditResourceType.ProxyHost,
            host.Id, domainNames.FirstOrDefault(), previousState, null);

        // The removal and its audit entry are saved together or not at all (ADR 0006).
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.RemoveAsync(host.Id, token);
            await auditLog.AppendAsync(entry, token);
        }, ct);

        return new ProxyHostDeletedEvent(host.Id, domainNames, DateTimeOffset.UtcNow);
    }
}
