namespace West94.ProxyManager.API.Options;

/// <summary>
/// The Authentik group whose members may use admin-only endpoints (ADR 0006). Must name the same
/// group as the UI's <c>ADMIN_GROUP_CLAIM</c>.
/// </summary>
public sealed class AdminAuthorizationOptions
{
    public const string Section = "Authorization";

    /// <summary>Name of the authorization policy that requires <see cref="AdminGroup"/>.</summary>
    public const string PolicyName = "Admin";

    /// <summary>Value the token's <c>groups</c> claim must contain.</summary>
    public string AdminGroup { get; set; } = "proxy-admins";
}
