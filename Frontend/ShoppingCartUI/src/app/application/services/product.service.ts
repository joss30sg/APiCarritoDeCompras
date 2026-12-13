import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, Observable, map, tap } from 'rxjs';
import { Product } from '../../shared/models/product.model';
import { environment } from '../../../environments/environment';

interface ProductApiDto {
  id: number;
  name: string;
  description: string;
  category: string;
  price: number;
  stock: number;
  imageUrl?: string | null;
}

/**
 * Catálogo de productos. Viene de GET /api/v1/products, así precios y stock
 * son los mismos que valida el servidor. El carrito vive en CartService.
 */
@Injectable({
  providedIn: 'root'
})
export class ProductService {
  private productsSubject = new BehaviorSubject<Product[]>([]);
  public products$: Observable<Product[]> = this.productsSubject.asObservable();

  constructor(private http: HttpClient) {}

  loadProducts(): Observable<Product[]> {
    return this.http.get<{ data: ProductApiDto[] }>(`${environment.apiUrl}/products`).pipe(
      map(response => response.data.map(p => ({
        id: String(p.id),
        name: p.name,
        description: p.description,
        category: p.category,
        price: p.price,
        quantity: p.stock,
        imageUrl: p.imageUrl ?? undefined
      }))),
      tap(products => this.productsSubject.next(products))
    );
  }

  getProductById(id: string): Product | undefined {
    return this.productsSubject.value.find(p => p.id === id);
  }
}
