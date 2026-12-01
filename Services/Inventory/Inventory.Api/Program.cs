using BuildingBlocks.Behaviors;
using BuildingBlocks.Exceptions.Handler;
using BuildingBlocks.Messaging.MassTransit;
using BuildingBlocks.Observability;
using BuildingBlocks.Security;
using HealthChecks.UI.Client;
using Inventory.Api.Data;
using Inventory.Api.Services;
using MassTransit;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.AddObservability("inventory-api");
var assembly = typeof(Program).Assembly;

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
	// Two orders racing for the last unit: the second save fails and is retried
	opt.Schema.For<InventoryItem>().UseOptimisticConcurrency(true);
	opt.Schema.For<StockReservation>();
	opt.Schema.For<StockMovement>().Index(x => x.ProductId);
	opt.Schema.For<ProcessedReturn>();
}).UseLightweightSessions();

if (builder.Environment.IsDevelopment())
	builder.Services.InitializeMartenWith<InventoryInitialData>();

builder.Services.AddScoped<StockService>();

builder.Services.AddMessageBroker(builder.Configuration, assembly, config =>
{
	config.AddConfigureEndpointsCallback((_, _, endpoint) =>
	{
		// Covers concurrency conflicts and transient database errors
		endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1000, 2000, 5000));
	});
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
