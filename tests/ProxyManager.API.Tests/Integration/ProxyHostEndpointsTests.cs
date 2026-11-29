using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using West94.ProxyManager.API.Tests.Helpers;
using West94.ProxyManager.API.Tests.Unit.Fakes;
using West94.ProxyManager.Core.AggregatesModel.AuditLogAggregate;
using West94.ProxyManager.Core.AggregatesModel.ProxyHostAggregate;
using West94.ProxyManager.Core.DTOs;

namespace West94.ProxyManager.API.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class ProxyHostEndpointsTests : IAsyncDisposable
{
    private readonly TestWebAppFactory _factory;
    private readonly HttpClient _client;

    public ProxyHostEndpointsTests()
    {
        _factory = new TestWebAppFactory();
        _client = _factory.CreateClient(new() { AllowAutoRedirect = false });
    }

    private async Task<Guid> SeedHostAsync(string domain = "integration-test.example.com")
    {
        var repo = _factory.Services.GetRequiredService<IProxyHostRepository>();
        var host = ProxyHost.Create([domain], DestinationUri.Parse("http://backend:8080"));
        await repo.AddAsync(host);
        return host.Id;
    }

    [Fact]
    public async Task GetProxyHosts_WithValidToken_Returns200WithPagedResult()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());

        var response = await _client.GetAsync("/api/proxyhosts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<PagedResult<ProxyHostDto>>();
        Assert.NotNull(result);
        Assert.NotNull(result.Items);
    }

    [Fact]
    public async Task GetProxyHosts_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync("/api/proxyhosts");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetProxyHostById_WithValidTokenAndExistingId_Returns200()
    {
        var seededId = await SeedHostAsync("byid-test.example.com");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());

        var response = await _client.GetAsync($"/api/proxyhosts/{seededId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ProxyHostDto>();
        Assert.NotNull(result);
        Assert.Equal(seededId, result.Id);
    }

    [Fact]
    public async Task GetProxyHostById_WithUnknownId_Returns404()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());

        var response = await _client.GetAsync($"/api/proxyhosts/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // --- US2: POST /api/proxyhosts ---

    [Fact]
    public async Task CreateProxyHost_WithValidBody_Returns201WithLocationHeader()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());
        var body = new { domainNames = new[] { "create-test.example.com" }, destinationUri = "http://backend:8080" };

        var response = await _client.PostAsJsonAsync("/api/proxyhosts", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var dto = await response.Content.ReadFromJsonAsync<ProxyHostDto>();
        Assert.NotNull(dto);
        Assert.NotEqual(Guid.Empty, dto.Id);
        Assert.Contains("create-test.example.com", dto.DomainNames);
        Assert.StartsWith("/api/proxyhosts/", response.Headers.Location.ToString());
    }

    [Fact]
    public async Task CreateProxyHost_DuplicateHostname_Returns409()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());
        await SeedHostAsync("duplicate.example.com");
        var body = new { domainNames = new[] { "duplicate.example.com" }, destinationUri = "http://backend:8080" };

        var response = await _client.PostAsJsonAsync("/api/proxyhosts", body);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CreateProxyHost_MissingDestinationUri_Returns400()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());
        var body = new { domainNames = new[] { "missing-dest.example.com" } };

        var response = await _client.PostAsJsonAsync("/api/proxyhosts", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProxyHost_WithoutToken_Returns401()
    {
        var body = new { domainNames = new[] { "noauth.example.com" }, destinationUri = "http://backend:8080" };

        var response = await _client.PostAsJsonAsync("/api/proxyhosts", body);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- US4: DELETE /api/proxyhosts/{id} ---

    [Fact]
    public async Task DeleteProxyHost_WithExistingId_Returns204()
    {
        var seededId = await SeedHostAsync("delete-integration.example.com");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());

        var response = await _client.DeleteAsync($"/api/proxyhosts/{seededId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteProxyHost_SecondDelete_Returns404()
    {
        var seededId = await SeedHostAsync("delete-twice.example.com");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());

        await _client.DeleteAsync($"/api/proxyhosts/{seededId}");
        var response = await _client.DeleteAsync($"/api/proxyhosts/{seededId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteProxyHost_WithoutToken_Returns401()
    {
        var response = await _client.DeleteAsync($"/api/proxyhosts/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- US3: PUT /api/proxyhosts/{id} ---

    [Fact]
    public async Task UpdateProxyHost_WithValidPartialUpdate_Returns200WithUpdatedDto()
    {
        var seededId = await SeedHostAsync("update-integration.example.com");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());
        var body = new { isEnabled = false };

        var response = await _client.PutAsJsonAsync($"/api/proxyhosts/{seededId}", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<ProxyHostDto>();
        Assert.NotNull(dto);
        Assert.Equal(seededId, dto.Id);
        Assert.False(dto.IsEnabled);
    }

    [Fact]
    public async Task UpdateProxyHost_UnknownId_Returns404()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());
        var body = new { isEnabled = false };

        var response = await _client.PutAsJsonAsync($"/api/proxyhosts/{Guid.NewGuid()}", body);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateProxyHost_MalformedDestinationUri_Returns400()
    {
        var seededId = await SeedHostAsync("update-bad-uri.example.com");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());
        var body = new { destinationUri = "not-a-valid-uri" };

        var response = await _client.PutAsJsonAsync($"/api/proxyhosts/{seededId}", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateProxyHost_WithoutToken_Returns401()
    {
        var body = new { isEnabled = false };

        var response = await _client.PutAsJsonAsync($"/api/proxyhosts/{Guid.NewGuid()}", body);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateProxyHost_WithHealthCheck_Returns201WithHealthCheck()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());
        var body = new
        {
            domainNames = new[] { "health-create.example.com" },
            destinationUri = "http://backend:8080",
            healthCheck = new
            {
                availableDestinationsPolicy = "HealthyAndUnknown",
                active = new { policy = "ConsecutiveFailures", intervalSeconds = 15, path = "/health" },
                passive = new { policy = "TransportFailureRate", failureRateLimit = 0.3 }
            }
        };

        var response = await _client.PostAsJsonAsync("/api/proxyhosts", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ProxyHostDto>();
        Assert.Equal(
            new HealthCheckDto(
                "HealthyAndUnknown",
                new ActiveHealthCheckDto("ConsecutiveFailures", IntervalSeconds: 15, Path: "/health"),
                new PassiveHealthCheckDto("TransportFailureRate", FailureRateLimit: 0.3)),
            result!.HealthCheck);
    }

    [Fact]
    public async Task CreateProxyHost_WithOutOfRangeFailureRateLimit_Returns400()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());
        var body = new
        {
            domainNames = new[] { "health-invalid.example.com" },
            destinationUri = "http://backend:8080",
            healthCheck = new
            {
                availableDestinationsPolicy = "HealthyAndUnknown",
                passive = new { policy = "TransportFailureRate", failureRateLimit = 1.5 }
            }
        };

        var response = await _client.PostAsJsonAsync("/api/proxyhosts", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProxyHost_AuditAppendFails_Returns500ProblemAndSavesNothing()
    {
        using var failing = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddScoped<IAuditLogRepository>(_ => new FakeAuditLogRepository { ThrowOnAppend = true })));
        using var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken());

        var response = await client.PostAsJsonAsync("/api/proxyhosts",
            new { domainNames = new[] { "rolled-back.example.com" }, destinationUri = "http://backend:8080" });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("The change was not saved.", problem?.Detail);

        var hosts = await client.GetFromJsonAsync<PagedResult<ProxyHostDto>>("/api/proxyhosts?pageSize=100");
        Assert.DoesNotContain(hosts!.Items, h => h.DomainNames.Contains("rolled-back.example.com"));
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
