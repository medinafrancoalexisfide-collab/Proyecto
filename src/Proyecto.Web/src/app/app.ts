import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { AuthService } from './auth/auth.service';
import { SaludService } from './salud.service';

/** Marco de la app: barra superior (ingresar / hola + salir), la página actual y el pie con la versión. */
@Component({
  imports: [RouterOutlet, RouterLink],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly version = signal<string | null>(null);

  constructor() {
    inject(SaludService)
      .obtener()
      .subscribe({ next: (s) => this.version.set(s.version), error: () => this.version.set(null) });
  }
}
