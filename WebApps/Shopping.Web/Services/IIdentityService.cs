namespace Shopping.Web.Services;

public record LoginApiRequest(string UserNameOrEmail, string Password);
public record RegisterApiRequest(string UserName, string Email, string Password, string FirstName, string LastName);
public record RefreshApiRequest(string RefreshToken);
public record ChangePasswordApiRequest(string CurrentPassword, string NewPassword);

public record TokenResponse(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt,
                            Guid UserId, string UserName, string Email, string FullName, List<string> Roles);

/// <summary>The Identity service (sign-up, sign-in, tokens), through the gateway.</summary>
public interface IIdentityService
{
    [Post("/identity-service/auth/login")]
    Task<TokenResponse> Login(LoginApiRequest request);

    [Post("/identity-service/auth/register")]
    Task<TokenResponse> Register(RegisterApiRequest request);

    [Post("/identity-service/auth/refresh")]
    Task<TokenResponse> Refresh(RefreshApiRequest request);

    [Post("/identity-service/auth/logout")]
    Task Logout(RefreshApiRequest request);

    [Post("/identity-service/auth/change-password")]
    Task<TokenResponse> ChangePassword(ChangePasswordApiRequest request);
}
