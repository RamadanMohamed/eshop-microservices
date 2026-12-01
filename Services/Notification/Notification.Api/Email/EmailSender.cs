using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Notification.Api.Email;

public class EmailOptions
{
	public string SmtpHost { get; set; } = "localhost";
	public int SmtpPort { get; set; } = 1025;
	public bool UseStartTls { get; set; }
	public string? UserName { get; set; }
	public string? Password { get; set; }
	public string From { get; set; } = "orders@eshop.local";
	public string FromName { get; set; } = "EShop";

	/// <summary>Public shop URL used for links in emails.</summary>
	public string ShopUrl { get; set; } = "http://localhost:6005";
}

public interface IEmailSender
{
	Task Send(string to, string toName, string subject, string htmlBody, CancellationToken ct);
}

/// <summary>SMTP sender (Mailpit locally; any SMTP relay such as SES/SendGrid/Postmark in production).</summary>
public class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
	public async Task Send(string to, string toName, string subject, string htmlBody, CancellationToken ct)
	{
		var settings = options.Value;
		var message = new MimeMessage();
		message.From.Add(new MailboxAddress(settings.FromName, settings.From));
		message.To.Add(new MailboxAddress(toName, to));
		message.Subject = subject;
		message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

		using var client = new SmtpClient();
		await client.ConnectAsync(settings.SmtpHost, settings.SmtpPort,
			settings.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);
		if (!string.IsNullOrEmpty(settings.UserName))
			await client.AuthenticateAsync(settings.UserName, settings.Password, ct);
		await client.SendAsync(message, ct);
		await client.DisconnectAsync(true, ct);
	}
}
