export interface OrderItem {
  id: string;
  name: string;
  price: number;
  quantity: number;
  imageUrl: string;
  subtotal: number;
}

export type PaymentMethod = 'card' | 'yape' | 'cash_on_delivery';

// Lo único que viaja al servidor sobre el pago: nunca el número completo ni el CVV.
export interface PaymentSelection {
  method: PaymentMethod;
  cardBrand?: string;
  cardLast4?: string;
}

// Etapas del envío, en orden.
export type OrderStatus = 'confirmed' | 'preparing' | 'shipped' | 'delivered';

export interface TrackingStep {
  status: OrderStatus;
  at: Date;          // real si ya pasó; si no, la estimada
  completed: boolean;
}

export interface Order {
  id: string;
  orderNumber: string;
  userId: string;
  items: OrderItem[];
  subtotal: number;
  tax: number;
  total: number;
  status: OrderStatus;
  steps: TrackingStep[];
  estimatedDelivery: Date;
  paymentMethod: PaymentMethod;
  cardBrand?: string;
  cardLast4?: string;
  paymentStatus: 'paid' | 'pending';
  createdAt: Date;
  orderDate: string;
}
