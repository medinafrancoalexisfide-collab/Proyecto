import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';

export interface Sesion {
  token: string;
  expira: string; // fecha ISO
  nombre: string;
  rol: string;
}

export interface Registro {
  nombre: string;
  apellido: string;
  cuit: string;
  telefono: string;
  email: string;
  password: string;
}

export interface UsuarioActual {
  nombre: string;
  apellido: string;
  email: string;
  rol: string;
}

const CLAVE_STORAGE = 'sesion';

/**
 * Maneja la sesión: registro, login, logout y el token guardado.
 * El token se guarda en localStorage para que la sesión sobreviva a recargar la página.
 * Riesgo conocido (ver CLAUDE.md): un XSS podría leerlo; lo mitigan el escape de Angular y la cabecera CSP.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly sesion = signal<Sesion | null>(leerSesionGuardada());

  /** Datos visibles de la sesión actual (o null). Los componentes leen esto, no localStorage. */
  readonly actual = this.sesion.asReadonly();
  readonly conSesion = computed(() => this.sesion() !== null);
  readonly esAdmin = computed(() => this.sesion()?.rol === 'Administrador');

  /** Pantalla de entrada según el rol: el admin va a la lista de turnos; el cliente, a su inicio. */
  inicio(): string {
    return this.esAdmin() ? '/admin/turnos' : '/inicio';
  }

  token(): string | null {
    const s = this.sesion();
    if (s && vencida(s)) {
      this.cerrar();
      return null;
    }
    return s?.token ?? null;
  }

  registrar(datos: Registro): Observable<Sesion> {
    return this.http.post<Sesion>('/api/auth/registro', datos).pipe(tap((s) => this.guardar(s)));
  }

  ingresar(email: string, password: string): Observable<Sesion> {
    return this.http.post<Sesion>('/api/auth/login', { email, password }).pipe(tap((s) => this.guardar(s)));
  }

  yo(): Observable<UsuarioActual> {
    return this.http.get<UsuarioActual>('/api/auth/yo');
  }

  /** Cierra la sesión y vuelve a la pantalla de ingreso. */
  salir(): void {
    this.cerrar();
    this.router.navigateByUrl('/ingresar');
  }

  private guardar(s: Sesion): void {
    localStorage.setItem(CLAVE_STORAGE, JSON.stringify(s));
    this.sesion.set(s);
  }

  private cerrar(): void {
    localStorage.removeItem(CLAVE_STORAGE);
    this.sesion.set(null);
  }
}

function vencida(s: Sesion): boolean {
  return new Date(s.expira).getTime() <= Date.now();
}

function leerSesionGuardada(): Sesion | null {
  try {
    const texto = localStorage.getItem(CLAVE_STORAGE);
    if (!texto) return null;
    const s = JSON.parse(texto) as Sesion;
    if (!s.token || vencida(s)) {
      localStorage.removeItem(CLAVE_STORAGE);
      return null;
    }
    return s;
  } catch {
    localStorage.removeItem(CLAVE_STORAGE);
    return null;
  }
}
