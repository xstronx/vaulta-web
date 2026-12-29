import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { Api, FiltrosOperaciones } from '../core/api';
import { DineroPipe, FechaPipe, fechaParaOperacion, finDelDia, hoyIso, inicioDelDia, mensajeDeError, nombreMes } from '../core/formato';
import {
  Categoria, Cuenta, Operacion, PagoRecurrente, ResultadoPaginado, SolicitudPagoRecurrente,
  TipoCategoria, TotalOperacionPorMoneda, VencimientoPagoRecurrente,
} from '../core/modelos';

export function errorMontoPago(monto: number | null, saldoDisponible: number | undefined): string | null {
  if (monto === null || !Number.isFinite(monto)) return null;
  if (monto <= 0) return 'El monto debe ser mayor que cero.';
  if (saldoDisponible !== undefined && monto > saldoDisponible) return 'El monto supera el saldo disponible.';
  return null;
}

export function totalizarOperacionesPorMoneda(operaciones: Pick<Operacion, 'moneda' | 'monto'>[]): TotalOperacionPorMoneda[] {
  const totales = new Map<string, number>();
  for (const operacion of operaciones) totales.set(operacion.moneda, (totales.get(operacion.moneda) ?? 0) + operacion.monto);
  return [...totales].map(([moneda, total]) => ({ moneda, total })).sort((a, b) => a.moneda.localeCompare(b.moneda));
}

/**
 * Pagos (servicios básicos y pagos en general) e ingresos comparten esta página;
 * la ruta indica cuál mediante data.tipo.
 */
@Component({
  selector: 'app-operaciones',
  imports: [ReactiveFormsModule, RouterLink, DineroPipe, FechaPipe],
  styles: `
    .chip.categoria-activa { background: var(--primario); border-color: var(--primario); color: #fff; font-weight: 650; }
    .disponible { color: var(--texto-2); font-size: .82rem; }
    .error-campo { color: var(--critico); font-size: .82rem; }
    .total-periodo { margin: 0 0 12px; color: var(--texto-2); }
    .acciones-fila { display: flex; gap: 6px; }
    .seccion-recurrentes { display: grid; gap: 16px; }
    .seccion-recurrentes > h2 { margin: 0; }
    .resumen-recurrente { display: flex; justify-content: space-between; gap: 12px; align-items: center; flex-wrap: wrap; }
  `,
  template: `
    <div class="pagina">
      <div class="encabezado">
        <div>
          <h1>{{ esPago() ? 'Pagos' : 'Ingresos' }}</h1>
          <p>{{ esPago()
            ? 'Servicios básicos (luz, agua, gas, internet…) y cualquier otro pago. Se descuenta del saldo de la cuenta.'
            : 'Sueldo, trabajos extra, ventas y otros ingresos. Se suma al saldo de la cuenta.' }}</p>
        </div>
      </div>

      @if (cuentasActivas().length === 0 && cargado()) {
        <div class="tarjeta"><div class="vacio">
          <p>Necesitas al menos una cuenta activa para registrar {{ esPago() ? 'pagos' : 'ingresos' }}.</p>
          <a class="boton" routerLink="/cuentas">Crear una cuenta</a>
        </div></div>
      } @else {
        <form class="tarjeta formulario" [formGroup]="formulario" (ngSubmit)="registrar()" novalidate>
          <h2>{{ editandoId() ? 'Editar pago' : (esPago() ? 'Registrar pago' : 'Registrar ingreso') }}</h2>
          @if (errorFormulario()) { <div class="alerta error" role="alert">{{ errorFormulario() }}</div> }
          @if (exito()) { <div class="alerta exito" role="status">{{ exito() }}</div> }

          <div class="campo">
            <span>Categoría</span>
            <div class="chips" role="group" aria-label="Categoría">
              @for (c of categorias(); track c.id) {
                <button type="button" class="chip" [class.categoria-activa]="categoriaElegida() === c.id"
                        [attr.aria-pressed]="categoriaElegida() === c.id" (click)="elegirCategoria(c.id)">{{ c.nombre }}</button>
              }
            </div>
            <small><a routerLink="/categorias">Administrar categorías</a></small>
          </div>

          <div class="campos">
            <label class="campo"><span>Cuenta</span>
              <select formControlName="cuentaId" [disabled]="editandoId() !== null">
                @for (c of cuentasActivas(); track c.id) {
                  <option [value]="c.id">{{ c.nombre }} ({{ c.saldoActual | dinero: c.moneda }})</option>
                }
              </select>
              @if (cuentaElegida(); as c) { <small class="disponible">Disponible: {{ c.saldoActual | dinero: c.moneda }}</small> }
            </label>
            <label class="campo"><span>Monto{{ cuentaElegida() ? ' (' + cuentaElegida()!.moneda + ')' : '' }}</span>
              <input type="number" formControlName="monto" min="0.01" step="0.01" [attr.aria-invalid]="!!errorMonto() || formulario.controls.monto.invalid" aria-describedby="error-monto" />
              @if (errorMonto(); as error) { <small id="error-monto" class="error-campo" role="alert">{{ error }}</small> }
              @else if (formulario.controls.monto.touched && formulario.controls.monto.hasError('required')) { <small id="error-monto" class="error-campo" role="alert">Ingresa un monto.</small> }
            </label>
            <label class="campo"><span>Fecha</span>
              <input type="date" formControlName="fecha" [max]="hoy" />
            </label>
          </div>
          <div class="campos">
            <label class="campo"><span>{{ esPago() ? 'Pagado a' : 'Recibido de' }} (opcional)</span>
              <input formControlName="contraparte" maxlength="150" [placeholder]="esPago() ? 'Empresa eléctrica' : 'Empleador'" />
            </label>
            <label class="campo"><span>Referencia (opcional)</span>
              <input formControlName="referencia" maxlength="100" [placeholder]="esPago() ? 'N.º de factura o medidor' : 'N.º de comprobante'" />
            </label>
          </div>
          <label class="campo"><span>Descripción{{ esOtros() ? ' (obligatoria)' : ' (opcional)' }}</span>
            <input formControlName="descripcion" maxlength="250" [required]="esOtros()" />
            @if (esOtros() && formulario.controls.descripcion.touched && formulario.controls.descripcion.invalid) { <small class="error-campo" role="alert">La descripción es obligatoria para Otros.</small> }
          </label>
          <div class="acciones">
            <button class="boton" type="submit" [disabled]="guardando() || formulario.invalid || !categoriaElegida() || !!errorMonto()">
              {{ guardando() ? 'Guardando…' : (editandoId() ? 'Guardar cambios' : (esPago() ? 'Registrar pago' : 'Registrar ingreso')) }}
            </button>
            @if (editandoId()) { <button class="boton secundario" type="button" (click)="cancelarEdicion()">Cancelar</button> }
          </div>
        </form>
      }

      @if (esPago()) {
        <section class="tarjeta seccion-recurrentes" aria-labelledby="titulo-plantillas">
          <h2 id="titulo-plantillas">Plantillas de pagos recurrentes</h2>
          <form class="formulario" [formGroup]="plantillaFormulario" (ngSubmit)="guardarPlantilla()" novalidate>
            <div class="campos">
              <label class="campo"><span>Cuenta</span>
                <select formControlName="cuentaId">
                  @for (c of cuentasActivas(); track c.id) { <option [value]="c.id">{{ c.nombre }} ({{ c.moneda }})</option> }
                </select>
              </label>
              <label class="campo"><span>Categoría</span>
                <select formControlName="categoriaId">
                  @for (c of categorias(); track c.id) { <option [value]="c.id">{{ c.nombre }}</option> }
                </select>
              </label>
              <label class="campo"><span>Monto</span>
                <input type="number" min="0.01" step="0.01" formControlName="monto" />
              </label>
              <label class="campo"><span>Día de vencimiento</span>
                <input type="number" min="1" max="31" step="1" formControlName="diaVencimiento" />
              </label>
            </div>
            @if (errorPlantilla()) { <div class="alerta error" role="alert">{{ errorPlantilla() }}</div> }
            @if (exitoPlantilla()) { <div class="alerta exito" role="status">{{ exitoPlantilla() }}</div> }
            <div class="acciones">
              <button class="boton" type="submit" [disabled]="guardandoPlantilla() || plantillaFormulario.invalid || cuentasActivas().length === 0 || categorias().length === 0">
                {{ guardandoPlantilla() ? 'Guardando…' : (editandoPlantillaId() ? 'Guardar cambios' : 'Crear plantilla') }}
              </button>
              @if (editandoPlantillaId()) { <button class="boton secundario" type="button" (click)="cancelarEdicionPlantilla()">Cancelar</button> }
            </div>
          </form>

          <div class="tabla-contenedor">
            <table>
              <thead><tr><th>Cuenta</th><th>Categoría</th><th class="monto">Monto</th><th>Vencimiento</th><th>Estado</th><th>Acciones</th></tr></thead>
              <tbody>
                @for (p of plantillas(); track p.id) {
                  <tr>
                    <td>{{ p.cuentaNombre }}</td><td>{{ p.categoriaNombre }}</td>
                    <td class="monto">{{ p.monto | dinero: p.moneda }}</td><td>Día {{ p.diaVencimiento }} de cada mes</td>
                    <td><span class="insignia" [class.bien]="p.activa" [class.aviso]="!p.activa">{{ p.activa ? 'Activa' : 'Inactiva' }}</span></td>
                    <td><div class="acciones-fila"><button class="boton secundario chico" type="button" [disabled]="cuentaArchivada(p.cuentaId)" (click)="editarPlantilla(p)">Editar</button><button class="boton secundario chico" type="button" [disabled]="!p.activa && cuentaArchivada(p.cuentaId)" (click)="cambiarEstadoPlantilla(p)">{{ p.activa ? 'Desactivar' : 'Activar' }}</button></div></td>
                  </tr>
                } @empty {
                  <tr><td colspan="6"><div class="vacio">Aún no hay plantillas. Crea una para generar vencimientos mensuales.</div></td></tr>
                }
              </tbody>
            </table>
          </div>
        </section>

        <section class="tarjeta seccion-recurrentes" aria-labelledby="titulo-proximos-pagos">
          <div class="resumen-recurrente">
            <div><h2 id="titulo-proximos-pagos">Próximos pagos</h2><p class="secundario">Pendientes de {{ tituloMesRecurrentes }}</p></div>
            <button class="boton secundario chico" type="button" [disabled]="cargandoVencimientos()" (click)="cargarVencimientos()">Actualizar</button>
          </div>
          @if (errorRecurrentes()) { <div class="alerta error" role="alert">{{ errorRecurrentes() }}</div> }
          @if (exitoRecurrente()) { <div class="alerta exito" role="status">{{ exitoRecurrente() }}</div> }
          @if (cargandoVencimientos() && vencimientos().length === 0) {
            <p class="secundario">Cargando próximos pagos…</p>
          } @else {
            <div class="tabla-contenedor">
              <table>
                <thead><tr><th>Vence</th><th>Categoría</th><th>Cuenta</th><th class="monto">Monto</th><th>Acciones</th></tr></thead>
                <tbody>
                  @for (v of vencimientos(); track v.id) {
                    <tr>
                      <td>{{ v.fechaVencimiento | fecha }}</td><td>{{ v.categoriaNombre }}</td><td>{{ v.cuentaNombre }}</td>
                      <td class="monto">{{ v.monto | dinero: v.moneda }}</td>
                      <td><div class="acciones-fila"><button class="boton chico" type="button" [disabled]="operacionRecurrenteOcupada() !== null" (click)="pagarVencimiento(v)">Marcar pagado</button><button class="boton peligro chico" type="button" [disabled]="operacionRecurrenteOcupada() !== null" (click)="cancelarVencimiento(v)">Cancelar</button></div></td>
                    </tr>
                  } @empty {
                    <tr><td colspan="5"><div class="vacio">No hay pagos pendientes para este mes.</div></td></tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      }

      <section class="tarjeta">
        <div class="encabezado" style="margin-bottom:10px"><h2>Historial</h2></div>
        <div class="campos" style="margin-bottom:12px">
          <label class="campo"><span>Cuenta</span>
            <select [value]="filtros().cuentaId ?? ''" (change)="filtrar({ cuentaId: valor($event) })">
              <option value="">Todas</option>
              @for (c of cuentas(); track c.id) { <option [value]="c.id">{{ c.nombre }}</option> }
            </select>
          </label>
          <label class="campo"><span>Categoría</span>
            <select [value]="filtros().categoriaId ?? ''" (change)="filtrar({ categoriaId: valor($event) })">
              <option value="">Todas</option>
              @for (c of categorias(); track c.id) { <option [value]="c.id">{{ c.nombre }}</option> }
            </select>
          </label>
          <label class="campo"><span>Desde</span>
            <input type="date" (change)="filtrar({ desde: dia($event, false) })" />
          </label>
          <label class="campo"><span>Hasta</span>
            <input type="date" (change)="filtrar({ hasta: dia($event, true) })" />
          </label>
        </div>
        @if (error()) { <div class="alerta error" role="alert">{{ error() }}</div> }
        @if (esPago()) {
          <p class="total-periodo">Total de pagos del periodo: @for (t of totales(); track t.moneda; let ultimo = $last) { <strong>{{ t.total | dinero: t.moneda }}</strong>{{ ultimo ? '' : ' · ' }} } @empty { @if (filtros().cuentaId; as cuentaId) { <strong>{{ 0 | dinero: monedaDeCuenta(cuentaId) }}</strong> } @else { <strong>0</strong> } }</p>
        }
        <div class="tabla-contenedor">
          <table>
            <thead><tr><th>Fecha</th><th>Categoría</th><th>Cuenta</th><th>Detalle</th><th class="monto">Monto</th>@if (esPago()) { <th>Acciones</th> }</tr></thead>
            <tbody>
              @for (o of resultado()?.items; track o.id) {
                <tr>
                  <td>{{ o.fecha | fecha }}</td>
                  <td><span class="insignia">{{ o.categoriaNombre }}</span></td>
                  <td>{{ o.cuentaNombre }}</td>
                  <td>
                    @if (o.contraparte || o.descripcion) { {{ o.contraparte || o.descripcion }} }
                    @if (o.referencia) { <div class="terciario">Ref. {{ o.referencia }}</div> }
                    @if (!o.contraparte && !o.descripcion && !o.referencia) { — }
                  </td>
                  <td class="monto" [class.negativo]="esPago()" [class.positivo]="!esPago()">
                    {{ esPago() ? '−' : '+' }}{{ o.monto | dinero: o.moneda }}
                  </td>
                  @if (esPago()) { <td><div class="acciones-fila"><button class="boton secundario chico" type="button" (click)="editar(o)">Editar</button><button class="boton peligro chico" type="button" (click)="eliminar(o)">Eliminar</button></div></td> }
                </tr>
              } @empty {
                <tr><td [attr.colspan]="esPago() ? 6 : 5"><div class="vacio">No hay {{ esPago() ? 'pagos' : 'ingresos' }} con estos filtros.</div></td></tr>
              }
            </tbody>
          </table>
        </div>
        @if ((resultado()?.totalPaginas ?? 0) > 1) {
          <div class="paginacion">
            <button class="boton secundario chico" type="button" [disabled]="pagina() === 1" (click)="pagina.set(pagina() - 1)">Anterior</button>
            <span class="terciario">Página {{ pagina() }} de {{ resultado()!.totalPaginas }}</span>
            <button class="boton secundario chico" type="button" [disabled]="pagina() >= resultado()!.totalPaginas" (click)="pagina.set(pagina() + 1)">Siguiente</button>
          </div>
        }
      </section>
    </div>
  `,
})
export class Operaciones {
  private readonly api = inject(Api);

  /** Desde data.tipo de la ruta. */
  readonly tipo = input.required<TipoCategoria>();
  /** Query param opcional ?cuenta=<id> para preseleccionar la cuenta. */
  readonly cuenta = input<string>();

  readonly hoy = hoyIso();
  private readonly fechaMesRecurrente = new Date();
  readonly anioRecurrente = this.fechaMesRecurrente.getFullYear();
  readonly mesRecurrente = this.fechaMesRecurrente.getMonth() + 1;
  readonly tituloMesRecurrentes = `${nombreMes(this.mesRecurrente)} ${this.anioRecurrente}`;
  readonly esPago = computed(() => this.tipo() === 'Pago');
  readonly recurso = computed(() => (this.esPago() ? 'pagos' : 'ingresos') as 'pagos' | 'ingresos');

  readonly cuentas = signal<Cuenta[]>([]);
  readonly cuentasActivas = computed(() => this.cuentas().filter(c => !c.archivada));
  readonly categorias = signal<Categoria[]>([]);
  readonly cargado = signal(false);
  readonly resultado = signal<ResultadoPaginado<Operacion> | null>(null);
  readonly totales = signal<TotalOperacionPorMoneda[]>([]);
  readonly plantillas = signal<PagoRecurrente[]>([]);
  readonly vencimientos = signal<VencimientoPagoRecurrente[]>([]);
  readonly filtros = signal<FiltrosOperaciones>({});
  readonly pagina = signal(1);

  readonly error = signal<string | null>(null);
  readonly errorFormulario = signal<string | null>(null);
  readonly exito = signal<string | null>(null);
  readonly guardando = signal(false);
  readonly guardandoPlantilla = signal(false);
  readonly cargandoVencimientos = signal(false);
  readonly operacionRecurrenteOcupada = signal<string | null>(null);
  readonly editandoPlantillaId = signal<string | null>(null);
  readonly errorPlantilla = signal<string | null>(null);
  readonly exitoPlantilla = signal<string | null>(null);
  readonly errorRecurrentes = signal<string | null>(null);
  readonly exitoRecurrente = signal<string | null>(null);
  readonly editandoId = signal<string | null>(null);
  readonly categoriaElegida = signal<string | null>(null);
  private readonly cuentaIdElegida = signal<string>('');
  readonly cuentaElegida = computed(() => this.cuentas().find(c => c.id === this.cuentaIdElegida()));

  errorMonto(): string | null {
    const monto = this.formulario.controls.monto.value;
    return this.esPago() ? errorMontoPago(monto, this.cuentaElegida()?.saldoActual) : null;
  }

  esOtros(): boolean {
    return this.esPago() && this.categorias().some(c => c.id === this.categoriaElegida() && c.nombre === 'Otros');
  }

  monedaDeCuenta(id: string): string {
    return this.cuentas().find(c => c.id === id)?.moneda ?? 'BOB';
  }

  cuentaArchivada(id: string): boolean {
    return this.cuentas().find(c => c.id === id)?.archivada ?? false;
  }

  cargarVencimientos(): void {
    if (!this.esPago()) return;
    this.cargandoVencimientos.set(true);
    this.errorRecurrentes.set(null);
    this.api.generarVencimientosRecurrentes(this.anioRecurrente, this.mesRecurrente)
      .pipe(switchMap(() => this.api.vencimientosRecurrentes(this.anioRecurrente, this.mesRecurrente)))
      .subscribe({
        next: pendientes => {
          this.vencimientos.set(pendientes);
          this.cargandoVencimientos.set(false);
        },
        error: e => {
          this.errorRecurrentes.set(mensajeDeError(e));
          this.cargandoVencimientos.set(false);
        },
      });
  }

  guardarPlantilla(): void {
    const valores = this.plantillaFormulario.getRawValue();
    if (this.plantillaFormulario.invalid || !valores.cuentaId || !valores.categoriaId || !valores.monto) {
      this.plantillaFormulario.markAllAsTouched();
      return;
    }
    const datos: SolicitudPagoRecurrente = {
      cuentaId: valores.cuentaId,
      categoriaId: valores.categoriaId,
      monto: Number(valores.monto),
      diaVencimiento: Number(valores.diaVencimiento),
    };
    const id = this.editandoPlantillaId();
    this.guardandoPlantilla.set(true);
    this.errorPlantilla.set(null);
    this.exitoPlantilla.set(null);
    const peticion = id
      ? this.api.actualizarPagoRecurrente(id, datos)
      : this.api.crearPagoRecurrente(datos);
    peticion.subscribe({
      next: plantilla => {
        this.exitoPlantilla.set(id ? 'Plantilla actualizada.' : 'Plantilla creada.');
        this.editandoPlantillaId.set(null);
        this.plantillaFormulario.reset({
          cuentaId: valores.cuentaId,
          categoriaId: valores.categoriaId,
          monto: null,
          diaVencimiento: 1,
        });
        this.guardandoPlantilla.set(false);
        this.plantillas.update(lista => id
          ? lista.map(p => p.id === plantilla.id ? plantilla : p)
          : [...lista, plantilla].sort((a, b) => a.diaVencimiento - b.diaVencimiento));
        this.cargarVencimientos();
      },
      error: e => {
        this.errorPlantilla.set(mensajeDeError(e));
        this.guardandoPlantilla.set(false);
      },
    });
  }

  editarPlantilla(plantilla: PagoRecurrente): void {
    this.editandoPlantillaId.set(plantilla.id);
    this.exitoPlantilla.set(null);
    this.plantillaFormulario.reset({
      cuentaId: plantilla.cuentaId,
      categoriaId: plantilla.categoriaId,
      monto: plantilla.monto,
      diaVencimiento: plantilla.diaVencimiento,
    });
  }

  cancelarEdicionPlantilla(): void {
    this.editandoPlantillaId.set(null);
    this.errorPlantilla.set(null);
    this.plantillaFormulario.reset({
      cuentaId: this.cuentasActivas()[0]?.id ?? '',
      categoriaId: this.categorias()[0]?.id ?? '',
      monto: null,
      diaVencimiento: 1,
    });
  }

  cambiarEstadoPlantilla(plantilla: PagoRecurrente): void {
    this.api.cambiarEstadoPagoRecurrente(plantilla.id, !plantilla.activa).subscribe({
      next: actualizada => {
        this.plantillas.update(lista => lista.map(p => p.id === actualizada.id ? actualizada : p));
        this.exitoPlantilla.set(actualizada.activa ? 'Plantilla activada.' : 'Plantilla desactivada.');
        if (actualizada.activa) this.cargarVencimientos();
      },
      error: e => this.errorPlantilla.set(mensajeDeError(e)),
    });
  }

  pagarVencimiento(vencimiento: VencimientoPagoRecurrente): void {
    if (!window.confirm(`¿Registrar el pago de ${vencimiento.monto} ${vencimiento.moneda} desde ${vencimiento.cuentaNombre}?`)) return;
    this.operacionRecurrenteOcupada.set(vencimiento.id);
    this.errorRecurrentes.set(null);
    this.api.pagarVencimientoRecurrente(vencimiento.id).subscribe({
      next: respuesta => {
        this.cuentas.update(lista => lista.map(c => c.id === vencimiento.cuentaId
          ? { ...c, saldoActual: respuesta.saldoActualCuenta } : c));
        this.exitoRecurrente.set('Pago recurrente registrado y saldo actualizado.');
        this.operacionRecurrenteOcupada.set(null);
        this.cargarVencimientos();
        this.cargarHistorial('pagos', this.filtros(), this.pagina());
        this.cargarTotales('pagos', this.filtros());
      },
      error: e => {
        this.errorRecurrentes.set(mensajeDeError(e));
        this.operacionRecurrenteOcupada.set(null);
      },
    });
  }

  cancelarVencimiento(vencimiento: VencimientoPagoRecurrente): void {
    if (!window.confirm(`¿Cancelar el pago pendiente de ${vencimiento.categoriaNombre}?`)) return;
    this.operacionRecurrenteOcupada.set(vencimiento.id);
    this.errorRecurrentes.set(null);
    this.api.cancelarVencimientoRecurrente(vencimiento.id).subscribe({
      next: () => {
        this.exitoRecurrente.set('Pago pendiente cancelado. El saldo no cambió.');
        this.operacionRecurrenteOcupada.set(null);
        this.cargarVencimientos();
      },
      error: e => {
        this.errorRecurrentes.set(mensajeDeError(e));
        this.operacionRecurrenteOcupada.set(null);
      },
    });
  }

  private cargarRecurrentes(): void {
    this.api.pagosRecurrentes().subscribe({
      next: plantillas => this.plantillas.set(plantillas),
      error: e => this.errorPlantilla.set(mensajeDeError(e)),
    });
    this.cargarVencimientos();
  }

  readonly formulario = inject(FormBuilder).nonNullable.group({
    cuentaId: ['', Validators.required],
    monto: [null as number | null, [Validators.required, Validators.min(0.01)]],
    fecha: [this.hoy],
    contraparte: [''],
    referencia: [''],
    descripcion: [''],
  });

  readonly plantillaFormulario = inject(FormBuilder).nonNullable.group({
    cuentaId: ['', Validators.required],
    categoriaId: ['', Validators.required],
    monto: [null as number | null, [Validators.required, Validators.min(0.01)]],
    diaVencimiento: [1, [Validators.required, Validators.min(1), Validators.max(31)]],
  });

  constructor() {
    this.formulario.controls.cuentaId.valueChanges.subscribe(id => this.cuentaIdElegida.set(id));

    // Datos de apoyo: cuentas y categorías del tipo.
    effect(() => {
      const tipo = this.tipo();
      const preseleccion = this.cuenta();
      this.api.cuentas(true).subscribe({
        next: cuentas => {
          this.cuentas.set(cuentas);
          const activas = cuentas.filter(c => !c.archivada);
          const inicial = activas.find(c => c.id === preseleccion) ?? activas[0];
          if (inicial) this.formulario.controls.cuentaId.setValue(inicial.id);
          if (inicial && !this.plantillaFormulario.controls.cuentaId.value)
            this.plantillaFormulario.controls.cuentaId.setValue(inicial.id);
          this.cargado.set(true);
          if (this.esPago()) this.cargarRecurrentes();
        },
        error: e => this.error.set(mensajeDeError(e)),
      });
      this.api.categorias(tipo).subscribe({
        // "Otros" al final, para que las categorías concretas (luz, agua…) queden primero.
        next: categorias => {
          const ordenadas = [...categorias].sort((a, b) => Number(a.nombre === 'Otros') - Number(b.nombre === 'Otros'));
          this.categorias.set(ordenadas);
          if (!this.plantillaFormulario.controls.categoriaId.value && ordenadas[0])
            this.plantillaFormulario.controls.categoriaId.setValue(ordenadas[0].id);
        },
        error: e => this.error.set(mensajeDeError(e)),
      });
    });

    effect(() => {
      const recurso = this.recurso();
      const filtros = this.filtros();
      untracked(() => this.cargarTotales(recurso, filtros));
    });

    // Historial: se recarga al cambiar tipo, filtros o página.
    effect(() => {
      const recurso = this.recurso();
      const filtros = this.filtros();
      const pagina = this.pagina();
      untracked(() => this.cargarHistorial(recurso, filtros, pagina));
    });
  }

  elegirCategoria(id: string): void {
    this.categoriaElegida.set(id);
    const requiereDescripcion = this.esPago() && this.categorias().some(c => c.id === id && c.nombre === 'Otros');
    const descripcion = this.formulario.controls.descripcion;
    descripcion.setValidators(requiereDescripcion ? [Validators.required, Validators.maxLength(250)] : [Validators.maxLength(250)]);
    descripcion.updateValueAndValidity();
  }

  editar(operacion: Operacion): void {
    this.editandoId.set(operacion.id);
    this.categoriaElegida.set(operacion.categoriaId);
    this.formulario.patchValue({
      cuentaId: operacion.cuentaId,
      monto: operacion.monto,
      fecha: operacion.fecha.slice(0, 10),
      contraparte: operacion.contraparte ?? '',
      referencia: operacion.referencia ?? '',
      descripcion: operacion.descripcion ?? '',
    });
    this.elegirCategoria(operacion.categoriaId);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  cancelarEdicion(): void {
    this.editandoId.set(null);
    const { cuentaId, fecha } = this.formulario.getRawValue();
    this.formulario.reset({ cuentaId, monto: null, fecha: fecha || this.hoy, contraparte: '', referencia: '', descripcion: '' });
    this.elegirCategoria('');
    this.errorFormulario.set(null);
  }

  eliminar(operacion: Operacion): void {
    if (!window.confirm(`¿Eliminar el pago de ${operacion.monto} ${operacion.moneda}? El monto se devolverá a ${operacion.cuentaNombre}.`)) return;
    this.api.eliminarOperacion('pagos', operacion.id).subscribe({
      next: respuesta => {
        this.cuentas.update(lista => lista.map(c => c.id === operacion.cuentaId
          ? { ...c, saldoActual: respuesta.saldoActualCuenta } : c));
        this.exito.set('Pago eliminado y saldo actualizado.');
        this.cargarHistorial('pagos', this.filtros(), this.pagina());
        this.cargarTotales('pagos', this.filtros());
      },
      error: e => this.error.set(mensajeDeError(e)),
    });
  }

  valor(evento: Event): string | undefined {
    return (evento.target as HTMLSelectElement).value || undefined;
  }

  dia(evento: Event, fin: boolean): string | undefined {
    const valor = (evento.target as HTMLInputElement).value;
    if (!valor) return undefined;
    return fin ? finDelDia(valor) : inicioDelDia(valor);
  }

  filtrar(cambio: Partial<FiltrosOperaciones>): void {
    this.filtros.update(f => ({ ...f, ...cambio }));
    this.pagina.set(1);
  }

  registrar(): void {
    const { cuentaId, monto, fecha, contraparte, referencia, descripcion } = this.formulario.getRawValue();
    const categoriaId = this.categoriaElegida();
    if (!categoriaId) {
      this.errorFormulario.set('Elige una categoría.');
      return;
    }
    if (!cuentaId || !monto || monto <= 0) {
      this.formulario.markAllAsTouched();
      this.errorFormulario.set('Elige una cuenta e ingresa un monto mayor que 0.');
      return;
    }
    if (this.errorMonto()) {
      this.formulario.controls.monto.markAsTouched();
      this.errorFormulario.set(this.errorMonto());
      return;
    }
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      this.errorFormulario.set(this.esOtros() ? 'La descripción es obligatoria para Otros.' : 'Revisa los campos del formulario.');
      return;
    }
    this.guardando.set(true);
    this.errorFormulario.set(null);
    this.exito.set(null);
    const datos = {
      cuentaId,
      categoriaId,
      monto: Number(monto),
      fecha: fechaParaOperacion(fecha),
      contraparte: contraparte.trim() || undefined,
      referencia: referencia.trim() || undefined,
      descripcion: descripcion.trim() || undefined,
    };
    const peticion = this.editandoId()
      ? this.api.actualizarOperacion(this.recurso(), this.editandoId()!, datos)
      : this.api.registrarOperacion(this.recurso(), datos);
    peticion.subscribe({
      next: r => {
        this.cuentas.update(lista => lista.map(c => (c.id === cuentaId ? { ...c, saldoActual: r.saldoActualCuenta } : c)));
        this.exito.set(`${this.esPago() ? 'Pago' : 'Ingreso'} ${this.editandoId() ? 'actualizado' : 'registrado'}.`);
        const fechaMantener = fecha || this.hoy;
        this.editandoId.set(null);
        this.formulario.reset({ cuentaId, monto: null, fecha: fechaMantener, contraparte: '', referencia: '', descripcion: '' });
        this.elegirCategoria('');
        this.guardando.set(false);
        this.cargarHistorial(this.recurso(), this.filtros(), this.pagina());
        this.cargarTotales(this.recurso(), this.filtros());
      },
      error: e => {
        this.errorFormulario.set(mensajeDeError(e));
        this.guardando.set(false);
      },
    });
  }

  private cargarHistorial(recurso: 'pagos' | 'ingresos', filtros: FiltrosOperaciones, pagina: number): void {
    this.api.operaciones(recurso, { ...filtros, pagina, tamanoPagina: 15 }).subscribe({
      next: r => {
        this.resultado.set(r);
        this.error.set(null);
      },
      error: e => this.error.set(mensajeDeError(e)),
    });
  }

  private cargarTotales(recurso: 'pagos' | 'ingresos', filtros: FiltrosOperaciones): void {
    if (recurso !== 'pagos') {
      this.totales.set([]);
      return;
    }
    this.api.totalesOperaciones(recurso, {
      cuentaId: filtros.cuentaId,
      categoriaId: filtros.categoriaId,
      desde: filtros.desde,
      hasta: filtros.hasta,
    }).subscribe({
      next: r => this.totales.set(r),
      error: e => this.error.set(mensajeDeError(e)),
    });
  }
}
