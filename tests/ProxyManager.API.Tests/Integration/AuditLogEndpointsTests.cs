using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using West94.ProxyManager.API.Tests.Helpers;
using West94.ProxyManager.API.Tests.Unit.Fakes;
using West94.ProxyManager.Core.DTOs;

namespace West94.ProxyManager.API.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class AuditLogEndpointsTests : IAsyncDisposable
{
    private readonly TestWebAppFactory _factory;
    private readonly HttpClient _client;

    public AuditLogEndpointsTests()
    {
        _factory = new TestWebAppFactory();
        _client = _factory.CreateClient(new() { AllowAutoRedirect = false });
    }

    private void SignIn(params string[] groups) =>
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtFactory.CreateToken("sub-admin", "alice", groups));

    /// <summary>Creates a proxy host and then a certificate through the API, as an administrator.</summary>
    private async Task CreateHostThenCertificateAsync()
    {
        SignIn(TestJwtFactory.AdminGroup);

        var hostResponse = await _client.PostAsJsonAsync("/api/proxyhosts",
            new { domainNames = new[] { "audited.example.com" }, destinationUri = "http://backend:8080" });
        Assert.Equal(HttpStatusCode.Created, hostResponse.StatusCode);

        var certAssetId = Guid.NewGuid();
        _factory.FilesClient.Seed(certAssetId, "audit.pfx", TestCertificateGenerator.CreatePfx(password: "pw"));
        var certResponse = await _client.PostAsJsonAsync("/api/certificates",
            new { name = "audited-cert", format = "Pfx", certificateAssetId = certAssetId, passPhrase = "pw" });
        Assert.Equal(HttpStatusCode.Created, certResponse.StatusCode);
    }

    private async Task<PagedResult<AuditLogEntryDto>> GetAsync(string query = "")
    {
        var response = await _client.GetAsync($"/api/audit-log{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<AuditLogEntryDto>>())!;
    }

    [Fact]
    public async Task GetAuditLog_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync("/api/audit-log");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAuditLog_WithoutAdminGroup_Returns403()
    {
        SignIn("some-other-group");

        var response = await _client.GetAsync("/api/audit-log");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAuditLog_AdminInSeveralGroups_Returns200()
    {
        SignIn("some-other-group", TestJwtFactory.AdminGroup);

        var response = await _client.GetAsync("/api/audit-log");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetAuditLog_AfterHostThenCertificate_ReturnsBothNewestFirstWithActorName()
    {
        await CreateHostThenCertificateAsync();

        var result = await GetAsync();

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(["Certificate", "ProxyHost"], result.Items.Select(e => e.ResourceType));
        Assert.Equal(["audited-cert", "audited.example.com"], result.Items.Select(e => e.ResourceName));
        Assert.All(result.Items, e => Assert.Equal("alice", e.ActorName));
        Assert.All(result.Items, e => Assert.Equal("sub-admin", e.ActorId));
        Assert.DoesNotContain("\"pw\"", result.Items[0].NewState);
    }

    [Fact]
    public async Task GetAuditLog_ResourceTypeFilter_ReturnsOnlyCertificate()
    {
        await CreateHostThenCertificateAsync();

        var result = await GetAsync("?resourceType=certificate");

        Assert.Equal("Certificate", Assert.Single(result.Items).ResourceType);
    }

    [Fact]
    public async Task GetAuditLog_PageSizeOne_ReturnsOneItemAndFullTotal()
    {
        await CreateHostThenCertificateAsync();

        var result = await GetAsync("?pageSize=1");

        Assert.Single(result.Items);
        Assert.Equal(2, result.TotalCount);
    }

    [Theory]
    [InlineData("?pageSize=500")]
    [InlineData("?pageSize=0")]
    [InlineData("?page=0")]
    [InlineData("?operation=Renamed")]
    [InlineData("?resourceType=1")]
    [InlineData("?from=2026-02-01T00:00:00Z&to=2026-01-01T00:00:00Z")]
    public async Task GetAuditLog_InvalidQuery_Returns400Problem(string query)
    {
        SignIn(TestJwtFactory.AdminGroup);

        var response = await _client.GetAsync($"/api/audit-log{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
