import { test, expect, Page, APIRequestContext } from '@playwright/test';

const PASSWORD = 'Clave-E2E-123';

// Cada prueba usa un usuario nuevo: sus compras no afectan a las demás pruebas.
async function nuevoUsuario(request: APIRequestContext): Promise<{ username: string; token: string }> {
  const username = `e2e_${Date.now()}_${Math.floor(Math.random() * 1000)}`;
  const response = await request.post('/api/v1/auth/register', { data: { username, password: PASSWORD } });
  expect(response.status()).toBe(201);
  const body = await response.json();
  return { username, token: body.data.token };
}

async function entrarCon(page: Page, token: string) {
  await page.addInitScript(t => localStorage.setItem('jwt_token', t), token);
  await page.goto('/');
  await expect(page.locator('.product-card:not(.skeleton)').first()).toBeVisible();
}

function tarjeta(page: Page, nombre: string) {
  return page.locator('.product-card').filter({ has: page.getByRole('heading', { name: nombre, exact: true }) });
}

async function stockDe(page: Page, nombre: string): Promise<number> {
  const texto = await tarjeta(page, nombre).locator('.stock').innerText();
  return Number(texto.replace(/\D/g, '') || 0);
}

async function agregar(page: Page, nombre: string, cantidad = 1) {
  await tarjeta(page, nombre).getByRole('button', { name: 'Agregar al carrito' }).click();
  const input = page.locator('.qty-input');
  await input.fill(String(cantidad));
  await page.locator('.btn-confirm').click();
  await expect(page.locator('.modal-overlay')).toBeHidden();
}

// Completa la tarjeta con los datos de prueba del formulario
async function usarTarjeta(page: Page, numero: string) {
  await page.getByRole('button', { name: numero }).click();
  await expect(page.locator('#card-number')).toHaveValue(numero);
}

async function abrirCarritoCon(page: Page, producto: string) {
  await agregar(page, producto, 1);
  await page.locator('.cart-icon-btn').click();
  await expect(page.locator('.cart-line')).toHaveCount(1);
}

test('inicia sesión desde el formulario y ve el catálogo', async ({ page, request }) => {
  const { username } = await nuevoUsuario(request);

  await page.goto('/login');
  await page.getByPlaceholder('Ingresa tu usuario').fill(username);
  await page.getByPlaceholder('Ingresa tu contraseña').fill(PASSWORD);
  await page.locator('button[type=submit]').click();

  await expect(page.locator('.product-card:not(.skeleton)')).toHaveCount(24);
  await expect(page.locator('.username')).toContainText(username);
});

test('un login incorrecto muestra el mismo mensaje exista o no el usuario', async ({ page, request }) => {
  const { username } = await nuevoUsuario(request);
  const boton = page.locator('button[type=submit]');

  for (const usuario of [username, `${username}_no_existe`]) {
    await page.goto('/login');
    await page.getByPlaceholder('Ingresa tu usuario').fill(usuario);
    await page.getByPlaceholder('Ingresa tu contraseña').fill('Clave-Incorrecta-1');
    await boton.click();

    await expect(page.getByRole('alert')).toHaveText('Usuario o contraseña incorrectos.');
    await expect(boton).toHaveText(/Iniciar Sesión/);
    await expect(boton).toBeEnabled();
  }
});

test('un producto sin stock no se puede agregar al carrito', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);

  const agotado = tarjeta(page, 'Nintendo Switch OLED');
  await expect(agotado.locator('.sold-out-badge')).toHaveText('Agotado');
  await expect(agotado.locator('.add-btn')).toBeDisabled();

  // El teclado compacto ya tiene stock y se puede agregar
  await expect(tarjeta(page, 'Teclado inalámbrico compacto').getByRole('button', { name: 'Agregar al carrito' })).toBeEnabled();
});

test('el modal no acepta más unidades que el stock', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);
  const stock = await stockDe(page, 'Nikon D7500');

  await tarjeta(page, 'Nikon D7500').getByRole('button', { name: 'Agregar al carrito' }).click();
  await page.locator('.qty-input').fill(String(stock + 3));
  await page.locator('.btn-confirm').click();

  await expect(page.locator('.quantity-error')).toContainText(`entre 1 y ${stock}`);
  await expect(page.locator('.subtotal-price')).toHaveText('—');
});

test('la búsqueda ignora tildes', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);

  await page.getByLabel('Buscar productos').fill('camara');

  await expect(tarjeta(page, 'Canon EOS R5')).toBeVisible();
  await expect(tarjeta(page, 'Laptop Dell XPS 13')).toHaveCount(0);
});

test('compra completa: carrito persistente, pago, stock e historial', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);
  const stockAntes = await stockDe(page, 'Smart TV 4K 55"');

  await agregar(page, 'Smart TV 4K 55"', 2);
  await agregar(page, 'Mouse inalámbrico Logitech G', 1);
  await page.locator('.cart-icon-btn').click();
  await expect(page.locator('.cart-line')).toHaveCount(2);

  // El carrito sobrevive a una recarga
  await page.reload();
  await expect(page.locator('.cart-line')).toHaveCount(2);

  await usarTarjeta(page, '4242 4242 4242 4242');
  await page.locator('.btn-checkout').click();
  await expect(page.locator('.paid-with')).toContainText('Visa •••• 4242');
  await expect(page.getByRole('heading', { name: '¡Gracias por tu compra!' })).toBeVisible();
  await page.locator('.dialog').getByRole('button', { name: 'Seguir comprando' }).click();

  // Lo comprado baja del stock y queda marcado como comprado
  await expect(tarjeta(page, 'Smart TV 4K 55"').locator('.add-btn')).toHaveText('✓ Ya comprado');
  expect(await stockDe(page, 'Smart TV 4K 55"')).toBe(stockAntes - 2);

  // El historial viene del servidor
  await page.goto('/order-history');
  await expect(page.locator('.order')).toHaveCount(1);
  await expect(page.locator('.order .status')).toHaveText(/Pagada/);
});

test('dos clics seguidos en "Pagar" crean una sola orden', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);
  await agregar(page, 'Kit de hogar inteligente', 1);
  await page.locator('.cart-icon-btn').click();

  await usarTarjeta(page, '4242 4242 4242 4242');
  const pagar = page.locator('.btn-checkout');
  await pagar.dblclick();
  await expect(page.getByRole('heading', { name: '¡Gracias por tu compra!' })).toBeVisible();

  const ordenes = await request.get('/api/v1/orders', { headers: { Authorization: `Bearer ${token}` } });
  expect((await ordenes.json()).data).toHaveLength(1);
});

test('una tarjeta rechazada no crea la orden ni cambia el stock', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);
  const stockAntes = await stockDe(page, 'Teclado mecánico RGB');
  await abrirCarritoCon(page, 'Teclado mecánico RGB');

  await usarTarjeta(page, '4000 0000 0000 0002');
  await page.locator('.btn-checkout').click();

  await expect(page.locator('.notice-error')).toContainText('rechazada');
  await expect(page.locator('.cart-line')).toHaveCount(1);
  await page.goto('/');
  expect(await stockDe(page, 'Teclado mecánico RGB')).toBe(stockAntes);
});

test('no deja pagar con una tarjeta incompleta', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);
  await abrirCarritoCon(page, 'Audífonos inalámbricos deportivos');

  await page.locator('#card-number').fill('4242 4242 4242 4241');
  await page.locator('.btn-checkout').click();

  await expect(page.locator('.notice-error')).toContainText('Completa los datos de tu tarjeta');
  await expect(page.locator('.payment .error').first()).toBeVisible();
});

test('Yape y pago contra entrega', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);

  await abrirCarritoCon(page, 'iPad Air');
  await page.getByRole('radio', { name: 'Yape / Plin' }).click();
  await page.locator('.btn-checkout').click();
  await expect(page.locator('.paid-with')).toContainText('Yape / Plin');
  await page.locator('.dialog').getByRole('button', { name: 'Seguir comprando' }).click();

  await abrirCarritoCon(page, 'Apple Watch Series 9');
  await page.getByRole('radio', { name: 'Contra entrega' }).click();
  await page.locator('.btn-checkout').click();
  await expect(page.getByRole('heading', { name: '¡Pedido confirmado!' })).toBeVisible();

  await page.goto('/order-history');
  await expect(page.locator('.order')).toHaveCount(2);
  await expect(page.locator('.order .status.pending')).toHaveText('Pago contra entrega');
});

// En el CI cada etapa dura 5 segundos (OrderTracking__StepSeconds=5)
test('el pedido muestra su seguimiento y avanza solo hasta entregado', async ({ page, request }) => {
  test.setTimeout(90_000);
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);
  await abrirCarritoCon(page, 'Mouse inalámbrico Logitech G');
  await page.getByRole('radio', { name: 'Contra entrega' }).click();
  await page.locator('.btn-checkout').click();
  await expect(page.locator('.eta-line')).toContainText('Llegada estimada');

  await page.locator('.dialog').getByRole('button', { name: 'Seguir mi pedido' }).click();
  await expect(page).toHaveURL(/order-history/);

  // El pedido recién comprado se abre solo con sus cuatro etapas
  const pasos = page.locator('.timeline .step');
  await expect(pasos).toHaveCount(4);
  await expect(pasos.first()).toHaveClass(/done/);
  await expect(pasos.first()).toContainText('Confirmado');
  await expect(page.locator('.order .status.pending')).toHaveText('Pago contra entrega');

  // Sin recargar la página llega a "Entregado" y el pago contra entrega queda cobrado
  await expect(page.locator('.ship-line')).toHaveText(/^Entregado/, { timeout: 60_000 });
  await expect(pasos.last()).toHaveClass(/done/);
  await expect(page.locator('.order .status')).toHaveText(/Pagada/);
});

test('crea una cuenta desde el formulario, con validación en cada campo', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('link', { name: 'Crear una nueva cuenta' }).click();
  await expect(page).toHaveURL(/register/);

  const enviar = page.getByRole('button', { name: 'Crear cuenta' });
  await page.locator('#username').fill('ab');
  await page.locator('#password').fill('123');
  await page.locator('#confirmPassword').fill('456');
  await enviar.click();
  await expect(page.locator('.invalid-feedback')).toHaveText([
    'El usuario debe tener al menos 3 caracteres',
    'La contraseña debe tener al menos 6 caracteres',
    'Las contraseñas no coinciden'
  ]);

  const username = `e2e_form_${Date.now()}`;
  await page.locator('#username').fill(username);
  await page.locator('#password').fill(PASSWORD);
  await page.locator('#confirmPassword').fill(PASSWORD);
  await enviar.click();

  await expect(page.locator('.product-card:not(.skeleton)')).toHaveCount(24);
  await expect(page.locator('.username')).toContainText(username);
});

test('la demo solo acepta tarjetas de prueba y lo avisa en toda la tienda', async ({ page, request }) => {
  const { token } = await nuevoUsuario(request);
  await entrarCon(page, token);
  await expect(page.locator('.demo-banner')).toContainText('Tienda de demostración');

  await abrirCarritoCon(page, 'Kit de hogar inteligente');
  // Un número válido que no es de prueba se rechaza antes de llegar al servidor
  await page.locator('#card-number').fill('4111 1111 1111 1111');
  await page.locator('#card-number').blur();
  await expect(page.locator('.payment .error').first()).toHaveText('Esta es una tienda de demostración: usa una de las tarjetas de prueba.');
  await page.locator('.btn-checkout').click();
  await expect(page.locator('.cart-line')).toHaveCount(1);

  // La API aplica la misma regla aunque alguien se salte el formulario
  const respuesta = await request.post('/api/v1/orders', {
    headers: { Authorization: `Bearer ${token}`, 'Idempotency-Key': crypto.randomUUID() },
    data: { items: [{ productId: 17, quantity: 1 }], payment: { method: 'card', cardBrand: 'visa', cardLast4: '1111' } }
  });
  expect(respuesta.status()).toBe(400);

  // La Mastercard de prueba sí se aprueba
  await usarTarjeta(page, '5555 5555 5555 4444');
  await page.locator('.btn-checkout').click();
  await expect(page.locator('.paid-with')).toContainText('Mastercard •••• 4444');
});
