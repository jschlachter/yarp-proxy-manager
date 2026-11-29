using System.Text.Json;

using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.AggregatesModel.CertificateAggregate;
using West94.ProxyManager.Core.DTOs;
using West94.ProxyManager.Core.Exceptions;
using West94.ProxyManager.Core.Messages.Commands;
using West94.ProxyManager.Core.Messages.Events;
using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.API.Handlers;

public sealed class UpdateCertificateHandler(
    ICertificateRepository repository, IAuditLogRepository auditLog, IUnitOfWork unitOfWork)
{
    public async Task<(CertificateDto, CertificateUpdatedEvent)> Handle(UpdateCertificateCommand command, CancellationToken ct)
    {
        var cert = await repository.FindAsync(command.Id, ct)
            ?? throw new CertificateNotFoundException(command.Id);

        var previousState = JsonSerializer.Serialize(GetCertificatesHandler.MapToDto(cert));

        if (command.Name is not null)
            cert.Rename(command.Name);

        if (command.PassPhrase is not null)
            cert.UpdatePassPhrase(command.PassPhrase);

        // The DTO carries no passphrase, so a passphrase change is recorded without its value.
        var dto = GetCertificatesHandler.MapToDto(cert);
        var entry = AuditLogEntry.Create(
            command.ActorId, command.ActorName, AuditOperation.Updated, AuditResourceType.Certificate,
            cert.Id, cert.Name, previousState, JsonSerializer.Serialize(dto));

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.UpdateAsync(cert, token);
            await auditLog.AppendAsync(entry, token);
        }, ct);

        var @event = new CertificateUpdatedEvent(cert.Id, cert.Name, DateTimeOffset.UtcNow);
        return (dto, @event);
    }
}
