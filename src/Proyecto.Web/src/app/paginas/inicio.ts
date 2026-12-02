import { Component, inject, signal } from '@angular/core';
import { AuthService, UsuarioActual } from '../auth/auth.service';
import { mensajesDeError } from '../errores';

/** Pantalla de inicio del cliente. Pide sus datos a la API (con el token) para confirmar que la sesión es válida. */
@Component({
  selector: 'app-inicio',
  template: `
    @if (usuario(); as u) {
      <h1>Hola, {{ u.nombre }}</h1>
      <p>Pronto vas a poder pedir tu turno de instalación desde acá.</p>
    } @else if (error()) {
      <p class="alerta" role="alert">{{ error() }}</p>
    } @else {
      <p>Cargando…</p>
    }
  `,
})
export class InicioPagina {
  protected readonly usuario = signal<UsuarioActual | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    inject(AuthService)
      .yo()
      .subscribe({
        next: (u) => this.usuario.set(u),
        error: (e) => this.error.set(mensajesDeError(e)[0]),
      });
  }
}
