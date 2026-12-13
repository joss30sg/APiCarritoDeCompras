import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { AbstractControl, FormBuilder, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../application/services/auth.service';
import { JwtTokenService } from '../../../infrastructure/interceptors/jwt-token.service';

// Mismas reglas que la API (AuthModels.cs): usuario de 3 a 50 caracteres, contraseña de 6 o más.
export const USERNAME_MIN = 3;
export const USERNAME_MAX = 50;
export const PASSWORD_MIN = 6;

export function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const password = group.get('password')?.value;
  const confirm = group.get('confirmPassword')?.value;
  return password && confirm && password !== confirm ? { passwordMismatch: true } : null;
}

export function registerErrorMessage(error: HttpErrorResponse): string {
  const detail: string = error?.error?.errors?.[0] ?? error?.error?.message ?? '';
  if (error?.status === 400 && /already exists/i.test(detail)) {
    return 'Ese usuario ya existe. Elige otro nombre.';
  }
  if (error?.status === 429) {
    const seconds = Number(error.error?.retryAfter) || 60;
    return `Demasiados registros seguidos. Espera ${seconds} segundos e inténtalo de nuevo.`;
  }
  if (error?.status === 400) {
    return detail || 'Revisa los datos e inténtalo de nuevo.';
  }
  return 'No se pudo crear la cuenta. Inténtalo de nuevo.';
}

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './register.component.html',
  // Mismo diseño que el inicio de sesión
  styleUrls: ['../login/login.component.scss']
})
export class RegisterComponent implements OnInit {
  readonly form: FormGroup;
  loading = false;
  submitted = false;
  showPassword = false;
  error = '';

  constructor(
    formBuilder: FormBuilder,
    private authService: AuthService,
    private jwtTokenService: JwtTokenService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {
    this.form = formBuilder.group(
      {
        username: ['', [Validators.required, Validators.minLength(USERNAME_MIN), Validators.maxLength(USERNAME_MAX)]],
        password: ['', [Validators.required, Validators.minLength(PASSWORD_MIN)]],
        confirmPassword: ['', Validators.required]
      },
      { validators: passwordsMatch }
    );
  }

  ngOnInit(): void {
    if (this.jwtTokenService.hasToken() && !this.jwtTokenService.isTokenExpired()) {
      this.router.navigate(['/']);
    }
  }

  get f() {
    return this.form.controls;
  }

  // Los errores aparecen al salir del campo o al intentar enviar, no mientras se escribe.
  showError(field: string): boolean {
    const control = this.form.get(field)!;
    return control.invalid && (control.touched || this.submitted);
  }

  showMismatch(): boolean {
    const confirm = this.form.get('confirmPassword')!;
    const visible = confirm.touched || this.submitted;
    return visible && (confirm.invalid || this.form.hasError('passwordMismatch'));
  }

  async register(): Promise<void> {
    this.submitted = true;
    this.error = '';
    if (this.form.invalid) {
      return;
    }

    this.loading = true;
    const { username, password } = this.form.value;
    try {
      // AuthService guarda el token si el registro sale bien
      await firstValueFrom(this.authService.register({ username: username.trim(), password }));
      this.router.navigate(['/']);
    } catch (error) {
      this.error = registerErrorMessage(error as HttpErrorResponse);
    } finally {
      this.loading = false;
      // Sin zone.js, Angular no se entera solo del cambio tras el await: hay que avisarle.
      this.cdr.markForCheck();
    }
  }
}
