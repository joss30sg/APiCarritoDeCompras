import { Injectable } from '@angular/core';
import { BehaviorSubject, Observable } from 'rxjs';
import { CartItem, Product } from '../../shared/models/product.model';
import { ProductService } from './product.service';

/**
 * Carrito de compras. Se guarda en el navegador para que no se pierda al recargar
 * y se actualiza solo cuando el catálogo trae precios o stock nuevos.
 */
@Injectable({
  providedIn: 'root'
})
export class CartService {
  private readonly CART_KEY = 'shopping_cart_items';
  private cartSubject = new BehaviorSubject<CartItem[]>(this.readStoredCart());
  public cart$: Observable<CartItem[]> = this.cartSubject.asObservable();

  constructor(productService: ProductService) {
    this.cartSubject.subscribe(items => {
      try {
        localStorage.setItem(this.CART_KEY, JSON.stringify(items));
      } catch {
        // sin almacenamiento disponible: el carrito vive solo en memoria
      }
    });

    // Cada vez que el catálogo se recarga, el carrito toma el precio y el stock actuales
    productService.products$.subscribe(products => this.syncWithCatalog(products));
  }

  getCart(): CartItem[] {
    return this.cartSubject.value;
  }

  /**
   * Agrega un producto. Devuelve false, sin cambiar nada, si no hay stock
   * o si la cantidad no es válida (menor a 1 o mayor a lo disponible).
   */
  addToCart(product: Product, quantity: number = 1): boolean {
    const existingItem = this.cartSubject.value.find(item => item.product.id === product.id);
    const enCarrito = existingItem?.quantity ?? 0;

    if (product.quantity <= 0 || !Number.isInteger(quantity) || quantity < 1 || enCarrito + quantity > product.quantity) {
      return false;
    }

    if (existingItem) {
      this.updateQuantity(product.id, enCarrito + quantity);
    } else {
      this.cartSubject.next([...this.cartSubject.value, { product, quantity }]);
    }
    return true;
  }

  removeFromCart(productId: string): void {
    this.cartSubject.next(this.cartSubject.value.filter(item => item.product.id !== productId));
  }

  updateQuantity(productId: string, quantity: number): void {
    const item = this.cartSubject.value.find(item => item.product.id === productId);
    if (!item) {
      return;
    }
    if (quantity <= 0) {
      this.removeFromCart(productId);
      return;
    }
    if (item.product.quantity <= 0) {
      return; // agotado: solo se puede quitar
    }

    const safeQuantity = Math.min(quantity, item.product.quantity);
    this.cartSubject.next(
      this.cartSubject.value.map(i => (i.product.id === productId ? { ...i, quantity: safeQuantity } : i))
    );
  }

  // Para "Deshacer": vuelve a ponerlo en la misma posición.
  restoreItem(item: CartItem, index: number): void {
    const cart = this.cartSubject.value.filter(i => i.product.id !== item.product.id);
    cart.splice(Math.min(index, cart.length), 0, item);
    this.cartSubject.next(cart);
  }

  clearCart(): void {
    this.cartSubject.next([]);
  }

  getTotalPrice(): number {
    return this.cartSubject.value.reduce((total, item) => total + item.product.price * item.quantity, 0);
  }

  // Un producto que se agotó se queda en el carrito marcado como agotado (no se borra sin avisar).
  private syncWithCatalog(products: Product[]): void {
    if (products.length === 0) return;
    const byId = new Map(products.map(p => [p.id, p]));
    const synced = this.cartSubject.value.map(item => {
      const fresh = byId.get(item.product.id);
      if (!fresh) return item;
      const quantity = fresh.quantity > 0 ? Math.min(item.quantity, fresh.quantity) : item.quantity;
      return { product: fresh, quantity };
    });
    this.cartSubject.next(synced);
  }

  private readStoredCart(): CartItem[] {
    try {
      const items = JSON.parse(localStorage.getItem(this.CART_KEY) ?? '[]');
      return Array.isArray(items) ? items.filter(i => i?.product?.id && i.quantity > 0) : [];
    } catch {
      return [];
    }
  }
}
