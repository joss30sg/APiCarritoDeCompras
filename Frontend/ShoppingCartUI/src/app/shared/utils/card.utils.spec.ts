import {
  detectCardBrand, formatCardNumber, formatExpiry, isValidCardNumber,
  isTestCard, isValidCvv, isValidExpiry, lastFour, passesLuhn, TEST_CARDS
} from './card.utils';

describe('card.utils', () => {
  it('detecta la marca por los primeros dígitos', () => {
    expect(detectCardBrand('4242 4242 4242 4242')).toBe('visa');
    expect(detectCardBrand('5555555555554444')).toBe('mastercard');
    expect(detectCardBrand('2223003122003222')).toBe('mastercard');
    expect(detectCardBrand('378282246310005')).toBe('amex');
    expect(detectCardBrand('6011111111111117')).toBeNull();
  });

  it('valida con el algoritmo de Luhn', () => {
    expect(passesLuhn('4242424242424242')).toBe(true);
    expect(passesLuhn('4242424242424241')).toBe(false);
  });

  it('exige el largo correcto según la marca', () => {
    expect(isValidCardNumber('4242 4242 4242 4242')).toBe(true);
    expect(isValidCardNumber('3782 822463 10005')).toBe(true);
    expect(isValidCardNumber('4242 4242 4242')).toBe(false);
  });

  it('formatea el número en grupos', () => {
    expect(formatCardNumber('4242424242424242999')).toBe('4242 4242 4242 4242');
    expect(formatCardNumber('378282246310005')).toBe('3782 822463 10005');
  });

  it('valida el vencimiento contra la fecha actual', () => {
    const hoy = new Date(2026, 11, 21);
    expect(formatExpiry('1228')).toBe('12/28');
    expect(isValidExpiry('12/26', hoy)).toBe(true);   // vence a fin de mes
    expect(isValidExpiry('11/26', hoy)).toBe(false);  // ya venció
    expect(isValidExpiry('13/28', hoy)).toBe(false);  // mes inválido
  });

  it('el CVV tiene 4 dígitos en Amex y 3 en las demás', () => {
    expect(isValidCvv('123', 'visa')).toBe(true);
    expect(isValidCvv('1234', 'visa')).toBe(false);
    expect(isValidCvv('1234', 'amex')).toBe(true);
  });

  it('devuelve solo los últimos 4 dígitos', () => {
    expect(lastFour('4242 4242 4242 4242')).toBe('4242');
  });

  it('solo acepta las tarjetas de prueba de la demo', () => {
    for (const card of TEST_CARDS) {
      expect(isValidCardNumber(card.number)).toBe(true);
      expect(isTestCard(card.number)).toBe(true);
    }
    // Número válido (pasa Luhn) pero no es de prueba: la demo no lo acepta
    expect(isValidCardNumber('4111 1111 1111 1111')).toBe(true);
    expect(isTestCard('4111 1111 1111 1111')).toBe(false);
    expect(isTestCard('4242 4242 4242 4242')).toBe(true);
  });
});
