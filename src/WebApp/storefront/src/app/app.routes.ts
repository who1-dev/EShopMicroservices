import { Routes } from '@angular/router';
import { adminGuard } from '@core/auth/admin.guard';
import { authGuard } from '@core/auth/auth.guard';

const productList = () =>
  import('@features/products/product-list/product-list').then((m) => m.ProductList);
const placeholder = () => import('@shared/placeholder/placeholder').then((m) => m.Placeholder);

const productDetail = () =>
  import('@features/products/product-detail/product-detail').then((m) => m.ProductDetail);
const cartPage = () => import('@features/cart/cart-page/cart-page').then((m) => m.CartPage);
const checkout = () => import('@features/checkout/checkout').then((m) => m.Checkout);
const adminOrders = () =>
  import('@features/admin/admin-orders/admin-orders').then((m) => m.AdminOrders);
const myOrders = () => import('@features/orders/my-orders/my-orders').then((m) => m.MyOrders);


export const routes: Routes = [
  { path: '', loadComponent: productList },
  { path: 'products', loadComponent: productList },
  { path: 'products/:id', loadComponent: productDetail },
  // The cart is stored by the Basket service, which needs a session.
  { path: 'cart', loadComponent: cartPage, canActivate: [authGuard] },
  { path: 'checkout', loadComponent: checkout, canActivate: [authGuard] },
  { path: 'orders', loadComponent: myOrders, canActivate: [authGuard] },
  { path: 'admin/orders', loadComponent: adminOrders, canActivate: [adminGuard] },
  { path: 'contact', loadComponent: placeholder, data: { title: 'Contact' } },
  { path: '**', redirectTo: '' },
];
