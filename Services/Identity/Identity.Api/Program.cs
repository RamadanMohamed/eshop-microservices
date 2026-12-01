using BuildingBlocks.Exceptions.Handler;
using BuildingBlocks.Observability;
using BuildingBlocks.Security;
using FluentValidation;
using HealthChecks.UI.Client;
using Identity.Api.Data;
using Identity.Api.Features;
using Identity.Api.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability("identity-api");

builder.Services.AddDbContext<IdentityContext>(options =>
	options.UseNpgsql(builder.Configuration.GetConnectionString("Database")));

builder.Services.AddIdentityCore<AppUser>(options =>
	{
		options.User.RequireUniqueEmail = true;
		options.Password.RequiredLength = 8;
		options.Password.RequireDigit = true;
		options.Password.RequireLowercase = true;
		options.Password.RequireUppercase = true;
		options.Password.RequireNonAlphanumeric = false;
		options.Lockout.MaxFailedAccessAttempts = 5;
		options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
		options.Lockout.AllowedForNewUsers = true;
	})
	.AddRoles<IdentityRole<Guid>>()
	.AddEntityFrameworkStores<IdentityContext>()
	.AddSignInManager();

// Validates its own tokens for /auth/me and /auth/change-password
builder.Services.AddEShopAuthentication(builder.Configuration);
builder.Services.AddScoped<TokenService>();
builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();

builder.Services.AddExceptionHandler<CustomExceptionHandler>();
builder.Services.AddHealthChecks()
	.AddNpgSql(builder.Configuration.GetConnectionString("Database")!);

var app = builder.Build();

app.UseObservability();
app.UseExceptionHandler(_ => { });
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapHealthChecks("/health", new HealthCheckOptions
{
	ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
}).AllowAnonymous();

await IdentitySeeder.SeedAsync(app);

app.Run();
