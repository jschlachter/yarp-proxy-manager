using System.Text.Json;

using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.AggregatesModel.CertificateAggregate;
using West94.ProxyManager.Core.Exceptions;
using West94.ProxyManager.Core.Messages.Commands;
using West94.ProxyManager.Core.Messages.Events;
using West94.ProxyManager.Core.SeedWork;

namespace West94.ProxyManager.API.Handlers;

public sealed class DeleteCertificateHandler(
    ICertificateRepository repository, IAuditLogRepository auditLog, IUnitOfWork unitOfWork)
{
    public async Task<CertificateDeletedEvent> Handle(DeleteCertificateCommand command, CancellationToken ct)
    {
        var cert = await repository.FindAsync(command.Id, ct)
            ?? throw new CertificateNotFoundException(command.Id);

        var entry = AuditLogEntry.Create(
            command.ActorId, command.ActorName, AuditOperation.Deleted, AuditResourceType.Certificate,
            cert.Id, cert.Name, JsonSerializer.Serialize(GetCertificatesHandler.MapToDto(cert)), null);

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.RemoveAsync(cert.Id, token);
            await auditLog.AppendAsync(entry, token);
        }, ct);

        // Blob cleanup is event-driven: Files subscribes to CertificateDeletedEvent and deletes by
        // owner. This handler no longer needs Files credentials or liveness to delete a certificate.
        return new CertificateDeletedEvent(cert.Id, DateTimeOffset.UtcNow);
    }
}
