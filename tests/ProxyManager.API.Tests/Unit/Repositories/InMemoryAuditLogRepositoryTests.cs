using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Infrastructure.Repositories;

namespace West94.ProxyManager.API.Tests.Unit.Repositories;

[Trait("Category", "Unit")]
public class InMemoryAuditLogRepositoryTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static AuditLogEntry MakeEntry(
        AuditOperation op = AuditOperation.Created,
        AuditResourceType type = AuditResourceType.ProxyHost,
        string actorId = "sub-1",
        string? actorName = "alice",
        string? resourceName = "app.example.com",
        DateTimeOffset? at = null) =>
        AuditLogEntry.Create(actorId, actorName, op, type, Guid.NewGuid(), resourceName, null, null)
            with { OccurredAt = at ?? Now };

    private static async Task<InMemoryAuditLogRepository> Seed(params AuditLogEntry[] entries)
    {
        var repo = new InMemoryAuditLogRepository();
        foreach (var e in entries)
            await repo.AppendAsync(e);
        return repo;
    }

    [Fact]
    public async Task QueryAsync_NoFilter_ReturnsNewestFirst()
    {
        var older = MakeEntry(at: Now.AddHours(-2));
        var newest = MakeEntry(at: Now);
        var middle = MakeEntry(at: Now.AddHours(-1));
        var repo = await Seed(older, newest, middle);

        var (items, total) = await repo.QueryAsync(new AuditLogFilter(), 1, 10);

        Assert.Equal(3, total);
        Assert.Equal([newest.Id, middle.Id, older.Id], items.Select(e => e.Id));
    }

    [Fact]
    public async Task QueryAsync_MultiplePages_ReturnsPageAndFullTotal()
    {
        var entries = Enumerable.Range(0, 5).Select(i => MakeEntry(at: Now.AddMinutes(-i))).ToArray();
        var repo = await Seed(entries);

        var (page2, total) = await repo.QueryAsync(new AuditLogFilter(), 2, 2);

        Assert.Equal(5, total);
        Assert.Equal([entries[2].Id, entries[3].Id], page2.Select(e => e.Id));
    }

    [Fact]
    public async Task QueryAsync_DateRange_IncludesBoundsOnly()
    {
        var repo = await Seed(
            MakeEntry(at: Now.AddHours(-3)),
            MakeEntry(at: Now.AddHours(-2)),
            MakeEntry(at: Now.AddHours(-1)),
            MakeEntry(at: Now));

        var (items, total) = await repo.QueryAsync(new AuditLogFilter(From: Now.AddHours(-2), To: Now.AddHours(-1)), 1, 10);

        Assert.Equal(2, total);
        Assert.All(items, e => Assert.InRange(e.OccurredAt, Now.AddHours(-2), Now.AddHours(-1)));
    }

    [Fact]
    public async Task QueryAsync_ResourceType_FiltersByType()
    {
        var cert = MakeEntry(type: AuditResourceType.Certificate);
        var repo = await Seed(MakeEntry(), cert);

        var (items, _) = await repo.QueryAsync(new AuditLogFilter(ResourceType: AuditResourceType.Certificate), 1, 10);

        Assert.Equal(cert.Id, Assert.Single(items).Id);
    }

    [Fact]
    public async Task QueryAsync_Operation_FiltersByOperation()
    {
        var deleted = MakeEntry(op: AuditOperation.Deleted);
        var repo = await Seed(MakeEntry(), deleted);

        var (items, _) = await repo.QueryAsync(new AuditLogFilter(Operation: AuditOperation.Deleted), 1, 10);

        Assert.Equal(deleted.Id, Assert.Single(items).Id);
    }

    [Theory]
    [InlineData("ALI")]
    [InlineData("sub-2")]
    public async Task QueryAsync_Actor_MatchesNameOrIdCaseInsensitively(string actor)
    {
        var alice = MakeEntry(actorId: "sub-2", actorName: "Alice");
        var repo = await Seed(MakeEntry(actorId: "sub-1", actorName: "bob"), alice);

        var (items, _) = await repo.QueryAsync(new AuditLogFilter(Actor: actor), 1, 10);

        Assert.Equal(alice.Id, Assert.Single(items).Id);
    }

    [Fact]
    public async Task QueryAsync_Search_MatchesResourceNameCaseInsensitively()
    {
        var match = MakeEntry(resourceName: "Shop.Example.com");
        var repo = await Seed(MakeEntry(resourceName: "blog.test"), MakeEntry(resourceName: null), match);

        var (items, _) = await repo.QueryAsync(new AuditLogFilter(Search: "shop.example"), 1, 10);

        Assert.Equal(match.Id, Assert.Single(items).Id);
    }

    [Fact]
    public async Task QueryAsync_EmptyStore_ReturnsEmpty()
    {
        var (items, total) = await new InMemoryAuditLogRepository().QueryAsync(new AuditLogFilter(), 1, 20);

        Assert.Empty(items);
        Assert.Equal(0, total);
    }
}
