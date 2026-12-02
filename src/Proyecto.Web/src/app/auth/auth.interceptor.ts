import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Se mete en cada pedido HTTP:
 * - si hay sesión y el pedido va a nuestra API, agrega "Authorization: Bearer <token>";
 * - si la API contesta 401 (token vencido o inválido), cierra la sesión y manda a /ingresar.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const esApi = req.url.startsWith('/api/');
  const token = esApi ? auth.token() : null;

  const pedido = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

  return next(pedido).pipe(
    catchError((error: unknown) => {
      const esLogin = req.url === '/api/auth/login';
      if (error instanceof HttpErrorResponse && error.status === 401 && token && !esLogin) {
        auth.salir();
      }
      return throwError(() => error);
    }),
  );
};
