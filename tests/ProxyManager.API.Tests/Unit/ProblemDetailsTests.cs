using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using West94.ProxyManager.API.Infrastructure;

namespace West94.ProxyManager.API.Tests.Unit;

[Trait("Category", "Unit")]
public class ProblemDetailsTests
{
    /// <summary>A bare host with the API's exception handling and endpoints that always throw.</summary>
    private static async Task<HttpClient> CreateClientAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddProxyManagerProblemDetails();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.MapPost("/boom", () => { throw new InvalidOperationException("secret internal detail"); });
        app.MapGet("/boom", () => { throw new InvalidOperationException("secret internal detail"); });
        await app.StartAsync();

        return app.GetTestClient();
    }

    [Fact]
    public async Task UnhandledException_OnWrite_Returns500ProblemSayingChangeNotSaved()
    {
        var client = await CreateClientAsync();

        var response = await client.PostAsync("/boom", null);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret internal detail", body);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("The change was not saved.", problem?.Detail);
    }

    [Fact]
    public async Task UnhandledException_OnRead_Returns500ProblemWithGenericDetail()
    {
        var client = await CreateClientAsync();

        var response = await client.GetAsync("/boom");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("An unexpected error occurred.", problem?.Detail);
    }
}
