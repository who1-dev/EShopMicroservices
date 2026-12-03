import { Injectable } from '@angular/core';
import { AbstractControl, FormGroup, ValidationErrors } from '@angular/forms';
import { ValidationError } from '@core/http/api-error';

type MessageFn = (label: string, error: any) => string;

// One message per validator key. Add new validators here, not in templates.
const MESSAGES: Record<string, MessageFn> = {
  required: (label) => `${label} is required.`,
  email: () => 'Enter a valid email address.',
  minlength: (label, e) => `${label} must be at least ${e.requiredLength} characters.`,
  maxlength: (label, e) => `${label} must be at most ${e.requiredLength} characters.`,
  min: (label, e) => `${label} must be at least ${e.min}.`,
  max: (label, e) => `${label} must be at most ${e.max}.`,
  pattern: (label) => `${label} has an invalid format.`,
  // Set by applyServerErrors: the server's own message, shown as is.
  server: (_label, message: string) => message,
};

// Turns form validation errors (client and server) into the text the user sees.
@Injectable({ providedIn: 'root' })
export class FormErrorService {
  // The message for the control's first error, or null when it's valid.
  messageFor(control: AbstractControl, label: string): string | null {
    return this.message(control.errors, label);
  }

  message(errors: ValidationErrors | null, label: string): string | null {
    if (!errors) return null;
    const [key, value] = Object.entries(errors)[0];
    return (MESSAGES[key] ?? ((l: string) => `${l} is invalid.`))(label, value);
  }

  // Puts the server's validation errors (400 from FluentValidation) on the matching controls.
  // "BasketCheckoutDto.FirstName" → control "firstName". The error clears on the next edit,
  // because the control's validators run again. Returns the messages no control matched.
  applyServerErrors(form: FormGroup, errors: readonly ValidationError[]): string[] {
    const unmatched: string[] = [];
    for (const { propertyName, errorMessage } of errors) {
      const control = form.get(toControlName(propertyName));
      if (control) {
        control.setErrors({ ...control.errors, server: errorMessage });
        control.markAsTouched();
      } else {
        unmatched.push(errorMessage);
      }
    }
    return unmatched;
  }
}

function toControlName(propertyName: string): string {
  const last = propertyName.split('.').pop() ?? propertyName;
  return last.charAt(0).toLowerCase() + last.slice(1);
}
