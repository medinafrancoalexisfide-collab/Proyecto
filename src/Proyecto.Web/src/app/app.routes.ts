import { Routes } from '@angular/router';
import { AdminTurnosPagina } from './admin/admin-turnos';
import { soloAdmin, soloCliente, soloSinSesion } from './auth/auth.guard';
import { IngresarPagina } from './paginas/ingresar';
import { ConsultaPagina } from './paginas/consulta';
import { InicioPagina } from './paginas/inicio';
import { MisTurnosPagina } from './paginas/mis-turnos';
import { PedirTurnoPagina } from './paginas/pedir-turno';
import { RegistroPagina } from './paginas/registro';
import { TurnoPedidoPagina } from './paginas/turno-pedido';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'inicio' },
  { path: 'inicio', component: InicioPagina, canActivate: [soloCliente], title: 'Inicio · Turnos' },
  { path: 'pedir-turno', component: PedirTurnoPagina, canActivate: [soloCliente], title: 'Pedir turno · Turnos' },
  { path: 'mis-turnos', component: MisTurnosPagina, canActivate: [soloCliente], title: 'Mis turnos · Turnos' },
  { path: 'turno-pedido', component: TurnoPedidoPagina, canActivate: [soloCliente], title: 'Turno pedido · Turnos' },
  { path: 'admin/turnos', component: AdminTurnosPagina, canActivate: [soloAdmin], title: 'Turnos (admin) · Turnos' },
  { path: 'consulta', component: ConsultaPagina, title: 'Consultar turno · Turnos' }, // pública: sin guard
  { path: 'ingresar', component: IngresarPagina, canActivate: [soloSinSesion], title: 'Ingresar · Turnos' },
  { path: 'registro', component: RegistroPagina, canActivate: [soloSinSesion], title: 'Crear cuenta · Turnos' },
  { path: '**', redirectTo: 'inicio' },
];
