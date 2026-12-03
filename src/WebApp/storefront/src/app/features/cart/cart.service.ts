import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '@core/http/api-error';
import { ProductLookupService } from '@features/products/product-lookup.service';
import {
  BasketCheckout,
  BasketItemRequest,
  CheckoutBasketResponse,
  GetBasketResponse,
  PricedBasket,
  StoreBasketRequest,
} from './cart.model';

const BASE_URL = '/basket-service/basket';
export const MAX_QUANTITY = 99;

// The cart lives in the Basket service, per logged-in user (the gateway requires a session).
// Every change sends the whole item list, then reloads the basket so the server prices it.
@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly http = inject(HttpClient);
  private readonly lookup = inject(ProductLookupService);

  private readonly _basket = signal<PricedBasket | null>(null);
  private readonly _busy = signal(false);

  readonly basket = this._basket.asReadonly();
  // True while a change is being saved. Pages disable their buttons so changes don't overlap.
  readonly busy = this._busy.asReadonly();
  readonly items = computed(() => this._basket()?.items ?? []);
  readonly unavailableProductIds = computed(() => this._basket()?.unavailableProductIds ?? []);
  readonly count = computed(() => this.items().reduce((sum, item) => sum + item.quantity, 0));
  readonly total = computed(() => this._basket()?.totalPrice ?? 0);

  // Basket items carry no image, so the Catalog is asked for them. The ids are joined into one
  // string, so a quantity change (same products) doesn't trigger another lookup.
  private readonly productIds = computed(() =>
    [...new Set(this.items().map((item) => item.productId))].sort().join(','),
  );
  private readonly catalogProducts = rxResource({
    params: () => this.productIds(),
    stream: ({ params }) => this.lookup.byIds(params ? params.split(',') : []),
    defaultValue: new Map(),
  });

  imageFile(productId: string): string | undefined {
    return this.catalogProducts.hasValue()
      ? this.catalogProducts.value().get(productId)?.imageFile
      : undefined;
  }

  // GET /basket. A 404 means the user has no basket yet, which is just an empty cart.
  async load(): Promise<void> {
    try {
      const response = await firstValueFrom(this.http.get<GetBasketResponse>(BASE_URL));
      this._basket.set(response.cart);
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) {
        this._basket.set(null);
        return;
      }
      throw error;
    }
  }

  // The same product in a different color is a separate line.
  add(productId: string, color: string, quantity = 1): Promise<void> {
    const lines = this.lines();
    const existing = lines.find((line) => isSameLine(line, productId, color));
    return this.save(
      existing
        ? lines.map((line) =>
            line === existing
              ? { ...line, quantity: Math.min(MAX_QUANTITY, line.quantity + quantity) }
              : line,
          )
        : [...lines, { productId, color, quantity }],
    );
  }

  setQuantity(productId: string, color: string, quantity: number): Promise<void> {
    return this.save(
      this.lines().map((line) =>
        isSameLine(line, productId, color) ? { ...line, quantity } : line,
      ),
    );
  }

  remove(productId: string, color: string): Promise<void> {
    return this.save(this.lines().filter((line) => !isSameLine(line, productId, color)));
  }

  // POST /basket/checkout. On success the server has deleted the basket and published the order.
  async checkout(checkout: BasketCheckout): Promise<boolean> {
    this._busy.set(true);
    try {
      const response = await firstValueFrom(
        this.http.post<CheckoutBasketResponse>(`${BASE_URL}/checkout`, {
          basketCheckoutDto: checkout,
        }),
      );
      if (response.isSuccess) this._basket.set(null);
      return response.isSuccess;
    } finally {
      this._busy.set(false);
    }
  }

  // Only the priced items are re-sent, so a save also drops unavailable products.
  private lines(): BasketItemRequest[] {
    return this.items().map(({ productId, color, quantity }) => ({ productId, color, quantity }));
  }

  // The Basket API rejects an empty item list, so removing the last line deletes the basket.
  private async save(items: BasketItemRequest[]): Promise<void> {
    this._busy.set(true);
    try {
      if (items.length === 0) {
        await firstValueFrom(this.http.delete(BASE_URL));
      } else {
        await firstValueFrom(this.http.post(BASE_URL, { items } satisfies StoreBasketRequest));
      }
      await this.load();
    } finally {
      this._busy.set(false);
    }
  }
}

function isSameLine(line: BasketItemRequest, productId: string, color: string): boolean {
  return line.productId === productId && line.color === color;
}
