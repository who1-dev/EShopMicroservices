import { HttpClient, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { GetOrdersByCustomerResponse, GetOrdersResponse, Order, OrderStatus } from './order.model';

export interface OrderSearch {
  pageIndex: number; // starts at 0
  pageSize: number;
  search: string;
}

const BASE_URL = '/ordering-service/orders';

@Injectable({ providedIn: 'root' })
export class OrdersService {
  private readonly http = inject(HttpClient);

  // GET /orders/me: the customer comes from the session, never from the URL.
  // Call from an injection context (e.g. a component field initializer).
  myOrders() {
    return httpResource<GetOrdersByCustomerResponse>(() => `${BASE_URL}/me`, {
      defaultValue: { orders: [] },
    });
  }

  // GET /orders?pageIndex=&pageSize=&search= (admin only). Newest first.
  // search matches a full order/customer id, or part of the customer's name or email.
  allOrders(params: () => OrderSearch) {
    return httpResource<GetOrdersResponse>(() => {
      const { pageIndex, pageSize, search } = params();
      return {
        url: BASE_URL,
        params: { pageIndex, pageSize, ...(search ? { search } : {}) },
      };
    });
  }

  // PUT /orders/{id} (admin only). The server takes the whole order but only changes the name,
  // addresses and status: items and payment are fixed once the order is placed.
  async updateStatus(order: Order, status: OrderStatus): Promise<void> {
    await firstValueFrom(
      this.http.put(`${BASE_URL}/${order.id}`, { order: { ...order, status } }),
    );
  }

  // DELETE /orders/{id} (admin only). Removes the order for good: prefer Cancelled.
  async delete(orderId: string): Promise<void> {
    await firstValueFrom(this.http.delete(`${BASE_URL}/${orderId}`));
  }
}
