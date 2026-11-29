using System.Security.Claims;

namespace West94.ProxyManager.Endpoints;

/// <summary>Reads the acting user from the JWT, for commands and their audit entries (ADR 0006).</summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>The stable user ID: <c>NameIdentifier</c>, then <c>sub</c>, then <c>"unknown"</c>.</summary>
    public static string GetActorId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? user.FindFirstValue("sub")
        ?? "unknown";

    /// <summary>The human-readable username: <c>preferred_username</c>, then <c>name</c>, then <c>Identity.Name</c>.</summary>
    public static string? GetActorName(this ClaimsPrincipal user) =>
        user.FindFirstValue("preferred_username")
        ?? user.FindFirstValue("name")
        ?? user.Identity?.Name;
}
