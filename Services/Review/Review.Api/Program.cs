using BuildingBlocks.Behaviors;
using BuildingBlocks.Exceptions.Handler;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.MassTransit;
using BuildingBlocks.Observability;
using HealthChecks.UI.Client;
using MassTransit;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
var assembly = typeof(Program).Assembly;

builder.AddObservability("review-api");

builder.Services.AddMediatR(config =>
{
	config.RegisterServicesFromAssembly(assembly);
	config.AddOpenBehavior(typeof(ValidationBehavior<,>));
	config.AddOpenBehavior(typeof(LoggingBehavior<,>));
});
builder.Services.AddValidatorsFromAssembly(assembly);
builder.Services.AddCarter();
builder.Services.AddEShopAuthentication(builder.Configuration);

builder.Services.AddMarten(opt =>
{
	opt.Connection(builder.Configuration.GetConnectionString("Database")!);
	opt.Schema.For<ProductReview>().Index(r => r.ProductId).Index(r => r.CustomerId);
	opt.Schema.For<VerifiedPurchase>();
	opt.UseOutbox();
}).UseLightweightSessions();

// Rating changes go to Catalog through the transactional outbox
builder.Services.AddMartenOutboxPublisher();

builder.Services.AddMessageBroker(builder.Configuration, assembly, config =>
{
	config.AddConfigureEndpointsCallback((_, _, endpoint) =>
		endpoint.UseMessageRetry(retry => retry.Intervals(200, 1000, 5000)));
});

builder.Services.AddExceptionHandler<CustomExceptionHandler>();
builder.Services.AddHealthChecks()
	.AddNpgSql(builder.Configuration.GetConnectionString("Database")!);

var app = builder.Build();

app.UseObservability();
app.UseExceptionHandler(_ => { });
app.UseAuthentication();
app.UseAuthorization();
app.MapCarter();
// Health probes must work without a token (the fallback auth policy would otherwise reject them)
app.MapHealthChecks("/health", new HealthCheckOptions
{
	ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
}).AllowAnonymous();

app.Run();
