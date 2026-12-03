import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/**
 * Guards: deciden si se puede entrar a una ruta. Son solo comodidad para el usuario (no mostrarle pantallas que no
 * le sirven): la seguridad real está en la API, que responde 401/403 igual.
 */

/** Pantallas del cliente: sin sesión → /ingresar; un admin → su lista de turnos. */
export const soloCliente: CanActivateFn = () => {
  const auth = inject(AuthService);
  if (!auth.token()) return inject(Router).parseUrl('/ingresar');
  return auth.esAdmin() ? inject(Router).parseUrl('/admin/turnos') : true;
};

/** Pantallas del admin: sin sesión → /ingresar; un cliente → /inicio. */
export const soloAdmin: CanActivateFn = () => {
  const auth = inject(AuthService);
  if (!auth.token()) return inject(Router).parseUrl('/ingresar');
  return auth.esAdmin() ? true : inject(Router).parseUrl('/inicio');
};

/** Para /ingresar y /registro: si ya hay sesión, no tiene sentido mostrarlas. */
export const soloSinSesion: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.token() ? inject(Router).parseUrl(auth.inicio()) : true;
};
