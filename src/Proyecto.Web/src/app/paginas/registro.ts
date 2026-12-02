import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { mensajesDeError } from '../errores';

@Component({
  selector: 'app-registro',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <h1>Crear cuenta</h1>

    <form [formGroup]="form" (ngSubmit)="enviar()" novalidate>
      @if (errores().length) {
        <div class="alerta" role="alert">
          @for (e of errores(); track e) { <p>{{ e }}</p> }
        </div>
      }

      <label>Nombre <input formControlName="nombre" autocomplete="given-name" /></label>
      @if (invalido('nombre')) { <small class="error">El nombre es obligatorio.</small> }

      <label>Apellido <input formControlName="apellido" autocomplete="family-name" /></label>
      @if (invalido('apellido')) { <small class="error">El apellido es obligatorio.</small> }

      <label>CUIT/CUIL <input formControlName="cuit" inputmode="numeric" placeholder="20-12345678-6" /></label>
      @if (invalido('cuit')) { <small class="error">El CUIT es obligatorio.</small> }

      <label>Teléfono <input formControlName="telefono" type="tel" autocomplete="tel" /></label>
      @if (invalido('telefono')) { <small class="error">El teléfono es obligatorio.</small> }

      <label>Email <input formControlName="email" type="email" autocomplete="email" /></label>
      @if (invalido('email')) { <small class="error">Ingresá un email válido.</small> }

      <label>Contraseña <input formControlName="password" type="password" autocomplete="new-password" /></label>
      @if (invalido('password')) { <small class="error">Al menos 8 caracteres.</small> }

      <button type="submit" [disabled]="enviando()">{{ enviando() ? 'Creando…' : 'Crear cuenta' }}</button>
    </form>

    <p>¿Ya tenés cuenta? <a routerLink="/ingresar">Ingresá</a></p>
  `,
})
export class RegistroPagina {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly form = inject(NonNullableFormBuilder).group({
    nombre: ['', Validators.required],
    apellido: ['', Validators.required],
    cuit: ['', Validators.required],
    telefono: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
  });
  protected readonly enviando = signal(false);
  protected readonly errores = signal<string[]>([]);

  protected invalido(campo: keyof typeof this.form.controls): boolean {
    const c = this.form.controls[campo];
    return c.invalid && c.touched;
  }

  protected enviar(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.enviando.set(true);
    this.errores.set([]);
    this.auth.registrar(this.form.getRawValue()).subscribe({
      next: () => this.router.navigateByUrl('/inicio'),
      error: (e) => {
        this.errores.set(mensajesDeError(e));
        this.enviando.set(false);
      },
    });
  }
}
