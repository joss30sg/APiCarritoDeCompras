import { ChangeDetectorRef, Component, OnDestroy, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { EMPTY, Subject, interval } from 'rxjs';
import { catchError, filter, switchMap, takeUntil } from 'rxjs/operators';
import { OrderService } from '../../../application/services/order.service';
import { Order } from '../../../shared/models/order.model';
import { paymentLabel } from '../../../shared/utils/payment.utils';
import { STATUS_LABELS, friendlyTime, trackingSummary } from '../../../shared/utils/tracking.utils';

// Cada cuánto se consulta el estado mientras haya pedidos sin entregar.
export const TRACKING_REFRESH_MS = 15_000;

@Component({
  selector: 'app-order-history',
  standalone: true,
  imports: [],
  templateUrl: './order-history.component.html',
  styleUrls: ['./order-history.component.scss']
})
export class OrderHistoryComponent implements OnInit, OnDestroy {
  orders: Order[] = [];
  loading = true;
  loadError = false;
  expandedId: string | null = null;
  readonly paymentLabel = paymentLabel;
  readonly statusLabels = STATUS_LABELS;
  readonly friendlyTime = friendlyTime;
  readonly trackingSummary = trackingSummary;

  private destroy$ = new Subject<void>();

  constructor(
    private orderService: OrderService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.load();

    // El pedido avanza solo: se actualiza sin recargar la página.
    interval(TRACKING_REFRESH_MS)
      .pipe(
        filter(() => !this.loading && this.orders.some(order => order.status !== 'delivered')),
        // Si una consulta falla se reintenta en la siguiente vuelta.
        switchMap(() => this.orderService.loadOrders().pipe(catchError(() => EMPTY))),
        takeUntil(this.destroy$)
      )
      .subscribe(orders => {
        this.orders = orders;
        this.cdr.markForCheck();
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  load(): void {
    this.loading = true;
    this.loadError = false;
    this.orderService.loadOrders().pipe(takeUntil(this.destroy$)).subscribe({
      next: orders => {
        this.orders = orders;
        // El pedido más reciente se abre solo si todavía está en camino.
        if (this.expandedId === null && orders[0] && orders[0].status !== 'delivered') {
          this.expandedId = orders[0].id;
        }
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

  get totalSpent(): number {
    return this.orders.reduce((sum, order) => sum + order.total, 0);
  }

  get unitsBought(): number {
    return this.orders.reduce((sum, order) => sum + order.items.reduce((s, i) => s + i.quantity, 0), 0);
  }

  toggle(order: Order): void {
    this.expandedId = this.expandedId === order.id ? null : order.id;
  }

  goShopping(): void {
    this.router.navigate(['/']);
  }

  goToCart(): void {
    this.router.navigate(['/cart']);
  }
}
