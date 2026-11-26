using System.Net;

namespace Basket.API.Services;

// Only the fields Basket needs from Catalog's Product
public record CatalogProduct(Guid Id, string Name, decimal Price);
public record GetCatalogProductResponse(CatalogProduct Product);

public class CatalogClient(HttpClient httpClient)
{
    // Returns null when Catalog doesn't know the product (404)
    public async Task<CatalogProduct?> GetProduct(Guid productId, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync($"/products/{productId}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<GetCatalogProductResponse>(cancellationToken);
        return body?.Product;
    }

    // One call per distinct id, in parallel. Unknown ids are simply missing from the result.
    // TODO: replace with a batch endpoint (GET /products?ids=) to avoid one call per product
    public async Task<Dictionary<Guid, CatalogProduct>> GetProducts(IEnumerable<Guid> productIds, CancellationToken cancellationToken)
    {
        var products = await Task.WhenAll(productIds.Distinct().Select(id => GetProduct(id, cancellationToken)));

        return products
            .Where(p => p is not null)
            .ToDictionary(p => p!.Id, p => p!);
    }
}
