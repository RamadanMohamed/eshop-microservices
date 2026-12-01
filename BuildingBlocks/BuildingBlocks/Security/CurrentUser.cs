using BuildingBlocks.Exceptions;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace BuildingBlocks.Security;

/// <summary>The signed-in caller, read from the validated JWT.</summary>
public interface ICurrentUser
{
	bool IsAuthenticated { get; }

	/// <summary>User id from the Identity service ("sub"); also used as the CustomerId across services.</summary>
	Guid UserId { get; }

	string UserName { get; }
	string? Email { get; }
	string? FullName { get; }
	bool IsAdmin { get; }

	/// <summary>Throws <see cref="ForbiddenException"/> unless the caller is that customer or an admin.</summary>
	void EnsureCanAccess(Guid customerId);

	/// <summary>Throws <see cref="ForbiddenException"/> unless the caller has that user name or is an admin.</summary>
	void EnsureCanAccess(string userName);
}

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
	private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

	public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

	public Guid UserId =>
		Guid.TryParse(Principal?.FindFirstValue(EShopClaims.Subject), out var id)
			? id
			: throw new ForbiddenException("The access token has no valid user id.");

	public string UserName => Principal?.FindFirstValue(EShopClaims.UserName) ?? string.Empty;
	public string? Email => Principal?.FindFirstValue(EShopClaims.Email);
	public string? FullName => Principal?.FindFirstValue(EShopClaims.Name);
	public bool IsAdmin => Principal?.IsInRole(EShopRoles.Admin) == true;

	public void EnsureCanAccess(Guid customerId)
	{
		if (IsAdmin)
			return;
		if (!IsAuthenticated || UserId != customerId)
			throw new ForbiddenException();
	}

	public void EnsureCanAccess(string userName)
	{
		if (IsAdmin)
			return;
		if (!IsAuthenticated || !string.Equals(UserName, userName, StringComparison.OrdinalIgnoreCase))
			throw new ForbiddenException();
	}
}

public static class EShopClaims
{
	public const string Subject = "sub";
	public const string UserName = "preferred_username";
	public const string Email = "email";
	public const string Name = "name";
	public const string Role = "role";
}

public static class EShopRoles
{
	public const string Admin = "admin";
	public const string Customer = "customer";
}

public static class EShopPolicies
{
	/// <summary>Staff-only endpoints.</summary>
	public const string Admin = "admin";
}
