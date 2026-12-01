using BuildingBlocks.Behaviors;
using BuildingBlocks.Exceptions.Handler;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.MassTransit;
using BuildingBlocks.Observability;
using BuildingBlocks.Security;
using Catalog.Api.Data;
using Catalog.Api.Models;
using Catalog.Api.Products.ImportProducts;
using Catalog.Api.Services;
using FluentValidation;
using HealthChecks.UI.Client;
using Marten;
using MassTransit;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
var assembly = typeof(Program).Assembly;

builder.AddObservability("catalog-api");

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
	opt.Schema.For<Product>()
		.Index(p => p.CurrentPrice)
		.Index(p => p.IsActive)
		.Index(p => p.Department)
		.Index(p => p.AverageRating)
		.FullTextIndex(p => p.Name, p => p.Description);
	opt.UseOutbox();
}).UseLightweightSessions();

if (builder.Environment.IsDevelopment())
	builder.Services.InitializeMartenWith<CatalogIntialData>();

// Product events (created/updated/deleted) leave through the transactional outbox
builder.Services.AddMartenOutboxPublisher();
builder.Services.AddHostedService<SalePriceRefresher>();
builder.Services.AddHostedService<CategoryBackfill>();

// External product feed (DummyJSON by default): POST /products/import, optionally once at startup
builder.Services.Configure<ProductFeedOptions>(builder.Configuration.GetSection(ProductFeedOptions.Section));
builder.Services.AddHttpClient<IProductFeedClient, DummyJsonProductFeedClient>((sp, http) =>
	{
		http.BaseAddress = new Uri(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ProductFeedOptions>>().Value.BaseUrl);
		http.DefaultRequestHeaders.UserAgent.ParseAdd("eshop-catalog/1.0");
	})
	.AddStandardResilienceHandler();
builder.Services.AddHostedService<ProductFeedStartupImport>();

builder.Services.AddMessageBroker(builder.Configuration, assembly, config =>
{
	config.AddConfigureEndpointsCallback((_, _, endpoint) =>
		endpoint.UseMessageRetry(retry => retry.Intervals(200, 1000, 5000)));
});

builder.Services.AddExceptionHandler<CustomExceptionHandler>();

builder
	   .Services
	   .AddHealthChecks()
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
