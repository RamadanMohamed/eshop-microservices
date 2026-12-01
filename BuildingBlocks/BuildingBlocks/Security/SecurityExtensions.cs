using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace BuildingBlocks.Security;

/// <summary>
/// Settings shared by the Identity service (which signs tokens) and every API (which validates them).
/// Configuration section "Identity":
///   Issuer      – default "eshop-identity"
///   Audience    – default "eshop-api"
///   SigningKey  – secret, at least 32 characters (from .env / a secret store, never from source)
/// </summary>
public static class JwtSettings
{
	public static string Issuer(IConfiguration configuration) => configuration["Identity:Issuer"] ?? "eshop-identity";
	public static string Audience(IConfiguration configuration) => configuration["Identity:Audience"] ?? "eshop-api";

	public static SymmetricSecurityKey SigningKey(IConfiguration configuration)
	{
		var key = configuration["Identity:SigningKey"];
		if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
			throw new InvalidOperationException("Identity:SigningKey must be set and at least 32 characters long.");
		return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
	}
}

public static class SecurityExtensions
{
	/// <summary>
	/// Validates access tokens issued by the Identity service (signature, issuer, audience, lifetime).
	/// Every endpoint requires a signed-in user unless it opts out with AllowAnonymous().
	/// </summary>
	public static IServiceCollection AddEShopAuthentication(this IServiceCollection services, IConfiguration configuration)
	{
		var signingKey = JwtSettings.SigningKey(configuration);

		services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
			.AddJwtBearer(options =>
			{
				options.MapInboundClaims = false; // keep "sub", "preferred_username", "role" as they are
				options.TokenValidationParameters = new TokenValidationParameters
				{
					ValidateIssuer = true,
					ValidIssuer = JwtSettings.Issuer(configuration),
					ValidateAudience = true,
					ValidAudience = JwtSettings.Audience(configuration),
					ValidateIssuerSigningKey = true,
					IssuerSigningKey = signingKey,
					ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
					ValidateLifetime = true,
					ClockSkew = TimeSpan.FromSeconds(30),
					NameClaimType = EShopClaims.UserName,
					RoleClaimType = EShopClaims.Role
				};
			});

		services.AddAuthorizationBuilder()
			.SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
			.AddPolicy(EShopPolicies.Admin, policy => policy.RequireRole(EShopRoles.Admin));

		services.AddHttpContextAccessor();
		services.AddScoped<ICurrentUser, CurrentUser>();
		return services;
	}
}
