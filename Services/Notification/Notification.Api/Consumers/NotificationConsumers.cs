using BuildingBlocks.Messaging.Events;
using Marten;
using MassTransit;
using Microsoft.Extensions.Options;
using Notification.Api.Email;
using Notification.Api.Models;

namespace Notification.Api.Consumers;

/// <summary>
/// Sends one email per event and records it. Keyed by MessageId: a redelivered event
/// that was already sent is skipped; a failed send throws so MassTransit retries it.
/// </summary>
public class NotificationDispatcher(IDocumentSession session, IEmailSender sender, ILogger<NotificationDispatcher> logger)
{
	public async Task Dispatch(ConsumeContext context, string type, string to, string toName,
							   Guid? customerId, Guid? orderId, EmailContent content)
	{
		var id = context.MessageId ?? NewId.NextGuid();
		var record = await session.LoadAsync<NotificationRecord>(id, context.CancellationToken)
			?? new NotificationRecord { Id = id, Type = type, CustomerId = customerId, OrderId = orderId };

		if (record.Status is NotificationStatus.Sent or NotificationStatus.Skipped)
			return;

		record.To = to;
		record.Subject = content.Subject;
		record.Body = content.HtmlBody;

		if (string.IsNullOrWhiteSpace(to))
		{
			record.Status = NotificationStatus.Skipped;
			record.Error = "No email address";
			session.Store(record);
			await session.SaveChangesAsync(context.CancellationToken);
			return;
		}

		record.Attempts++;
		try
		{
			await sender.Send(to, toName, content.Subject, content.HtmlBody, context.CancellationToken);
			record.Status = NotificationStatus.Sent;
			record.SentAt = DateTime.UtcNow;
			record.Error = null;
			logger.LogInformation("{Type} email sent for order {OrderId}", type, orderId);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			record.Status = NotificationStatus.Failed;
			record.Error = ex.Message;
			session.Store(record);
			await session.SaveChangesAsync(context.CancellationToken);
			throw; // retry
		}

		session.Store(record);
		await session.SaveChangesAsync(context.CancellationToken);
	}
}

public class OrderPaidConsumer(NotificationDispatcher dispatcher, IOptions<EmailOptions> options) : IConsumer<OrderPaidEvent>
{
	public Task Consume(ConsumeContext<OrderPaidEvent> context) =>
		dispatcher.Dispatch(context, "OrderConfirmed", context.Message.CustomerEmail, context.Message.CustomerName,
			context.Message.CustomerId, context.Message.OrderId, EmailTemplates.OrderConfirmed(context.Message, options.Value.ShopUrl));
}

public class OrderCancelledConsumer(NotificationDispatcher dispatcher, IOptions<EmailOptions> options) : IConsumer<OrderCancelledEvent>
{
	public Task Consume(ConsumeContext<OrderCancelledEvent> context) =>
		dispatcher.Dispatch(context, "OrderCancelled", context.Message.CustomerEmail, context.Message.CustomerName,
			context.Message.CustomerId, context.Message.OrderId, EmailTemplates.OrderCancelled(context.Message, options.Value.ShopUrl));
}

public class OrderShippedConsumer(NotificationDispatcher dispatcher, IOptions<EmailOptions> options) : IConsumer<OrderShippedEvent>
{
	public Task Consume(ConsumeContext<OrderShippedEvent> context) =>
		dispatcher.Dispatch(context, "OrderShipped", context.Message.CustomerEmail, context.Message.CustomerName,
			context.Message.CustomerId, context.Message.OrderId, EmailTemplates.OrderShipped(context.Message, options.Value.ShopUrl));
}

public class OrderDeliveredConsumer(NotificationDispatcher dispatcher, IOptions<EmailOptions> options) : IConsumer<OrderDeliveredEvent>
{
	public Task Consume(ConsumeContext<OrderDeliveredEvent> context) =>
		dispatcher.Dispatch(context, "OrderDelivered", context.Message.CustomerEmail, context.Message.CustomerName,
			context.Message.CustomerId, context.Message.OrderId, EmailTemplates.OrderDelivered(context.Message, options.Value.ShopUrl));
}

public class ReturnStatusChangedConsumer(NotificationDispatcher dispatcher, IOptions<EmailOptions> options) : IConsumer<ReturnStatusChangedEvent>
{
	public Task Consume(ConsumeContext<ReturnStatusChangedEvent> context) =>
		dispatcher.Dispatch(context, $"Return{context.Message.Status}", context.Message.CustomerEmail, context.Message.CustomerName,
			context.Message.CustomerId, context.Message.OrderId, EmailTemplates.ReturnStatusChanged(context.Message, options.Value.ShopUrl));
}

public class ReturnCompletedConsumer(NotificationDispatcher dispatcher, IOptions<EmailOptions> options) : IConsumer<ReturnCompletedEvent>
{
	public Task Consume(ConsumeContext<ReturnCompletedEvent> context) =>
		dispatcher.Dispatch(context, "RefundIssued", context.Message.CustomerEmail, context.Message.CustomerName,
			context.Message.CustomerId, context.Message.OrderId, EmailTemplates.RefundIssued(context.Message, options.Value.ShopUrl));
}

public class CustomerRegisteredConsumer(NotificationDispatcher dispatcher, IOptions<EmailOptions> options) : IConsumer<CustomerRegisteredEvent>
{
	public Task Consume(ConsumeContext<CustomerRegisteredEvent> context) =>
		dispatcher.Dispatch(context, "Welcome", context.Message.Email, context.Message.FullName,
			context.Message.CustomerId, null, EmailTemplates.Welcome(context.Message, options.Value.ShopUrl));
}
