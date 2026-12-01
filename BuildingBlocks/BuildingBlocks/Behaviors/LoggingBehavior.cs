using MediatR;
using Microsoft.Extensions.Logging;
using System.Diagnostics;


namespace BuildingBlocks.Behaviors
{
	/// <summary>
	/// Logs each request's name and duration. The request body is deliberately NOT logged:
	/// commands such as checkout carry card numbers and personal data.
	/// </summary>
	public class LoggingBehavior<TRequest, TResponse>
		(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
		: IPipelineBehavior<TRequest, TResponse>
		where TRequest : notnull, IRequest<TResponse>
		where TResponse : notnull
	{
		private static readonly TimeSpan SlowThreshold = TimeSpan.FromSeconds(3);

		public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
		{
			var requestName = typeof(TRequest).Name;
			logger.LogInformation("[START] {Request}", requestName);

			var timer = Stopwatch.StartNew();
			var response = await next();
			timer.Stop();

			if (timer.Elapsed > SlowThreshold)
				logger.LogWarning("[PERFORMANCE] {Request} took {ElapsedMs} ms", requestName, timer.ElapsedMilliseconds);

			logger.LogInformation("[END] {Request} in {ElapsedMs} ms", requestName, timer.ElapsedMilliseconds);
			return response;
		}
	}
}
