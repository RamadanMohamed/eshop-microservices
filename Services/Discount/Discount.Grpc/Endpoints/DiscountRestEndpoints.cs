using Discount.Grpc.Data;
using Discount.Grpc.Models;
using Discount.Grpc.Services;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Endpoints
{
	public record CouponCodeRequest(
		string Code,
		string Description,
		CouponDiscountType DiscountType,
		decimal Value,
		decimal MinimumOrderAmount = 0,
		decimal? MaximumDiscountAmount = null,
		DateTime? StartsAt = null,
		DateTime? ExpiresAt = null,
		int? MaxUses = null,
		bool IsActive = true);

	public record ProductDiscountRequest(string ProductName, string Description, int Amount);

	/// <summary>
	/// Admin REST API (HTTP/1.1, served on its own port) for coupon codes and
	/// per-product discounts. gRPC stays on the HTTP/2 port for Basket.
	/// </summary>
	public static class DiscountRestEndpoints
	{
		public static IEndpointRouteBuilder MapDiscountRestEndpoints(this IEndpointRouteBuilder app)
		{
			// Staff only
			MapCouponCodes(app.MapGroup("/coupon-codes").WithTags("Coupon codes")
				.RequireAuthorization(BuildingBlocks.Security.EShopPolicies.Admin));
			MapProductDiscounts(app.MapGroup("/product-discounts").WithTags("Product discounts")
				.RequireAuthorization(BuildingBlocks.Security.EShopPolicies.Admin));
			MapTaxRates(app.MapGroup("/tax-rates").WithTags("Tax rates")
				.RequireAuthorization(BuildingBlocks.Security.EShopPolicies.Admin));

			// Public: tax estimate for a delivery address
			app.MapGet("/tax/estimate", async (string country, string? state, decimal amount, TaxCalculator calculator, CancellationToken ct) =>
					Results.Ok(await calculator.Calculate(country, state, amount, ct)))
				.AllowAnonymous()
				.WithTags("Tax rates");
			return app;
		}

		public record TaxRateRequest(string Country, string? State, string Name, decimal Rate);

		private static void MapTaxRates(RouteGroupBuilder group)
		{
			group.MapGet("/", async (DiscountContext db) =>
				Results.Ok(await db.TaxRates.AsNoTracking().OrderBy(t => t.Country).ThenBy(t => t.State).ToListAsync()));

			group.MapPost("/", async (TaxRateRequest request, DiscountContext db) =>
			{
				if (string.IsNullOrWhiteSpace(request.Country) || request.Rate is < 0 or > 1)
					return Results.ValidationProblem(new Dictionary<string, string[]>
						{ ["taxRate"] = ["Country is required and Rate must be between 0 and 1 (e.g. 0.0725)."] });

				var existing = TaxCalculator.Find(await db.TaxRates.ToListAsync(), request.Country, request.State);
				if (existing is not null && string.Equals(existing.State, request.State, StringComparison.OrdinalIgnoreCase))
					return Results.Conflict(new { Message = "A rate for this country/state already exists." });

				var rate = new TaxRate { Country = request.Country.Trim(), State = request.State?.Trim(), Name = request.Name, Rate = request.Rate };
				db.TaxRates.Add(rate);
				await db.SaveChangesAsync();
				return Results.Created($"/tax-rates/{rate.Id}", rate);
			});

			group.MapPut("/{id:int}", async (int id, TaxRateRequest request, DiscountContext db) =>
			{
				var rate = await db.TaxRates.FindAsync(id);
				if (rate is null)
					return Results.NotFound();
				if (request.Rate is < 0 or > 1)
					return Results.ValidationProblem(new Dictionary<string, string[]> { ["taxRate"] = ["Rate must be between 0 and 1."] });

				rate.Name = request.Name;
				rate.Rate = request.Rate;
				await db.SaveChangesAsync();
				return Results.Ok(rate);
			});

			group.MapDelete("/{id:int}", async (int id, DiscountContext db) =>
			{
				var rate = await db.TaxRates.FindAsync(id);
				if (rate is null)
					return Results.NotFound();
				db.TaxRates.Remove(rate);
				await db.SaveChangesAsync();
				return Results.NoContent();
			});
		}

		private static void MapCouponCodes(RouteGroupBuilder group)
		{
			group.MapGet("/", async (bool? activeOnly, DiscountContext db) =>
			{
				var query = db.CouponCodes.AsNoTracking();
				if (activeOnly == true)
					query = query.Where(c => c.IsActive);
				return Results.Ok(await query.OrderBy(c => c.Code).ToListAsync());
			});

			group.MapGet("/{code}", async (string code, DiscountContext db) =>
			{
				var coupon = await Find(db, code);
				return coupon is null ? NotFound(code) : Results.Ok(coupon);
			});

			// Preview a code against an order total without using it
			group.MapGet("/{code}/validate", async (string code, decimal orderTotal, DiscountContext db) =>
			{
				var coupon = await Find(db, code);
				return Results.Ok(CouponCodeEvaluator.Evaluate(coupon, orderTotal, DateTime.UtcNow));
			});

			group.MapGet("/{code}/redemptions", async (string code, DiscountContext db) =>
			{
				var coupon = await Find(db, code);
				if (coupon is null)
					return NotFound(code);

				var redemptions = await db.CouponRedemptions.AsNoTracking()
					.Where(r => r.CouponCodeId == coupon.Id)
					.OrderByDescending(r => r.RedeemedAt)
					.ToListAsync();
				return Results.Ok(redemptions);
			});

			group.MapPost("/", async (CouponCodeRequest request, DiscountContext db) =>
			{
				var error = Validate(request);
				if (error is not null)
					return Results.ValidationProblem(new Dictionary<string, string[]> { ["coupon"] = [error] });

				var code = CouponCodeEvaluator.Normalize(request.Code);
				if (await db.CouponCodes.AnyAsync(c => c.Code == code))
					return Results.Conflict(new { Message = $"Coupon code {code} already exists." });

				var coupon = new CouponCode { Code = code, CreatedAt = DateTime.UtcNow };
				Apply(coupon, request);
				db.CouponCodes.Add(coupon);
				await db.SaveChangesAsync();
				return Results.Created($"/coupon-codes/{coupon.Code}", coupon);
			});

			group.MapPut("/{code}", async (string code, CouponCodeRequest request, DiscountContext db) =>
			{
				var error = Validate(request);
				if (error is not null)
					return Results.ValidationProblem(new Dictionary<string, string[]> { ["coupon"] = [error] });

				var coupon = await db.CouponCodes.FirstOrDefaultAsync(c => c.Code == CouponCodeEvaluator.Normalize(code));
				if (coupon is null)
					return NotFound(code);

				Apply(coupon, request); // the code itself can't be renamed
				await db.SaveChangesAsync();
				return Results.Ok(coupon);
			});

			// Soft delete keeps redemption history intact
			group.MapPost("/{code}/deactivate", async (string code, DiscountContext db) =>
			{
				var coupon = await db.CouponCodes.FirstOrDefaultAsync(c => c.Code == CouponCodeEvaluator.Normalize(code));
				if (coupon is null)
					return NotFound(code);
				coupon.IsActive = false;
				await db.SaveChangesAsync();
				return Results.Ok(coupon);
			});

			group.MapDelete("/{code}", async (string code, DiscountContext db) =>
			{
				var coupon = await db.CouponCodes.FirstOrDefaultAsync(c => c.Code == CouponCodeEvaluator.Normalize(code));
				if (coupon is null)
					return NotFound(code);
				if (coupon.UsedCount > 0)
					return Results.Conflict(new { Message = "This code was used by orders; deactivate it instead." });

				db.CouponCodes.Remove(coupon);
				await db.SaveChangesAsync();
				return Results.NoContent();
			});
		}

		private static void MapProductDiscounts(RouteGroupBuilder group)
		{
			group.MapGet("/", async (DiscountContext db) =>
				Results.Ok(await db.Coupons.AsNoTracking().OrderBy(c => c.ProductName).ToListAsync()));

			group.MapGet("/{productName}", async (string productName, DiscountContext db) =>
			{
				var coupon = await db.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.ProductName == productName);
				return coupon is null ? Results.NotFound() : Results.Ok(coupon);
			});

			group.MapPost("/", async (ProductDiscountRequest request, DiscountContext db) =>
			{
				if (string.IsNullOrWhiteSpace(request.ProductName) || request.Amount <= 0)
					return Results.ValidationProblem(new Dictionary<string, string[]>
						{ ["discount"] = ["ProductName is required and Amount must be greater than 0."] });
				if (await db.Coupons.AnyAsync(c => c.ProductName == request.ProductName))
					return Results.Conflict(new { Message = $"{request.ProductName} already has a discount." });

				var coupon = new Coupon { ProductName = request.ProductName, Description = request.Description, Amount = request.Amount };
				db.Coupons.Add(coupon);
				await db.SaveChangesAsync();
				return Results.Created($"/product-discounts/{coupon.ProductName}", coupon);
			});

			group.MapPut("/{productName}", async (string productName, ProductDiscountRequest request, DiscountContext db) =>
			{
				var coupon = await db.Coupons.FirstOrDefaultAsync(c => c.ProductName == productName);
				if (coupon is null)
					return Results.NotFound();
				if (request.Amount <= 0)
					return Results.ValidationProblem(new Dictionary<string, string[]> { ["discount"] = ["Amount must be greater than 0."] });

				coupon.Description = request.Description;
				coupon.Amount = request.Amount;
				await db.SaveChangesAsync();
				return Results.Ok(coupon);
			});

			group.MapDelete("/{productName}", async (string productName, DiscountContext db) =>
			{
				var coupon = await db.Coupons.FirstOrDefaultAsync(c => c.ProductName == productName);
				if (coupon is null)
					return Results.NotFound();
				db.Coupons.Remove(coupon);
				await db.SaveChangesAsync();
				return Results.NoContent();
			});
		}

		private static Task<CouponCode?> Find(DiscountContext db, string code) =>
			db.CouponCodes.AsNoTracking().FirstOrDefaultAsync(c => c.Code == CouponCodeEvaluator.Normalize(code));

		private static IResult NotFound(string code) =>
			Results.NotFound(new { Message = $"Coupon code {CouponCodeEvaluator.Normalize(code)} was not found." });

		private static string? Validate(CouponCodeRequest r)
		{
			if (string.IsNullOrWhiteSpace(r.Code) || r.Code.Trim().Length > 50) return "Code is required (max 50 characters).";
			if (r.Value <= 0) return "Value must be greater than 0.";
			if (r.DiscountType == CouponDiscountType.Percentage && r.Value > 100) return "A percentage can't exceed 100.";
			if (r.MinimumOrderAmount < 0) return "MinimumOrderAmount can't be negative.";
			if (r.MaximumDiscountAmount is <= 0) return "MaximumDiscountAmount must be greater than 0.";
			if (r.MaxUses is <= 0) return "MaxUses must be greater than 0.";
			if (r.StartsAt is not null && r.ExpiresAt is not null && r.ExpiresAt <= r.StartsAt) return "ExpiresAt must be after StartsAt.";
			return null;
		}

		private static void Apply(CouponCode coupon, CouponCodeRequest r)
		{
			coupon.Description = r.Description;
			coupon.DiscountType = r.DiscountType;
			coupon.Value = r.Value;
			coupon.MinimumOrderAmount = r.MinimumOrderAmount;
			coupon.MaximumDiscountAmount = r.MaximumDiscountAmount;
			coupon.StartsAt = r.StartsAt;
			coupon.ExpiresAt = r.ExpiresAt;
			coupon.MaxUses = r.MaxUses;
			coupon.IsActive = r.IsActive;
		}
	}
}
