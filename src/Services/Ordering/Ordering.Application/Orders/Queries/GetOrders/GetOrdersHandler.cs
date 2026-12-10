using BuildingBlocks.Pagination;

namespace Ordering.Application.Orders.Queries.GetOrders;

public class GetOrdersHandler(IApplicationDbContext dbContext)
    : IQueryHandler<GetOrdersQuery, GetOrdersResult>
{
    public async Task<GetOrdersResult> Handle(GetOrdersQuery query, CancellationToken cancellationToken)
    {
        var pageIndex = query.PaginationRequest.PageIndex;
        var pageSize = query.PaginationRequest.PageSize;

        var filtered = Filter(dbContext.Orders.AsNoTracking(), query.Search);

        // Counted after filtering, so the page count matches the search
        var totalCount = await filtered.LongCountAsync(cancellationToken);

        var orders = await filtered
            .Include(x => x.OrderItems)
            .OrderByDescending(x => x.CreatedAt)   // newest first
            .Skip(pageSize * pageIndex)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new GetOrdersResult(
            new PaginatedResult<OrderDto>(
                    pageIndex,
                    pageSize,
                    totalCount,
                    orders.ToOrderDtoList()
                )
            );
    }

    private IQueryable<Order> Filter(IQueryable<Order> orders, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return orders;

        var term = search.Trim();

        // Ids are stored as GUIDs, so they're matched exactly, not by substring
        if (Guid.TryParse(term, out var id) && id != Guid.Empty)
        {
            var orderId = OrderId.Of(id);
            var customerId = CustomerId.Of(id);
            return orders.Where(o => o.Id == orderId || o.CustomerId == customerId);
        }

        // Customer name/email from the Customers table, or the order's shipping contact.
        // SQL Server's default collation makes Contains case-insensitive
        var customerIds = dbContext.Customers
            .Where(c => c.Name.Contains(term) || c.Email.Contains(term))
            .Select(c => c.Id);

        return orders.Where(o =>
            customerIds.Contains(o.CustomerId) ||
            o.ShippingAddress.FirstName.Contains(term) ||
            o.ShippingAddress.LastName.Contains(term) ||
            (o.ShippingAddress.EmailAddress != null && o.ShippingAddress.EmailAddress.Contains(term)));
    }
}
