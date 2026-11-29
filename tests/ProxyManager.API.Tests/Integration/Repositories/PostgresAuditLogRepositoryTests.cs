using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;
using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Infrastructure.Data;
using West94.ProxyManager.Infrastructure.Extensions;
using West94.ProxyManager.Infrastructure.Options;

namespace West94.ProxyManager.API.Tests.Integration.Repositories;

[Trait("Category", "Integration")]
public sealed class PostgresAuditLogRepositoryTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithDatabase("proxymanager_test")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    private IServiceScope _scope = null!;
    private ProxyManagerDbContext _db = null!;
    private IAuditLogRepository _repo = null!;

    async ValueTask IAsyncLifetime.InitializeAsync()
    {
        await _postgres.StartAsync();

        var services = new ServiceCollection();
        services.AddSingleton<IOptions<DatabaseOptions>>(
            new OptionsWrapper<DatabaseOptions>(new DatabaseOptions { ConnectionString = _postgres.GetConnectionString() }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddProxyManagerInfrastructure();

        var provider = services.BuildServiceProvider();
        _scope = provider.CreateScope();

        _db = _scope.ServiceProvider.GetRequiredService<ProxyManagerDbContext>();
        await _db.Database.MigrateAsync();

        _repo = _scope.ServiceProvider.GetRequiredService<IAuditLogRepository>();
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        _scope.Dispose();
        await _postgres.DisposeAsync();
    }

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static AuditLogEntry MakeEntry(
        AuditResourceType type = AuditResourceType.ProxyHost,
        string actorId = "actor-test",
        string? actorName = null,
        string? resourceName = null,
        DateTimeOffset? at = null)
    {
        var entry = AuditLogEntry.Create(actorId, actorName, AuditOperation.Created, type, Guid.NewGuid(), resourceName, null, null);
        return at is null ? entry : entry with { OccurredAt = at.Value };
    }

    private Task<(IReadOnlyList<AuditLogEntry> Items, int TotalCount)> Query(AuditLogFilter filter, int page = 1, int pageSize = 50) =>
        _repo.QueryAsync(filter, page, pageSize);

    [Fact]
    public async Task AppendAsync_And_QueryAsync_RoundTripAllFields()
    {
        var entry = AuditLogEntry.Create(
            "sub-1", "alice", AuditOperation.Updated, AuditResourceType.Certificate, Guid.NewGuid(), "my-cert", "{\"a\":1}", "{\"a\":2}");

        await _repo.AppendAsync(entry);
        var (items, _) = await Query(new AuditLogFilter());

        var read = Assert.Single(items);
        Assert.Equal(entry.ResourceId, read.ResourceId);
        Assert.Equal(AuditResourceType.Certificate, read.ResourceType);
        Assert.Equal("my-cert", read.ResourceName);
        Assert.Equal("alice", read.ActorName);
        Assert.Equal(AuditOperation.Updated, read.Operation);
    }

    [Fact]
    public async Task QueryAsync_Pagination_ReturnsNewestFirstWithTotal()
    {
        var entries = Enumerable.Range(0, 5).Select(i => MakeEntry(at: Now.AddMinutes(-i))).ToList();
        foreach (var e in entries)
            await _repo.AppendAsync(e);

        var (page2, total) = await Query(new AuditLogFilter(), page: 2, pageSize: 2);

        Assert.Equal(5, total);
        Assert.Equal([entries[2].Id, entries[3].Id], page2.Select(e => e.Id));
    }

    [Fact]
    public async Task QueryAsync_DateRange_ExcludesEntriesOutside()
    {
        await _repo.AppendAsync(MakeEntry(at: Now.AddHours(-3)));
        await _repo.AppendAsync(MakeEntry(at: Now.AddHours(-2)));
        await _repo.AppendAsync(MakeEntry(at: Now.AddHours(-1)));
        await _repo.AppendAsync(MakeEntry(at: Now));

        var (_, total) = await Query(new AuditLogFilter(From: Now.AddHours(-2.5), To: Now.AddMinutes(-30)));

        Assert.Equal(2, total);
    }

    [Fact]
    public async Task QueryAsync_ResourceType_FiltersByType()
    {
        await _repo.AppendAsync(MakeEntry());
        var cert = MakeEntry(type: AuditResourceType.Certificate);
        await _repo.AppendAsync(cert);

        var (items, _) = await Query(new AuditLogFilter(ResourceType: AuditResourceType.Certificate));

        Assert.Equal(cert.Id, Assert.Single(items).Id);
    }

    [Theory]
    [InlineData("ALI")]
    [InlineData("SUB-ALICE")]
    public async Task QueryAsync_Actor_ILikeOnNameOrId(string actor)
    {
        await _repo.AppendAsync(MakeEntry(actorId: "sub-bob", actorName: "bob"));
        var alice = MakeEntry(actorId: "sub-alice", actorName: "Alice");
        await _repo.AppendAsync(alice);

        var (items, _) = await Query(new AuditLogFilter(Actor: actor));

        Assert.Equal(alice.Id, Assert.Single(items).Id);
    }

    [Fact]
    public async Task QueryAsync_Search_ILikeOnResourceName()
    {
        await _repo.AppendAsync(MakeEntry(resourceName: "blog.test"));
        await _repo.AppendAsync(MakeEntry(resourceName: null));
        var shop = MakeEntry(resourceName: "Shop.Example.com");
        await _repo.AppendAsync(shop);

        var (items, _) = await Query(new AuditLogFilter(Search: "shop.EXAMPLE"));

        Assert.Equal(shop.Id, Assert.Single(items).Id);
    }

    [Theory]
    [InlineData("100%")]
    [InlineData("a_b")]
    public async Task QueryAsync_Search_TreatsWildcardsLiterally(string search)
    {
        var literal = MakeEntry(resourceName: $"x-{search}-y");
        await _repo.AppendAsync(literal);
        await _repo.AppendAsync(MakeEntry(resourceName: "100 percent axb"));

        var (items, _) = await Query(new AuditLogFilter(Search: search));

        Assert.Equal(literal.Id, Assert.Single(items).Id);
    }

    [Fact]
    public async Task PurgeOlderThanAsync_DeletesOnlyOldEntries()
    {
        await _repo.AppendAsync(MakeEntry(at: DateTimeOffset.UtcNow.AddDays(-100)));
        await _repo.AppendAsync(MakeEntry(at: DateTimeOffset.UtcNow));

        var deleted = await _repo.PurgeOlderThanAsync(DateTimeOffset.UtcNow.AddDays(-91));

        Assert.Equal(1, deleted);
        var (_, total) = await Query(new AuditLogFilter());
        Assert.Equal(1, total);
    }

    [Fact]
    public async Task GeneralizeAuditLogMigration_BackfillsExistingRowsAsProxyHost()
    {
        var migrator = _db.GetService<IMigrator>();
        await migrator.MigrateAsync("AddProxyHostHealthCheck");

        var id = Guid.NewGuid();
        var hostId = Guid.NewGuid();
        await _db.Database.ExecuteSqlAsync($"""
            INSERT INTO audit_log_entries ("Id", actor_id, operation, proxy_host_id, occurred_at)
            VALUES ({id}, 'legacy-sub', 1, {hostId}, now())
            """);

        await migrator.MigrateAsync();

        var (items, _) = await Query(new AuditLogFilter());
        var row = Assert.Single(items);
        Assert.Equal(id, row.Id);
        Assert.Equal(AuditResourceType.ProxyHost, row.ResourceType);
        Assert.Equal(hostId, row.ResourceId);
        Assert.Null(row.ActorName);
        Assert.Null(row.ResourceName);
    }
}
