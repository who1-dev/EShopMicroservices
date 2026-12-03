import { Component, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiError } from '@core/http/api-error';
import { BannerService } from '@shared/banner/banner.service';
import { FormError } from '@shared/form-error/form-error';
import { FormErrorService } from '@shared/form-error/form-error.service';
import { ProductThumb } from '@features/products/product-thumb/product-thumb';
import { PAYMENT_METHODS, PaymentMethod } from '@features/cart/cart.model';
import { CartService } from '@features/cart/cart.service';

@Component({
  selector: 'app-checkout',
  imports: [CurrencyPipe, FormError, ProductThumb, ReactiveFormsModule, RouterLink],
  templateUrl: './checkout.html',
  styleUrl: './checkout.scss',
})
export class Checkout {
  protected readonly cart = inject(CartService);
  private readonly bannerService = inject(BannerService);
  private readonly formErrors = inject(FormErrorService);
  private readonly router = inject(Router);

  protected readonly paymentMethods = PAYMENT_METHODS;
  protected readonly loading = signal(true);
  // Set after a 409: the total was refreshed and the customer has to confirm the new amount.
  protected readonly pricesChanged = signal(false);

  // Mirrors the Basket API's validator, so most mistakes are caught before the request.
  protected readonly form = inject(NonNullableFormBuilder).group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    emailAddress: ['', [Validators.required, Validators.email]],
    addressLine: ['', Validators.required],
    country: ['', Validators.required],
    state: ['', Validators.required],
    zipCode: ['', Validators.required],
    paymentMethod: [PaymentMethod.CreditCard, Validators.required],
  });

  constructor() {
    this.refresh();
  }

  protected async placeOrder(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    try {
      const placed = await this.cart.checkout({
        ...this.form.getRawValue(),
        // The total shown on this page. The server re-prices and refuses (409) if it differs.
        expectedTotalPrice: this.cart.total(),
      });

      if (placed) {
        // The order is created asynchronously (RabbitMQ), so it can take a moment to appear.
        this.bannerService.success('Order placed. It will appear in your orders in a few seconds.');
        await this.router.navigate(['/orders']);
      } else {
        this.bannerService.error('Your cart is empty.');
        await this.refresh();
      }
    } catch (error) {
      // 400 with field errors: show them under the fields; only the leftovers go in the banner.
      if (error instanceof ApiError && error.validationErrors.length) {
        const unmatched = this.formErrors.applyServerErrors(this.form, error.validationErrors);
        this.bannerService.error('Please check the highlighted fields.', unmatched);
        return;
      }
      if (error instanceof ApiError && error.status === 409) {
        this.bannerService.error(error);
        this.pricesChanged.set(true);
        await this.refresh();
        return;
      }
      this.bannerService.error(error instanceof ApiError ? error : 'Could not place your order.');
    }
  }

  private async refresh(): Promise<void> {
    this.loading.set(true);
    try {
      await this.cart.load();
    } catch (error) {
      this.bannerService.error(error instanceof ApiError ? error : 'Could not load your cart.');
    } finally {
      this.loading.set(false);
    }
  }
}
