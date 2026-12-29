import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { Api } from '../core/api';
import { DineroPipe, FechaPipe, hoyIso, mensajeDeError, NOMBRES_TIPO, PorcentajePipe } from '../core/formato';
import { Cuenta, EstadoMeta, Meta } from '../core/modelos';

const CLASE_ESTADO: Record<EstadoMeta, string> = { Cumplida: 'bien', Vencida: 'critico', EnCurso: 'info' };

@Component({
  selector: 'app-metas',
  imports: [ReactiveFormsModule, RouterLink, DineroPipe, FechaPipe, PorcentajePipe],
  template: `
    <div class="pagina">
      <div class="encabezado">
        <div>
          <h1>Metas de ahorro</h1>
          <p>El progreso es el saldo actual de la cuenta frente al monto objetivo.</p>
        </div>
      </div>

      @if (cuentasActivas().length === 0 && cargado()) {
        <div class="tarjeta"><div class="vacio">
          <p>Necesitas una cuenta activa para crear una meta.</p>
          <a class="boton" routerLink="/cuentas">Crear una cuenta</a>
        </div></div>
      } @else {
        <form class="tarjeta formulario" [formGroup]="formulario" (ngSubmit)="guardar()" novalidate>
          <h2>{{ editando() ? 'Editar meta' : 'Nueva meta' }}</h2>
          @if (errorFormulario()) { <div class="alerta error" role="alert">{{ errorFormulario() }}</div> }
          <div class="campos">
            <label class="campo"><span>Nombre</span>
              <input formControlName="nombre" maxlength="100" placeholder="Viaje, fondo de emergencia…" />
            </label>
            <label class="campo"><span>Cuenta</span>
              <select formControlName="cuentaId">
                @for (c of cuentasActivas(); track c.id) { <option [value]="c.id">{{ c.nombre }} ({{ c.moneda }})</option> }
              </select>
              @if (editando()) { <small>La cuenta no se puede cambiar.</small> }
            </label>
            <label class="campo"><span>Monto objetivo</span>
              <input type="number" formControlName="montoObjetivo" min="0.01" step="0.01" />
            </label>
            <label class="campo"><span>Fecha límite</span>
              <input type="date" formControlName="fechaLimite" [min]="hoy" />
            </label>
          </div>
          <div class="acciones">
            <button class="boton" type="submit" [disabled]="guardando()">
              {{ guardando() ? 'Guardando…' : (editando() ? 'Guardar cambios' : 'Crear meta') }}
            </button>
            @if (editando()) {
              <button class="boton secundario" type="button" (click)="cancelar()">Cancelar</button>
            }
          </div>
        </form>
      }

      @if (error()) { <div class="alerta error" role="alert">{{ error() }}</div> }

      <section class="tarjeta">
        <h2>Mis metas</h2>
        <ul class="lista">
          @for (m of metas(); track m.id) {
            <li style="display:block">
              <div class="encabezado" style="margin-bottom:6px">
                <div>
                  <strong>{{ m.nombre }}</strong>
                  <span [class]="'insignia ' + claseEstado(m.estado)" style="margin-left:6px">{{ nombreEstado(m.estado) }}</span>
                  <div class="terciario">
                    {{ m.cuentaNombre }} · vence el {{ m.fechaLimite | fecha }}
                    @if (m.estado === 'EnCurso') { · {{ m.diasRestantes }} {{ m.diasRestantes === 1 ? 'día' : 'días' }} }
                  </div>
                </div>
                <div class="acciones">
                  <button class="boton secundario chico" type="button" (click)="editar(m)">Editar</button>
                  <button class="boton peligro chico" type="button" (click)="eliminar(m)">Eliminar</button>
                </div>
              </div>
              <div class="progreso" [class.bien]="m.estado === 'Cumplida'" [class.critico]="m.estado === 'Vencida'"
                   role="progressbar" [attr.aria-valuenow]="m.porcentaje" aria-valuemin="0" aria-valuemax="100"
                   [attr.aria-label]="'Progreso de ' + m.nombre">
                <div [style.width.%]="m.porcentaje"></div>
              </div>
              <div class="encabezado terciario" style="margin-top:4px">
                <span class="numero">{{ m.montoAcumulado | dinero: m.moneda }} de {{ m.montoObjetivo | dinero: m.moneda }} ({{ m.porcentaje | porcentaje }})</span>
                @if (m.montoFaltante > 0) { <span class="numero">Faltan {{ m.montoFaltante | dinero: m.moneda }}</span> }
              </div>
            </li>
          } @empty {
            <li><div class="vacio" style="width:100%">Todavía no tienes metas.</div></li>
          }
        </ul>
      </section>
    </div>
  `,
})
export class Metas {
  private readonly api = inject(Api);
  readonly hoy = hoyIso();

  readonly metas = signal<Meta[]>([]);
  readonly cuentas = signal<Cuenta[]>([]);
  readonly cuentasActivas = computed(() => this.cuentas().filter(c => !c.archivada));
  readonly cargado = signal(false);
  readonly editando = signal<Meta | null>(null);
  readonly guardando = signal(false);
  readonly error = signal<string | null>(null);
  readonly errorFormulario = signal<string | null>(null);

  readonly formulario = inject(FormBuilder).nonNullable.group({
    nombre: ['', [Validators.required, Validators.maxLength(100)]],
    cuentaId: ['', Validators.required],
    montoObjetivo: [null as number | null, [Validators.required, Validators.min(0.01)]],
    fechaLimite: ['', Validators.required],
  });

  constructor() {
    forkJoin({ metas: this.api.metas(), cuentas: this.api.cuentas() }).subscribe({
      next: ({ metas, cuentas }) => {
        this.metas.set(metas);
        this.cuentas.set(cuentas);
        if (cuentas[0]) this.formulario.controls.cuentaId.setValue(cuentas[0].id);
        this.cargado.set(true);
      },
      error: e => this.error.set(mensajeDeError(e)),
    });
  }

  claseEstado(estado: EstadoMeta): string {
    return CLASE_ESTADO[estado];
  }

  nombreEstado(estado: EstadoMeta): string {
    return NOMBRES_TIPO[estado];
  }

  editar(meta: Meta): void {
    this.editando.set(meta);
    this.errorFormulario.set(null);
    this.formulario.setValue({
      nombre: meta.nombre, cuentaId: meta.cuentaId, montoObjetivo: meta.montoObjetivo, fechaLimite: meta.fechaLimite,
    });
    this.formulario.controls.cuentaId.disable();
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  cancelar(): void {
    this.editando.set(null);
    this.errorFormulario.set(null);
    this.formulario.controls.cuentaId.enable();
    this.formulario.reset({ nombre: '', cuentaId: this.cuentasActivas()[0]?.id ?? '', montoObjetivo: null, fechaLimite: '' });
  }

  guardar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      this.errorFormulario.set('Completa nombre, cuenta, monto objetivo mayor que 0 y fecha límite.');
      return;
    }
    const { nombre, cuentaId, montoObjetivo, fechaLimite } = this.formulario.getRawValue();
    const meta = this.editando();
    const peticion = meta
      ? this.api.actualizarMeta(meta.id, nombre.trim(), Number(montoObjetivo), fechaLimite)
      : this.api.crearMeta(cuentaId, nombre.trim(), Number(montoObjetivo), fechaLimite);

    this.guardando.set(true);
    this.errorFormulario.set(null);
    peticion.subscribe({
      next: guardada => {
        this.metas.update(lista => meta
          ? lista.map(m => (m.id === guardada.id ? guardada : m))
          : [...lista, guardada]);
        this.guardando.set(false);
        this.cancelar();
      },
      error: e => {
        this.errorFormulario.set(mensajeDeError(e));
        this.guardando.set(false);
      },
    });
  }

  eliminar(meta: Meta): void {
    if (!confirm(`¿Eliminar la meta "${meta.nombre}"? El dinero de la cuenta no cambia.`)) return;
    this.api.eliminarMeta(meta.id).subscribe({
      next: () => {
        this.metas.update(lista => lista.filter(m => m.id !== meta.id));
        if (this.editando()?.id === meta.id) this.cancelar();
      },
      error: e => this.error.set(mensajeDeError(e)),
    });
  }
}
