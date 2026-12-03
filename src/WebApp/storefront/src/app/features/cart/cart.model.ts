// Shapes of the Basket API (/basket-service/basket). Prices are never sent by the client:
// the server stores only product, color and quantity, and prices the basket on every read.

// One line of POST /basket. The same product + color must appear only once.
export interface BasketItemRequest {
  productId: string;
  color: string;
  quantity: number;
}

export interface StoreBasketRequest {
  items: BasketItemRequest[];
}

// One priced line of GET /basket (Basket's PricedBasketItem).
export interface PricedBasketItem {
  productId: string;
  productName: string;
  color: string;
  quantity: number;
  unitPrice: number; // Catalog price
  discount: number; // Discount service amount, per unit
  price: number; // unitPrice - discount
  lineTotal: number; // price * quantity
}

export interface PricedBasket {
  userName: string;
  items: PricedBasketItem[];
  // Still in the stored basket but no longer in the Catalog. Not counted in totalPrice.
  unavailableProductIds: string[];
  totalPrice: number;
}

export interface GetBasketResponse {
  cart: PricedBasket;
}

// Sent as a number; matches BuildingBlocks.Contracts.Enums.PaymentMethod. Never renumber.
export enum PaymentMethod {
  CreditCard = 1,
  DebitCard = 2,
  PayPal = 3,
  CashOnDelivery = 4,
}

export const PAYMENT_METHODS: readonly { value: PaymentMethod; label: string }[] = [
  { value: PaymentMethod.CreditCard, label: 'Credit card' },
  { value: PaymentMethod.DebitCard, label: 'Debit card' },
  { value: PaymentMethod.PayPal, label: 'PayPal' },
  { value: PaymentMethod.CashOnDelivery, label: 'Cash on delivery' },
];

// Body of POST /basket/checkout. No user name, customer id or real total: the server takes
// those from the token and its own pricing. No card data: only the chosen payment method.
export interface BasketCheckout {
  // The total the customer saw. If prices changed since, the server answers 409.
  expectedTotalPrice: number;
  firstName: string;
  lastName: string;
  emailAddress: string;
  addressLine: string;
  country: string;
  state: string;
  zipCode: string;
  paymentMethod: PaymentMethod;
}

export interface CheckoutBasketResponse {
  isSuccess: boolean;
}
