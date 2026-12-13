import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, BehaviorSubject, tap, catchError, throwError } from 'rxjs';
import { LoginRequest, RegisterRequest, AuthResponse, AuthState } from '../../shared/models/auth.model';
import { JwtTokenService } from '../../infrastructure/interceptors/jwt-token.service';
import { environment } from '../../../environments/environment';

/**
 * Inicio de sesión, registro y estado de la sesión.
 * El token se guarda con JwtTokenService; el interceptor lo agrega a cada llamada a la API.
 */
@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly apiUrl = `${environment.apiUrl}/auth`;
  
  // Estado de autenticación
  private authStateSubject = new BehaviorSubject<AuthState>({
    isAuthenticated: false,
    user: null,
    token: null,
    error: null
  });
  
  authState$ = this.authStateSubject.asObservable();

  constructor(
    private httpClient: HttpClient,
    private jwtTokenService: JwtTokenService
  ) {
    // Inicializar estado con token existente
    this.initializeAuthState();
  }

  /**
   * Inicializar el estado de autenticación con el token actual
   */
  private initializeAuthState(): void {
    const token = this.jwtTokenService.getToken();
    if (token && !this.jwtTokenService.isTokenExpired(token)) {
      this.authStateSubject.next({
        isAuthenticated: true,
        user: this.userFromToken(token),
        token: token,
        error: null
      });
    }
  }

  // Al recargar la página el usuario se reconstruye con los datos del propio token
  private userFromToken(token: string): { id: string; username: string } | null {
    const claims = this.jwtTokenService.decodeToken(token);
    if (!claims) return null;
    return { id: String(claims.nameid ?? claims.userId ?? ''), username: claims.unique_name ?? claims.name ?? '' };
  }

  /**
   * HTTP call para registrar un nuevo usuario
   * 
   * @param request - Datos de registro (username, password)
   * @returns Observable<any> con la respuesta del servidor
   *          Estructura esperada: { data: { token, refreshToken, user } }
   */
  register(request: RegisterRequest): Observable<any> {
    return this.httpClient.post<any>(`${this.apiUrl}/register`, request).pipe(
      tap((response: any) => {
        
        // Extraer token de la respuesta (estructura: { success, data: { token, ... }, ... })
        const token = response?.data?.token;
        if (token) {
          this.jwtTokenService.setToken(token);
          this.updateAuthState({
            isAuthenticated: true,
            user: this.userFromToken(token),
            token: token,
            error: null
          });
        } else {
          console.warn('[AuthService] No se encontró token en respuesta de registro');
        }
      }),
      // El error se muestra en el formulario; no hace falta repetirlo en la consola.
      catchError((error) => {
        this.updateAuthState({
          isAuthenticated: false,
          error: error?.error?.message || 'Error en registro'
        });
        return throwError(() => error);
      })
    );
  }

  /**
   * HTTP call para autenticar un usuario existente
   * 
   * @param request - Credenciales (username, password)
   * @returns Observable<any> con la respuesta del servidor
   *          Estructura esperada: { data: { token, refreshToken, user } }
   */
  login(request: LoginRequest): Observable<any> {
    return this.httpClient.post<any>(`${this.apiUrl}/login`, request).pipe(
      tap((response: any) => {
        
        // Extraer token de la respuesta (estructura: { success, data: { token, ... }, ... })
        const token = response?.data?.token;
        
        if (token) {
          // Guardar token en localStorage
          this.jwtTokenService.setToken(token);
          
          // Actualizar estado de autenticación
          this.updateAuthState({
            isAuthenticated: true,
            user: this.userFromToken(token),
            token: token,
            error: null
          });
          
        } else {
          console.error('[AuthService] No se encontró token en la respuesta de login', {
            response,
            dataExists: !!response?.data,
            tokenExists: !!response?.data?.token
          });
          throw new Error('No token in response');
        }
      }),
      catchError((error) => {
        this.updateAuthState({
          isAuthenticated: false,
          error: error?.error?.message || 'Error en autenticación'
        });
        return throwError(() => error);
      })
    );
  }

  /**
   * Obtener el token almacenado en localStorage
   * 
   * NOTA IMPORTANTE:
   * Los componentes deberían usar selectores del store en lugar de esto:
   * this.store.select(selectAuthToken)
   * 
   * Este método es útil solo para guards u otros servicios que necesiten
   * verificar rápidamente el token sin acceder al store.
   * 
   * @returns Token JWT o null si no existe
   */
  getToken(): string | null {
    return this.jwtTokenService.getToken();
  }

  /**
   * Obtener refresh token almacenado en localStorage
   * 
   * @returns Refresh token o null si no existe
   */
  getRefreshToken(): string | null {
    return this.jwtTokenService.getRefreshToken();
  }

  /**
   * Verificar si el usuario está autenticado
   * 
   * NOTA IMPORTANTE:
   * Los componentes deberían usar selectores del store en lugar de esto:
   * this.store.select(selectIsAuthenticated)
   * 
   * Este método verifica:
   * 1. Que exista un token en localStorage
   * 2. Que el token no esté expirado
   * 
   * @returns true si hay token válido y no expirado, false en caso contrario
   */
  isAuthenticated(): boolean {
    const token = this.jwtTokenService.getToken();
    if (!token) return false;
    return !this.jwtTokenService.isTokenExpired(token);
  }

  /**
   * Verificar si el token ha expirado
   * 
   * @param token - Token JWT (opcional, usa el actual si se omite)
   * @returns true si ha expirado, false si todavía es válido
   */
  isTokenExpired(token?: string): boolean {
    return this.jwtTokenService.isTokenExpired(token);
  }

  /**
   * Obtener fecha de expiración del token actual
   * 
   * @returns Objeto Date con la expiración, o null si no es válida
   */
  getTokenExpiration(): Date | null {
    return this.jwtTokenService.getTokenExpiration();
  }

  /**
   * Alias para isAuthenticated() - Verificar si el token es válido
   * Se mantiene para compatibilidad con componentes
   * 
   * @returns true si hay token válido y no expirado, false en caso contrario
   */
  isTokenValid(): boolean {
    return this.isAuthenticated();
  }

  /**
   * Obtener el estado actual de autenticación
   * 
   * @returns Estado actual de autenticación
   */
  getAuthState(): AuthState {
    return this.authStateSubject.getValue();
  }

  /**
   * Actualizar el estado de autenticación
   * (Uso interno del servicio)
   */
  private updateAuthState(state: Partial<AuthState>): void {
    const current = this.authStateSubject.getValue();
    this.authStateSubject.next({
      ...current,
      ...state
    });
  }

  /**
   * Cierra la sesión: borra el token y limpia el estado.
   */
  logout(): void {
    this.jwtTokenService.removeToken();
    this.authStateSubject.next({
      isAuthenticated: false,
      user: null,
      token: null,
      error: null
    });
  }
}
