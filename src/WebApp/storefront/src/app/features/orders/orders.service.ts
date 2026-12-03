import { httpResource } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { GetOrdersByCustomerResponse, GetOrdersResponse } from './order.model';

export interface OrderSearch {
  pageIndex: number; // starts at 0
  pageSize: number;
  search: string;
}

const BASE_URL = '/ordering-service/orders';

@Injectable({ providedIn: 'root' })
export class OrdersService {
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
}
