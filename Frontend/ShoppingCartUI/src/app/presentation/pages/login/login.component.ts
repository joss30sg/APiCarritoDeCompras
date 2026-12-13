import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';

import { FormsModule, ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Router, ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../../application/services/auth.service';
import { LoginRequest } from '../../../shared/models/auth.model';

// El servidor responde lo mismo si el usuario no existe o si la contraseña es incorrecta.
export function loginErrorMessage(error: HttpErrorResponse): string {
  const serverMessage: string = error.error?.message ?? '';
  if (error.status === 401) {
    return 'Usuario o contraseña incorrectos.';
  }
  if (error.status === 429) {
    const seconds = Number(error.error?.retryAfter) || 60;
    return `Demasiados intentos. Espera ${seconds} segundos e inténtalo de nuevo.`;
  }
  if (error.status === 400 && /locked/i.test(serverMessage)) {
    return 'Tu cuenta está bloqueada por varios intentos fallidos. Inténtalo de nuevo en 15 minutos.';
  }
  if (error.status === 400) {
    return 'Revisa el usuario y la contraseña.';
  }
  return 'No se pudo conectar con el servidor. Inténtalo de nuevo.';
}

/**
 * Login Page Component
 * Página de autenticación del usuario con buenas prácticas
 */
@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule, ReactiveFormsModule, RouterLink],
  templateUrl: './login.component.html',
  styleUrls: ['./login.component.scss']
})
export class LoginComponent implements OnInit {
  loginForm!: FormGroup;
  loading = false;
  submitted = false;
  returnUrl: string = '';
  showPassword = false;

  errorMessage = '';

  constructor(
    private formBuilder: FormBuilder,
    private authService: AuthService,
    private router: Router,
    private route: ActivatedRoute,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    
    // Si ya está autenticado, redirigir a home
    if (this.authService.isTokenValid()) {
      this.router.navigate(['/']);
      return;
    }

    
    // Obtener URL de retorno
    this.returnUrl = this.route.snapshot.queryParams['returnUrl'] || '/';

    // Inicializar formulario reactivo
    this.initializeForm();
  }

  initializeForm(): void {
    this.loginForm = this.formBuilder.group({
      username: ['', [Validators.required, Validators.minLength(3)]],
      password: ['', [Validators.required, Validators.minLength(6)]]
    });
  }

  get getErrorMessage(): { [key: string]: string } {
    return {
      usernameRequired: 'El usuario es requerido',
      usernameMinLength: 'El usuario debe tener al menos 3 caracteres',
      passwordRequired: 'La contraseña es requerida',
      passwordMinLength: 'La contraseña debe tener al menos 6 caracteres'
    };
  }

  get f() {
    return this.loginForm.controls;
  }

  togglePasswordVisibility(): void {
    this.showPassword = !this.showPassword;
  }

  onSubmit(): void {
    this.submitted = true;

    if (this.loginForm.invalid) {
      return;
    }

    this.loading = true;
    const loginRequest: LoginRequest = {
      username: this.f['username'].value,
      password: this.f['password'].value
    };


    this.errorMessage = '';
    this.authService.login(loginRequest).subscribe({
      next: () => {
        this.loading = false;
        this.router.navigate([this.returnUrl]);
      },
      error: (error: HttpErrorResponse) => {
        this.loading = false;
        this.errorMessage = loginErrorMessage(error);
        this.cdr.markForCheck();
      }
    });
  }
}
