import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface Salud {
  estado: string;
  version: string;
}

/** Habla con GET /api/salud. Los componentes no usan HttpClient directo: pasan por servicios como este. */
@Injectable({ providedIn: 'root' })
export class SaludService {
  private readonly http = inject(HttpClient);

  obtener(): Observable<Salud> {
    return this.http.get<Salud>('/api/salud');
  }
}
