using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api.Data;

/// <summary>Applies migrations, creates the roles, and (in Development) the demo users.</summary>
public static class IdentitySeeder
{
	// Same ids as the seed data in Ordering and Loyalty
	private static readonly Guid DemoCustomerId = new("58c49479-ec65-4de2-86e7-033c546291aa");
	private static readonly Guid DemoAdminId = new("0f8fad5b-d9cb-469f-a165-70867728950e");

	public static async Task SeedAsync(WebApplication app)
	{
		using var scope = app.Services.CreateScope();
		var services = scope.ServiceProvider;
		var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

		await services.GetRequiredService<IdentityContext>().Database.MigrateAsync();

		var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
		foreach (var role in new[] { Roles.Customer, Roles.Admin })
			if (!await roles.RoleExistsAsync(role))
				await roles.CreateAsync(new IdentityRole<Guid>(role));

		if (!app.Environment.IsDevelopment())
			return;

		var password = app.Configuration["Seed:DemoPassword"];
		if (string.IsNullOrWhiteSpace(password))
		{
			logger.LogWarning("Seed:DemoPassword is not set; demo users were not created");
			return;
		}

		var users = services.GetRequiredService<UserManager<AppUser>>();
		await EnsureUser(users, logger, DemoCustomerId, "swn", "swn@eshop.local", "Demo", "Customer", password, Roles.Customer);
		await EnsureUser(users, logger, DemoAdminId, "admin", "admin@eshop.local", "Store", "Admin", password, Roles.Customer, Roles.Admin);
	}

	private static async Task EnsureUser(UserManager<AppUser> users, ILogger logger, Guid id, string userName, string email,
										 string firstName, string lastName, string password, params string[] roles)
	{
		if (await users.FindByNameAsync(userName) is not null)
			return;

		var user = new AppUser { Id = id, UserName = userName, Email = email, EmailConfirmed = true, FirstName = firstName, LastName = lastName };
		var result = await users.CreateAsync(user, password);
		if (!result.Succeeded)
		{
			logger.LogError("Could not create demo user {User}: {Errors}", userName, string.Join(" ", result.Errors.Select(e => e.Description)));
			return;
		}
		await users.AddToRolesAsync(user, roles);
		logger.LogInformation("Demo user {User} created", userName);
	}
}
