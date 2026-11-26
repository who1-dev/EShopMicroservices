using Discount.Grpc.Models;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Data;

public class DiscountContext : DbContext
{
    public DbSet<Coupon> Coupons { get; set; } = default!;

    public DiscountContext(DbContextOptions<DiscountContext> options)
        : base (options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // One coupon per product
        modelBuilder.Entity<Coupon>().HasIndex(c => c.ProductId).IsUnique();

        // Ids match Catalog's seed data (IPhone X, Samsung 10)
        modelBuilder.Entity<Coupon>().HasData(
            new Coupon { Id = 1, ProductId = new Guid("5334c996-8457-4cf0-815c-ed2b77c4ff61"), Description = "IPhone Discount", Amount = 150 },
            new Coupon { Id = 2, ProductId = new Guid("c67d6323-e8b1-4bdf-9a75-b0d0d2e7e914"), Description = "Samsung Discount", Amount = 100 }
            );
    }
}
