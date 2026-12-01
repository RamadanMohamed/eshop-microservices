using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Globalization;
using System.Security.Claims;

namespace Shopping.Web.Services.Auth;

/// <summary>
/// Sign-in with the shop's own Identity service. The shop shows its own login/register pages,
/// gets an access token + refresh token from the Identity service, and keeps them in the
/// encrypted, HTTP-only auth cookie. The access token is refreshed shortly before it expires.
/// </summary>
public static class AuthenticationSetup
{
    public static IServiceCollection AddShopAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        // Keys that encrypt the sign-in cookie must survive restarts (and be shared by all instances)
        services.AddDataProtection()
            .SetApplicationName("eshop-shopping-web")
            .PersistKeysToFileSystem(new DirectoryInfo(configuration["DataProtection:KeysPath"] ?? "/app/data/keys"));

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentShopper, CurrentShopper>();
        services.AddScoped<ShopSignInManager>();
        services.AddTransient<AccessTokenHandler>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "eshop.auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromDays(14);   // bounded by the refresh token
                options.SlidingExpiration = true;
                options.LoginPath = "/Account/Login";
                options.LogoutPath = "/Account/Logout";
                options.AccessDeniedPath = "/Account/AccessDenied";
                options.Events.OnValidatePrincipal = RefreshTokenIfNeeded;
            });

        services.AddAuthorization(options =>
            options.AddPolicy("admin", policy => policy.RequireRole("admin")));

        return services;
    }

    private static async Task RefreshTokenIfNeeded(CookieValidatePrincipalContext context)
    {
        var expiresAt = context.Properties.GetTokenValue("expires_at");
        if (expiresAt is not null &&
            DateTimeOffset.Parse(expiresAt, CultureInfo.InvariantCulture) > DateTimeOffset.UtcNow.AddMinutes(1))
            return;

        var refreshToken = context.Properties.GetTokenValue("refresh_token");
        var identity = context.HttpContext.RequestServices.GetRequiredService<IIdentityService>();
        try
        {
            if (string.IsNullOrEmpty(refreshToken))
                throw new InvalidOperationException("No refresh token");

            var tokens = await identity.Refresh(new RefreshApiRequest(refreshToken));
            context.ReplacePrincipal(ShopSignInManager.PrincipalFrom(tokens));
            ShopSignInManager.StoreTokens(context.Properties, tokens);
            context.ShouldRenew = true;
        }
        catch (Exception ex) when (ex is ApiException or InvalidOperationException or HttpRequestException)
        {
            // Session ended (expired, revoked, password changed): sign in again
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}

/// <summary>Turns Identity-service tokens into the shop's sign-in cookie.</summary>
public class ShopSignInManager(IHttpContextAccessor accessor, IIdentityService identity)
{
    public async Task SignIn(TokenResponse tokens, bool rememberMe)
    {
        var properties = new AuthenticationProperties { IsPersistent = rememberMe };
        StoreTokens(properties, tokens);
        await accessor.HttpContext!.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, PrincipalFrom(tokens), properties);
    }

    public async Task SignOut()
    {
        var context = accessor.HttpContext!;
        var refreshToken = await context.GetTokenAsync("refresh_token");
        if (!string.IsNullOrEmpty(refreshToken))
        {
            try { await identity.Logout(new RefreshApiRequest(refreshToken)); }
            catch (Exception ex) when (ex is ApiException or HttpRequestException) { /* still sign out locally */ }
        }
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    /// <summary>The cookie identity carries the same claims as the access token.</summary>
    public static ClaimsPrincipal PrincipalFrom(TokenResponse tokens)
    {
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(tokens.AccessToken);
        var identity = new ClaimsIdentity(jwt.Claims.Where(c => c.Type is "sub" or "preferred_username" or "email" or "name" or "role"),
            CookieAuthenticationDefaults.AuthenticationScheme, "preferred_username", "role");
        return new ClaimsPrincipal(identity);
    }

    public static void StoreTokens(AuthenticationProperties properties, TokenResponse tokens) =>
        properties.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = tokens.AccessToken },
            new AuthenticationToken { Name = "refresh_token", Value = tokens.RefreshToken },
            new AuthenticationToken { Name = "expires_at", Value = tokens.AccessTokenExpiresAt.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture) }
        ]);
}
