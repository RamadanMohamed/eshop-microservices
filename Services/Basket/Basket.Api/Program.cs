using Basket.Api.Basket.Coupon;
using Basket.Api.Clients;
using Basket.Api.Data;
using Basket.Api.Models;
using Basket.API.Basket.CheckoutBasket;
using BuildingBlocks.Behaviors;
using BuildingBlocks.Exceptions.Handler;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.MassTransit;
using BuildingBlocks.Observability;
using BuildingBlocks.Security;
using Carter;
using Discount.Grpc;
using FluentValidation;
using HealthChecks.UI.Client;
using Marten;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability("basket-api");

// gRPC to Discount over plain HTTP/2 inside the private network
AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

builder.Services.AddCarter();
builder.Services.AddEShopAuthentication(builder.Configuration);

builder.Services.AddScoped<IBasketRepository, BasketRepository>();
builder.Services.Decorate<IBasketRepository, CachedBasketRepository>();
builder.Services.AddStackExchangeRedisCache(opt =>
{
	opt.Configuration = builder.Configuration.GetConnectionString("Redis");
});

// gRPC to Discount: gRPC's own retry policy (the HTTP resilience handler can't wrap gRPC clients)
builder.Services.AddGrpcClient<DiscountProtoService.DiscountProtoServiceClient>(opt =>
{
	opt.Address = new Uri(builder.Configuration["GrpcSettings:DiscountUrl"]!);
	opt.ChannelOptionsActions.Add(channel => channel.ServiceConfig = new Grpc.Net.Client.Configuration.ServiceConfig
	{
		MethodConfigs =
		{
			new Grpc.Net.Client.Configuration.MethodConfig
			{
				Names = { Grpc.Net.Client.Configuration.MethodName.Default },
				RetryPolicy = new Grpc.Net.Client.Configuration.RetryPolicy
				{
					MaxAttempts = 4,
					InitialBackoff = TimeSpan.FromMilliseconds(200),
					MaxBackoff = TimeSpan.FromSeconds(2),
					BackoffMultiplier = 2,
					RetryableStatusCodes = { Grpc.Core.StatusCode.Unavailable, Grpc.Core.StatusCode.DeadlineExceeded }
				}
			}
		}
	});
});

// HTTP calls: retries with backoff, timeouts and a circuit breaker

builder.Services.AddHttpClient<CatalogClient>(c => c.BaseAddress = new Uri(builder.Configuration["ServiceUrls:Catalog"]!))
	.AddStandardResilienceHandler();
builder.Services.AddHttpClient<ShippingClient>(c => c.BaseAddress = new Uri(builder.Configuration["ServiceUrls:Shipping"]!))
	.AddStandardResilienceHandler();

builder.Services.AddScoped<CouponCodeValidator>();
builder.Services.AddScoped<CheckoutCalculator>();

builder.Services.AddMessageBroker(builder.Configuration);

builder.Services.AddExceptionHandler<CustomExceptionHandler>();
builder
	   .Services
	   .AddHealthChecks()
	   .AddNpgSql(builder.Configuration.GetConnectionString("Database")!)
	   .AddRedis(builder.Configuration.GetConnectionString("Redis")!);
var assembly = typeof(Program).Assembly;

builder.Services.AddMediatR(config =>
{
	config.RegisterServicesFromAssembly(assembly);
	config.AddOpenBehavior(typeof(ValidationBehavior<,>));
	config.AddOpenBehavior(typeof(LoggingBehavior<,>));
});
builder.Services.AddValidatorsFromAssembly(assembly);
builder.Services.AddMarten(opt =>
{
	opt.Connection(builder.Configuration.GetConnectionString("Database")!);
	opt.Schema.For<ShoppingCart>().Identity(x => x.UserName);
	opt.UseOutbox();
}).UseLightweightSessions();

// Publishes checkout events saved in the outbox (transactional outbox pattern)
builder.Services.AddMartenOutboxPublisher();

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
