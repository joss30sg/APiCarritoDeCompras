import { ApplicationConfig, provideZonelessChangeDetection } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';

import { routes } from './app.routes';
import { authInterceptor } from './infrastructure/interceptors/auth.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    // Sin zone.js: Angular actualiza la vista con señales, eventos y markForCheck()
    provideZonelessChangeDetection(),
    provideRouter(routes),
    // El interceptor agrega el token JWT y maneja la sesión vencida (401)
    provideHttpClient(withInterceptors([authInterceptor]))
  ]
};
