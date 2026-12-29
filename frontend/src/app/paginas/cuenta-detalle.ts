import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api } from '../core/api';
import {
  DineroPipe, FechaPipe, fechaParaOperacion, hoyIso, mensajeDeError, NOMBRES_TIPO, nombreMes, zonaDelNavegador,
} from '../core/formato';
import { Cuenta, Movimiento, ResultadoPaginado, ResumenMensual, TipoMovimiento } from '../core/modelos';

@Component({
  selector: 'app-cuenta-detalle',
  imports: [ReactiveFormsModule, RouterLink, DineroPipe, FechaPipe],
  template: `
    <div class="pagina">
      <a routerLink="/cuentas">‹ Cuentas</a>

      @if (cuenta(); as c) {
        <div class="encabezado">
          <div>
            <h1>{{ c.nombre }} @if (c.archivada) { <span class="insignia" style="margin-left:6px">Archivada</span> }</h1>
            <p>Saldo actual: <strong class="numero">{{ c.saldoActual | dinero: c.moneda }}</strong></p>
          </div>
          <div class="acciones">
            <a class="boton secundario" routerLink="/pagos" [queryParams]="{ cuenta: c.id }">Registrar pago</a>
            <a class="boton secundario" routerLink="/ingresos" [queryParams]="{ cuenta: c.id }">Registrar ingreso</a>
          </div>
        </div>

        <div class="rejilla-2">
          <form class="tarjeta formulario" [formGroup]="formulario" (ngSubmit)="registrar()" novalidate>
            <h2>Depósito o retiro</h2>
            @if (c.archivada) {
              <div class="alerta info">La cuenta está archivada. Reactívala para registrar movimientos.</div>
            }
            @if (errorFormulario()) { <div class="alerta error" role="alert">{{ errorFormulario() }}</div> }
            @if (exito()) { <div class="alerta exito" role="status">{{ exito() }}</div> }
            <div class="chips" role="radiogroup" aria-label="Tipo de movimiento">
              @for (t of tiposMovimiento; track t) {
                <button type="button" class="chip" role="radio" [class.activo]="formulario.value.tipo === t"
                        [attr.aria-checked]="formulario.value.tipo === t"
                        (click)="formulario.patchValue({ tipo: t })">{{ nombreTipo(t) }}</button>
              }
            </div>
            <div class="campos">
              <label class="campo"><span>Monto ({{ c.moneda }})</span>
                <input type="number" formControlName="monto" min="0.01" step="0.01" />
              </label>
              <label class="campo"><span>Fecha</span>
                <input type="date" formControlName="fecha" [max]="hoy" />
              </label>
            </div>
            <label class="campo"><span>Descripción (opcional)</span>
              <input formControlName="descripcion" maxlength="250" />
            </label>
            <div class="acciones">
              <button class="boton" type="submit" [disabled]="guardando() || c.archivada">
                {{ guardando() ? 'Guardando…' : 'Registrar ' + nombreTipo(formulario.value.tipo ?? 'Deposito').toLowerCase() }}
              </button>
            </div>
          </form>

          <section class="tarjeta">
            <div class="encabezado">
              <h2>Resumen mensual</h2>
              <div class="selector-mes">
                <button class="boton secundario chico" type="button" (click)="moverMes(-1)" aria-label="Mes anterior">‹</button>
                <strong>{{ tituloMes() }}</strong>
                <button class="boton secundario chico" type="button" (click)="moverMes(1)" aria-label="Mes siguiente">›</button>
              </div>
            </div>
            @if (resumen(); as r) {
              <table>
                <tbody>
                  <tr><td>Saldo al inicio</td><td class="monto">{{ r.saldoInicial | dinero: r.moneda }}</td></tr>
                  <tr><td>+ Depósitos</td><td class="monto">{{ r.totalDepositos | dinero: r.moneda }}</td></tr>
                  <tr><td>+ Ingresos</td><td class="monto">{{ r.totalIngresos | dinero: r.moneda }}</td></tr>
                  <tr><td>− Retiros</td><td class="monto">{{ r.totalRetiros | dinero: r.moneda }}</td></tr>
                  <tr><td>− Pagos</td><td class="monto">{{ r.totalPagos | dinero: r.moneda }}</td></tr>
                  <tr><td><strong>Saldo al final</strong></td><td class="monto"><strong>{{ r.saldoFinal | dinero: r.moneda }}</strong></td></tr>
                </tbody>
              </table>
              @if (r.pagosPorCategoria.length) {
                <h3 style="margin-top:14px">Pagos por categoría</h3>
                <ul class="lista">
                  @for (p of r.pagosPorCategoria; track p.categoriaId) {
                    <li><span>{{ p.nombre }} <span class="terciario">({{ p.cantidad }})</span></span>
                        <span class="numero">{{ p.total | dinero: r.moneda }}</span></li>
                  }
                </ul>
              }
            }
          </section>
        </div>

        <section class="tarjeta">
          <div class="encabezado">
            <h2>Movimientos</h2>
            <div class="chips" aria-label="Filtrar por tipo">
              <button type="button" class="chip" [class.activo]="!filtroTipo()" (click)="filtrar(undefined)">Todos</button>
              @for (t of todosLosTipos; track t) {
                <button type="button" class="chip" [class.activo]="filtroTipo() === t" (click)="filtrar(t)">{{ nombreTipo(t) }}</button>
              }
            </div>
          </div>
          <div class="tabla-contenedor">
            <table>
              <thead><tr><th>Fecha</th><th>Tipo</th><th>Detalle</th><th class="monto">Monto</th></tr></thead>
              <tbody>
                @for (m of movimientos()?.items; track m.id) {
                  <tr>
                    <td>{{ m.fecha | fecha }}</td>
                    <td><span class="insignia">{{ nombreTipo(m.tipo) }}</span></td>
                    <td>{{ m.descripcion || m.contraparte || '—' }}</td>
                    <td class="monto" [class.positivo]="suma(m.tipo)" [class.negativo]="!suma(m.tipo)">
                      {{ suma(m.tipo) ? '+' : '−' }}{{ m.monto | dinero: c.moneda }}
                    </td>
                  </tr>
                } @empty {
                  <tr><td colspan="4"><div class="vacio">Sin movimientos.</div></td></tr>
                }
              </tbody>
            </table>
          </div>
          @if ((movimientos()?.totalPaginas ?? 0) > 1) {
            <div class="paginacion">
              <button class="boton secundario chico" type="button" [disabled]="pagina() === 1" (click)="irAPagina(pagina() - 1)">Anterior</button>
              <span class="terciario">Página {{ pagina() }} de {{ movimientos()!.totalPaginas }}</span>
              <button class="boton secundario chico" type="button" [disabled]="pagina() >= movimientos()!.totalPaginas" (click)="irAPagina(pagina() + 1)">Siguiente</button>
            </div>
          }
        </section>
      } @else if (error()) {
        <div class="alerta error" role="alert">{{ error() }}</div>
      } @else {
        <p class="secundario">Cargando…</p>
      }
    </div>
  `,
})
export class CuentaDetalle {
  private readonly api = inject(Api);

  /** Desde el parámetro :id de la ruta. */
  readonly id = input.required<string>();

  readonly hoy = hoyIso();
  readonly tiposMovimiento = ['Deposito', 'Retiro'] as const;
  readonly todosLosTipos: TipoMovimiento[] = ['Deposito', 'Retiro', 'Ingreso', 'Pago'];

  readonly cuenta = signal<Cuenta | null>(null);
  readonly movimientos = signal<ResultadoPaginado<Movimiento> | null>(null);
  readonly resumen = signal<ResumenMensual | null>(null);
  readonly pagina = signal(1);
  readonly filtroTipo = signal<TipoMovimiento | undefined>(undefined);
  readonly anio = signal(new Date().getFullYear());
  readonly mes = signal(new Date().getMonth() + 1);
  readonly tituloMes = computed(() => `${nombreMes(this.mes())} ${this.anio()}`);

  readonly error = signal<string | null>(null);
  readonly errorFormulario = signal<string | null>(null);
  readonly exito = signal<string | null>(null);
  readonly guardando = signal(false);

  readonly formulario = inject(FormBuilder).nonNullable.group({
    tipo: ['Deposito' as 'Deposito' | 'Retiro'],
    monto: [null as number | null, [Validators.required, Validators.min(0.01)]],
    fecha: [this.hoy],
    descripcion: [''],
  });

  constructor() {
    effect(() => {
      const id = this.id();
      this.api.cuenta(id).subscribe({
        next: c => this.cuenta.set(c),
        error: e => this.error.set(mensajeDeError(e)),
      });
    });
    effect(() => this.cargarMovimientos(this.id(), this.pagina(), this.filtroTipo()));
    effect(() => this.cargarResumen(this.id(), this.anio(), this.mes()));
  }

  nombreTipo(tipo: string): string {
    return NOMBRES_TIPO[tipo] ?? tipo;
  }

  suma(tipo: TipoMovimiento): boolean {
    return tipo === 'Deposito' || tipo === 'Ingreso';
  }

  filtrar(tipo: TipoMovimiento | undefined): void {
    this.filtroTipo.set(tipo);
    this.pagina.set(1);
  }

  irAPagina(pagina: number): void {
    this.pagina.set(pagina);
  }

  moverMes(delta: number): void {
    const fecha = new Date(this.anio(), this.mes() - 1 + delta, 1);
    this.anio.set(fecha.getFullYear());
    this.mes.set(fecha.getMonth() + 1);
  }

  registrar(): void {
    const { tipo, monto, fecha, descripcion } = this.formulario.getRawValue();
    if (!monto || monto <= 0) {
      this.formulario.markAllAsTouched();
      this.errorFormulario.set('Ingresa un monto mayor que 0.');
      return;
    }
    this.guardando.set(true);
    this.errorFormulario.set(null);
    this.exito.set(null);
    this.api.registrarMovimiento(this.id(), tipo, Number(monto), fechaParaOperacion(fecha), descripcion.trim() || undefined)
      .subscribe({
        next: r => {
          this.cuenta.update(c => (c ? { ...c, saldoActual: r.saldoActualCuenta } : c));
          this.exito.set(`${this.nombreTipo(tipo)} registrado.`);
          this.formulario.reset({ tipo, monto: null, fecha: this.hoy, descripcion: '' });
          this.guardando.set(false);
          // Volver a la página 1 recarga los movimientos por el effect; si ya estaba en ella, se recarga a mano.
          if (this.pagina() === 1) this.cargarMovimientos(this.id(), 1, this.filtroTipo());
          else this.pagina.set(1);
          this.cargarResumen(this.id(), this.anio(), this.mes());
        },
        error: e => {
          this.errorFormulario.set(mensajeDeError(e));
          this.guardando.set(false);
        },
      });
  }

  private cargarMovimientos(id: string, pagina: number, tipo: TipoMovimiento | undefined): void {
    this.api.movimientos(id, pagina, tipo).subscribe({
      next: m => this.movimientos.set(m),
      error: e => this.error.set(mensajeDeError(e)),
    });
  }

  private cargarResumen(id: string, anio: number, mes: number): void {
    this.api.resumenCuenta(id, anio, mes, zonaDelNavegador()).subscribe({
      next: r => this.resumen.set(r),
      error: e => this.error.set(mensajeDeError(e)),
    });
  }
}
