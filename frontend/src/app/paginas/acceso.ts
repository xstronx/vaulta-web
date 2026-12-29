import { Component, computed, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../core/api';
import { mensajeDeError } from '../core/formato';
import { Sesion } from '../core/sesion';

/** Login y registro: el modo llega desde los datos de la ruta. */
@Component({
  selector: 'app-acceso',
  imports: [ReactiveFormsModule, RouterLink],
  styles: `
    :host { display: grid; place-items: center; min-height: 100vh; padding: 24px; }
    .caja { width: 100%; max-width: 400px; display: grid; gap: 20px; }
    .marca { text-align: center; }
    .marca strong { font-size: 1.6rem; color: var(--primario); }
    .marca p { color: var(--texto-2); }
    .pie { text-align: center; font-size: 0.9rem; color: var(--texto-2); }
  `,
  template: `
    <div class="caja">
      <div class="marca">
        <strong>Vaulta</strong>
        <p>Tus cuentas, ingresos, pagos y metas en un solo lugar.</p>
      </div>

      <form class="tarjeta formulario" [formGroup]="formulario" (ngSubmit)="enviar()" novalidate>
        <h1>{{ esRegistro() ? 'Crear cuenta' : 'Iniciar sesión' }}</h1>

        @if (vencida()) {
          <div class="alerta info" role="status">Tu sesión venció. Vuelve a iniciar sesión.</div>
        }
        @if (error()) {
          <div class="alerta error" role="alert">{{ error() }}</div>
        }

        @if (esRegistro()) {
          <label class="campo">
            <span>Nombre</span>
            <input formControlName="nombre" autocomplete="name" maxlength="100" />
          </label>
        }
        <label class="campo">
          <span>Email</span>
          <input type="email" formControlName="email" autocomplete="email" />
        </label>
        <label class="campo">
          <span>Contraseña</span>
          <input type="password" formControlName="password"
                 [attr.autocomplete]="esRegistro() ? 'new-password' : 'current-password'" />
          @if (esRegistro()) { <small>Al menos 8 caracteres.</small> }
        </label>

        <button class="boton" type="submit" [disabled]="enviando()">
          {{ enviando() ? 'Enviando…' : (esRegistro() ? 'Crear cuenta' : 'Entrar') }}
        </button>
      </form>

      <p class="pie">
        @if (esRegistro()) {
          ¿Ya tienes cuenta? <a routerLink="/login">Inicia sesión</a>
        } @else {
          ¿Primera vez? <a routerLink="/registro">Crea tu cuenta</a>
        }
      </p>
    </div>
  `,
})
export class Acceso {
  private readonly api = inject(Api);
  private readonly sesion = inject(Sesion);
  private readonly router = inject(Router);

  /** Desde data de la ruta. */
  readonly modo = input<'login' | 'registro'>('login');
  /** Query params. */
  readonly volver = input<string>();
  readonly vencida = input<string>();

  readonly esRegistro = computed(() => this.modo() === 'registro');
  readonly enviando = signal(false);
  readonly error = signal<string | null>(null);

  readonly formulario = inject(FormBuilder).nonNullable.group({
    nombre: [''],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]],
  });

  enviar(): void {
    const { nombre, email, password } = this.formulario.getRawValue();
    const faltan = !email || !password || (this.esRegistro() && !nombre.trim());
    if (faltan) {
      this.formulario.markAllAsTouched();
      this.error.set('Completa todos los campos.');
      return;
    }
    if (this.esRegistro() && password.length < 8) {
      this.error.set('La contraseña debe tener al menos 8 caracteres.');
      return;
    }

    this.enviando.set(true);
    this.error.set(null);
    const peticion = this.esRegistro()
      ? this.api.registrar(nombre, email, password)
      : this.api.login(email, password);

    peticion.subscribe({
      next: respuesta => {
        this.sesion.iniciar(respuesta);
        const destino = this.volver();
        void this.router.navigateByUrl(destino && destino.startsWith('/') ? destino : '/');
      },
      error: e => {
        this.error.set(mensajeDeError(e));
        this.enviando.set(false);
      },
    });
  }
}
