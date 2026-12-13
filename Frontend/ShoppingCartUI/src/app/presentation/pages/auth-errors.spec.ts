import { HttpErrorResponse } from '@angular/common/http';
import { loginErrorMessage } from './login/login.component';
import { passwordsMatch, registerErrorMessage } from './register/register.component';
import { FormControl, FormGroup } from '@angular/forms';

describe('loginErrorMessage', () => {
  const err = (status: number, error: unknown = {}) => new HttpErrorResponse({ status, error });

  it('no distingue entre usuario inexistente y contraseña incorrecta', () => {
    expect(loginErrorMessage(err(401, { message: 'Invalid credentials' }))).toBe('Usuario o contraseña incorrectos.');
  });

  it('explica el bloqueo de cuenta y el límite de intentos', () => {
    expect(loginErrorMessage(err(400, { message: 'Account is locked until 2026-12-22' }))).toMatch(/bloqueada/);
    expect(loginErrorMessage(err(429, { retryAfter: 42 }))).toMatch(/42 segundos/);
  });

  it('avisa cuando no hay conexión', () => {
    expect(loginErrorMessage(err(0))).toMatch(/No se pudo conectar/);
  });
});

describe('registerErrorMessage', () => {
  const err = (status: number, error: unknown = {}) => new HttpErrorResponse({ status, error });

  it('traduce el usuario repetido y el límite de registros', () => {
    expect(registerErrorMessage(err(400, { message: 'Username already exists', errors: ['Username already exists'] })))
      .toBe('Ese usuario ya existe. Elige otro nombre.');
    expect(registerErrorMessage(err(429, { retryAfter: 30 }))).toMatch(/30 segundos/);
  });
});

describe('passwordsMatch', () => {
  const group = (password: string, confirmPassword: string) =>
    new FormGroup({ password: new FormControl(password), confirmPassword: new FormControl(confirmPassword) });

  it('marca el error solo cuando las dos contraseñas están escritas y son distintas', () => {
    expect(passwordsMatch(group('Clave123', 'Clave124'))).toEqual({ passwordMismatch: true });
    expect(passwordsMatch(group('Clave123', 'Clave123'))).toBeNull();
    expect(passwordsMatch(group('Clave123', ''))).toBeNull();
  });
});
