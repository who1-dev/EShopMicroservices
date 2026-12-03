import { Component, computed, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl } from '@angular/forms';
import { startWith, switchMap } from 'rxjs';
import { FormErrorService } from './form-error.service';

// Shows a control's validation message once the user has touched it (or tried to submit).
// Usage: <app-form-error [control]="form.controls.email" label="Email" />
@Component({
  selector: 'app-form-error',
  template: `
    @if (message(); as text) {
      <small role="alert">{{ text }}</small>
    }
  `,
  styles: `
    small {
      color: var(--danger);
      font-size: 0.8rem;
    }
  `,
})
export class FormError {
  private readonly formErrors = inject(FormErrorService);

  readonly control = input.required<AbstractControl>();
  // Used in messages, e.g. "First name is required."
  readonly label = input('This field');

  // Forms aren't signal-based: listen to the control's events (value, status, touched)
  // so the message updates whatever triggers the change, including markAllAsTouched().
  private readonly changes = toSignal(
    toObservable(this.control).pipe(switchMap((c) => c.events.pipe(startWith(null)))),
  );

  protected readonly message = computed(() => {
    this.changes();
    const control = this.control();
    return control.invalid && control.touched
      ? this.formErrors.messageFor(control, this.label())
      : null;
  });
}
