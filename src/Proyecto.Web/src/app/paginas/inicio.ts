import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService, UsuarioActual } from '../auth/auth.service';
import { mensajesDeError } from '../errores';

/** Pantalla de inicio del cliente. Pide sus datos a la API (con el token) para confirmar que la sesión es válida. */
@Component({
  selector: 'app-inicio',
  imports: [RouterLink],
  template: `
    @if (usuario(); as u) {
      <h1>Hola, {{ u.nombre }}</h1>
      <p>Pedí tu turno de visita e instalación. Atendemos de lunes a viernes, un cliente por día.</p>
      <p class="acciones">
        <a class="boton" routerLink="/pedir-turno">Pedir turno de instalación</a>
        <a class="boton secundario" routerLink="/mis-turnos">Mis turnos</a>
      </p>
    } @else if (error()) {
      <p class="alerta" role="alert">{{ error() }}</p>
    } @else {
      <p>Cargando…</p>
    }
  `,
  styles: `.acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; } .acciones a { margin: 0; }`,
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
