import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

// Shape returned by the gateway's GET /bff/user. The browser never sees a token.
export interface BffUser {
  id: string;
  name: string;
  roles: string[];
  logoutUrl: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  readonly user = signal<BffUser | null>(null);
  readonly isAuthenticated = computed(() => this.user() !== null);
  // Display only: the gateway route policies and the services enforce the real rules.
  readonly isAdmin = computed(() => this.user()?.roles.includes('admin') ?? false);

  // Called once at startup. 401 just means "not logged in".
  async load(): Promise<void> {
    try {
      this.user.set(await firstValueFrom(this.http.get<BffUser>('/bff/user')));
    } catch {
      this.user.set(null);
    }
  }

  // Full-page navigations: the browser has to visit Keycloak's pages.
  login(returnUrl: string = window.location.pathname): void {
    window.location.href = `/bff/login?returnUrl=${encodeURIComponent(returnUrl)}`;
  }

  logout(): void {
    const url = this.user()?.logoutUrl;
    if (url) window.location.href = url;
  }
}
