namespace West94.ProxyManager.API.Options;

/// <summary>
/// The Authentik group whose members may use admin-only endpoints (ADR 0006). When
/// <c>Authorization:AdminGroup</c> isn't set, the API uses the UI's <c>ADMIN_GROUP_CLAIM</c>, so one
/// setting names the admin group for both.
/// </summary>
public sealed class AdminAuthorizationOptions
{
    public const string Section = "Authorization";

    /// <summary>Name of the authorization policy that requires <see cref="AdminGroup"/>.</summary>
    public const string PolicyName = "Admin";

    /// <summary>The UI's admin-group setting, used when <see cref="AdminGroup"/> isn't configured.</summary>
    public const string UiAdminGroupKey = "ADMIN_GROUP_CLAIM";

    /// <summary>Value the token's <c>groups</c> claim must contain.</summary>
    public string AdminGroup { get; set; } = "proxy-admins";
}
