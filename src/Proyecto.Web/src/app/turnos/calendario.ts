import { Component, ElementRef, computed, inject, input, linkedSignal, model } from '@angular/core';
import { aFecha, aIso, diaDeSemana, esFinDeSemana, fechaAccesible, nombreMes, sumarDias } from './fechas';

interface Celda {
  iso: string;
  dia: number;
  elegible: boolean;
  tomada: boolean;
}

/**
 * Calendario de un mes para elegir el día del turno.
 * - Solo se pueden elegir días entre `desde` y `hasta`, de lunes a viernes y que no estén en `tomadas`.
 * - Teclado: Tab entra al calendario; las flechas saltan al día elegible anterior/siguiente (← → un día, ↑ ↓ una
 *   semana); Enter o Espacio lo eligen.
 * - `seleccion` es un model(): el padre lo lee y lo puede cambiar ([(seleccion)]).
 */
@Component({
  selector: 'app-calendario',
  template: `
    <div class="cabecera">
      <button type="button" class="nav" (click)="moverMes(-1)" [disabled]="!puedeRetroceder()" aria-label="Mes anterior">◀</button>
      <h2 id="titulo-mes" aria-live="polite">{{ titulo() }}</h2>
      <button type="button" class="nav" (click)="moverMes(1)" [disabled]="!puedeAvanzar()" aria-label="Mes siguiente">▶</button>
    </div>

    <table role="grid" aria-labelledby="titulo-mes">
      <thead>
        <tr>
          @for (d of diasSemana; track d.corto) { <th scope="col" [attr.abbr]="d.largo">{{ d.corto }}</th> }
        </tr>
      </thead>
      <tbody>
        @for (semana of semanas(); track $index) {
          <tr>
            @for (c of semana; track $index) {
              <td>
                @if (c) {
                  <button
                    type="button"
                    [attr.data-iso]="c.iso"
                    [disabled]="!c.elegible"
                    [class.tomada]="c.tomada"
                    [class.elegida]="c.iso === seleccion()"
                    [attr.aria-pressed]="c.iso === seleccion()"
                    [attr.aria-label]="etiqueta(c)"
                    [tabIndex]="c.iso === foco() ? 0 : -1"
                    (click)="elegir(c.iso)"
                    (keydown)="teclado($event, c.iso)"
                  >{{ c.dia }}</button>
                }
              </td>
            }
          </tr>
        }
      </tbody>
    </table>

    <p class="referencias">
      <span class="muestra libre"></span> libre
      <span class="muestra tomada"></span> tomado
      <span class="muestra no"></span> no disponible
    </p>
  `,
  styleUrl: './calendario.css',
})
export class Calendario {
  readonly desde = input.required<string>();
  readonly hasta = input.required<string>();
  readonly tomadas = input<string[]>([]);
  readonly seleccion = model<string | null>(null);

  private readonly host: ElementRef<HTMLElement> = inject(ElementRef);

  protected readonly diasSemana = [
    { corto: 'Lu', largo: 'lunes' }, { corto: 'Ma', largo: 'martes' }, { corto: 'Mi', largo: 'miércoles' },
    { corto: 'Ju', largo: 'jueves' }, { corto: 'Vi', largo: 'viernes' }, { corto: 'Sá', largo: 'sábado' },
    { corto: 'Do', largo: 'domingo' },
  ];

  private readonly tomadasSet = computed(() => new Set(this.tomadas()));

  /** Mes visible como "2026-12". Arranca en el mes de `desde` (y se reinicia si `desde` cambia). */
  protected readonly mes = linkedSignal(() => this.desde().slice(0, 7));

  protected readonly titulo = computed(() => {
    const [a, m] = this.mes().split('-').map(Number);
    const t = nombreMes(a, m);
    return t.charAt(0).toUpperCase() + t.slice(1);
  });

  protected readonly puedeRetroceder = computed(() => this.mes() > this.desde().slice(0, 7));
  protected readonly puedeAvanzar = computed(() => this.mes() < this.hasta().slice(0, 7));

  /** Grilla del mes: semanas de lunes a domingo; null = casillero vacío antes del día 1 o después del último. */
  protected readonly semanas = computed<(Celda | null)[][]>(() => {
    const primero = `${this.mes()}-01`;
    const f = aFecha(primero);
    const diasDelMes = new Date(Date.UTC(f.getUTCFullYear(), f.getUTCMonth() + 1, 0)).getUTCDate();

    const celdas: (Celda | null)[] = Array(diaDeSemana(primero)).fill(null);
    for (let d = 0; d < diasDelMes; d++) {
      const iso = sumarDias(primero, d);
      const tomada = this.tomadasSet().has(iso);
      celdas.push({ iso, dia: d + 1, tomada, elegible: this.esElegible(iso) });
    }
    while (celdas.length % 7) celdas.push(null);

    const semanas = [];
    for (let i = 0; i < celdas.length; i += 7) semanas.push(celdas.slice(i, i + 7));
    return semanas;
  });

  /** El único día del mes al que se llega con Tab: el elegido, o si no, el primero elegible. */
  protected readonly foco = computed(() => {
    const sel = this.seleccion();
    if (sel && sel.startsWith(this.mes())) return sel;
    return this.semanas().flat().find((c) => c?.elegible)?.iso ?? null;
  });

  protected esElegible(iso: string): boolean {
    return iso >= this.desde() && iso <= this.hasta() && !esFinDeSemana(iso) && !this.tomadasSet().has(iso);
  }

  protected etiqueta(c: Celda): string {
    const texto = fechaAccesible(c.iso);
    if (c.tomada) return `${texto}, tomado`;
    if (!c.elegible) return `${texto}, no disponible`;
    return c.iso === this.seleccion() ? `${texto}, elegido` : texto;
  }

  protected moverMes(delta: number): void {
    const [a, m] = this.mes().split('-').map(Number);
    this.mes.set(aIso(new Date(Date.UTC(a, m - 1 + delta, 1))).slice(0, 7));
  }

  protected elegir(iso: string): void {
    if (this.esElegible(iso)) this.seleccion.set(iso);
  }

  protected teclado(evento: KeyboardEvent, iso: string): void {
    const paso = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 }[evento.key];
    if (!paso) return;
    evento.preventDefault();

    // Busca el próximo día elegible en esa dirección, sin salirse del rango permitido.
    let destino = sumarDias(iso, paso);
    while (destino >= this.desde() && destino <= this.hasta() && !this.esElegible(destino)) {
      destino = sumarDias(destino, Math.sign(paso));
    }
    if (!this.esElegible(destino)) return;

    this.mes.set(destino.slice(0, 7));
    // Esperamos a que Angular dibuje el mes nuevo y movemos el foco al botón de ese día.
    setTimeout(() => this.host.nativeElement.querySelector<HTMLButtonElement>(`[data-iso="${destino}"]`)?.focus());
  }
}
