using Discount.Grpc.Data;
using Discount.Grpc.Models;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Services;

public class DiscountService(
    DiscountContext dbContext, ILogger<DiscountService> logger) : DiscountProtoService.DiscountProtoServiceBase
{
    public override async Task<CouponModel> GetDiscount(GetDiscountRequest request, ServerCallContext context)
    {
        var productId = ParseProductId(request.ProductId);

        var coupon = await dbContext
            .Coupons
            .FirstOrDefaultAsync(x => x.ProductId == productId);

        if (coupon is null)
            coupon = new Coupon { ProductId = productId, Amount = 0, Description = "No Discount" };

        logger.LogInformation("Discount was succesfully retrieved for ProductId : {productId}, Amount : {amount}", coupon.ProductId, coupon.Amount);

        return ToModel(coupon);
    }

    public override async Task<CouponModel> CreateDiscount(CreateDiscountRequest request, ServerCallContext context)
    {
        if (request.Coupon is null)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid request object."));

        var coupon = ToEntity(request.Coupon);

        if (await dbContext.Coupons.AnyAsync(x => x.ProductId == coupon.ProductId))
            throw new RpcException(new Status(StatusCode.AlreadyExists, $"Discount for ProductId={coupon.ProductId} already exists."));

        dbContext.Coupons.Add(coupon);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Discount was succesfully created. ProductId: {ProductId}", coupon.ProductId);

        return ToModel(coupon);
    }

    public override async Task<CouponModel> UpdateDiscount(UpdateDiscountRequest request, ServerCallContext context)
    {
        if (request.Coupon is null)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid request object."));

        var coupon = ToEntity(request.Coupon);

        dbContext.Update(coupon);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Discount was successfully updated. ProductId : {ProductId}", coupon.ProductId);

        return ToModel(coupon);
    }

    public override async Task<DeleteDiscountResponse> DeleteDiscount(DeleteDiscountRequest request, ServerCallContext context)
    {
        var productId = ParseProductId(request.ProductId);

        var coupon = await dbContext
            .Coupons
            .FirstOrDefaultAsync(x => x.ProductId == productId);

        if (coupon is null)
            throw new RpcException(new Status(StatusCode.NotFound, $"Discount with ProductId={productId} is not found."));

        dbContext.Coupons.Remove(coupon);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Discount was successfully deleted. ProductId : {ProductId}", productId);

        return new DeleteDiscountResponse { Success = true };
    }

    // proto3 has no Guid type, so the id travels as a string and is checked here
    private static Guid ParseProductId(string value) =>
        Guid.TryParse(value, out var id) && id != Guid.Empty
            ? id
            : throw new RpcException(new Status(StatusCode.InvalidArgument, $"ProductId '{value}' is not a valid Guid."));

    // Mapped by hand: Mapster doesn't convert string <-> Guid
    private static CouponModel ToModel(Coupon coupon) => new()
    {
        Id = coupon.Id,
        ProductId = coupon.ProductId.ToString(),
        Description = coupon.Description,
        Amount = coupon.Amount
    };

    private static Coupon ToEntity(CouponModel model) => new()
    {
        Id = model.Id,
        ProductId = ParseProductId(model.ProductId),
        Description = model.Description,
        Amount = model.Amount
    };
}
