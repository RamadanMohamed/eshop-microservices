using System.Security.Claims;

namespace Shopping.Web.Services.Auth;

/// <summary>The signed-in shopper, from the shop's sign-in cookie.</summary>
public interface ICurrentShopper
{
    bool IsSignedIn { get; }
    bool IsAdmin { get; }
    Guid CustomerId { get; }
    string UserName { get; }
    string? Email { get; }
    string? FullName { get; }
}

public class CurrentShopper(IHttpContextAccessor accessor) : ICurrentShopper
{
    private ClaimsPrincipal User => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public bool IsSignedIn => User.Identity?.IsAuthenticated == true;
    public bool IsAdmin => User.IsInRole("admin");

    public Guid CustomerId => Guid.TryParse(User.FindFirstValue("sub"), out var id)
        ? id
        : throw new InvalidOperationException("No signed-in shopper.");

    public string UserName => User.FindFirstValue("preferred_username") ?? string.Empty;
    public string? Email => User.FindFirstValue("email");
    public string? FullName => User.FindFirstValue("name");
}
