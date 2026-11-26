namespace Basket.API.Baskets.GetBasket;

public record GetBasketQuery(string UserName) : IQuery<GetBasketResult>;
public record GetBasketResult(PricedBasket Cart);
public class GetBasketHandler(IBasketRepository repository, BasketPricer pricer)
    : IQueryHandler<GetBasketQuery, GetBasketResult>
{
    public async Task<GetBasketResult> Handle(GetBasketQuery query, CancellationToken cancellationToken)
    {
        var basket = await repository.GetBasket(query.UserName, cancellationToken);

        // Priced live, so the total shown is always today's price
        var priced = await pricer.Price(basket, cancellationToken);

        return new GetBasketResult(priced);
    }
}
