import { Component, computed, input } from '@angular/core';
import { ORDER_STATUS_LABELS, OrderStatus } from '../order.model';

// Colored order status label, shared by the customer's and the admin's order lists.
@Component({
  selector: 'app-order-status-badge',
  host: { '[attr.data-status]': 'status()' },
  template: `{{ label() }}`,
  styles: `
    :host {
      display: inline-block;
      padding: 0.3rem 0.75rem;
      border: 1px solid var(--border-strong);
      border-radius: var(--radius-sm);
      background: var(--surface);
      color: var(--text-soft);
      font-size: 0.7rem;
      font-weight: 600;
      letter-spacing: 0.12em;
      text-transform: uppercase;
      white-space: nowrap;
    }

    :host([data-status='2']) {
      border-color: var(--gold);
      background: var(--gold-soft);
    }

    :host([data-status='3']) {
      border-color: var(--success);
      background: var(--success-soft);
      color: var(--success);
    }

    :host([data-status='4']) {
      border-color: var(--danger);
      background: var(--danger-soft);
      color: var(--danger);
    }
  `,
})
export class OrderStatusBadge {
  readonly status = input.required<OrderStatus>();

  protected readonly label = computed(() => ORDER_STATUS_LABELS[this.status()] ?? 'Unknown');
}
