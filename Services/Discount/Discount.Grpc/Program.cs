
using BuildingBlocks.Messaging.MassTransit;
using BuildingBlocks.Observability;
using BuildingBlocks.Security;
using Discount.Grpc.Data;
using Discount.Grpc.Endpoints;
using Discount.Grpc.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability("discount-grpc");

builder.Services.AddGrpc();
builder.Services.AddEShopAuthentication(builder.Configuration);

builder.Services.AddDbContext<DiscountContext>(opt =>
{
	opt.UseSqlite(builder.Configuration.GetConnectionString("Database"));
});
builder.Services.AddScoped<TaxCalculator>();

// Records/releases coupon-code uses when orders are paid/cancelled
builder.Services.AddMessageBroker(builder.Configuration, typeof(Program).Assembly, config =>
{
	config.AddConfigureEndpointsCallback((_, _, endpoint) =>
	{
		endpoint.UseMessageRetry(retry => retry.Intervals(200, 1000, 5000));
	});
});

builder.Services
	   .AddHealthChecks()
	   .AddDbContextCheck<DiscountContext>();

var app = builder.Build();
app.UseMigtration();

app.UseObservability();
app.UseAuthentication();
app.UseAuthorization();

// gRPC is only reachable inside the private network (Basket); it isn't routed by the gateway
app.MapGrpcService<DiscountService>().AllowAnonymous();
app.MapDiscountRestEndpoints();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapGet("/", () => "Communication with gRPC endpoints must be made through a gRPC client. To learn how to create a client, visit: https://go.microsoft.com/fwlink/?linkid=2086909")
   .AllowAnonymous();

app.Run();
