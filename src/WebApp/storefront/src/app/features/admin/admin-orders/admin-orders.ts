import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { CurrencyPipe, SlicePipe } from '@angular/common';
import { rxResource } from '@angular/core/rxjs-interop';
import { ApiError } from '@core/http/api-error';
import { ProductLookupService } from '@features/products/product-lookup.service';
import { OrderStatusBadge } from '@features/orders/order-status-badge/order-status-badge';
import { Order, PAYMENT_METHOD_LABELS, orderTotal } from '@features/orders/order.model';
import { OrdersService } from '@features/orders/orders.service';
import { BannerService } from '@shared/banner/banner.service';

const PAGE_SIZE = 10;
const SEARCH_DELAY_MS = 300;

@Component({
  selector: 'app-admin-orders',
  imports: [CurrencyPipe, OrderStatusBadge, SlicePipe],
  templateUrl: './admin-orders.html',
  styleUrl: './admin-orders.scss',
})
export class AdminOrders {
  private readonly ordersService = inject(OrdersService);
  private readonly lookup = inject(ProductLookupService);
  private readonly bannerService = inject(BannerService);
  private searchTimer?: ReturnType<typeof setTimeout>;
  private errorBannerId: number | null = null;

  protected readonly paymentLabels = PAYMENT_METHOD_LABELS;
  protected readonly total = orderTotal;

  // What's typed in the box, and what's actually searched (after a short pause in typing).
  protected readonly searchInput = signal('');
  private readonly search = signal('');
  protected readonly pageIndex = signal(0);
  protected readonly expandedId = signal<string | null>(null);

  protected readonly resource = this.ordersService.allOrders(() => ({
    pageIndex: this.pageIndex(),
    pageSize: PAGE_SIZE,
    search: this.search(),
  }));

  private readonly page = computed(() =>
    this.resource.hasValue() ? this.resource.value().orders : undefined,
  );
  protected readonly orders = computed<Order[]>(() => this.page()?.data ?? []);
  protected readonly count = computed(() => this.page()?.count ?? 0);
  protected readonly pageCount = computed(() => Math.max(1, Math.ceil(this.count() / PAGE_SIZE)));

  // Item names for the expanded order only, looked up in the Catalog.
  protected readonly products = rxResource({
    params: () => this.orders().find((o) => o.id === this.expandedId())?.orderItems.map((i) => i.productId),
    stream: ({ params }) => this.lookup.byIds(params),
    defaultValue: new Map(),
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.searchTimer));

    effect(() => {
      const error = this.resource.error();
      if (this.errorBannerId !== null) {
        this.bannerService.dismiss(this.errorBannerId);
        this.errorBannerId = null;
      }
      if (error) {
        this.errorBannerId = this.bannerService.error(
          error instanceof ApiError ? error : `Could not load orders. ${error.message}`,
        );
      }
    });
  }

  protected onSearchInput(value: string): void {
    this.searchInput.set(value);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.applySearch(value), SEARCH_DELAY_MS);
  }

  protected submitSearch(event: Event): void {
    event.preventDefault();
    clearTimeout(this.searchTimer);
    this.applySearch(this.searchInput());
  }

  protected clearSearch(): void {
    clearTimeout(this.searchTimer);
    this.searchInput.set('');
    this.applySearch('');
  }

  protected goToPage(index: number): void {
    this.pageIndex.set(Math.min(this.pageCount() - 1, Math.max(0, index)));
    this.expandedId.set(null);
  }

  protected toggle(order: Order): void {
    this.expandedId.update((id) => (id === order.id ? null : order.id));
  }

  protected productName(productId: string): string {
    if (this.products.isLoading()) return '…';
    const products = this.products.hasValue() ? this.products.value() : undefined;
    return products?.get(productId)?.name ?? 'Product no longer available';
  }

  // A new search starts again from the first page.
  private applySearch(value: string): void {
    this.search.set(value.trim());
    this.pageIndex.set(0);
    this.expandedId.set(null);
  }
}
