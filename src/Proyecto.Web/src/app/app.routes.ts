import { Routes } from '@angular/router';
import { soloConSesion, soloSinSesion } from './auth/auth.guard';
import { IngresarPagina } from './paginas/ingresar';
import { InicioPagina } from './paginas/inicio';
import { PedirTurnoPagina } from './paginas/pedir-turno';
import { RegistroPagina } from './paginas/registro';
import { TurnoPedidoPagina } from './paginas/turno-pedido';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'inicio' },
  { path: 'inicio', component: InicioPagina, canActivate: [soloConSesion], title: 'Inicio · Turnos' },
  { path: 'pedir-turno', component: PedirTurnoPagina, canActivate: [soloConSesion], title: 'Pedir turno · Turnos' },
  { path: 'turno-pedido', component: TurnoPedidoPagina, canActivate: [soloConSesion], title: 'Turno pedido · Turnos' },
  { path: 'ingresar', component: IngresarPagina, canActivate: [soloSinSesion], title: 'Ingresar · Turnos' },
  { path: 'registro', component: RegistroPagina, canActivate: [soloSinSesion], title: 'Crear cuenta · Turnos' },
  { path: '**', redirectTo: 'inicio' },
];
