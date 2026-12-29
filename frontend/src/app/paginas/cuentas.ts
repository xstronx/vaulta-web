import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api } from '../core/api';
import { DineroPipe, mensajeDeError } from '../core/formato';
import { Cuenta } from '../core/modelos';

/** Códigos ISO 4217 sugeridos en el formulario; la API acepta cualquier código válido. */
const CODIGOS_MONEDA = ['USD', 'BOB', 'EUR', 'ARS', 'CLP', 'PEN', 'MXN', 'COP', 'BRL', 'PYG', 'UYU'];

const nombresMoneda = new Intl.DisplayNames(['es'], { type: 'currency' });

/** Monedas sugeridas con su nombre en español, por ejemplo "USD — Dólar estadounidense". */
const MONEDAS_SUGERIDAS = CODIGOS_MONEDA.map(codigo => ({
  codigo,
  nombre: nombresMoneda.of(codigo) ?? codigo,
}));

@Component({
  selector: 'app-cuentas',
  imports: [ReactiveFormsModule, RouterLink, DineroPipe],
  template: `
    <div class="pagina">
      <div class="encabezado">
        <div>
          <h1>Cuentas</h1>
          <p>Cada cuenta tiene una moneda. Las cuentas no se borran: se archivan.</p>
        </div>
      </div>

      <form class="tarjeta formulario" [formGroup]="formulario" (ngSubmit)="crear()" novalidate>
        <h2>Nueva cuenta</h2>
        @if (errorFormulario()) { <div class="alerta error" role="alert">{{ errorFormulario() }}</div> }
        <div class="campos">
          <label class="campo"><span>Nombre</span>
            <input formControlName="nombre" maxlength="100" placeholder="Ahorro principal" />
          </label>
          <label class="campo"><span>Moneda</span>
          <small>Se usa en todos los movimientos de esta cuenta. No se puede cambiar después.</small>
            <select formControlName="moneda">
              @for (m of monedas; track m.codigo) {
                <option [value]="m.codigo">{{ m.codigo }} — {{ m.nombre }}</option>
              }
            </select>
          </label>
          <label class="campo"><span>Saldo inicial ({{ formulario.controls.moneda.value }})</span>
            <input type="number" formControlName="saldoInicial" min="0" step="0.01" />
          </label>
        </div>
        <div class="acciones">
          <button class="boton" type="submit" [disabled]="guardando()">{{ guardando() ? 'Guardando…' : 'Crear cuenta' }}</button>
        </div>
      </form>

      <section class="tarjeta">
        <div class="encabezado">
          <h2>Mis cuentas</h2>
          <label class="acciones terciario">
            <input type="checkbox" [checked]="verArchivadas()" (change)="alternarArchivadas()" style="width:auto" />
            Mostrar archivadas
          </label>
        </div>
        @if (error()) { <div class="alerta error" role="alert">{{ error() }}</div> }

        <div class="tabla-contenedor">
          <table>
            <thead><tr><th>Cuenta</th><th>Moneda</th><th class="monto">Saldo actual</th><th></th></tr></thead>
            <tbody>
              @for (c of visibles(); track c.id) {
                <tr>
                  <td>
                    @if (editando() === c.id) {
                      <span class="acciones">
                        <input #nuevoNombre [value]="c.nombre" maxlength="100" style="max-width:240px"
                               (keydown.enter)="renombrar(c, nuevoNombre.value)" (keydown.escape)="editando.set(null)" />
                        <button class="boton chico" type="button" (click)="renombrar(c, nuevoNombre.value)">Guardar</button>
                        <button class="boton secundario chico" type="button" (click)="editando.set(null)">Cancelar</button>
                      </span>
                    } @else {
                      <a [routerLink]="['/cuentas', c.id]">{{ c.nombre }}</a>
                      @if (c.archivada) { <span class="insignia" style="margin-left:6px">Archivada</span> }
                    }
                  </td>
                  <td>{{ c.moneda }}</td>
                  <td class="monto">{{ c.saldoActual | dinero: c.moneda }}</td>
                  <td class="acciones" style="justify-content:flex-end">
                    @if (editando() !== c.id) {
                      <button class="boton secundario chico" type="button" (click)="editando.set(c.id)">Renombrar</button>
                    }
                    <button class="boton secundario chico" type="button" [disabled]="ocupada() === c.id" (click)="archivar(c)">
                      {{ c.archivada ? 'Reactivar' : 'Archivar' }}
                    </button>
                  </td>
                </tr>
              } @empty {
                <tr><td colspan="4"><div class="vacio">Todavía no tienes cuentas. Crea la primera con el formulario de arriba.</div></td></tr>
              }
            </tbody>
          </table>
        </div>
      </section>
    </div>
  `,
})
export class Cuentas {
  private readonly api = inject(Api);
  readonly monedas = MONEDAS_SUGERIDAS;

  readonly cuentas = signal<Cuenta[]>([]);
  readonly verArchivadas = signal(false);
  readonly visibles = computed(() => this.cuentas().filter(c => this.verArchivadas() || !c.archivada));
  readonly error = signal<string | null>(null);
  readonly errorFormulario = signal<string | null>(null);
  readonly guardando = signal(false);
  readonly editando = signal<string | null>(null);
  readonly ocupada = signal<string | null>(null);

  readonly formulario = inject(FormBuilder).nonNullable.group({
    nombre: ['', [Validators.required, Validators.maxLength(100)]],
    moneda: ['USD', [Validators.required, Validators.pattern(/^[A-Za-z]{3}$/)]],
    saldoInicial: [0, [Validators.required, Validators.min(0)]],
  });

  constructor() {
    this.cargar();
  }

  alternarArchivadas(): void {
    this.verArchivadas.update(v => !v);
  }

  crear(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      this.errorFormulario.set('Revisa los campos: nombre obligatorio, moneda válida y saldo inicial mayor o igual a 0.');
      return;
    }
    const { nombre, moneda, saldoInicial } = this.formulario.getRawValue();
    this.guardando.set(true);
    this.errorFormulario.set(null);
    this.api.crearCuenta(nombre.trim(), moneda.toUpperCase(), Number(saldoInicial)).subscribe({
      next: cuenta => {
        this.cuentas.update(lista => [...lista, cuenta].sort((a, b) => a.nombre.localeCompare(b.nombre)));
        this.formulario.reset({ nombre: '', moneda, saldoInicial: 0 });
        this.guardando.set(false);
      },
      error: e => {
        this.errorFormulario.set(mensajeDeError(e));
        this.guardando.set(false);
      },
    });
  }

  renombrar(cuenta: Cuenta, nombre: string): void {
    if (!nombre.trim() || nombre.trim() === cuenta.nombre) {
      this.editando.set(null);
      return;
    }
    this.api.renombrarCuenta(cuenta.id, nombre.trim()).subscribe({
      next: actualizada => {
        this.reemplazar(actualizada);
        this.editando.set(null);
      },
      error: e => this.error.set(mensajeDeError(e)),
    });
  }

  archivar(cuenta: Cuenta): void {
    if (!cuenta.archivada && !confirm(`¿Archivar "${cuenta.nombre}"? No admitirá movimientos hasta que la reactives.`)) return;
    this.ocupada.set(cuenta.id);
    this.api.archivarCuenta(cuenta.id, !cuenta.archivada).subscribe({
      next: actualizada => {
        this.reemplazar(actualizada);
        this.ocupada.set(null);
      },
      error: e => {
        this.error.set(mensajeDeError(e));
        this.ocupada.set(null);
      },
    });
  }

  private reemplazar(cuenta: Cuenta): void {
    this.cuentas.update(lista => lista.map(c => (c.id === cuenta.id ? cuenta : c)));
  }

  private cargar(): void {
    this.api.cuentas(true).subscribe({
      next: cuentas => this.cuentas.set(cuentas),
      error: e => this.error.set(mensajeDeError(e)),
    });
  }
}