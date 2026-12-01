using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Data
{
	public static class Extentions
	{
		public static IApplicationBuilder UseMigtration(this IApplicationBuilder app) 
		{
			using var scope = app.ApplicationServices.CreateScope();
			using var dbContext = scope.ServiceProvider.GetRequiredService<DiscountContext>();
			// Run synchronously so the database is ready before the app starts serving requests
			dbContext.Database.Migrate();
			return app;
		}
	}
}
