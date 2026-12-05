import { Component } from '@angular/core';

import { ShoppingCartComponent } from '../../components/shopping-cart/shopping-cart.component';

/**
 * Shopping Cart Page Component
 * Página dedicada para visualizar el carrito de compras
 */
@Component({
  selector: 'app-shopping-cart-page',
  standalone: true,
  imports: [ShoppingCartComponent],
  templateUrl: './shopping-cart-page.component.html',
  styleUrls: ['./shopping-cart-page.component.scss']
})
export class ShoppingCartPageComponent {}
