import { Component, computed, inject } from '@angular/core';
import { CurrencyPipe, SlicePipe } from '@angular/common';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AuthService } from '@core/auth/auth.service';
import { ProductLookupService } from '@features/products/product-lookup.service';
import { Order, PAYMENT_METHOD_LABELS, orderTotal } from '../order.model';
import { OrderStatusBadge } from '../order-status-badge/order-status-badge';
import { OrdersService } from '../orders.service';

@Component({
  selector: 'app-my-orders',
  imports: [CurrencyPipe, OrderStatusBadge, RouterLink, SlicePipe],
  templateUrl: './my-orders.html',
  styleUrl: './my-orders.scss',
})
export class MyOrders {
  private readonly ordersService = inject(OrdersService);
  protected readonly auth = inject(AuthService);
  private readonly lookup = inject(ProductLookupService);

  protected readonly paymentLabels = PAYMENT_METHOD_LABELS;
  protected readonly total = orderTotal;

  protected readonly resource = this.ordersService.myOrders();

  // value() throws while the resource is in an error state, so guard with hasValue().
  protected readonly orders = computed<Order[]>(() =>
    this.resource.hasValue() ? this.resource.value().orders : [],
  );

  // Orders don't store product names, so they're looked up in the Catalog.
  protected readonly products = rxResource({
    params: () => this.orders().flatMap((o) => o.orderItems.map((i) => i.productId)),
    stream: ({ params }) => this.lookup.byIds(params),
    defaultValue: new Map(),
  });

  protected productName(productId: string): string {
    if (this.products.isLoading()) return '…';
    const products = this.products.hasValue() ? this.products.value() : undefined;
    return products?.get(productId)?.name ?? 'Product no longer available';
  }
}
