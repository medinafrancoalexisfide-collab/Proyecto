import { Component, inject, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Salud, SaludService } from './salud.service';

@Component({
  imports: [RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  private readonly saludService = inject(SaludService);

  // Tres estados posibles de la pantalla: cargando, con datos, o con error.
  protected readonly salud = signal<Salud | null>(null);
  protected readonly error = signal(false);

  constructor() {
    this.saludService.obtener().subscribe({
      next: (s) => this.salud.set(s),
      error: () => this.error.set(true),
    });
  }
}
