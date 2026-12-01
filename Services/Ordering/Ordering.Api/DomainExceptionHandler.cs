using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ordering.Domain.Exceptions;

namespace Ordering.Api;

/// <summary>
/// Turns broken business rules into 400 and concurrent-update conflicts into 409.
/// Runs before the shared CustomExceptionHandler, which handles everything else.
/// </summary>
public class DomainExceptionHandler(ILogger<DomainExceptionHandler> logger) : IExceptionHandler
{
	public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
	{
		var (status, title) = exception switch
		{
			DomainException => (StatusCodes.Status400BadRequest, "Business rule violated"),
			ArgumentException => (StatusCodes.Status400BadRequest, "Invalid argument"),
			DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "The order was changed by someone else; reload and try again"),
			_ => (0, string.Empty)
		};
		if (status == 0)
			return false;

		logger.LogWarning("{Title}: {Message}", title, exception.Message);
		httpContext.Response.StatusCode = status;
		await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
		{
			Title = title,
			Detail = exception.Message,
			Status = status,
			Instance = httpContext.Request.Path
		}, cancellationToken);
		return true;
	}
}
