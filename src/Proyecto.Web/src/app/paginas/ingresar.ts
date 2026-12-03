import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { mensajesDeError } from '../errores';

@Component({
  selector: 'app-ingresar',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <h1>Ingresar</h1>

    <form [formGroup]="form" (ngSubmit)="enviar()" novalidate>
      @if (errores().length) {
        <div class="alerta" role="alert">
          @for (e of errores(); track e) { <p>{{ e }}</p> }
        </div>
      }

      <label>Email <input formControlName="email" type="email" autocomplete="email" /></label>
      <label>Contraseña <input formControlName="password" type="password" autocomplete="current-password" /></label>

      <button type="submit" [disabled]="enviando()">{{ enviando() ? 'Ingresando…' : 'Ingresar' }}</button>
    </form>

    <p>¿No tenés cuenta? <a routerLink="/registro">Creala</a></p>
    <p>¿Solo querés saber cómo va un turno? <a routerLink="/consulta">Consultalo con el código o el CUIT</a></p>
  `,
})
export class IngresarPagina {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', Validators.required],
    password: ['', Validators.required],
  });
  protected readonly enviando = signal(false);
  protected readonly errores = signal<string[]>([]);

  protected enviar(): void {
    if (this.form.invalid) {
      this.errores.set(['Completá email y contraseña.']);
      return;
    }
    this.enviando.set(true);
    this.errores.set([]);
    const { email, password } = this.form.getRawValue();
    this.auth.ingresar(email, password).subscribe({
      next: () => this.router.navigateByUrl(this.auth.inicio()),
      error: (e) => {
        this.errores.set(mensajesDeError(e));
        this.enviando.set(false);
      },
    });
  }
}
