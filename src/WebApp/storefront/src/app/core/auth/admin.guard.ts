import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

// Admin pages: anonymous visitors log in first; logged-in non-admins go back to the shop.
// Display only: the Ordering and Catalog services still check the admin role on every call.
export const adminGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  if (!auth.isAuthenticated()) {
    auth.login(state.url);
    return false;
  }
  return auth.isAdmin() || inject(Router).parseUrl('/');
};
