using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace HEAL.HeuristicLib.Server;

/// <summary>Decides who may use the server.</summary>
public static class AccessSetup
{
    public const string AdministratorPolicy = "Administrator";

    private const string AnyScheme = "Any";

    public static IServiceCollection AddAccess(this IServiceCollection services, ServerOptions options)
    {
        var access = options.Access;
        switch (access.Mode)
        {
            case AccessMode.Token:
                Check(access.Tokens);
                services.AddAuthentication(TokenAuthentication.SchemeName)
                    .AddScheme<AuthenticationSchemeOptions, TokenAuthentication>(TokenAuthentication.SchemeName, null);
                break;
            case AccessMode.OpenIdConnect:
                AddOpenIdConnect(services, access.OpenIdConnect);
                break;
            case AccessMode.Anonymous:
                services.AddAuthentication();
                break;
        }

        return services.AddAuthorization(authorization =>
        {
            if (access.Mode != AccessMode.Anonymous)
                authorization.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            authorization.AddPolicy(AdministratorPolicy, policy => policy.RequireAssertion(context => GetUser(context.User, access).IsAdministrator));
        });
    }

    /// <summary>Lets the web page sign users in and out.</summary>
    public static void MapSignIn(this WebApplication app, ServerOptions options)
    {
        var provider = options.Access.Mode == AccessMode.OpenIdConnect ? options.Access.OpenIdConnect : null;
        var hasSignIn = provider?.ClientId is not null;
        app.MapGet("/access", () => new AccessInfo(options.Access.Mode, hasSignIn, provider?.Authority, provider?.DeviceClientId))
            .AllowAnonymous().WithName("GetAccess").WithTags("Access").WithSummary("Tells how clients prove who they are. Needs no token.");
        app.MapGet("/user", (HttpContext context) => GetUser(context.User, options.Access))
            .WithName("GetUser").WithTags("Access").WithSummary("Tells who the server takes the client for.");
        if (!hasSignIn)
            return;

        app.MapGet("/sign-in", () => TypedResults.Challenge(
            new AuthenticationProperties { RedirectUri = "/" }, [OpenIdConnectDefaults.AuthenticationScheme])).AllowAnonymous().ExcludeFromDescription();
        app.MapPost("/sign-out", () => TypedResults.SignOut(
            new AuthenticationProperties { RedirectUri = "/" }, [CookieAuthenticationDefaults.AuthenticationScheme])).ExcludeFromDescription();
    }

    public static UserInfo GetUser(ClaimsPrincipal principal, AccessOptions access)
    {
        var name = principal.Identity?.Name ?? principal.FindFirstValue("sub") ?? "";
        switch (access.Mode)
        {
            case AccessMode.Token:
                var token = access.Tokens.Find(token => token.Name == name);
                return CreateUser(name, token?.Projects ?? [], AccessOptions.DefaultProject, token?.Administrator ?? false);
            case AccessMode.OpenIdConnect:
                // Keycloak writes a group as a path, such as '/administrators'.
                var provider = access.OpenIdConnect;
                var groups = principal.FindAll(provider.GroupClaim).Select(claim => claim.Value.TrimStart('/')).ToList();
                var projects = groups.Where(group => group.Length > provider.ProjectPrefix.Length && group.StartsWith(provider.ProjectPrefix, StringComparison.Ordinal))
                    .Select(group => group[provider.ProjectPrefix.Length..]).ToList();
                var isAdministrator = provider.AdministratorGroup is string administrators && groups.Contains(administrators);
                return CreateUser(name, projects, provider.DefaultProject ?? (isAdministrator ? AccessOptions.DefaultProject : null), isAdministrator);
            default:
                return CreateUser(Environment.UserName, [], AccessOptions.DefaultProject, isAdministrator: true);
        }
    }

    private static UserInfo CreateUser(string name, List<string> projects, string? otherwise, bool isAdministrator)
    {
        if (projects.Count == 0 && otherwise is not null)
            projects = [otherwise];
        return new UserInfo(name, [.. projects], isAdministrator);
    }

    /// <summary>Refuses tokens that would give a client the rights of another one, or access without a token.</summary>
    private static void Check(List<TokenOptions> tokens)
    {
        if (tokens.Exists(token => string.IsNullOrWhiteSpace(token.Name) || string.IsNullOrWhiteSpace(token.Token)))
            throw new InvalidOperationException("Every entry of 'Access:Tokens' needs a name and a token.");
        if (tokens.DistinctBy(token => token.Name).Count() < tokens.Count || tokens.DistinctBy(token => token.Token).Count() < tokens.Count)
            throw new InvalidOperationException("Two entries of 'Access:Tokens' have the same name or the same token.");
    }

    // Programs send an access token, and the web page has a cookie after the sign-in.
    private static void AddOpenIdConnect(IServiceCollection services, OpenIdConnectOptions options)
    {
        var authentication = services.AddAuthentication(AnyScheme)
            .AddPolicyScheme(AnyScheme, null, scheme => scheme.ForwardDefaultSelector = context =>
                context.Request.Headers.ContainsKey("Authorization") ? JwtBearerDefaults.AuthenticationScheme : CookieAuthenticationDefaults.AuthenticationScheme)
            .AddJwtBearer(token =>
            {
                token.Authority = options.Authority;
                // Null keeps the standard address below the authority.
                token.MetadataAddress = options.MetadataAddress!;
                token.Audience = options.Audience;
                token.RequireHttpsMetadata = !options.AllowHttp;
                token.MapInboundClaims = false;
                token.TokenValidationParameters.NameClaimType = options.NameClaim;
            })
            .AddCookie(cookie =>
            {
                cookie.Cookie.SameSite = SameSiteMode.Lax;
                // The groups of a user come from the sign-in, so a change at the provider has an effect after this time at the latest.
                cookie.ExpireTimeSpan = TimeSpan.FromHours(12);
                cookie.SlidingExpiration = false;
                // A script needs a status it understands instead of the redirect to a sign-in page.
                cookie.Events.OnRedirectToLogin = context =>
                {
                    context.Response.Headers.WWWAuthenticate = "Bearer";
                    return Answer(context, StatusCodes.Status401Unauthorized);
                };
                cookie.Events.OnRedirectToAccessDenied = context => Answer(context, StatusCodes.Status403Forbidden);
            });

        if (options.ClientId is null)
            return;
        // All replicas can read the cookies, also after a restart.
        services.AddDataProtection().SetApplicationName(options.Audience).PersistKeysToDbContext<RunDatabase>();
        authentication.AddOpenIdConnect(client =>
        {
            client.Authority = options.Authority;
            client.MetadataAddress = options.MetadataAddress;
            client.ClientId = options.ClientId;
            client.ClientSecret = options.ClientSecret;
            client.RequireHttpsMetadata = !options.AllowHttp;
            client.ResponseType = OpenIdConnectResponseType.Code;
            // The provider answers with a redirect. The usual form would arrive as a request of another site, which the server rejects.
            client.ResponseMode = OpenIdConnectResponseMode.Query;
            client.CorrelationCookie.SameSite = SameSiteMode.Lax;
            client.NonceCookie.SameSite = SameSiteMode.Lax;
            client.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            client.MapInboundClaims = false;
            client.TokenValidationParameters.NameClaimType = options.NameClaim;
        });
    }

    private static Task Answer(RedirectContext<CookieAuthenticationOptions> context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }
}
