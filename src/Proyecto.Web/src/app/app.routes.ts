import { Routes } from '@angular/router';
import { soloConSesion, soloSinSesion } from './auth/auth.guard';
import { IngresarPagina } from './paginas/ingresar';
import { InicioPagina } from './paginas/inicio';
import { RegistroPagina } from './paginas/registro';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'inicio' },
  { path: 'inicio', component: InicioPagina, canActivate: [soloConSesion], title: 'Inicio · Turnos' },
  { path: 'ingresar', component: IngresarPagina, canActivate: [soloSinSesion], title: 'Ingresar · Turnos' },
  { path: 'registro', component: RegistroPagina, canActivate: [soloSinSesion], title: 'Crear cuenta · Turnos' },
  { path: '**', redirectTo: 'inicio' },
];
