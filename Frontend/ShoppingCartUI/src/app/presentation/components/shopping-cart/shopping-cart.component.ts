import { ChangeDetectorRef, Component, ElementRef, OnInit, OnDestroy, ViewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { ProductService } from '../../../application/services/product.service';
import { CartService } from '../../../application/services/cart.service';
import { OrderService } from '../../../application/services/order.service';
import { CartItem } from '../../../shared/models/product.model';
import { Order, PaymentSelection } from '../../../shared/models/order.model';
import { PaymentFormComponent } from '../payment-form/payment-form.component';
import { paymentLabel } from '../../../shared/utils/payment.utils';
import { friendlyTime } from '../../../shared/utils/tracking.utils';

interface RemovedItem {
  item: CartItem;
  index: number;
}

@Component({
  selector: 'app-shopping-cart',
  standalone: true,
  imports: [PaymentFormComponent],
  templateUrl: './shopping-cart.component.html',
  styleUrls: ['./shopping-cart.component.scss']
})
export class ShoppingCartComponent implements OnInit, OnDestroy {
  cartItems: CartItem[] = [];
  subtotal = 0;
  taxAmount = 0;
  totalPrice = 0;

  isProcessing = false;

  purchasedItems: CartItem[] = [];
  outOfStockItems: CartItem[] = [];

  errorMessage = '';

  lastRemoved: RemovedItem | null = null;

  showClearConfirm = false;

  // Forma de pago lista para enviar (null si falta completar la tarjeta)
  payment: PaymentSelection | null = null;
  @ViewChild(PaymentFormComponent) paymentForm?: PaymentFormComponent;
  @ViewChild(PaymentFormComponent, { read: ElementRef }) paymentFormEl?: ElementRef<HTMLElement>;
  showOrderConfirmation = false;
  lastOrder: Order | null = null;

  private undoTimer?: ReturnType<typeof setTimeout>;
  private destroy$ = new Subject<void>();

  constructor(
    private productService: ProductService,
    private cartService: CartService,
    private orderService: OrderService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.cartService.cart$
      .pipe(takeUntil(this.destroy$))
      .subscribe(items => {
        this.cartItems = items;
        this.updatePrices();
        this.purchasedItems = items.filter(item => this.isPurchased(item));
        this.outOfStockItems = items.filter(item => item.product.quantity <= 0);
        this.cdr.markForCheck();
      });

    // Trae precio y stock actuales: si algo se agotó desde que se agregó, se marca
    this.productService.loadProducts().pipe(takeUntil(this.destroy$)).subscribe({ error: () => {} });

    // Historial del usuario conectado para detectar productos ya comprados
    this.orderService.loadOrders().pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.purchasedItems = this.cartItems.filter(item => this.isPurchased(item));
        this.cdr.markForCheck();
      },
      error: () => {}
    });
  }

  ngOnDestroy(): void {
    clearTimeout(this.undoTimer);
    this.destroy$.next();
    this.destroy$.complete();
  }

  private updatePrices(): void {
    this.subtotal = this.cartService.getTotalPrice();
    this.taxAmount = this.subtotal * 0.10; // 10% de impuesto
    this.totalPrice = this.subtotal + this.taxAmount;
  }

  onPaymentChange(payment: PaymentSelection | null): void {
    this.payment = payment;
    if (payment) this.errorMessage = '';
  }

  readonly paymentLabel = paymentLabel;
  readonly friendlyTime = friendlyTime;

  get itemCount(): number {
    return this.cartItems.reduce((sum, item) => sum + item.quantity, 0);
  }

  getItemSubtotal(item: CartItem): number {
    return item.product.price * item.quantity;
  }

  isPurchased(item: CartItem): boolean {
    return this.orderService.isProductPurchased(item.product.id);
  }

  get canCheckout(): boolean {
    return this.cartItems.length > 0 && this.purchasedItems.length === 0 && this.outOfStockItems.length === 0 && !this.isProcessing;
  }

  increaseQuantity(item: CartItem): void {
    this.cartService.updateQuantity(item.product.id, item.quantity + 1);
  }

  decreaseQuantity(item: CartItem): void {
    if (item.quantity > 1) {
      this.cartService.updateQuantity(item.product.id, item.quantity - 1);
    }
  }

  removeFromCart(item: CartItem): void {
    const index = this.cartItems.findIndex(i => i.product.id === item.product.id);
    this.cartService.removeFromCart(item.product.id);

    this.lastRemoved = { item, index };
    clearTimeout(this.undoTimer);
    this.undoTimer = setTimeout(() => {
      this.lastRemoved = null;
      this.cdr.markForCheck();
    }, 5000);
  }

  undoRemove(): void {
    if (this.lastRemoved) {
      this.cartService.restoreItem(this.lastRemoved.item, this.lastRemoved.index);
      this.lastRemoved = null;
      clearTimeout(this.undoTimer);
    }
  }

  isOutOfStock(item: CartItem): boolean {
    return item.product.quantity <= 0;
  }

  removeOutOfStockItems(): void {
    this.outOfStockItems.forEach(item => this.cartService.removeFromCart(item.product.id));
  }

  removePurchasedItems(): void {
    this.purchasedItems.forEach(item => this.cartService.removeFromCart(item.product.id));
  }

  askClearCart(): void {
    this.showClearConfirm = true;
  }

  confirmClearCart(): void {
    this.cartService.clearCart();
    this.showClearConfirm = false;
  }

  cancelClearCart(): void {
    this.showClearConfirm = false;
  }

  async checkout(): Promise<void> {
    if (this.isProcessing) {
      return;
    }

    this.errorMessage = '';
    if (!this.payment) {
      this.paymentForm?.showErrors();
      this.errorMessage = 'Completa los datos de tu tarjeta o elige otra forma de pago.';
      this.paymentFormEl?.nativeElement.scrollIntoView({ behavior: 'smooth', block: 'center' });
      return;
    }
    this.isProcessing = true;

    const result = await this.orderService.placeOrder(this.cartItems, this.payment);

    this.isProcessing = false;
    this.cdr.markForCheck();

    if (result.ok) {
      this.lastOrder = result.order;
      this.showOrderConfirmation = true;
      this.cartService.clearCart();
      this.paymentForm?.reset();
      return;
    }

    switch (result.reason) {
      case 'PRODUCTOS_YA_COMPRADOS':
        this.purchasedItems = result.duplicates ?? [];
        this.errorMessage = 'Algunos productos ya los compraste antes. Quítalos para continuar.';
        break;
      case 'PAGO_EN_CURSO':
        this.errorMessage = 'Ya hay un pago en proceso. Espera a que termine.';
        break;
      case 'CARRITO_VACIO':
        this.errorMessage = 'Tu carrito está vacío.';
        break;
      case 'PAGO_RECHAZADO':
        this.errorMessage = 'Tu tarjeta fue rechazada. No se hizo ningún cobro; prueba con otra tarjeta u otra forma de pago.';
        break;
      case 'SESION_EXPIRADA':
        this.errorMessage = 'Tu sesión expiró. Vuelve a iniciar sesión para pagar.';
        break;
      default:
        this.errorMessage = 'No se pudo completar el pago. Puedes reintentar con seguridad: no se cobrará dos veces.';
    }
  }

  closeOrderConfirmation(): void {
    this.showOrderConfirmation = false;
    this.lastOrder = null;
    this.continueShopping();
  }

  viewOrderHistory(): void {
    this.router.navigate(['/order-history']);
  }

  continueShopping(): void {
    this.router.navigate(['/']);
  }
}
