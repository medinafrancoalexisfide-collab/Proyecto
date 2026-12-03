import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { fechaLarga } from '../turnos/fechas';
import { NOMBRE_ESTADO, TurnoPedido } from '../turnos/turnos.service';

/**
 * Confirmación después de pedir un turno. Los datos llegan en el "state" de la navegación (no en la URL).
 * Si se recarga la página ese state se pierde: el turno igual se ve en "Mis turnos".
 */
@Component({
  selector: 'app-turno-pedido',
  imports: [RouterLink],
  template: `
    @if (turno; as t) {
      <h1>¡Listo! Pediste tu turno</h1>
      <dl>
        <dt>Código de seguimiento</dt>
        <dd class="codigo">{{ t.codigo }}</dd>
        <dt>Fecha</dt>
        <dd>{{ largo(t.fecha) }}</dd>
        <dt>Estado</dt>
        <dd>{{ estado[t.estado] }}</dd>
      </dl>
      <p>Guardá el código: te sirve para consultar el estado de tu turno.</p>
    } @else {
      <h1>No hay un turno para mostrar</h1>
    }
    <p><a routerLink="/mis-turnos">Ver mis turnos</a> · <a routerLink="/inicio">Volver al inicio</a></p>
  `,
  styles: `
    dl { display: grid; grid-template-columns: auto 1fr; gap: 0.4rem 1rem; }
    dt { color: #555; }
    dd { margin: 0; font-weight: 500; }
    .codigo { font-family: ui-monospace, monospace; font-size: 1.3rem; letter-spacing: 0.08em; }
  `,
})
export class TurnoPedidoPagina {
  protected readonly turno = (history.state?.turno ?? null) as TurnoPedido | null;
  protected readonly largo = fechaLarga;
  protected readonly estado = NOMBRE_ESTADO;
}
