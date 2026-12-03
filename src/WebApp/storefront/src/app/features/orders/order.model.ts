import { PaymentMethod } from '@features/cart/cart.model';

// Shapes of the Ordering API (/ordering-service/orders). Enums arrive as numbers.

// Matches Ordering.Domain.Enums.OrderStatus.
export enum OrderStatus {
  Draft = 1,
  Pending = 2,
  Completed = 3,
  Cancelled = 4,
}

export const ORDER_STATUS_LABELS: Record<OrderStatus, string> = {
  [OrderStatus.Draft]: 'Draft',
  [OrderStatus.Pending]: 'Pending',
  [OrderStatus.Completed]: 'Completed',
  [OrderStatus.Cancelled]: 'Cancelled',
};

export const PAYMENT_METHOD_LABELS: Record<PaymentMethod, string> = {
  [PaymentMethod.CreditCard]: 'Credit card',
  [PaymentMethod.DebitCard]: 'Debit card',
  [PaymentMethod.PayPal]: 'PayPal',
  [PaymentMethod.CashOnDelivery]: 'Cash on delivery',
};

export interface Address {
  firstName: string;
  lastName: string;
  emailAddress: string;
  addressLine: string;
  country: string;
  state: string;
  zipCode: string;
}

// No product name or color: Ordering stores only the id, quantity and the price paid per unit.
export interface OrderItem {
  orderId: string;
  productId: string;
  quantity: number;
  price: number;
}

export interface Order {
  id: string;
  customerId: string;
  orderName: string;
  shippingAddress: Address;
  billingAddress: Address;
  // Reference is the simulated payment provider's id (SIM-...), set by the server.
  payment: { paymentMethod: PaymentMethod; reference: string | null };
  status: OrderStatus;
  orderItems: OrderItem[];
}

// GET /orders/me
export interface GetOrdersByCustomerResponse {
  orders: Order[];
}

// BuildingBlocks' PaginatedResult. pageIndex starts at 0.
export interface PaginatedResult<T> {
  pageIndex: number;
  pageSize: number;
  count: number;
  data: T[];
}

// GET /orders?pageIndex=&pageSize= (admin)
export interface GetOrdersResponse {
  orders: PaginatedResult<Order>;
}

export function orderTotal(order: Order): number {
  return order.orderItems.reduce((sum, item) => sum + item.price * item.quantity, 0);
}
