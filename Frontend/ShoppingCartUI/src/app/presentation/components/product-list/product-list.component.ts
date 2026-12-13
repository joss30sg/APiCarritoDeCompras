import { ChangeDetectorRef, Component, OnInit } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { ProductService } from '../../../application/services/product.service';
import { CartService } from '../../../application/services/cart.service';
import { OrderService } from '../../../application/services/order.service';
import { Product } from '../../../shared/models/product.model';

@Component({
  selector: 'app-product-list',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './product-list.component.html',
  styleUrls: ['./product-list.component.scss']
})
export class ProductListComponent implements OnInit {
  products: Product[] = [];
  categories: string[] = [];
  selectedCategory = '';
  searchTerm = '';
  sortBy: 'relevance' | 'price-asc' | 'price-desc' | 'name' = 'relevance';
  loading = true;
  loadError = false;
  selectedProduct: Product | null = null;
  selectedQuantity: number = 1;
  showModal: boolean = false;
  quantityError = '';

  constructor(
    private productService: ProductService,
    private cartService: CartService,
    private orderService: OrderService,
    private cdr: ChangeDetectorRef
  ) {}

  isPurchased(product: Product): boolean {
    return this.orderService.isProductPurchased(product.id);
  }

  ngOnInit(): void {
    this.loadProducts();
    // Historial del usuario: marca "Ya comprado" en el catálogo
    this.orderService.loadOrders().subscribe({ next: () => this.cdr.markForCheck(), error: () => {} });
  }

  loadProducts(): void {
    this.loading = true;
    this.loadError = false;
    this.productService.loadProducts().subscribe({
      next: products => {
        this.products = products;
        this.categories = [...new Set(products.map(p => p.category).filter((c): c is string => !!c))].sort();
        this.loading = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.loading = false;
        this.loadError = true;
        this.cdr.markForCheck();
      }
    });
  }

  get visibleProducts(): Product[] {
    // Sin tildes ni mayúsculas: "camara" encuentra "Cámaras"
    const normalize = (text: string) => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
    const term = normalize(this.searchTerm.trim());

    const filtered = this.products.filter(p =>
      (!this.selectedCategory || p.category === this.selectedCategory) &&
      (!term || normalize(`${p.name} ${p.description} ${p.category ?? ''}`).includes(term))
    );

    switch (this.sortBy) {
      case 'price-asc': return [...filtered].sort((a, b) => a.price - b.price);
      case 'price-desc': return [...filtered].sort((a, b) => b.price - a.price);
      case 'name': return [...filtered].sort((a, b) => a.name.localeCompare(b.name, 'es'));
      default: return filtered;
    }
  }

  clearFilters(): void {
    this.searchTerm = '';
    this.selectedCategory = '';
    this.sortBy = 'relevance';
  }

  selectCategory(category: string): void {
    this.selectedCategory = category;
  }

  openProductModal(product: Product): void {
    if (product.quantity <= 0 || this.isPurchased(product)) {
      return;
    }
    this.quantityError = '';
    this.selectedProduct = product;
    this.selectedQuantity = 1;
    this.showModal = true;
  }

  closeModal(): void {
    this.showModal = false;
    this.selectedProduct = null;
    this.selectedQuantity = 1;
  }

  // Subtotal del modal: solo si la cantidad escrita es válida
  get modalSubtotal(): number | null {
    const product = this.selectedProduct;
    const quantity = Number(this.selectedQuantity);
    if (!product || !Number.isInteger(quantity) || quantity < 1 || quantity > product.quantity) {
      return null;
    }
    return product.price * quantity;
  }

  addToCart(): void {
    const product = this.selectedProduct;
    if (!product || this.isPurchased(product)) {
      return;
    }

    // El campo admite texto libre: se valida aquí aunque el botón + / − ya limite
    const quantity = Number(this.selectedQuantity);
    if (product.quantity <= 0) {
      this.quantityError = 'Este producto está agotado.';
      return;
    }
    if (!Number.isInteger(quantity) || quantity < 1 || quantity > product.quantity) {
      this.quantityError = `Elige una cantidad entre 1 y ${product.quantity}.`;
      return;
    }

    if (!this.cartService.addToCart(product, quantity)) {
      this.quantityError = 'Ya tienes en el carrito todas las unidades disponibles de este producto.';
      return;
    }
    this.closeModal();
  }

  increaseQuantity(): void {
    if (this.selectedProduct && this.selectedQuantity < this.selectedProduct.quantity) {
      this.selectedQuantity++;
    }
  }

  decreaseQuantity(): void {
    if (this.selectedQuantity > 1) {
      this.selectedQuantity--;
    }
  }
}
