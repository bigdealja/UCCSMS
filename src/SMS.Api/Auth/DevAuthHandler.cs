using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using SMS.Infrastructure.Security;

namespace SMS.Api.Auth;

/// <summary>DEVELOPMENT ONLY. Authenticates every request as a fixed dev user so the UI is usable
/// without a running Keycloak. Never registered outside the Development environment — production
/// uses real OIDC/JWT bearer tokens.
///
/// To exercise the role-aware UI it will impersonate any seeded role when asked: a <c>devRole</c>
/// cookie (sent on every request, so data endpoints are gated too, not just menus) or an
/// <c>X-Dev-Role</c> header. An unknown or missing value falls back to <c>Admin</c>.</summary>
public class DevAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Dev";
    public const string RoleCookie = "devRole";
    public const string RoleHeader = "X-Dev-Role";
    public const string UserCookie = "devUser";
    public const string UserHeader = "X-Dev-User";
    public const string DefaultRole = "Admin";

    public DevAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e)
        : base(o, l, e) { }

    /// <summary>Resolve the role to impersonate from the request, falling back to Admin. A requested
    /// role is honoured only when it is a real seeded role, so a stray value can never grant access.</summary>
    public static string ResolveRole(string? cookie, string? header)
    {
        var requested = !string.IsNullOrWhiteSpace(cookie) ? cookie : header;
        return !string.IsNullOrWhiteSpace(requested) && Permissions.RoleMap.ContainsKey(requested!)
            ? requested! : DefaultRole;
    }

    /// <summary>The user name (claim) to present. A <c>devUser</c> cookie / <c>X-Dev-User</c> header lets
    /// the demo impersonate a specific account — e.g. a student number — so personal data and
    /// notifications resolve to that user; otherwise a synthetic per-role name is used.</summary>
    public static string ResolveUser(string? cookie, string? header, string role)
    {
        var requested = !string.IsNullOrWhiteSpace(cookie) ? cookie : header;
        return string.IsNullOrWhiteSpace(requested) ? $"dev+{role}@local" : requested!.Trim();
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role = ResolveRole(Request.Cookies[RoleCookie], Request.Headers[RoleHeader].FirstOrDefault());
        var name = ResolveUser(Request.Cookies[UserCookie], Request.Headers[UserHeader].FirstOrDefault(), role);
        var claims = new[] { new Claim(ClaimTypes.Name, name), new Claim(ClaimTypes.Role, role) };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
