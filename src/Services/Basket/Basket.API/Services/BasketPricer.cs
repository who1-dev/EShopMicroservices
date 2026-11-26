using Discount.Grpc;

namespace Basket.API.Services;

public record PricedBasketItem(
    Guid ProductId,
    string ProductName,
    string Color,
    int Quantity,
    decimal UnitPrice,   // Catalog price
    decimal Discount,    // Discount.Grpc amount
    decimal Price)       // UnitPrice - Discount, never below 0
{
    public decimal LineTotal => Price * Quantity;
}

public record PricedBasket(
    string UserName,
    List<PricedBasketItem> Items,
    List<Guid> UnavailableProductIds)   // in the basket, but no longer in Catalog
{
    public decimal TotalPrice => Items.Sum(i => i.LineTotal);
}

// The one place that turns a stored basket (ids + quantities) into money.
// GetBasket and CheckoutBasket both use it, so the total shown is the total charged.
public class BasketPricer(
    CatalogClient catalog,
    DiscountProtoService.DiscountProtoServiceClient discountProto)
{
    public async Task<PricedBasket> Price(ShoppingCart cart, CancellationToken cancellationToken)
    {
        var catalogById = await catalog.GetProducts(cart.Items.Select(i => i.ProductId), cancellationToken);

        var items = new List<PricedBasketItem>();
        foreach (var item in cart.Items.Where(i => catalogById.ContainsKey(i.ProductId)))
        {
            var product = catalogById[item.ProductId];

            // Looked up by id: names aren't unique, and the client never supplies either
            var coupon = await discountProto.GetDiscountAsync(
                new GetDiscountRequest { ProductId = item.ProductId.ToString() },
                cancellationToken: cancellationToken);

            var discount = (decimal)coupon.Amount;
            items.Add(new PricedBasketItem(
                item.ProductId, product.Name, item.Color, item.Quantity,
                UnitPrice: product.Price,
                Discount: discount,
                Price: Math.Max(0, product.Price - discount)));
        }

        var unavailable = cart.Items
            .Select(i => i.ProductId)
            .Where(id => !catalogById.ContainsKey(id))
            .Distinct()
            .ToList();

        return new PricedBasket(cart.UserName, items, unavailable);
    }
}
