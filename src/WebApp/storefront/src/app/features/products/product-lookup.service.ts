import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, forkJoin, map, of, shareReplay } from 'rxjs';
import { GetProductByIdResponse, Product } from './product.model';

// Looks up Catalog products by id, for pages whose data holds only product ids
// (basket images, order item names). Each id is fetched once per session.
@Injectable({ providedIn: 'root' })
export class ProductLookupService {
  private readonly http = inject(HttpClient);
  private readonly cache = new Map<string, Observable<Product | undefined>>();

  // Products missing from the Catalog (e.g. deleted) are left out of the map.
  byIds(ids: readonly string[]): Observable<Map<string, Product>> {
    const unique = [...new Set(ids)];
    if (unique.length === 0) return of(new Map());

    return forkJoin(unique.map((id) => this.byId(id))).pipe(
      map((products) => new Map(products.filter((p) => !!p).map((p) => [p.id, p]))),
    );
  }

  private byId(id: string): Observable<Product | undefined> {
    let product = this.cache.get(id);
    if (!product) {
      product = this.http.get<GetProductByIdResponse>(`/catalog-service/products/${id}`).pipe(
        map((r) => r.product),
        catchError(() => of(undefined)),
        shareReplay(1),
      );
      this.cache.set(id, product);
    }
    return product;
  }
}
