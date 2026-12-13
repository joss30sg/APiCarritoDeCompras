import { Order } from '../models/order.model';
import { CARD_BRAND_LABELS, CardBrand } from './card.utils';

// "Visa •••• 4242", "Yape / Plin" o "Pago contra entrega"
export function paymentLabel(order: Pick<Order, 'paymentMethod' | 'cardBrand' | 'cardLast4'>): string {
  if (order.paymentMethod === 'card') {
    const brand = CARD_BRAND_LABELS[order.cardBrand as CardBrand] ?? 'Tarjeta';
    return `${brand} •••• ${order.cardLast4}`;
  }
  return order.paymentMethod === 'yape' ? 'Yape / Plin' : 'Pago contra entrega';
}
