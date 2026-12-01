using BuildingBlocks.Exceptions.Handler;
using BuildingBlocks.Messaging.MassTransit;
using BuildingBlocks.Observability;
using BuildingBlocks.Security;
using HealthChecks.UI.Client;
using Marten;
using MassTransit;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Notification.Api.Consumers;
using Notification.Api.Email;
using Notification.Api.Models;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability("notification-api");
builder.Services.AddEShopAuthentication(builder.Configuration);

builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<NotificationDispatcher>();

builder.Services.AddMarten(opt =>
{
	opt.Connection(builder.Configuration.GetConnectionString("Database")!);
	opt.Schema.For<NotificationRecord>().Index(n => n.CustomerId).Index(n => n.OrderId);
}).UseLightweightSessions();

builder.Services.AddMessageBroker(builder.Configuration, typeof(Program).Assembly, config =>
{
	config.AddConfigureEndpointsCallback((_, _, endpoint) =>
		// SMTP outages: back off for a few minutes before giving up to the error queue
		endpoint.UseMessageRetry(retry => retry.Exponential(6, TimeSpan.FromSeconds(2), TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(5))));
});

builder.Services.AddExceptionHandler<CustomExceptionHandler>();
builder.Services.AddHealthChecks()
	.AddNpgSql(builder.Configuration.GetConnectionString("Database")!);

var app = builder.Build();

app.UseObservability();
app.UseExceptionHandler(_ => { });
app.UseAuthentication();
app.UseAuthorization();

// Email history: customers see their own, staff can see everything
app.MapGet("/notifications/me", async (IQuerySession session, ICurrentUser user, CancellationToken ct) =>
	Results.Ok(await session.Query<NotificationRecord>()
		.Where(n => n.CustomerId == user.UserId)
		.OrderByDescending(n => n.CreatedAt)
		.Take(50)
		.Select(n => new { n.Id, n.Type, n.Subject, n.Status, n.CreatedAt, n.SentAt, n.OrderId })
		.ToListAsync(ct)));

app.MapGet("/notifications", async (NotificationStatus? status, int? take, IQuerySession session, CancellationToken ct) =>
{
	IQueryable<NotificationRecord> query = session.Query<NotificationRecord>();
	if (status is not null)
		query = query.Where(n => n.Status == status);
	return Results.Ok(await query.OrderByDescending(n => n.CreatedAt).Take(Math.Clamp(take ?? 100, 1, 500)).ToListAsync(ct));
}).RequireAuthorization(EShopPolicies.Admin);

// Health probes must work without a token (the fallback auth policy would otherwise reject them)
app.MapHealthChecks("/health", new HealthCheckOptions
{
	ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
}).AllowAnonymous();

app.Run();
