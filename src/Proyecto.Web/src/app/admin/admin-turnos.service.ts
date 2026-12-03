import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { EstadoTurno } from '../turnos/turnos.service';

/** Filtro de la lista: un estado, los tres activos o todos. */
export type FiltroEstado = EstadoTurno | 'Activos' | 'Todos';

export interface TurnoAdmin {
  id: number;
  codigo: string; // "K7QM-3XPA"
  fecha: string; // ISO "2026-12-10"
  estado: EstadoTurno;
  /** A qué estados puede pasar hoy. Lo calcula la API: acá no se repiten las reglas. */
  estadosPosibles: EstadoTurno[];
  direccion: string;
  localidad: string;
  observaciones: string | null;
  cliente: { nombre: string; apellido: string; cuit: string | null; telefono: string; email: string };
  actualizadoEn: string;
}

/** Habla con /api/admin/turnos. */
@Injectable({ providedIn: 'root' })
export class AdminTurnosService {
  private readonly http = inject(HttpClient);

  listar(estado: FiltroEstado): Observable<TurnoAdmin[]> {
    return this.http.get<TurnoAdmin[]>('/api/admin/turnos', { params: new HttpParams().set('estado', estado) });
  }

  /** estadoActual = el que el admin estaba viendo; si cambió mientras tanto, la API responde 409. */
  cambiarEstado(id: number, estadoActual: EstadoTurno, estado: EstadoTurno): Observable<TurnoAdmin> {
    return this.http.put<TurnoAdmin>(`/api/admin/turnos/${id}/estado`, { estadoActual, estado });
  }
}
