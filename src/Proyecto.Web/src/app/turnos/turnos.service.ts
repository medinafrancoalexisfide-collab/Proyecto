import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type EstadoTurno = 'EnEspera' | 'EnPresupuesto' | 'Confirmado' | 'Instalado' | 'Cancelado';

export const NOMBRE_ESTADO: Record<EstadoTurno, string> = {
  EnEspera: 'En espera',
  EnPresupuesto: 'En presupuesto',
  Confirmado: 'Confirmado',
  Instalado: 'Instalado',
  Cancelado: 'Cancelado',
};

export interface Disponibilidad {
  desde: string; // ISO "2026-12-03"
  hasta: string;
  tomadas: string[];
}

export interface PedidoTurno {
  fecha: string;
  direccion: string;
  localidad: string;
  observaciones: string | null;
}

export interface TurnoPedido {
  codigo: string; // "K7QM-3XPA"
  fecha: string;
  estado: EstadoTurno;
}

export interface MiTurno {
  codigo: string;
  fecha: string;
  estado: EstadoTurno;
  direccion: string;
  localidad: string;
  observaciones: string | null;
  /** Lo calcula la API: true solo en el turno activo. */
  puedeCancelar: boolean;
}

/** Lo único que muestra la consulta pública. */
export interface ResultadoConsulta {
  fecha: string;
  estado: EstadoTurno;
}

/** Habla con /api/turnos (y con /api/consulta, la consulta pública). */
@Injectable({ providedIn: 'root' })
export class TurnosService {
  private readonly http = inject(HttpClient);

  disponibilidad(): Observable<Disponibilidad> {
    return this.http.get<Disponibilidad>('/api/turnos/disponibilidad');
  }

  pedir(pedido: PedidoTurno): Observable<TurnoPedido> {
    return this.http.post<TurnoPedido>('/api/turnos', pedido);
  }

  /** Por código o por CUIT (uno de los dos). Va en el cuerpo de un POST para que el CUIT no quede en la URL. */
  consultar(dato: { codigo: string } | { cuit: string }): Observable<ResultadoConsulta> {
    return this.http.post<ResultadoConsulta>('/api/consulta', dato);
  }

  misTurnos(): Observable<MiTurno[]> {
    return this.http.get<MiTurno[]>('/api/turnos/mios');
  }

  cancelar(codigo: string): Observable<MiTurno> {
    return this.http.post<MiTurno>(`/api/turnos/${encodeURIComponent(codigo)}/cancelar`, null);
  }
}
