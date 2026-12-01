using BuildingBlocks.Exceptions;
using BuildingBlocks.Security;
using FluentValidation;
using Identity.Api.Data;
using Identity.Api.Services;
using Microsoft.AspNetCore.Identity;

namespace Identity.Api.Features;

public record RegisterRequest(string UserName, string Email, string Password, string FirstName, string LastName);
public record LoginRequest(string UserNameOrEmail, string Password);
public record RefreshRequest(string RefreshToken);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
	public RegisterRequestValidator()
	{
		RuleFor(x => x.UserName).NotEmpty().Length(3, 30).Matches("^[a-zA-Z0-9._-]+$")
			.WithMessage("User name can contain letters, digits, '.', '_' and '-' (3-30 characters).");
		RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(100);
		RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
		RuleFor(x => x.FirstName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.LastName).NotEmpty().MaximumLength(50);
	}
}

/// <summary>Sign-up, sign-in, token refresh, sign-out and password change.</summary>
public static class AuthEndpoints
{
	public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
	{
		var auth = app.MapGroup("/auth").WithTags("Auth");

		auth.MapPost("/register", async (RegisterRequest request, IValidator<RegisterRequest> validator,
										 UserManager<AppUser> users, TokenService tokens, CancellationToken ct) =>
		{
			var validation = await validator.ValidateAsync(request, ct);
			if (!validation.IsValid)
				throw new ValidationException(validation.Errors);

			var user = new AppUser
			{
				UserName = request.UserName.Trim(),
				Email = request.Email.Trim(),
				FirstName = request.FirstName.Trim(),
				LastName = request.LastName.Trim()
			};
			var result = await users.CreateAsync(user, request.Password);
			if (!result.Succeeded)
				throw new BadRequestException(string.Join(" ", result.Errors.Select(e => e.Description)));

			await users.AddToRoleAsync(user, Roles.Customer);
			return Results.Ok(await tokens.Issue(user, ct));
		}).AllowAnonymous();

		auth.MapPost("/login", async (LoginRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn,
									  TokenService tokens, CancellationToken ct) =>
		{
			var login = request.UserNameOrEmail?.Trim() ?? string.Empty;
			var user = login.Contains('@') ? await users.FindByEmailAsync(login) : await users.FindByNameAsync(login);

			// Same message for unknown user and wrong password: don't reveal which accounts exist
			if (user is null)
				throw new BadRequestException("Invalid user name or password.");

			var check = await signIn.CheckPasswordSignInAsync(user, request.Password ?? string.Empty, lockoutOnFailure: true);
			if (check.IsLockedOut)
				throw new BadRequestException("Too many failed attempts. Try again in 15 minutes.");
			if (!check.Succeeded)
				throw new BadRequestException("Invalid user name or password.");

			return Results.Ok(await tokens.Issue(user, ct));
		}).AllowAnonymous();

		auth.MapPost("/refresh", async (RefreshRequest request, TokenService tokens, CancellationToken ct) =>
			await tokens.Refresh(request.RefreshToken, ct) is { } next
				? Results.Ok(next)
				: Results.Unauthorized()).AllowAnonymous();

		auth.MapPost("/logout", async (RefreshRequest request, TokenService tokens, CancellationToken ct) =>
		{
			await tokens.Revoke(request.RefreshToken, ct);
			return Results.NoContent();
		}).AllowAnonymous();

		auth.MapGet("/me", async (ICurrentUser current, UserManager<AppUser> users) =>
		{
			var user = await users.FindByIdAsync(current.UserId.ToString())
				?? throw new NotFoundException("User", current.UserId);
			return Results.Ok(new { user.Id, user.UserName, user.Email, user.FirstName, user.LastName, Roles = await users.GetRolesAsync(user) });
		});

		auth.MapPost("/change-password", async (ChangePasswordRequest request, ICurrentUser current,
												UserManager<AppUser> users, TokenService tokens, CancellationToken ct) =>
		{
			var user = await users.FindByIdAsync(current.UserId.ToString())
				?? throw new NotFoundException("User", current.UserId);
			var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
			if (!result.Succeeded)
				throw new BadRequestException(string.Join(" ", result.Errors.Select(e => e.Description)));

			await tokens.RevokeAll(user.Id, ct); // sign out other sessions
			return Results.Ok(await tokens.Issue(user, ct));
		});

		return app;
	}
}
