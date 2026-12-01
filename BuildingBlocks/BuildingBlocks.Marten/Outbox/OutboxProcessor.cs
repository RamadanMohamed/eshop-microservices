using Marten;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace BuildingBlocks.Marten.Outbox;

/// <summary>
/// Background worker that publishes pending outbox messages to the broker.
/// Delivery is at-least-once: a crash between publishing and marking a message processed
/// publishes it again. Each message is published with MessageId = outbox Id, so consumers
/// with an inbox (or idempotent handlers) drop the repeat.
/// </summary>
public class OutboxProcessor(IServiceScopeFactory scopeFactory,
							 IBus bus,
							 ILogger<OutboxProcessor> logger) : BackgroundService
{
	private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan KeepProcessedFor = TimeSpan.FromDays(7);
	private const int BatchSize = 50;
	private const int MaxAttempts = 10;

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		using var timer = new PeriodicTimer(PollingInterval);
		var lastCleanup = DateTime.MinValue;
		do
		{
			try
			{
				await ProcessPendingMessages(stoppingToken);

				if (DateTime.UtcNow - lastCleanup > TimeSpan.FromHours(1))
				{
					// Set first: a failing cleanup must not be retried on every 2-second tick
					lastCleanup = DateTime.UtcNow;
					await DeleteOldMessages(stoppingToken);
				}
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				// e.g. database unavailable: log and retry on the next tick
				logger.LogError(ex, "Outbox processing failed");
			}
		}
		while (await timer.WaitForNextTickAsync(stoppingToken));
	}

	private async Task ProcessPendingMessages(CancellationToken cancellationToken)
	{
		using var scope = scopeFactory.CreateScope();
		var session = scope.ServiceProvider.GetRequiredService<IDocumentSession>();

		var messages = await session.Query<OutboxMessage>()
			.Where(m => m.ProcessedOn == null && m.Attempts < MaxAttempts)
			.OrderBy(m => m.OccurredOn)
			.Take(BatchSize)
			.ToListAsync(cancellationToken);

		foreach (var message in messages)
		{
			try
			{
				var eventType = Type.GetType(message.Type)
					?? throw new InvalidOperationException($"Unknown outbox message type '{message.Type}'");
				var integrationEvent = JsonSerializer.Deserialize(message.Content, eventType)!;

				await bus.Publish(integrationEvent,
								  eventType,
								  Pipe.Execute<PublishContext>(ctx => ctx.MessageId = message.Id),
								  cancellationToken);

				message.ProcessedOn = DateTime.UtcNow;
				message.Error = null;
				logger.LogInformation("Outbox message {MessageId} ({Type}) published", message.Id, eventType.Name);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				message.Attempts++;
				message.Error = ex.Message;
				if (message.Attempts >= MaxAttempts)
					logger.LogError(ex, "Outbox message {MessageId} gave up after {Attempts} attempts", message.Id, message.Attempts);
				else
					logger.LogWarning(ex, "Failed to publish outbox message {MessageId} (attempt {Attempt})", message.Id, message.Attempts);
			}

			// Save after each message so a crash mid-batch doesn't republish the whole batch
			session.Store(message);
			await session.SaveChangesAsync(cancellationToken);
		}
	}

	private async Task DeleteOldMessages(CancellationToken cancellationToken)
	{
		using var scope = scopeFactory.CreateScope();
		var session = scope.ServiceProvider.GetRequiredService<IDocumentSession>();
		// Marten compares JSON dates as 'timestamp without time zone', so pass an unspecified-kind value
		var cutoff = DateTime.SpecifyKind(DateTime.UtcNow - KeepProcessedFor, DateTimeKind.Unspecified);
		session.DeleteWhere<OutboxMessage>(m => m.ProcessedOn != null && m.ProcessedOn < cutoff);
		await session.SaveChangesAsync(cancellationToken);
	}
}
