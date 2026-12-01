using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api.Data;

/// <summary>A shop account. Its Id is the CustomerId used by every other service.</summary>
public class AppUser : IdentityUser<Guid>
{
	public string FirstName { get; set; } = string.Empty;
	public string LastName { get; set; } = string.Empty;
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	public string FullName => $"{FirstName} {LastName}".Trim();
}

/// <summary>
/// A long-lived token that gets new access tokens. Only its SHA-256 hash is stored.
/// Each use replaces it (rotation); reusing a replaced token revokes the whole family.
/// </summary>
public class RefreshToken
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid UserId { get; set; }
	public string TokenHash { get; set; } = default!;
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public DateTime ExpiresAt { get; set; }
	public DateTime? RevokedAt { get; set; }
	public string? ReplacedByHash { get; set; }

	public bool IsActive(DateTime nowUtc) => RevokedAt is null && nowUtc < ExpiresAt;
}

public class IdentityContext(DbContextOptions<IdentityContext> options)
	: IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
	public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

	protected override void OnModelCreating(ModelBuilder builder)
	{
		base.OnModelCreating(builder);
		builder.Entity<AppUser>(user =>
		{
			user.Property(u => u.FirstName).HasMaxLength(50);
			user.Property(u => u.LastName).HasMaxLength(50);
		});
		builder.Entity<RefreshToken>(token =>
		{
			token.HasIndex(t => t.TokenHash).IsUnique();
			token.HasIndex(t => t.UserId);
			token.Property(t => t.TokenHash).HasMaxLength(100).IsRequired();
			token.Property(t => t.ReplacedByHash).HasMaxLength(100);
		});
	}
}

public static class Roles
{
	public const string Customer = "customer";
	public const string Admin = "admin";
}
