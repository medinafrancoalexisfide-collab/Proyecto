import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Deja entrar a la ruta solo con sesión; si no, manda a /ingresar. */
export const soloConSesion: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.token() ? true : inject(Router).parseUrl('/ingresar');
};

/** Para /ingresar y /registro: si ya hay sesión, no tiene sentido mostrarlas. */
export const soloSinSesion: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.token() ? inject(Router).parseUrl('/inicio') : true;
};
