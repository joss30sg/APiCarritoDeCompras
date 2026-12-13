import { Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { BehaviorSubject, Observable, firstValueFrom, map, tap } from 'rxjs';
import { Order, OrderStatus, PaymentMethod, PaymentSelection } from '../../shared/models/order.model';
import { CartItem } from '../../shared/models/product.model';
import { environment } from '../../../environments/environment';

// Si ok es false no se cobró nada.
export type PlaceOrderResult =
  | { ok: true; order: Order }
  | {
      ok: false;
      reason: 'PAGO_EN_CURSO' | 'CARRITO_VACIO' | 'PRODUCTOS_YA_COMPRADOS' | 'PAGO_RECHAZADO' | 'SESION_EXPIRADA' | 'ERROR';
      duplicates?: CartItem[];
    };

interface OrderApiDto {
  id: string;
  orderNumber: string;
  items: { productId: number; name: string; unitPrice: number; quantity: number; subtotal: number; imageUrl?: string | null }[];
  subtotal: number;
  tax: number;
  total: number;
  createdAtUtc: string;
  paymentMethod: PaymentMethod;
  cardBrand?: string | null;
  cardLast4?: string | null;
  paymentStatus: 'paid' | 'pending';
  tracking?: {
    status: OrderStatus;
    estimatedDeliveryUtc: string;
    steps: { status: OrderStatus; atUtc: string; completed: boolean }[];
  };
}

interface PendingPayment {
  fingerprint: string;
  idempotencyKey: string;
}

@Injectable({
  providedIn: 'root'
})
export class OrderService {
  static readonly API_URL = `${environment.apiUrl}/orders`;

  private readonly PENDING_PAYMENT_KEY = 'pending_payment';

  // Órdenes del usuario conectado, tal como las guarda el servidor
  private ordersSubject = new BehaviorSubject<Order[]>([]);
  public orders$: Observable<Order[]> = this.ordersSubject.asObservable();

  // Evita que un doble clic envíe dos pagos.
  private paymentInProgress = false;

  constructor(private http: HttpClient) {}

  /** Trae el historial del usuario conectado desde GET /api/v1/orders. */
  loadOrders(): Observable<Order[]> {
    return this.http.get<{ data: OrderApiDto[] }>(OrderService.API_URL).pipe(
      map(response => response.data.map(dto => this.toOrder(dto))),
      tap(orders => this.ordersSubject.next(orders))
    );
  }

  /** Al cerrar sesión: el siguiente usuario no debe ver estas órdenes. */
  clearOrders(): void {
    this.ordersSubject.next([]);
    localStorage.removeItem(this.PENDING_PAYMENT_KEY);
  }

  async placeOrder(cartItems: CartItem[], payment: PaymentSelection): Promise<PlaceOrderResult> {
    if (this.paymentInProgress) {
      return { ok: false, reason: 'PAGO_EN_CURSO' };
    }
    if (cartItems.length === 0) {
      return { ok: false, reason: 'CARRITO_VACIO' };
    }

    this.paymentInProgress = true;
    try {
      // Si ya sabemos que algo está comprado, no hace falta llamar al servidor.
      const knownDuplicates = cartItems.filter(item => this.isProductPurchased(item.product.id));
      if (knownDuplicates.length > 0) {
        return { ok: false, reason: 'PRODUCTOS_YA_COMPRADOS', duplicates: knownDuplicates };
      }

      const idempotencyKey = this.getIdempotencyKeyFor(cartItems, payment);
      const body = {
        items: cartItems.map(item => ({ productId: Number(item.product.id), quantity: item.quantity })),
        payment: {
          method: payment.method,
          cardBrand: payment.method === 'card' ? payment.cardBrand : undefined,
          cardLast4: payment.method === 'card' ? payment.cardLast4 : undefined
        }
      };

      const response = await firstValueFrom(
        this.http.post<{ data: OrderApiDto }>(OrderService.API_URL, body, {
          headers: new HttpHeaders({ 'Idempotency-Key': idempotencyKey })
        })
      );

      const order = this.toOrder(response.data);
      this.addOrder(order);
      localStorage.removeItem(this.PENDING_PAYMENT_KEY);
      return { ok: true, order };
    } catch (error) {
      return this.handlePaymentError(error, cartItems);
    } finally {
      this.paymentInProgress = false;
    }
  }

  isPaymentInProgress(): boolean {
    return this.paymentInProgress;
  }

  /** ¿El usuario conectado ya compró este producto? */
  isProductPurchased(productId: string): boolean {
    return this.ordersSubject.value.some(order => order.items.some(item => item.id === productId));
  }

  // Si el carrito es igual al del último intento fallido se reutiliza la clave,
  // así el servidor reconoce el reintento y no cobra dos veces.
  private getIdempotencyKeyFor(cartItems: CartItem[], payment: PaymentSelection): string {
    const fingerprint = cartItems
      .map(item => `${item.product.id}x${item.quantity}`)
      .sort()
      .join(';') + `|${payment.method}:${payment.cardBrand ?? ''}:${payment.cardLast4 ?? ''}`;

    const pending = this.readPendingPayment();
    if (pending && pending.fingerprint === fingerprint) {
      return pending.idempotencyKey;
    }

    const fresh: PendingPayment = { fingerprint, idempotencyKey: crypto.randomUUID() };
    localStorage.setItem(this.PENDING_PAYMENT_KEY, JSON.stringify(fresh));
    return fresh.idempotencyKey;
  }

  private readPendingPayment(): PendingPayment | null {
    try {
      return JSON.parse(localStorage.getItem(this.PENDING_PAYMENT_KEY) ?? 'null');
    } catch {
      return null;
    }
  }

  private handlePaymentError(error: unknown, cartItems: CartItem[]): PlaceOrderResult {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 409) {
        // Cada error viene como "1: Laptop Dell XPS 13".
        const ids: string[] = (error.error?.errors ?? []).map((e: string) => e.split(':')[0].trim());
        const duplicates = cartItems.filter(item => ids.includes(item.product.id));
        localStorage.removeItem(this.PENDING_PAYMENT_KEY);
        return { ok: false, reason: 'PRODUCTOS_YA_COMPRADOS', duplicates };
      }
      if (error.status === 402) {
        localStorage.removeItem(this.PENDING_PAYMENT_KEY);
        return { ok: false, reason: 'PAGO_RECHAZADO' };
      }
      if (error.status === 401) {
        return { ok: false, reason: 'SESION_EXPIRADA' };
      }
      if (error.status === 400 || error.status === 422) {
        localStorage.removeItem(this.PENDING_PAYMENT_KEY);
      }
      // En errores de red o 5xx la clave se conserva para el reintento.
    }
    console.error('Error durante el pago:', error);
    return { ok: false, reason: 'ERROR' };
  }

  private addOrder(order: Order): void {
    const others = this.ordersSubject.value.filter(o => o.id !== order.id);
    this.ordersSubject.next([order, ...others]);
  }

  private toOrder(dto: OrderApiDto): Order {
    const createdAt = new Date(dto.createdAtUtc);
    const tracking = dto.tracking ?? {
      status: 'confirmed' as const,
      estimatedDeliveryUtc: dto.createdAtUtc,
      steps: [{ status: 'confirmed' as const, atUtc: dto.createdAtUtc, completed: true }]
    };
    return {
      id: dto.id,
      orderNumber: dto.orderNumber,
      userId: '',
      items: dto.items.map(item => ({
        id: String(item.productId),
        name: item.name,
        price: item.unitPrice,
        quantity: item.quantity,
        imageUrl: item.imageUrl ?? '',
        subtotal: item.subtotal
      })),
      subtotal: dto.subtotal,
      tax: dto.tax,
      total: dto.total,
      status: tracking.status,
      steps: tracking.steps.map(step => ({ status: step.status, at: new Date(step.atUtc), completed: step.completed })),
      estimatedDelivery: new Date(tracking.estimatedDeliveryUtc),
      paymentMethod: dto.paymentMethod,
      cardBrand: dto.cardBrand ?? undefined,
      cardLast4: dto.cardLast4 ?? undefined,
      paymentStatus: dto.paymentStatus,
      createdAt,
      orderDate: createdAt.toLocaleDateString('es-PE', {
        year: 'numeric',
        month: 'long',
        day: 'numeric',
        hour: '2-digit',
        minute: '2-digit'
      })
    };
  }
}
