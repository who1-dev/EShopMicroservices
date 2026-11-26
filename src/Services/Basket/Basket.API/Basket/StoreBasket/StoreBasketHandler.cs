namespace Basket.API.Baskets.StoreBasket;

public record StoreBasketItemRequest(Guid ProductId, int Quantity, string Color);

public record StoreBasketCommand(List<StoreBasketItemRequest> Items, string UserId) : ICommand<StoreBasketResult>;
public record StoreBasketResult(string UserName);


public class StoreBasketCommandValidator: AbstractValidator<StoreBasketCommand>
{
    public StoreBasketCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("UserId is required");
        RuleFor(x => x.Items).NotEmpty().WithMessage("Basket must contain at least one item");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId).NotEmpty().WithMessage("ProductId is required");
            item.RuleFor(i => i.Quantity).InclusiveBetween(1, 99).WithMessage("Quantity must be between 1 and 99");
            item.RuleFor(i => i.Color).NotEmpty().WithMessage("Color is required");
        });

        // The same product in the same color must be one line with a quantity, not several lines
        RuleFor(x => x.Items)
            .Must(items => items.DistinctBy(i => (i.ProductId, i.Color)).Count() == items.Count)
            .When(x => x.Items is not null)
            .WithMessage("Each ProductId + Color pair can appear only once");
    }
}

public class StoreBasketHandler(IBasketRepository repository, CatalogClient catalog):
    ICommandHandler<StoreBasketCommand, StoreBasketResult>
{
    public async Task<StoreBasketResult> Handle(StoreBasketCommand command, CancellationToken cancellationToken)
    {
        // Only checks that the products exist. Prices are NOT stored: they're looked up
        // when the basket is shown and again at checkout (BasketPricer)
        var productIds = command.Items.Select(i => i.ProductId).Distinct().ToList();
        var catalogById = await catalog.GetProducts(productIds, cancellationToken);

        var unknownIds = productIds.Where(id => !catalogById.ContainsKey(id)).ToList();
        if (unknownIds.Count > 0)
            throw new BadRequestException($"Unknown product(s): {string.Join(", ", unknownIds)}");

        var cart = new ShoppingCart(command.UserId)
        {
            Items = command.Items.Select(i => new ShoppingCartItem
            {
                ProductId = i.ProductId,
                Quantity = i.Quantity,
                Color = i.Color
            }).ToList()
        };

        await repository.StoreBasket(cart, cancellationToken);

        return new StoreBasketResult(cart.UserName);
    }
}
