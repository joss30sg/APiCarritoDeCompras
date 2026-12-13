import { friendlyTime, trackingSummary } from './tracking.utils';

describe('tracking.utils', () => {
  const now = new Date(2026, 11, 22, 15, 0);

  it('describe la fecha de forma cercana', () => {
    expect(friendlyTime(new Date(2026, 11, 22, 15, 6), now)).toMatch(/^hoy /);
    expect(friendlyTime(new Date(2026, 11, 23, 9, 30), now)).toMatch(/^mañana /);
    expect(friendlyTime(new Date(2026, 11, 21, 9, 30), now)).toMatch(/^ayer /);
    expect(friendlyTime(new Date(2026, 11, 28, 9, 30), now)).toMatch(/28/);
  });

  it('resume el envío según la etapa', () => {
    const eta = new Date(2026, 11, 22, 15, 6);
    expect(trackingSummary({ status: 'shipped', estimatedDelivery: eta }, now)).toMatch(/^En camino · llega hoy /);
    expect(trackingSummary({ status: 'delivered', estimatedDelivery: eta }, now)).toMatch(/^Entregado hoy /);
  });
});
