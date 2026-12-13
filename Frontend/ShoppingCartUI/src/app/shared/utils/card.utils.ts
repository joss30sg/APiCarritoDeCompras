// Validaciones de tarjeta que corren solo en el navegador.
// El número completo nunca se envía al servidor: solo la marca y los últimos 4 dígitos.

export type CardBrand = 'visa' | 'mastercard' | 'amex';

export const CARD_BRAND_LABELS: Record<CardBrand, string> = {
  visa: 'Visa',
  mastercard: 'Mastercard',
  amex: 'American Express'
};

export function onlyDigits(value: string): string {
  return value.replace(/\D/g, '');
}

export function detectCardBrand(cardNumber: string): CardBrand | null {
  const digits = onlyDigits(cardNumber);
  if (/^4/.test(digits)) return 'visa';
  if (/^(5[1-5]|2(2[2-9]|[3-6]\d|7[01]|720))/.test(digits)) return 'mastercard';
  if (/^3[47]/.test(digits)) return 'amex';
  return null;
}

export function cardNumberLength(brand: CardBrand | null): number {
  return brand === 'amex' ? 15 : 16;
}

export function cvvLength(brand: CardBrand | null): number {
  return brand === 'amex' ? 4 : 3;
}

// Algoritmo de Luhn: detecta números mal escritos (un dígito cambiado o dos invertidos).
export function passesLuhn(cardNumber: string): boolean {
  const digits = onlyDigits(cardNumber);
  if (digits.length < 12) return false;
  let sum = 0;
  let double = false;
  for (let i = digits.length - 1; i >= 0; i--) {
    let d = Number(digits[i]);
    if (double) {
      d *= 2;
      if (d > 9) d -= 9;
    }
    sum += d;
    double = !double;
  }
  return sum % 10 === 0;
}

export function isValidCardNumber(cardNumber: string): boolean {
  const brand = detectCardBrand(cardNumber);
  return brand !== null && onlyDigits(cardNumber).length === cardNumberLength(brand) && passesLuhn(cardNumber);
}

// La tienda es una demo pública: solo se aceptan estas tarjetas (la API aplica la misma regla).
export interface TestCard {
  number: string;
  label: string;
  approved: boolean;
}

export const TEST_CARDS: readonly TestCard[] = [
  { number: '4242424242424242', label: 'Visa', approved: true },
  { number: '5555555555554444', label: 'Mastercard', approved: true },
  { number: '378282246310005', label: 'Amex', approved: true },
  { number: '4000000000000002', label: 'Visa', approved: false }
];

export function isTestCard(cardNumber: string): boolean {
  const digits = onlyDigits(cardNumber);
  return TEST_CARDS.some(card => card.number === digits);
}

// "4242424242424242" → "4242 4242 4242 4242"; Amex usa grupos 4-6-5.
export function formatCardNumber(value: string): string {
  const brand = detectCardBrand(value);
  const digits = onlyDigits(value).slice(0, cardNumberLength(brand));
  const groups = brand === 'amex' ? [4, 6, 5] : [4, 4, 4, 4];
  const parts: string[] = [];
  let index = 0;
  for (const size of groups) {
    if (index >= digits.length) break;
    parts.push(digits.slice(index, index + size));
    index += size;
  }
  return parts.join(' ');
}

// "1228" → "12/28"
export function formatExpiry(value: string): string {
  const digits = onlyDigits(value).slice(0, 4);
  return digits.length > 2 ? `${digits.slice(0, 2)}/${digits.slice(2)}` : digits;
}

// Vence al final del mes indicado.
export function isValidExpiry(value: string, today: Date = new Date()): boolean {
  const match = /^(\d{2})\/(\d{2})$/.exec(value);
  if (!match) return false;
  const month = Number(match[1]);
  const year = 2000 + Number(match[2]);
  if (month < 1 || month > 12) return false;
  const endOfMonth = new Date(year, month, 0, 23, 59, 59);
  return endOfMonth >= today;
}

export function isValidCvv(value: string, brand: CardBrand | null): boolean {
  return new RegExp(`^\\d{${cvvLength(brand)}}$`).test(value);
}

export function lastFour(cardNumber: string): string {
  return onlyDigits(cardNumber).slice(-4);
}
