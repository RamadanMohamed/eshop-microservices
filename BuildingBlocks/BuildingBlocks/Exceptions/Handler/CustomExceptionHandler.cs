
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace BuildingBlocks.Exceptions.Handler
{
	public class CustomExceptionHandler
		(ILogger<CustomExceptionHandler> logger, IHostEnvironment environment)
		: IExceptionHandler
	{
		public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
		{
			var statusCode = exception switch
			{
				ValidationException or BadRequestException => StatusCodes.Status400BadRequest,
				ForbiddenException => StatusCodes.Status403Forbidden,
				NotFoundException => StatusCodes.Status404NotFound,
				_ => StatusCodes.Status500InternalServerError
			};

			if (statusCode == StatusCodes.Status500InternalServerError)
				logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
			else
				logger.LogWarning("{ExceptionType} for {Method} {Path}: {Message}",
					exception.GetType().Name, httpContext.Request.Method, httpContext.Request.Path, exception.Message);

			// Never leak internal error details to callers outside development
			var exposeDetails = statusCode != StatusCodes.Status500InternalServerError || environment.IsDevelopment();

			var problemDetails = new ProblemDetails
			{
				Title = exposeDetails ? exception.GetType().Name : "Internal Server Error",
				Detail = exposeDetails ? exception.Message : "An unexpected error occurred.",
				Status = statusCode,
				Instance = httpContext.Request.Path
			};

			problemDetails.Extensions.Add("traceId", Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier);

			if (exception is ValidationException validationException)
			{
				problemDetails.Extensions.Add("ValidationErrors", validationException.Errors
					.Select(e => new { e.PropertyName, e.ErrorMessage }));
			}

			httpContext.Response.StatusCode = statusCode;
			await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
			return true;
		}
	}
}
