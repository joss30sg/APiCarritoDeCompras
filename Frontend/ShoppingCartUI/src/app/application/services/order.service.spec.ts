import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { OrderService } from './order.service';
import { CartItem } from '../../shared/models/product.model';

describe('OrderService.placeOrder', () => {
  let service: OrderService;
  let http: HttpTestingController;

  const laptop: CartItem = {
    product: { id: '1', name: 'Laptop', description: '', price: 100, quantity: 10 },
    quantity: 2
  };
  const mouse: CartItem = {
    product: { id: '2', name: 'Mouse', description: '', price: 20, quantity: 5 },
    quantity: 1
  };

  const tarjeta = { method: 'card' as const, cardBrand: 'visa', cardLast4: '4242' };

  const serverOrder = (id = 'order-1') => ({
    data: {
      id,
      orderNumber: 'ORD-20261214-ABC123',
      items: [{ productId: 1, name: 'Laptop', unitPrice: 100, quantity: 2, subtotal: 200 }],
      subtotal: 200,
      tax: 20,
      total: 220,
      createdAtUtc: '2026-12-14T10:00:00Z',
      paymentMethod: 'card',
      cardBrand: 'visa',
      cardLast4: '4242',
      paymentStatus: 'paid',
      tracking: {
        status: 'preparing',
        estimatedDeliveryUtc: '2026-12-14T10:06:00Z',
        steps: [
          { status: 'confirmed', atUtc: '2026-12-14T10:00:00Z', completed: true },
          { status: 'preparing', atUtc: '2026-12-14T10:02:00Z', completed: true },
          { status: 'shipped', atUtc: '2026-12-14T10:04:00Z', completed: false },
          { status: 'delivered', atUtc: '2026-12-14T10:06:00Z', completed: false }
        ]
      }
    }
  });

  const flushMicrotasks = () => new Promise(resolve => setTimeout(resolve, 0));

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [OrderService, provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(OrderService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  it('envía productos y cantidades con una Idempotency-Key', async () => {
    const pending = service.placeOrder([laptop, mouse], tarjeta);
    await flushMicrotasks();

    const req = http.expectOne(OrderService.API_URL);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      items: [{ productId: 1, quantity: 2 }, { productId: 2, quantity: 1 }],
      payment: { method: 'card', cardBrand: 'visa', cardLast4: '4242' }
    });
    // Nunca viaja el número completo de la tarjeta
    expect(JSON.stringify(req.request.body)).not.toMatch(/\d{12,}/);
    expect(req.request.headers.get('Idempotency-Key')).toMatch(/^[0-9a-f-]{36}$/);
    req.flush(serverOrder(), { status: 201, statusText: 'Created' });

    const result = await pending;
    expect(result.ok).toBe(true);
    if (result.ok) {
      expect(result.order.total).toBe(220);
      expect(result.order.items[0].id).toBe('1');
      expect(result.order.status).toBe('preparing');
      expect(result.order.steps.map(s => s.completed)).toEqual([true, true, false, false]);
      expect(result.order.estimatedDelivery.toISOString()).toBe('2026-12-14T10:06:00.000Z');
    }
    expect(service.isProductPurchased('1')).toBe(true);
  });

  it('rechaza un carrito vacío sin llamar al servidor', async () => {
    const result = await service.placeOrder([], tarjeta);

    expect(result).toEqual({ ok: false, reason: 'CARRITO_VACIO' });
  });

  it('ignora el segundo clic mientras el pago está en curso', async () => {
    const primerClic = service.placeOrder([laptop], tarjeta);
    const segundoClic = await service.placeOrder([laptop], tarjeta);
    await flushMicrotasks();

    expect(segundoClic).toEqual({ ok: false, reason: 'PAGO_EN_CURSO' });
    http.expectOne(OrderService.API_URL).flush(serverOrder(), { status: 201, statusText: 'Created' });
    expect((await primerClic).ok).toBe(true);
  });

  it('si la red falla, el reintento usa la misma clave', async () => {
    const intento1 = service.placeOrder([laptop], tarjeta);
    await flushMicrotasks();
    const req1 = http.expectOne(OrderService.API_URL);
    const clave1 = req1.request.headers.get('Idempotency-Key');
    req1.error(new ProgressEvent('error'), { status: 0, statusText: 'Network error' });
    expect(await intento1).toEqual({ ok: false, reason: 'ERROR' });

    const intento2 = service.placeOrder([laptop], tarjeta);
    await flushMicrotasks();
    const req2 = http.expectOne(OrderService.API_URL);
    expect(req2.request.headers.get('Idempotency-Key')).toBe(clave1);
    req2.flush(serverOrder(), { status: 200, statusText: 'OK' });

    expect((await intento2).ok).toBe(true);
  });

  it('una compra nueva (carrito distinto) usa una clave nueva', async () => {
    const primera = service.placeOrder([laptop], tarjeta);
    await flushMicrotasks();
    const req1 = http.expectOne(OrderService.API_URL);
    req1.flush(serverOrder('order-1'), { status: 201, statusText: 'Created' });
    await primera;

    const segunda = service.placeOrder([mouse], tarjeta);
    await flushMicrotasks();
    const req2 = http.expectOne(OrderService.API_URL);
    expect(req2.request.headers.get('Idempotency-Key')).not.toBe(req1.request.headers.get('Idempotency-Key'));
    req2.flush(serverOrder('order-2'), { status: 201, statusText: 'Created' });
    await segunda;
  });

  it('no llama al servidor si el producto ya se compró antes', async () => {
    const primera = service.placeOrder([laptop], tarjeta);
    await flushMicrotasks();
    http.expectOne(OrderService.API_URL).flush(serverOrder(), { status: 201, statusText: 'Created' });
    await primera;

    const result = await service.placeOrder([laptop, mouse], tarjeta);

    expect(result.ok).toBe(false);
    if (!result.ok) {
      expect(result.reason).toBe('PRODUCTOS_YA_COMPRADOS');
      expect(result.duplicates?.map(i => i.product.id)).toEqual(['1']);
    }
  });

  it('si el servidor responde 409, indica qué productos ya se compraron', async () => {
    const pending = service.placeOrder([laptop, mouse], tarjeta);
    await flushMicrotasks();
    http.expectOne(OrderService.API_URL).flush(
      { errors: ['2: Mouse'] },
      { status: 409, statusText: 'Conflict' }
    );

    const result = await pending;
    expect(result.ok).toBe(false);
    if (!result.ok) {
      expect(result.reason).toBe('PRODUCTOS_YA_COMPRADOS');
      expect(result.duplicates?.map(i => i.product.id)).toEqual(['2']);
    }
  });

  it('si el servidor responde 401, avisa que la sesión expiró', async () => {
    const pending = service.placeOrder([laptop], tarjeta);
    await flushMicrotasks();
    http.expectOne(OrderService.API_URL).flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(await pending).toEqual({ ok: false, reason: 'SESION_EXPIRADA' });
  });

  it('si la tarjeta es rechazada (402) no hay orden y se puede reintentar con otra', async () => {
    const pending = service.placeOrder([laptop], { method: 'card', cardBrand: 'visa', cardLast4: '0002' });
    await flushMicrotasks();
    http.expectOne(OrderService.API_URL).flush({}, { status: 402, statusText: 'Payment Required' });

    expect(await pending).toEqual({ ok: false, reason: 'PAGO_RECHAZADO' });
    expect(service.isProductPurchased('1')).toBe(false);
    expect(service.isPaymentInProgress()).toBe(false);
  });

  it('pago contra entrega no envía datos de tarjeta', async () => {
    const pending = service.placeOrder([laptop], { method: 'cash_on_delivery' });
    await flushMicrotasks();
    const req = http.expectOne(OrderService.API_URL);

    expect(req.request.body.payment).toEqual({ method: 'cash_on_delivery', cardBrand: undefined, cardLast4: undefined });
    req.flush({ data: { ...serverOrder().data, paymentMethod: 'cash_on_delivery', cardBrand: null, cardLast4: null, paymentStatus: 'pending' } }, { status: 201, statusText: 'Created' });

    const result = await pending;
    expect(result.ok && result.order.paymentStatus).toBe('pending');
  });

  it('carga el historial del servidor y marca lo ya comprado', () => {
    service.loadOrders().subscribe();
    http.expectOne(OrderService.API_URL).flush({ data: [serverOrder().data] });

    expect(service.isProductPurchased('1')).toBe(true);
    expect(service.isProductPurchased('2')).toBe(false);
  });

  it('al cerrar sesión olvida las órdenes del usuario anterior', () => {
    service.loadOrders().subscribe();
    http.expectOne(OrderService.API_URL).flush({ data: [serverOrder().data] });

    service.clearOrders();

    expect(service.isProductPurchased('1')).toBe(false);
  });

  it('libera el candado después de un error, para poder reintentar', async () => {
    const pending = service.placeOrder([laptop], tarjeta);
    await flushMicrotasks();
    http.expectOne(OrderService.API_URL).flush({}, { status: 500, statusText: 'Server Error' });
    await pending;

    expect(service.isPaymentInProgress()).toBe(false);
  });
});
