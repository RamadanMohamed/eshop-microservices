using Discount.Grpc.Models;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Data
{
	public class DiscountContext : DbContext
	{
		public DbSet<Coupon> Coupons { get; set; } = default!;
		public DbSet<CouponCode> CouponCodes { get; set; } = default!;
		public DbSet<CouponRedemption> CouponRedemptions { get; set; } = default!;
		public DbSet<TaxRate> TaxRates { get; set; } = default!;

        public DiscountContext(DbContextOptions<DiscountContext> options) : base(options)
        {

        }
		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			modelBuilder.Entity<Coupon>().HasData(
				new Coupon
				{
					Id = 1,
					Description = "IPhone Discount",
					Amount = 20,
					ProductName = "IPhone X"
				},
				new Coupon
				{
					Id = 2,
					Description = "Samsung Discount",
					Amount = 30,
					ProductName = "Samsung 10"
				}
				);

			modelBuilder.Entity<CouponCode>(code =>
			{
				code.HasIndex(c => c.Code).IsUnique();
				code.Property(c => c.Code).HasMaxLength(50).IsRequired();
				code.Property(c => c.Description).HasMaxLength(250);
				code.Property(c => c.DiscountType).HasConversion<string>().HasMaxLength(20);

				code.HasData(
					new CouponCode
					{
						Id = 1,
						Code = "WELCOME10",
						Description = "10% off your order (max $100)",
						DiscountType = CouponDiscountType.Percentage,
						Value = 10,
						MaximumDiscountAmount = 100,
						IsActive = true,
						CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
					},
					new CouponCode
					{
						Id = 2,
						Code = "SAVE50",
						Description = "$50 off orders of $500 or more",
						DiscountType = CouponDiscountType.FixedAmount,
						Value = 50,
						MinimumOrderAmount = 500,
						MaxUses = 100,
						IsActive = true,
						CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
					});
			});

			modelBuilder.Entity<TaxRate>(tax =>
			{
				tax.Property(t => t.Country).HasMaxLength(60).IsRequired();
				tax.Property(t => t.State).HasMaxLength(60);
				tax.Property(t => t.Name).HasMaxLength(100);
				tax.HasIndex(t => new { t.Country, t.State }).IsUnique();
				tax.HasData(
					new TaxRate { Id = 1, Country = "United States", State = "California", Name = "CA sales tax", Rate = 0.0725m },
					new TaxRate { Id = 2, Country = "United States", State = "New York", Name = "NY sales tax", Rate = 0.04m },
					new TaxRate { Id = 3, Country = "United States", State = "Texas", Name = "TX sales tax", Rate = 0.0625m },
					new TaxRate { Id = 4, Country = "Canada", State = null, Name = "GST", Rate = 0.05m },
					new TaxRate { Id = 5, Country = "UK", State = null, Name = "VAT", Rate = 0.20m });
			});

			modelBuilder.Entity<CouponRedemption>(redemption =>
			{
				redemption.HasIndex(r => r.OrderId).IsUnique();
				redemption.HasIndex(r => r.CouponCodeId);
				redemption.HasOne<CouponCode>()
						  .WithMany()
						  .HasForeignKey(r => r.CouponCodeId)
						  .OnDelete(DeleteBehavior.Cascade);
			});
		}
	}
}
