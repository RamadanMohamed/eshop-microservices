using BuildingBlocks.Security;
using Identity.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Identity.Api.Services;

public record TokenResponse(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt,
							Guid UserId, string UserName, string Email, string FullName, IReadOnlyList<string> Roles);

/// <summary>Issues short-lived access tokens (JWT) and rotating refresh tokens.</summary>
public class TokenService(IdentityContext db, UserManager<AppUser> users, IConfiguration configuration)
{
	private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);
	private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(14);

	public async Task<TokenResponse> Issue(AppUser user, CancellationToken ct)
	{
		var roles = (await users.GetRolesAsync(user)).ToList();
		var now = DateTime.UtcNow;
		var accessExpires = now + AccessTokenLifetime;

		var claims = new List<Claim>
		{
			new(EShopClaims.Subject, user.Id.ToString()),
			new(EShopClaims.UserName, user.UserName!),
			new(EShopClaims.Email, user.Email ?? string.Empty),
			new(EShopClaims.Name, user.FullName),
			new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
		};
		claims.AddRange(roles.Select(role => new Claim(EShopClaims.Role, role)));

		var accessToken = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
		{
			Issuer = JwtSettings.Issuer(configuration),
			Audience = JwtSettings.Audience(configuration),
			Subject = new ClaimsIdentity(claims),
			NotBefore = now,
			IssuedAt = now,
			Expires = accessExpires,
			SigningCredentials = new SigningCredentials(JwtSettings.SigningKey(configuration), SecurityAlgorithms.HmacSha256)
		});

		var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
		var refreshExpires = now + RefreshTokenLifetime;
		db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = Hash(refreshToken), ExpiresAt = refreshExpires });
		await db.SaveChangesAsync(ct);

		return new TokenResponse(accessToken, accessExpires, refreshToken, refreshExpires,
			user.Id, user.UserName!, user.Email ?? string.Empty, user.FullName, roles);
	}

	/// <returns>New tokens, or null when the refresh token is unknown, expired or revoked.</returns>
	public async Task<TokenResponse?> Refresh(string refreshToken, CancellationToken ct)
	{
		var hash = Hash(refreshToken);
		var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
		if (stored is null)
			return null;

		var now = DateTime.UtcNow;
		if (stored.ReplacedByHash is not null)
		{
			// A token that was already exchanged is being reused: assume it was stolen
			await RevokeAll(stored.UserId, ct);
			return null;
		}
		if (!stored.IsActive(now))
			return null;

		var user = await users.FindByIdAsync(stored.UserId.ToString());
		if (user is null || await users.IsLockedOutAsync(user))
			return null;

		var next = await Issue(user, ct);
		stored.RevokedAt = now;
		stored.ReplacedByHash = Hash(next.RefreshToken);
		await db.SaveChangesAsync(ct);
		return next;
	}

	public async Task Revoke(string refreshToken, CancellationToken ct)
	{
		var hash = Hash(refreshToken);
		var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
		if (stored is { RevokedAt: null })
		{
			stored.RevokedAt = DateTime.UtcNow;
			await db.SaveChangesAsync(ct);
		}
	}

	public async Task RevokeAll(Guid userId, CancellationToken ct)
	{
		var now = DateTime.UtcNow;
		await db.RefreshTokens
			.Where(t => t.UserId == userId && t.RevokedAt == null)
			.ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
	}

	private static string Hash(string token) =>
		Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
