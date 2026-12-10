import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService } from '@core/auth/auth.service';
import { CartService } from '@features/cart/cart.service';

interface NavLink {
  label: string;
  path: string;
  exact: boolean;
  // A dropdown: the item opens these links instead of navigating itself.
  children?: { label: string; path: string }[];
}

@Component({
  selector: 'app-navbar',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './navbar.html',
  styleUrl: './navbar.scss',
})
export class Navbar {
  private readonly router = inject(Router);
  protected readonly cart = inject(CartService);
  protected readonly auth = inject(AuthService);

  // Admins get an Orders dropdown with "All orders" (every customer's); everyone else a plain
  // "My orders" link. Display only: Ordering checks the admin role on every call.
  protected readonly links = computed<NavLink[]>(() => [
    { label: 'Home', path: '/', exact: true },
    { label: 'Products', path: '/products', exact: false },
    { label: 'Cart', path: '/cart', exact: false },
    this.auth.isAdmin()
      ? {
          label: 'Orders',
          path: '/orders',
          exact: false,
          children: [
            { label: 'My orders', path: '/orders' },
            { label: 'All orders', path: '/admin/orders' },
          ],
        }
      : { label: 'My orders', path: '/orders', exact: false },
    { label: 'Contact', path: '/contact', exact: false },
  ]);

  // Path of the open dropdown (opened by click or keyboard; hover is CSS only).
  protected readonly openDropdown = signal<string | null>(null);

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: this.router.url },
  );

  // A dropdown is highlighted when the current page is one of its links.
  protected isDropdownActive(link: NavLink): boolean {
    const path = this.url().split(/[?#]/)[0];
    return !!link.children?.some((c) => path === c.path || path.startsWith(c.path + '/'));
  }

  protected toggleDropdown(path: string): void {
    this.openDropdown.update((open) => (open === path ? null : path));
  }

  // Close when focus leaves the dropdown (Tab past it, or a click elsewhere).
  protected onDropdownFocusOut(event: FocusEvent): void {
    const item = event.currentTarget as HTMLElement;
    if (!item.contains(event.relatedTarget as Node | null)) this.openDropdown.set(null);
  }

  protected readonly menuOpen = signal(false);

  protected toggleMenu(): void {
    this.menuOpen.update((open) => !open);
  }

  protected closeMenu(): void {
    this.menuOpen.set(false);
    this.openDropdown.set(null);
  }

  protected search(event: Event, term: string): void {
    event.preventDefault();
    const q = term.trim();
    this.router.navigate(['/products'], { queryParams: { q: q || null } });
    this.closeMenu();
  }
}
