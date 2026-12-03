import { TestBed } from '@angular/core/testing';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { FormErrorService } from './form-error.service';

describe('FormErrorService', () => {
  let service: FormErrorService;

  beforeEach(() => {
    service = TestBed.inject(FormErrorService);
  });

  it('builds a message from the first error', () => {
    const control = new FormControl('', [Validators.required, Validators.email]);
    expect(service.messageFor(control, 'Email')).toBe('Email is required.');

    control.setValue('not-an-email');
    expect(service.messageFor(control, 'Email')).toBe('Enter a valid email address.');

    control.setValue('a@example.com');
    expect(service.messageFor(control, 'Email')).toBeNull();
  });

  it('puts server errors on matching controls and returns the rest', () => {
    const form = new FormGroup({ firstName: new FormControl('x') });

    const unmatched = service.applyServerErrors(form, [
      { propertyName: 'BasketCheckoutDto.FirstName', errorMessage: 'FirstName is required' },
      { propertyName: 'BasketCheckoutDto.ExpectedTotalPrice', errorMessage: "Can't be negative" },
    ]);

    const firstName = form.controls.firstName;
    expect(firstName.touched).toBe(true);
    expect(service.messageFor(firstName, 'First name')).toBe('FirstName is required');
    expect(unmatched).toEqual(["Can't be negative"]);

    // Editing the field runs the validators again, which clears the server error.
    firstName.setValue('Jane');
    expect(firstName.errors).toBeNull();
  });
});
