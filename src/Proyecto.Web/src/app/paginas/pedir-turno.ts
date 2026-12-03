import { Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { mensajesDeError } from '../errores';
import { Calendario } from '../turnos/calendario';
import { fechaLarga } from '../turnos/fechas';
import { Disponibilidad, TurnosService } from '../turnos/turnos.service';

@Component({
  selector: 'app-pedir-turno',
  imports: [ReactiveFormsModule, RouterLink, Calendario],
  template: `
    <h1>Pedir turno</h1>

    @if (disponibilidad(); as d) {
      <p>Elegí el día de la visita e instalación. Atendemos de lunes a viernes, un cliente por día.</p>

      <app-calendario [desde]="d.desde" [hasta]="d.hasta" [tomadas]="d.tomadas" [(seleccion)]="fecha" />

      <form [formGroup]="form" (ngSubmit)="enviar()" novalidate>
        @if (errores().length) {
          <div class="alerta" role="alert">
            @for (e of errores(); track e) { <p>{{ e }}</p> }
            @if (conTurnoActivo()) { <p><a routerLink="/mis-turnos">Ver mis turnos</a></p> }
          </div>
        }

        <p class="elegida" aria-live="polite">
          @if (fecha(); as f) { Fecha elegida: <strong>{{ largo(f) }}</strong> }
          @else { Todavía no elegiste una fecha. }
        </p>

        <label>Dirección <input formControlName="direccion" autocomplete="street-address" /></label>
        @if (invalido('direccion')) { <small class="error">La dirección es obligatoria.</small> }

        <label>Localidad <input formControlName="localidad" autocomplete="address-level2" /></label>
        @if (invalido('localidad')) { <small class="error">La localidad es obligatoria.</small> }

        <label>
          Observaciones (opcional)
          <textarea formControlName="observaciones" rows="3" maxlength="500"
            placeholder="Ej.: piso, cómo llegar, horario preferido"></textarea>
        </label>

        <button type="submit" [disabled]="enviando()">{{ enviando() ? 'Enviando…' : 'Pedir turno' }}</button>
      </form>
    } @else if (errorCarga()) {
      <p class="alerta" role="alert">{{ errorCarga() }}</p>
      <p><a routerLink="/inicio">Volver al inicio</a></p>
    } @else {
      <p>Cargando fechas disponibles…</p>
    }
  `,
  styles: `
    app-calendario { margin: 1rem 0; }
    .elegida { margin: 0.5rem 0; }
    textarea { padding: 0.55rem 0.6rem; font: inherit; border: 1px solid #aaa; border-radius: 6px; resize: vertical; }
  `,
})
export class PedirTurnoPagina {
  private readonly turnos = inject(TurnosService);
  private readonly router = inject(Router);

  protected readonly disponibilidad = signal<Disponibilidad | null>(null);
  protected readonly errorCarga = signal<string | null>(null);
  protected readonly fecha = signal<string | null>(null);
  protected readonly enviando = signal(false);
  protected readonly errores = signal<string[]>([]);
  protected readonly largo = fechaLarga;
  /** El error de "ya tenés un turno activo" trae un enlace a Mis turnos, para verlo o cancelarlo. */
  protected readonly conTurnoActivo = computed(() => this.errores().some((e) => e.startsWith('Ya tenés un turno activo')));

  protected readonly form = inject(NonNullableFormBuilder).group({
    direccion: ['', [Validators.required, Validators.maxLength(200)]],
    localidad: ['', [Validators.required, Validators.maxLength(100)]],
    observaciones: ['', Validators.maxLength(500)],
  });

  constructor() {
    this.cargar();
  }

  private cargar(): void {
    this.turnos.disponibilidad().subscribe({
      next: (d) => this.disponibilidad.set(d),
      error: (e) => this.errorCarga.set(mensajesDeError(e)[0]),
    });
  }

  protected invalido(campo: 'direccion' | 'localidad'): boolean {
    const c = this.form.controls[campo];
    return c.invalid && c.touched;
  }

  protected enviar(): void {
    const fecha = this.fecha();
    if (!fecha || this.form.invalid) {
      this.form.markAllAsTouched();
      this.errores.set(fecha ? [] : ['Elegí una fecha en el calendario.']);
      return;
    }

    this.enviando.set(true);
    this.errores.set([]);
    const { direccion, localidad, observaciones } = this.form.getRawValue();
    this.turnos.pedir({ fecha, direccion, localidad, observaciones: observaciones || null }).subscribe({
      next: (turno) => this.router.navigateByUrl('/turno-pedido', { state: { turno } }),
      error: (e: unknown) => {
        this.errores.set(mensajesDeError(e));
        this.enviando.set(false);
        // Si alguien tomó la fecha mientras tanto, refrescamos el calendario para que aparezca tomada.
        if (e instanceof HttpErrorResponse && e.status === 409) {
          this.fecha.set(null);
          this.cargar();
        }
      },
    });
  }
}
