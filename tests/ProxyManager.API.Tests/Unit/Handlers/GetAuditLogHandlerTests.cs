using West94.ProxyManager.API.Handlers;
using West94.ProxyManager.API.Tests.Unit.Fakes;
using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.Messages.Queries;

namespace West94.ProxyManager.API.Tests.Unit.Handlers;

[Trait("Category", "Unit")]
public class GetAuditLogHandlerTests
{
    private static AuditLogEntry Entry(AuditResourceType type, string name, DateTimeOffset at) =>
        AuditLogEntry.Create("sub-1", "alice", AuditOperation.Updated, type, Guid.NewGuid(), name, "{\"a\":1}", "{\"a\":2}")
            with { OccurredAt = at };

    [Fact]
    public async Task Handle_PassesFiltersAndReturnsPageWithTotals()
    {
        var now = DateTimeOffset.UtcNow;
        var repo = new FakeAuditLogRepository();
        repo.Entries.AddRange(
        [
            Entry(AuditResourceType.Certificate, "cert-a", now.AddMinutes(-3)),
            Entry(AuditResourceType.Certificate, "cert-b", now.AddMinutes(-2)),
            Entry(AuditResourceType.Certificate, "cert-c", now.AddMinutes(-1)),
            Entry(AuditResourceType.ProxyHost, "cert-like.example.com", now),
        ]);
        var handler = new GetAuditLogHandler(repo);

        var result = await handler.Handle(
            new GetAuditLogQuery(null, null, AuditResourceType.Certificate, AuditOperation.Updated, "ALICE", "cert", Page: 2, PageSize: 2),
            CancellationToken.None);

        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.Page);
        Assert.Equal(2, result.PageSize);
        var dto = Assert.Single(result.Items);
        Assert.Equal("cert-a", dto.ResourceName);
        Assert.Equal("Certificate", dto.ResourceType);
        Assert.Equal("Updated", dto.Operation);
        Assert.Equal("alice", dto.ActorName);
        Assert.Equal("sub-1", dto.ActorId);
        Assert.Equal("{\"a\":1}", dto.PreviousState);
        Assert.Equal("{\"a\":2}", dto.NewState);
    }
}
