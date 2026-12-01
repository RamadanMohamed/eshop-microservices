using BuildingBlocks.Messaging.Events;
using System.Net;
using System.Text;

namespace Notification.Api.Email;

public record EmailContent(string Subject, string HtmlBody);

/// <summary>HTML emails for each customer-facing event. All values are HTML-encoded.</summary>
public static class EmailTemplates
{
	public static EmailContent OrderConfirmed(OrderPaidEvent e, string shopUrl)
	{
		var rows = new StringBuilder();
		foreach (var item in e.Items)
			rows.Append($"<tr><td>{H(string.IsNullOrEmpty(item.ProductName) ? "Item" : item.ProductName)}</td>" +
						$"<td style='text-align:center'>{item.Quantity}</td><td style='text-align:right'>{Money(item.UnitPrice * item.Quantity)}</td></tr>");

		var lines = new StringBuilder();
		if (e.CouponDiscount > 0) lines.Append(Line($"Coupon {e.CouponCode}", -e.CouponDiscount));
		if (e.ShippingCost > 0) lines.Append(Line("Shipping", e.ShippingCost));
		if (e.TaxAmount > 0) lines.Append(Line("Tax", e.TaxAmount));
		if (e.LoyaltyDiscount > 0) lines.Append(Line("Loyalty points", -e.LoyaltyDiscount));

		return new EmailContent($"Order confirmed – #{Short(e.OrderId)}", Layout(e.CustomerName,
			$"<p>Thanks for your order! Your payment was received and we're getting it ready to ship.</p>" +
			$"<table width='100%' cellpadding='6' style='border-collapse:collapse'>" +
			$"<tr style='background:#f3f3f3'><th align='left'>Item</th><th>Qty</th><th align='right'>Total</th></tr>{rows}{lines}" +
			$"<tr><td colspan='2'><strong>Charged</strong></td><td style='text-align:right'><strong>{Money(e.Amount)}</strong></td></tr></table>" +
			Button(shopUrl + "/Order", "View your order")));
	}

	public static EmailContent OrderCancelled(OrderCancelledEvent e, string shopUrl) =>
		new($"Order cancelled – #{Short(e.OrderId)}", Layout(e.CustomerName,
			$"<p>Your order #{Short(e.OrderId)} was cancelled.</p>" +
			(string.IsNullOrWhiteSpace(e.Reason) ? "" : $"<p><strong>Reason:</strong> {H(e.Reason)}</p>") +
			(e.WasPaid
				? "<p>Your payment is being refunded to the original card, and any loyalty points you used have been returned.</p>"
				: "<p>You have not been charged.</p>") +
			Button(shopUrl + "/Product", "Continue shopping")));

	public static EmailContent OrderShipped(OrderShippedEvent e, string shopUrl) =>
		new($"Your order is on its way – #{Short(e.OrderId)}", Layout(e.CustomerName,
			$"<p>Good news: your order #{Short(e.OrderId)} has shipped.</p>" +
			$"<p><strong>Carrier:</strong> {H(e.Carrier)}<br/><strong>Tracking number:</strong> {H(e.TrackingNumber)}</p>" +
			Button(shopUrl + "/Order", "Track your order")));

	public static EmailContent OrderDelivered(OrderDeliveredEvent e, string shopUrl) =>
		new($"Delivered – #{Short(e.OrderId)}", Layout(e.CustomerName,
			"<p>Your order was delivered. We hope you love it!</p>" +
			"<p>You've earned loyalty points on this order, and you can now review the products you bought.</p>" +
			Button(shopUrl + "/Order", "Review your items")));

	public static EmailContent ReturnStatusChanged(ReturnStatusChangedEvent e, string shopUrl)
	{
		var (subject, text) = e.Status switch
		{
			"Requested" => ("We received your return request", "We've received your return request and will review it shortly."),
			"Approved" => ("Your return was approved", "Your return was approved. Please send the items back; we'll refund you once they arrive."),
			"Rejected" => ("Your return request", "Unfortunately we can't accept this return."),
			_ => ($"Return update: {e.Status}", $"Your return is now {H(e.Status)}.")
		};
		return new($"{subject} – order #{Short(e.OrderId)}", Layout(e.CustomerName,
			$"<p>{text}</p>" +
			(string.IsNullOrWhiteSpace(e.Note) ? "" : $"<p><strong>Note:</strong> {H(e.Note)}</p>") +
			(e.RefundAmount > 0 && e.Status != "Rejected" ? $"<p>Expected refund: <strong>{Money(e.RefundAmount)}</strong></p>" : "") +
			Button(shopUrl + "/Return", "View your returns")));
	}

	public static EmailContent RefundIssued(ReturnCompletedEvent e, string shopUrl) =>
		new($"Refund issued – order #{Short(e.OrderId)}", Layout(e.CustomerName,
			$"<p>We received your returned items and refunded <strong>{Money(e.RefundAmount)}</strong> to your original payment method.</p>" +
			"<p>It can take 3–5 business days to appear on your statement.</p>" +
			Button(shopUrl + "/Return", "View your returns")));

	public static EmailContent Welcome(CustomerRegisteredEvent e, string shopUrl) =>
		new("Welcome to EShop", Layout(e.FullName,
			"<p>Thanks for creating an account. You'll earn loyalty points on every delivered order, " +
			"and you can save favourites to your wishlist.</p>" +
			"<p>Use code <strong>WELCOME10</strong> for 10% off your first order.</p>" +
			Button(shopUrl + "/Product", "Start shopping")));

	private static string Layout(string name, string content) =>
		"<div style='font-family:Segoe UI,Arial,sans-serif;max-width:600px;margin:auto;color:#222'>" +
		"<h2 style='color:#1a73e8'>EShop</h2>" +
		$"<p>Hi {H(string.IsNullOrWhiteSpace(name) ? "there" : name)},</p>{content}" +
		"<hr/><p style='font-size:12px;color:#777'>You're receiving this email because of activity on your EShop account.</p></div>";

	private static string Button(string url, string text) =>
		$"<p><a href='{H(url)}' style='background:#1a73e8;color:#fff;padding:10px 16px;text-decoration:none;border-radius:4px'>{H(text)}</a></p>";

	private static string Line(string label, decimal amount) =>
		$"<tr><td colspan='2'>{H(label)}</td><td style='text-align:right'>{Money(amount)}</td></tr>";

	private static string Money(decimal amount) => (amount < 0 ? "-$" : "$") + Math.Abs(amount).ToString("0.00");
	private static string Short(Guid id) => id.ToString()[..8].ToUpperInvariant();
	private static string H(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
