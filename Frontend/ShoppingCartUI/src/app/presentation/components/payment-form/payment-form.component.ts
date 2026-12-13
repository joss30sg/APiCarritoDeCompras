import { Component, EventEmitter, Input, Output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { PaymentMethod, PaymentSelection } from '../../../shared/models/order.model';
import {
  CARD_BRAND_LABELS, CardBrand, cvvLength, detectCardBrand, formatCardNumber, formatExpiry,
  TEST_CARDS, isTestCard, isValidCardNumber, isValidCvv, isValidExpiry, lastFour, onlyDigits
} from '../../../shared/utils/card.utils';

/**
 * Forma de pago del checkout. Los datos de la tarjeta viven solo en este componente:
 * no se guardan en el navegador y al padre solo le llega la marca y los últimos 4 dígitos.
 */
@Component({
  selector: 'app-payment-form',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './payment-form.component.html',
  styleUrls: ['./payment-form.component.scss']
})
export class PaymentFormComponent {
  @Input() disabled = false;

  // null mientras la forma de pago elegida no esté completa y válida
  @Output() paymentChange = new EventEmitter<PaymentSelection | null>();

  readonly brandLabels = CARD_BRAND_LABELS;
  readonly testCards = TEST_CARDS.map(card => ({ ...card, display: formatCardNumber(card.number) }));

  method: PaymentMethod = 'card';
  cardNumber = '';
  cardName = '';
  expiry = '';
  cvv = '';
  touched = { number: false, name: false, expiry: false, cvv: false };

  get brand(): CardBrand | null {
    return detectCardBrand(this.cardNumber);
  }

  get cvvMaxLength(): number {
    return cvvLength(this.brand);
  }

  get numberError(): string {
    if (!onlyDigits(this.cardNumber)) return 'Ingresa el número de la tarjeta.';
    if (!this.brand) return 'Aceptamos Visa, Mastercard y American Express.';
    if (!isValidCardNumber(this.cardNumber)) return 'El número de tarjeta no es válido.';
    if (!isTestCard(this.cardNumber)) return 'Esta es una tienda de demostración: usa una de las tarjetas de prueba.';
    return '';
  }

  get nameError(): string {
    return this.cardName.trim().length < 3 ? 'Escribe el nombre como aparece en la tarjeta.' : '';
  }

  get expiryError(): string {
    if (!/^\d{2}\/\d{2}$/.test(this.expiry)) return 'Usa el formato MM/AA.';
    return isValidExpiry(this.expiry) ? '' : 'La tarjeta está vencida o la fecha no existe.';
  }

  get cvvError(): string {
    return isValidCvv(this.cvv, this.brand) ? '' : `Ingresa los ${this.cvvMaxLength} dígitos del código de seguridad.`;
  }

  get isCardValid(): boolean {
    return !this.numberError && !this.nameError && !this.expiryError && !this.cvvError;
  }

  selectMethod(method: PaymentMethod): void {
    if (this.disabled) return;
    this.method = method;
    this.emit();
  }

  onNumberInput(value: string): void {
    this.cardNumber = formatCardNumber(value);
    if (this.cvv.length > this.cvvMaxLength) this.cvv = this.cvv.slice(0, this.cvvMaxLength);
    this.emit();
  }

  onExpiryInput(value: string): void {
    this.expiry = formatExpiry(value);
    this.emit();
  }

  onCvvInput(value: string): void {
    this.cvv = onlyDigits(value).slice(0, this.cvvMaxLength);
    this.emit();
  }

  onNameInput(value: string): void {
    this.cardName = value;
    this.emit();
  }

  useTestCard(number: string): void {
    this.cardNumber = formatCardNumber(number);
    this.cardName = this.cardName || 'Cliente Demo';
    this.expiry = this.expiry || '12/30';
    this.cvv = onlyDigits(number).length === 15 ? '1234' : '123';
    this.emit();
  }

  /** Borra los datos de la tarjeta (por ejemplo, después de pagar). */
  reset(): void {
    this.cardNumber = '';
    this.cardName = '';
    this.expiry = '';
    this.cvv = '';
    this.touched = { number: false, name: false, expiry: false, cvv: false };
    this.emit();
  }

  /** Marca todos los campos como tocados para mostrar los errores pendientes. */
  showErrors(): void {
    this.touched = { number: true, name: true, expiry: true, cvv: true };
  }

  private emit(): void {
    if (this.method !== 'card') {
      this.paymentChange.emit({ method: this.method });
      return;
    }
    this.paymentChange.emit(
      this.isCardValid ? { method: 'card', cardBrand: this.brand!, cardLast4: lastFour(this.cardNumber) } : null
    );
  }
}
