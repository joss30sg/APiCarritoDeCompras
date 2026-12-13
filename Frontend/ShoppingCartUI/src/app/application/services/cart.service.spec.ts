import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProductService } from './product.service';
import { CartService } from './cart.service';
import { Product } from '../../shared/models/product.model';
import { environment } from '../../../environments/environment';

describe('CartService (carrito y stock)', () => {
  let service: CartService;
  let catalog: ProductService;
  let http: HttpTestingController;

  const producto = (id: string, stock: number): Product => ({ id, name: 'Producto ' + id, description: '', price: 10, quantity: stock });
  const cantidadEnCarrito = (id: string) => service.getCart().find(i => i.product.id === id)?.quantity ?? 0;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [CartService, ProductService, provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(CartService);
    catalog = TestBed.inject(ProductService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  it('no agrega un producto con stock 0', () => {
    const agregado = service.addToCart(producto('1', 0), 1);

    expect(agregado).toBe(false);
    expect(service.getCart()).toEqual([]);
  });

  it('no agrega cantidades inválidas', () => {
    const p = producto('1', 5);

    expect(service.addToCart(p, 0)).toBe(false);
    expect(service.addToCart(p, -2)).toBe(false);
    expect(service.addToCart(p, 1.5)).toBe(false);
    expect(service.addToCart(p, 6)).toBe(false);
    expect(service.getCart()).toEqual([]);
  });

  it('no deja superar el stock sumando lo que ya está en el carrito', () => {
    const p = producto('1', 3);
    expect(service.addToCart(p, 2)).toBe(true);

    expect(service.addToCart(p, 2)).toBe(false);
    expect(cantidadEnCarrito('1')).toBe(2);
    expect(service.addToCart(p, 1)).toBe(true);
    expect(cantidadEnCarrito('1')).toBe(3);
  });

  it('un producto que se agota se marca en el carrito y no se puede aumentar', () => {
    service.addToCart(producto('1', 4), 2);

    catalog.loadProducts().subscribe();
    http.expectOne(`${environment.apiUrl}/products`).flush({
      data: [{ id: 1, name: 'Producto 1', description: '', category: 'X', price: 10, stock: 0 }]
    });

    expect(service.getCart()[0].product.quantity).toBe(0);
    service.updateQuantity('1', 3);
    expect(cantidadEnCarrito('1')).toBe(2);
  });

  it('si baja el stock, la cantidad del carrito se ajusta al nuevo máximo', () => {
    service.addToCart(producto('1', 10), 5);

    catalog.loadProducts().subscribe();
    http.expectOne(`${environment.apiUrl}/products`).flush({
      data: [{ id: 1, name: 'Producto 1', description: '', category: 'X', price: 10, stock: 2 }]
    });

    expect(cantidadEnCarrito('1')).toBe(2);
  });
});
