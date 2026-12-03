import { Component, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ApiError } from '@core/http/api-error';
import { BannerService } from '@shared/banner/banner.service';
import { ProductThumb } from '@features/products/product-thumb/product-thumb';
import { PricedBasketItem } from '../cart.model';
import { CartService, MAX_QUANTITY } from '../cart.service';

@Component({
  selector: 'app-cart-page',
  imports: [CurrencyPipe, ProductThumb, RouterLink],
  templateUrl: './cart-page.html',
  styleUrl: './cart-page.scss',
})
export class CartPage {
  protected readonly cart = inject(CartService);
  private readonly bannerService = inject(BannerService);

  protected readonly maxQuantity = MAX_QUANTITY;
  protected readonly loading = signal(true);
  protected readonly loadFailed = signal(false);

  constructor() {
    // Always reload on entry: prices are live, so the total shown here is the one checkout expects.
    this.reload();
  }

  protected async reload(): Promise<void> {
    this.loading.set(true);
    this.loadFailed.set(false);
    try {
      await this.cart.load();
    } catch {
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  protected changeQuantity(item: PricedBasketItem, delta: number): Promise<void> {
    const quantity = Math.min(this.maxQuantity, Math.max(1, item.quantity + delta));
    return this.run(() => this.cart.setQuantity(item.productId, item.color, quantity));
  }

  protected remove(item: PricedBasketItem): Promise<void> {
    return this.run(() => this.cart.remove(item.productId, item.color));
  }

  private async run(change: () => Promise<void>): Promise<void> {
    try {
      await change();
    } catch (error) {
      this.bannerService.error(error instanceof ApiError ? error : 'Could not update your cart.');
    }
  }
}
