import { Order, OrderStatus } from '../models/order.model';

export const STATUS_LABELS: Record<OrderStatus, string> = {
  confirmed: 'Confirmado',
  preparing: 'Preparando',
  shipped: 'En camino',
  delivered: 'Entregado'
};

// "hoy 15:06", "mañana 09:30" o "24 dic 15:06"
export function friendlyTime(date: Date, now: Date = new Date()): string {
  const time = date.toLocaleTimeString('es-PE', { hour: '2-digit', minute: '2-digit' });
  const dayDiff = Math.round((startOfDay(date) - startOfDay(now)) / 86_400_000);
  if (dayDiff === 0) return `hoy ${time}`;
  if (dayDiff === 1) return `mañana ${time}`;
  if (dayDiff === -1) return `ayer ${time}`;
  return `${date.toLocaleDateString('es-PE', { day: 'numeric', month: 'short' })} ${time}`;
}

// Resumen para la lista: "En camino · llega hoy 15:06" o "Entregado hoy 15:06"
export function trackingSummary(order: Pick<Order, 'status' | 'estimatedDelivery'>, now: Date = new Date()): string {
  const when = friendlyTime(order.estimatedDelivery, now);
  return order.status === 'delivered'
    ? `Entregado ${when}`
    : `${STATUS_LABELS[order.status]} · llega ${when}`;
}

function startOfDay(date: Date): number {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime();
}
