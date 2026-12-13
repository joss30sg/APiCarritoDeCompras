import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { authInterceptor } from './auth.interceptor';
import { environment } from '../../../environments/environment';

describe('authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()]
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    backend.verify();
    localStorage.clear();
  });

  it('agrega el token a las llamadas a la API', () => {
    localStorage.setItem('jwt_token', 'token-de-prueba');

    http.get(`${environment.apiUrl}/orders`).subscribe();

    const req = backend.expectOne(`${environment.apiUrl}/orders`);
    expect(req.request.headers.get('Authorization')).toBe('Bearer token-de-prueba');
    req.flush({});
  });

  it('no envía el token a login/registro ni a otros dominios', () => {
    localStorage.setItem('jwt_token', 'token-de-prueba');

    http.post(`${environment.apiUrl}/auth/login`, {}).subscribe();
    http.get('https://images.unsplash.com/foto.jpg').subscribe();

    expect(backend.expectOne(`${environment.apiUrl}/auth/login`).request.headers.has('Authorization')).toBe(false);
    expect(backend.expectOne('https://images.unsplash.com/foto.jpg').request.headers.has('Authorization')).toBe(false);
    backend.match(() => true).forEach(r => r.flush({}));
  });

  it('con 401 borra el token y lleva al login', () => {
    localStorage.setItem('jwt_token', 'token-vencido');
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    http.get(`${environment.apiUrl}/orders`).subscribe({ error: () => {} });
    backend.expectOne(`${environment.apiUrl}/orders`).flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(localStorage.getItem('jwt_token')).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login'], expect.anything());
  });
});
