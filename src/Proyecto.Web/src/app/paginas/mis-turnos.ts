import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { mensajesDeError } from '../errores';
import { fechaLarga } from '../turnos/fechas';
import { MiTurno, NOMBRE_ESTADO, TurnosService } from '../turnos/turnos.service';

/**
 * Mis turnos: todos los turnos del cliente (el activo y los anteriores) y el botón para cancelar el activo.
 * Si se puede cancelar lo dice la API (puedeCancelar): acá no se repite la regla.
 */
@Component({
  selector: 'app-mis-turnos',
  imports: [RouterLink],
  template: `
    <h1>Mis turnos</h1>

    @if (aviso()) { <p class="aviso" role="status">{{ aviso() }}</p> }
    @if (error()) { <p class="alerta" role="alert">{{ error() }}</p> }

    @if (turnos(); as lista) {
      @if (lista.length === 0) {
        <p>Todavía no pediste ningún turno.</p>
      }
      @for (t of lista; track t.codigo) {
        <article class="turno" [class.activo]="t.puedeCancelar" [attr.aria-label]="'Turno ' + t.codigo">
          <div class="cabecera">
            <span class="codigo">{{ t.codigo }}</span>
            <span [class]="'estado ' + t.estado">{{ nombre(t.estado) }}</span>
          </div>
          <p class="fecha">{{ largo(t.fecha) }}</p>
          <p>{{ t.direccion }}, {{ t.localidad }}</p>
          @if (t.observaciones) { <p class="obs">Obs.: {{ t.observaciones }}</p> }
          @if (t.puedeCancelar) {
            <button type="button" class="secundario" [disabled]="cancelando()" (click)="cancelar(t)">
              {{ cancelando() ? 'Cancelando…' : 'Cancelar turno' }}
            </button>
          }
        </article>
      }
      @if (!tieneActivo()) {
        <a class="boton" routerLink="/pedir-turno">Pedir turno</a>
      }
    } @else if (!error()) {
      <p>Cargando tus turnos…</p>
    }
    <p><a routerLink="/inicio">Volver al inicio</a></p>
  `,
  styles: `
    .turno { margin: 0.75rem 0; padding: 0.75rem 1rem; border: 1px solid #ddd; border-radius: 8px; }
    .turno.activo { border-color: var(--primario); }
    .turno p { margin: 0.25rem 0; }
    .cabecera { display: flex; justify-content: space-between; align-items: center; gap: 0.5rem; }
    .codigo { font-family: ui-monospace, monospace; font-size: 1.05rem; letter-spacing: 0.05em; }
    .fecha { font-weight: 500; }
    .obs { color: #555; font-size: 0.9rem; }
    .turno button { margin-top: 0.5rem; }
    .estado { display: inline-block; padding: 0.1rem 0.5rem; border-radius: 999px; background: #eee; font-size: 0.9rem; }
    .estado.EnEspera { background: #fff4d6; }
    .estado.EnPresupuesto { background: #e3eefc; }
    .estado.Confirmado { background: #d9f2e1; }
    .estado.Instalado { background: #d0e8d6; color: #1d5e20; }
    .estado.Cancelado { background: #f1f1f1; color: #666; }
  `,
})
export class MisTurnosPagina {
  private readonly api = inject(TurnosService);

  protected readonly turnos = signal<MiTurno[] | null>(null);
  protected readonly cancelando = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly aviso = signal<string | null>(null);
  protected readonly tieneActivo = computed(() => this.turnos()?.some((t) => t.puedeCancelar) ?? false);

  protected readonly largo = fechaLarga;
  protected readonly nombre = (e: MiTurno['estado']) => NOMBRE_ESTADO[e];

  constructor() {
    this.cargar();
  }

  protected cancelar(t: MiTurno): void {
    // No tiene vuelta atrás: se pide confirmación.
    if (!confirm(`¿Cancelar el turno del ${fechaLarga(t.fecha)} (${t.codigo})? No se puede deshacer.`)) return;

    this.cancelando.set(true);
    this.error.set(null);
    this.aviso.set(null);
    this.api.cancelar(t.codigo).subscribe({
      next: () => {
        this.cancelando.set(false);
        this.aviso.set(`Cancelaste el turno ${t.codigo}. La fecha quedó libre y podés pedir otro.`);
        this.cargar();
      },
      error: (e: unknown) => {
        this.cancelando.set(false);
        this.error.set(mensajesDeError(e)[0]);
        // 409: el turno cambió (ej. el admin lo movió); recargamos para mostrar el estado real.
        if (e instanceof HttpErrorResponse && e.status === 409) this.cargar();
      },
    });
  }

  private cargar(): void {
    this.api.misTurnos().subscribe({
      next: (lista) => this.turnos.set(lista),
      error: (e) => this.error.set(mensajesDeError(e)[0]),
    });
  }
}
