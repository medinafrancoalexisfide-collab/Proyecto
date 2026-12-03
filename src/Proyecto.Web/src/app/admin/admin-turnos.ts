import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { mensajesDeError } from '../errores';
import { fechaCorta } from '../turnos/fechas';
import { EstadoTurno, NOMBRE_ESTADO } from '../turnos/turnos.service';
import { AdminTurnosService, FiltroEstado, TurnoAdmin } from './admin-turnos.service';

/**
 * Lista de turnos para el admin: filtra por estado y cambia el estado de cada uno.
 * Las opciones del desplegable vienen de la API (estadosPosibles), así la regla vive en un solo lugar.
 */
@Component({
  selector: 'app-admin-turnos',
  host: { class: 'pagina-ancha' },
  template: `
    <div class="titulo">
      <h1>Turnos</h1>
      <label class="filtro">
        Mostrar
        <select [value]="filtro()" (change)="filtrar($any($event.target).value)">
          @for (f of filtros; track f.valor) { <option [value]="f.valor">{{ f.nombre }}</option> }
        </select>
      </label>
    </div>

    @if (aviso()) { <p class="aviso" role="status">{{ aviso() }}</p> }
    @if (error()) { <p class="alerta" role="alert">{{ error() }}</p> }

    @if (turnos(); as lista) {
      @if (lista.length === 0) {
        <p>No hay turnos {{ filtro() === 'Todos' ? '' : 'con ese estado' }}.</p>
      } @else {
        <div class="tabla">
          <table>
            <thead>
              <tr>
                <th scope="col">Fecha</th>
                <th scope="col">Código</th>
                <th scope="col">Cliente</th>
                <th scope="col">Dirección</th>
                <th scope="col">Estado</th>
                <th scope="col">Cambiar a</th>
              </tr>
            </thead>
            <tbody>
              @for (t of lista; track t.id) {
                <tr>
                  <td class="nowrap">{{ corta(t.fecha) }}</td>
                  <td class="codigo">{{ t.codigo }}</td>
                  <td>
                    <strong>{{ t.cliente.apellido }}, {{ t.cliente.nombre }}</strong>
                    @if (t.cliente.cuit) { <br /><small>CUIT {{ cuit(t.cliente.cuit) }}</small> }
                    <br /><a [href]="'tel:' + t.cliente.telefono">{{ t.cliente.telefono }}</a>
                    <br /><small>{{ t.cliente.email }}</small>
                  </td>
                  <td>
                    {{ t.direccion }}, {{ t.localidad }}
                    @if (t.observaciones) { <br /><small>Obs.: {{ t.observaciones }}</small> }
                  </td>
                  <td><span [class]="'estado ' + t.estado">{{ nombre(t.estado) }}</span></td>
                  <td>
                    @if (t.estadosPosibles.length) {
                      <div class="cambiar">
                        <select #nuevo [attr.aria-label]="'Nuevo estado para el turno ' + t.codigo">
                          @for (e of t.estadosPosibles; track e) { <option [value]="e">{{ nombre(e) }}</option> }
                        </select>
                        <button type="button" [disabled]="cambiando() === t.id" (click)="cambiar(t, $any(nuevo.value))">
                          {{ cambiando() === t.id ? 'Cambiando…' : 'Cambiar' }}
                        </button>
                      </div>
                    } @else {
                      <span class="sin-cambios">—</span>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    } @else if (!error()) {
      <p>Cargando turnos…</p>
    }
  `,
  styles: `
    .titulo { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 0.5rem 1rem; }
    .filtro { flex-direction: row; align-items: center; gap: 0.5rem; }
    .tabla { overflow-x: auto; margin-top: 1rem; }
    table { width: 100%; border-collapse: collapse; font-size: 0.9rem; }
    th, td { padding: 0.5rem; text-align: left; vertical-align: top; border-bottom: 1px solid #e3e3e3; }
    th { font-size: 0.8rem; color: #555; }
    small { color: #555; }
    .nowrap, .codigo { white-space: nowrap; }
    .codigo { font-family: ui-monospace, monospace; }
    .estado { display: inline-block; padding: 0.1rem 0.5rem; border-radius: 999px; background: #eee; white-space: nowrap; }
    .estado.EnEspera { background: #fff4d6; }
    .estado.EnPresupuesto { background: #e3eefc; }
    .estado.Confirmado { background: #d9f2e1; }
    .estado.Instalado { background: #d0e8d6; color: #1d5e20; }
    .estado.Cancelado { background: #f1f1f1; color: #666; text-decoration: line-through; }
    .cambiar { display: flex; gap: 0.4rem; align-items: center; }
    .cambiar button { margin: 0; padding: 0.45rem 0.75rem; }
    .sin-cambios { color: #888; }
  `,
})
export class AdminTurnosPagina {
  private readonly api = inject(AdminTurnosService);

  protected readonly filtros: { valor: FiltroEstado; nombre: string }[] = [
    { valor: 'Activos', nombre: 'Activos' },
    { valor: 'EnEspera', nombre: NOMBRE_ESTADO.EnEspera },
    { valor: 'EnPresupuesto', nombre: NOMBRE_ESTADO.EnPresupuesto },
    { valor: 'Confirmado', nombre: NOMBRE_ESTADO.Confirmado },
    { valor: 'Instalado', nombre: NOMBRE_ESTADO.Instalado },
    { valor: 'Cancelado', nombre: NOMBRE_ESTADO.Cancelado },
    { valor: 'Todos', nombre: 'Todos' },
  ];

  protected readonly filtro = signal<FiltroEstado>('Activos');
  protected readonly turnos = signal<TurnoAdmin[] | null>(null);
  protected readonly cambiando = signal<number | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly aviso = signal<string | null>(null);

  protected readonly corta = fechaCorta;
  protected readonly nombre = (e: EstadoTurno) => NOMBRE_ESTADO[e];
  protected readonly cuit = (c: string) => `${c.slice(0, 2)}-${c.slice(2, 10)}-${c.slice(10)}`;

  constructor() {
    this.cargar();
  }

  protected filtrar(valor: FiltroEstado): void {
    this.filtro.set(valor);
    this.aviso.set(null);
    this.cargar();
  }

  protected cambiar(t: TurnoAdmin, nuevo: EstadoTurno): void {
    // Cancelado e Instalado son finales: se pide confirmación porque no hay vuelta atrás.
    if ((nuevo === 'Cancelado' || nuevo === 'Instalado') &&
        !confirm(`¿Pasar el turno ${t.codigo} (${t.cliente.apellido}) a ${this.nombre(nuevo)}? No se puede deshacer.`)) {
      return;
    }

    this.cambiando.set(t.id);
    this.error.set(null);
    this.aviso.set(null);
    this.api.cambiarEstado(t.id, t.estado, nuevo).subscribe({
      next: (actualizado) => {
        this.cambiando.set(null);
        this.aviso.set(`Turno ${actualizado.codigo}: ahora está ${this.nombre(actualizado.estado)}.`);
        this.cargar();
      },
      error: (e: unknown) => {
        this.cambiando.set(null);
        this.error.set(mensajesDeError(e)[0]);
        // 409: el turno cambió o el cambio no vale; recargamos para mostrar el estado real.
        if (e instanceof HttpErrorResponse && e.status === 409) this.cargar();
      },
    });
  }

  private cargar(): void {
    this.api.listar(this.filtro()).subscribe({
      next: (lista) => this.turnos.set(lista),
      error: (e) => this.error.set(mensajesDeError(e)[0]),
    });
  }
}
