import { Component, input, signal } from '@angular/core';
import { ProductImagePipe } from '../product-image.pipe';

// Small square product image for lists (cart, checkout). Falls back to the name's first letter
// while the image is unknown or when it fails to load.
@Component({
  selector: 'app-product-thumb',
  imports: [ProductImagePipe],
  host: { class: 'media-tile' },
  template: `
    @if (imageFile() && !broken()) {
      <img [src]="imageFile() | productImage" alt="" loading="lazy" (error)="broken.set(true)" />
    } @else {
      <span class="media-tile__placeholder">{{ name().charAt(0) }}</span>
    }
  `,
  styles: `
    :host {
      width: var(--thumb-size, 4.5rem);
      aspect-ratio: 1;
      flex-shrink: 0;
      border-radius: var(--radius-sm);
    }

    img {
      width: 100%;
      height: 100%;
      padding: 10%;
    }

    .media-tile__placeholder {
      font-size: calc(var(--thumb-size, 4.5rem) / 2);
    }
  `,
})
export class ProductThumb {
  readonly imageFile = input<string | undefined>();
  readonly name = input('');

  protected readonly broken = signal(false);
}
