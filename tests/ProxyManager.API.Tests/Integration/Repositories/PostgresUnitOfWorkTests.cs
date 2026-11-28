using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;
using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.AggregatesModel.ProxyHostAggregate;
using West94.ProxyManager.Core.SeedWork;
using West94.ProxyManager.Infrastructure.Data;
using West94.ProxyManager.Infrastructure.Extensions;
using West94.ProxyManager.Infrastructure.Options;

namespace West94.ProxyManager.API.Tests.Integration.Repositories;

/// <summary>A change and its audit entry are saved together or not at all (ADR 0006).</summary>
[Trait("Category", "Integration")]
public sealed class PostgresUnitOfWorkTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithDatabase("proxymanager_test")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    private ServiceProvider _provider = null!;

    async ValueTask IAsyncLifetime.InitializeAsync()
    {
        await _postgres.StartAsync();

        var services = new ServiceCollection();
        services.AddSingleton<IOptions<DatabaseOptions>>(
            new OptionsWrapper<DatabaseOptions>(new DatabaseOptions { ConnectionString = _postgres.GetConnectionString() }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddProxyManagerInfrastructure();
        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ProxyManagerDbContext>().Database.MigrateAsync();
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await _provider.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    /// <summary>Adds a host and its audit entry in one unit of work, optionally throwing before commit.</summary>
    private async Task<Guid> AddHostWithAudit(bool fail)
    {
        using var scope = _provider.CreateScope();
        var sp = scope.ServiceProvider;
        var host = ProxyHost.Create(["uow.example.com"], DestinationUri.Parse("http://backend:8080"));
        var entry = AuditLogEntry.Create(
            "actor", "alice", AuditOperation.Created, AuditResourceType.ProxyHost, host.Id, "uow.example.com", null, "{}");

        var work = sp.GetRequiredService<IUnitOfWork>().ExecuteInTransactionAsync(async ct =>
        {
            await sp.GetRequiredService<IProxyHostRepository>().AddAsync(host, ct);
            await sp.GetRequiredService<IAuditLogRepository>().AppendAsync(entry, ct);
            if (fail)
                throw new InvalidOperationException("boom");
        });

        if (fail)
            await Assert.ThrowsAsync<InvalidOperationException>(() => work);
        else
            await work;

        return host.Id;
    }

    /// <summary>Counts the host and audit rows for <paramref name="hostId"/> from a fresh scope.</summary>
    private async Task<(int Hosts, int Entries)> CountRows(Guid hostId)
    {
        using var scope = _provider.CreateScope();
        var sp = scope.ServiceProvider;
        var host = await sp.GetRequiredService<IProxyHostRepository>().FindAsync(hostId);
        var entries = await sp.GetRequiredService<ProxyManagerDbContext>().AuditLogEntries
            .CountAsync(e => e.ResourceId == hostId);
        return (host is null ? 0 : 1, entries);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WorkThrows_RollsBackBothRows()
    {
        var hostId = await AddHostWithAudit(fail: true);

        Assert.Equal((0, 0), await CountRows(hostId));
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_WorkCompletes_CommitsBothRows()
    {
        var hostId = await AddHostWithAudit(fail: false);

        Assert.Equal((1, 1), await CountRows(hostId));
    }
}
