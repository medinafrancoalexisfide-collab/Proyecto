import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { mensajesDeError } from '../errores';
import { fechaLarga } from '../turnos/fechas';
import { NOMBRE_ESTADO, ResultadoConsulta, TurnosService } from '../turnos/turnos.service';

type Modo = 'codigo' | 'cuit';

/**
 * Consulta pública: sin sesión, por código o por CUIT. Muestra solo fecha y estado (la API no devuelve nada más).
 */
@Component({
  selector: 'app-consulta',
  imports: [FormsModule, RouterLink],
  template: `
    <h1>Consultar turno</h1>
    <p>Sin iniciar sesión: escribí el código de seguimiento o el CUIT y te mostramos la fecha y el estado.</p>

    <form (ngSubmit)="consultar()" novalidate>
      <fieldset class="modo">
        <legend>Consultar por</legend>
        <label><input type="radio" name="modo" value="codigo" [ngModel]="modo()" (ngModelChange)="cambiarModo($event)" /> Código</label>
        <label><input type="radio" name="modo" value="cuit" [ngModel]="modo()" (ngModelChange)="cambiarModo($event)" /> CUIT</label>
      </fieldset>

      @if (modo() === 'codigo') {
        <label>
          Código de seguimiento
          <input name="codigo" [(ngModel)]="codigo" placeholder="K7QM-3XPA" autocomplete="off" autocapitalize="characters"
            maxlength="12" />
        </label>
      } @else {
        <label>
          CUIT
          <input name="cuit" [(ngModel)]="cuit" placeholder="20-12345678-9" inputmode="numeric" autocomplete="off"
            maxlength="13" />
        </label>
      }

      @if (error()) { <p class="alerta" role="alert">{{ error() }}</p> }

      <button type="submit" [disabled]="consultando()">{{ consultando() ? 'Consultando…' : 'Consultar' }}</button>
    </form>

    @if (resultado(); as r) {
      <section class="resultado" aria-live="polite" aria-label="Resultado de la consulta">
        <p class="fecha">{{ largo(r.fecha) }}</p>
        <p>Estado: <span [class]="'estado ' + r.estado">{{ estado[r.estado] }}</span></p>
      </section>
    }

    @if (!auth.conSesion()) {
      <p>¿Sos cliente? <a routerLink="/ingresar">Ingresá</a> para ver todos tus turnos.</p>
    }
  `,
  styles: `
    .modo { display: flex; gap: 1.25rem; border: none; padding: 0; margin: 0 0 0.25rem; }
    .modo legend { padding: 0; margin-bottom: 0.25rem; font-size: 0.9rem; }
    .modo label { flex-direction: row; align-items: center; gap: 0.35rem; font-size: 1rem; }
    .resultado { margin-top: 1rem; padding: 0.75rem 1rem; border: 1px solid var(--primario); border-radius: 8px; }
    .resultado p { margin: 0.25rem 0; }
    .fecha { font-weight: 600; font-size: 1.1rem; }
    .estado { display: inline-block; padding: 0.1rem 0.5rem; border-radius: 999px; background: #eee; }
    .estado.EnEspera { background: #fff4d6; }
    .estado.EnPresupuesto { background: #e3eefc; }
    .estado.Confirmado { background: #d9f2e1; }
    .estado.Instalado { background: #d0e8d6; color: #1d5e20; }
    .estado.Cancelado { background: #f1f1f1; color: #666; }
  `,
})
export class ConsultaPagina {
  private readonly turnos = inject(TurnosService);
  protected readonly auth = inject(AuthService);

  protected readonly modo = signal<Modo>('codigo');
  protected codigo = '';
  protected cuit = '';
  protected readonly consultando = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly resultado = signal<ResultadoConsulta | null>(null);

  protected readonly largo = fechaLarga;
  protected readonly estado = NOMBRE_ESTADO;

  protected cambiarModo(modo: Modo): void {
    this.modo.set(modo);
    this.error.set(null);
    this.resultado.set(null);
  }

  protected consultar(): void {
    const valor = (this.modo() === 'codigo' ? this.codigo : this.cuit).trim();
    if (!valor) {
      this.error.set(this.modo() === 'codigo' ? 'Escribí el código de seguimiento.' : 'Escribí el CUIT.');
      return;
    }

    this.consultando.set(true);
    this.error.set(null);
    this.resultado.set(null);
    this.turnos.consultar(this.modo() === 'codigo' ? { codigo: valor } : { cuit: valor }).subscribe({
      next: (r) => {
        this.resultado.set(r);
        this.consultando.set(false);
      },
      error: (e) => {
        this.error.set(mensajesDeError(e)[0]);
        this.consultando.set(false);
      },
    });
  }
}
