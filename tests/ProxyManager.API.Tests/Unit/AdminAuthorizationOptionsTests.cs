using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using West94.ProxyManager.API.Infrastructure;
using West94.ProxyManager.API.Options;

namespace West94.ProxyManager.API.Tests.Unit;

[Trait("Category", "Unit")]
public class AdminAuthorizationOptionsTests
{
    private static string ResolveAdminGroup(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddProxyManagerAuthorization(configuration);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<AdminAuthorizationOptions>>().Value.AdminGroup;
    }

    [Fact]
    public void AdminGroup_NothingConfigured_DefaultsToProxyAdmins() =>
        Assert.Equal("proxy-admins", ResolveAdminGroup([]));

    [Fact]
    public void AdminGroup_OnlyUiSettingConfigured_UsesUiGroup() =>
        Assert.Equal("ypm admins", ResolveAdminGroup(new() { ["ADMIN_GROUP_CLAIM"] = "ypm admins" }));

    [Fact]
    public void AdminGroup_BothConfigured_ApiSettingWins() =>
        Assert.Equal("api-admins", ResolveAdminGroup(new()
        {
            ["ADMIN_GROUP_CLAIM"] = "ypm admins",
            ["Authorization:AdminGroup"] = "api-admins",
        }));
}
