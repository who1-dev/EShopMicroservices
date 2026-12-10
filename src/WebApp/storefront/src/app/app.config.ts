import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { apiErrorInterceptor } from '@core/http/api-error.interceptor';
import { csrfInterceptor } from '@core/http/csrf.interceptor';
import { AuthService } from '@core/auth/auth.service';
import { CartService } from '@features/cart/cart.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withFetch(), withInterceptors([csrfInterceptor, apiErrorInterceptor])),
    // Know who the user is before the first route renders (guards depend on it).
    // The cart badge loads in the background: startup doesn't wait for the Basket service.
    provideAppInitializer(async () => {
      const auth = inject(AuthService);
      const cart = inject(CartService);
      await auth.load();
      if (auth.isAuthenticated()) cart.load().catch(() => undefined);
    }),
  ],
};
