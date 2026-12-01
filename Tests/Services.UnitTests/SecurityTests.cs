using BuildingBlocks.Exceptions;
using BuildingBlocks.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;

namespace Services.UnitTests;

public class SecurityTests
{
	private static readonly Guid Alice = Guid.NewGuid();
	private const string Key = "unit-test-signing-key-0123456789-abcdefghijklmnop";

	private static IConfiguration Config(string? key = Key) => new ConfigurationBuilder()
		.AddInMemoryCollection(new Dictionary<string, string?> { ["Identity:SigningKey"] = key })
		.Build();

	private static ICurrentUser UserWith(params Claim[] claims)
	{
		var identity = new ClaimsIdentity(claims, "test", EShopClaims.UserName, EShopClaims.Role);
		var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
		return new CurrentUser(accessor);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("too-short")]
	public void Signing_key_must_be_long_enough(string? key) =>
		Assert.Throws<InvalidOperationException>(() => JwtSettings.SigningKey(Config(key)));

	[Fact]
	public async Task Tokens_signed_with_the_shared_key_validate_and_others_do_not()
	{
		var config = Config();
		string Token(SecurityKey signingKey, string issuer) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
		{
			Issuer = issuer,
			Audience = JwtSettings.Audience(config),
			Subject = new ClaimsIdentity([new Claim(EShopClaims.Subject, Alice.ToString()), new Claim(EShopClaims.Role, EShopRoles.Admin)]),
			Expires = DateTime.UtcNow.AddMinutes(5),
			SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256)
		});

		var parameters = new TokenValidationParameters
		{
			ValidIssuer = JwtSettings.Issuer(config),
			ValidAudience = JwtSettings.Audience(config),
			IssuerSigningKey = JwtSettings.SigningKey(config),
			RoleClaimType = EShopClaims.Role
		};
		var handler = new JsonWebTokenHandler { MapInboundClaims = false };

		var good = await handler.ValidateTokenAsync(Token(JwtSettings.SigningKey(config), "eshop-identity"), parameters);
		Assert.True(good.IsValid);
		Assert.True(new ClaimsPrincipal(good.ClaimsIdentity).IsInRole(EShopRoles.Admin));

		var forged = await handler.ValidateTokenAsync(Token(JwtSettings.SigningKey(Config("another-key-that-is-long-enough-0123456789")), "eshop-identity"), parameters);
		Assert.False(forged.IsValid);

		var wrongIssuer = await handler.ValidateTokenAsync(Token(JwtSettings.SigningKey(config), "someone-else"), parameters);
		Assert.False(wrongIssuer.IsValid);
	}

	[Fact]
	public void Customers_can_only_access_their_own_data()
	{
		var alice = UserWith(new Claim(EShopClaims.Subject, Alice.ToString()), new Claim(EShopClaims.UserName, "alice"));

		alice.EnsureCanAccess(Alice);
		alice.EnsureCanAccess("ALICE");
		Assert.Throws<ForbiddenException>(() => alice.EnsureCanAccess(Guid.NewGuid()));
		Assert.Throws<ForbiddenException>(() => alice.EnsureCanAccess("bob"));
	}

	[Fact]
	public void Admins_can_access_any_customer()
	{
		var admin = UserWith(new Claim(EShopClaims.Subject, Guid.NewGuid().ToString()), new Claim(EShopClaims.Role, EShopRoles.Admin));
		admin.EnsureCanAccess(Alice);
		admin.EnsureCanAccess("anyone");
	}
}
