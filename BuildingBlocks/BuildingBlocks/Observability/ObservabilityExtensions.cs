using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;

namespace BuildingBlocks.Observability;

/// <summary>
/// Logs, traces and metrics, the same way in every service.
/// Configuration (section "Observability"):
///   SeqUrl        – structured logs, e.g. http://seq:5341 (logs go to the console either way)
///   OtlpEndpoint  – traces over OTLP/HTTP, e.g. http://seq:5341/ingest/otlp/v1/traces
/// Metrics are exposed for Prometheus at /metrics.
/// </summary>
public static class ObservabilityExtensions
{
	public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder, string serviceName)
	{
		var section = builder.Configuration.GetSection("Observability");
		var seqUrl = section["SeqUrl"];
		var otlpEndpoint = section["OtlpEndpoint"];

		builder.Host.UseSerilog((context, services, logger) =>
		{
			logger.ReadFrom.Configuration(context.Configuration)
				  .MinimumLevel.Information()
				  .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
				  .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
				  // Per-request HTTP client and SQL command logs are noise (traces already have them)
				  .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
				  .MinimumLevel.Override("Npgsql", LogEventLevel.Warning)
				  .MinimumLevel.Override("Marten", LogEventLevel.Warning)
				  .Enrich.FromLogContext()
				  .Enrich.WithProperty("Service", serviceName)
				  .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
				  .WriteTo.Console(outputTemplate:
					  "[{Timestamp:HH:mm:ss} {Level:u3}] {Service} {Message:lj} {Properties:j}{NewLine}{Exception}");
			if (!string.IsNullOrWhiteSpace(seqUrl))
				logger.WriteTo.Seq(seqUrl);
		});

		builder.Services.AddOpenTelemetry()
			.ConfigureResource(resource => resource.AddService(serviceName))
			.WithTracing(tracing =>
			{
				tracing.AddAspNetCoreInstrumentation(options =>
						   options.Filter = ctx => !IsInfrastructurePath(ctx.Request.Path))
					   .AddHttpClientInstrumentation()
					   .AddSource("MassTransit")  // message publish/consume spans across RabbitMQ
					   .AddSource("Marten")
					   .AddSource("Npgsql");

				if (!string.IsNullOrWhiteSpace(otlpEndpoint))
					tracing.AddOtlpExporter(options =>
					{
						options.Endpoint = new Uri(otlpEndpoint);
						options.Protocol = OtlpExportProtocol.HttpProtobuf;
					});
			})
			.WithMetrics(metrics =>
			{
				metrics.AddAspNetCoreInstrumentation()
					   .AddHttpClientInstrumentation()
					   .AddRuntimeInstrumentation()
					   .AddMeter("MassTransit")
					   .AddPrometheusExporter();
			});

		return builder;
	}

	/// <summary>Request logging and the /metrics endpoint. Call early in the pipeline.</summary>
	public static WebApplication UseObservability(this WebApplication app)
	{
		app.UseSerilogRequestLogging(options =>
		{
			// Health probes and metric scrapes would flood the logs
			options.GetLevel = (ctx, _, ex) =>
				ex is not null || ctx.Response.StatusCode >= 500 ? LogEventLevel.Error
				: IsInfrastructurePath(ctx.Request.Path) ? LogEventLevel.Verbose
				: LogEventLevel.Information;
		});
		app.MapPrometheusScrapingEndpoint("/metrics").AllowAnonymous();
		return app;
	}

	private static bool IsInfrastructurePath(PathString path) =>
		path.StartsWithSegments("/health") || path.StartsWithSegments("/metrics");
}
