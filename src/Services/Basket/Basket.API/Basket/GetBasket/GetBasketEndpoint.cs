namespace Basket.API.Baskets.GetBasket;

public record GetBasketResponse(PricedBasket Cart);

public class GetBasketEndpoint: ICarterModule
{
   public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/basket", async (ClaimsPrincipal user, ISender sender) =>
        {
            var result = await sender.Send(new GetBasketQuery(user.GetUserId()));
            // Built by hand: Mapster can't compile a map for PricedBasket (positional record + computed totals)
            var response = new GetBasketResponse(result.Cart);

            return Results.Ok(response);
        })
            .RequireAuthorization(EshopPolicies.Authenticated)
            .WithName("GetBasket")
            .Produces<GetBasketResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .WithSummary("Get Basket")
            .WithDescription("Get Basket");
    }
}
