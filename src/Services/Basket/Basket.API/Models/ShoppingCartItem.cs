namespace Basket.API.Models;

// Only what the customer chose. No prices are stored: they're looked up from Catalog
// every time the basket is shown or checked out (see BasketPricer), so they can't go stale
public class ShoppingCartItem
{
    public Guid ProductId { get; set; } = default!;
    public int Quantity { get; set; } = default!;
    public string Color { get; set; } = default!;
}
