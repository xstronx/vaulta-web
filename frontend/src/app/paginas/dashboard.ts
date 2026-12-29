import { Component, computed, effect, ElementRef, inject, OnDestroy, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  BarController, BarElement, CategoryScale, Chart, Legend, LinearScale, Tooltip,
} from 'chart.js';
import { forkJoin } from 'rxjs';
import { Api } from '../core/api';
import { DineroPipe, formatearDinero, mensajeDeError, NOMBRES_TIPO, nombreMes, PorcentajePipe, zonaDelNavegador } from '../core/formato';
import { EstadoMeta, Meta, ResumenGeneral, ResumenPorMoneda } from '../core/modelos';

// Solo las piezas de Chart.js que usa este gráfico: el resto no se descarga.
Chart.register(BarController, BarElement, CategoryScale, LinearScale, Tooltip, Legend);

const ESTILO_ESTADO: Record<EstadoMeta, string> = { EnCurso: 'info', Cumplida: 'bien', Vencida: 'critico' };

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, DineroPipe, PorcentajePipe],
  styles: `
    .monedas { display: flex; gap: 6px; }
    .grafico { position: relative; height: 280px; }
    .meta { display: grid; gap: 6px; padding: 10px 0; border-bottom: 1px solid var(--borde); }
    .meta:last-child { border-bottom: none; }
    .meta-linea { display: flex; justify-content: space-between; gap: 8px; align-items: center; }
  `,
  template: `
    <div class="pagina">
      <div class="encabezado">
        <div>
          <h1>Resumen</h1>
          <p>Todas tus cuentas, agrupadas por moneda.</p>
        </div>
        <div class="selector-mes" role="group" aria-label="Mes del resumen">
          <button class="boton secundario chico" type="button" (click)="moverMes(-1)" aria-label="Mes anterior">‹</button>
          <strong>{{ tituloMes() }}</strong>
          <button class="boton secundario chico" type="button" (click)="moverMes(1)" aria-label="Mes siguiente">›</button>
        </div>
      </div>

      @if (error()) {
        <div class="alerta error" role="alert">{{ error() }}</div>
      }

      @if (cargando() && !resumen()) {
        <p class="secundario">Cargando…</p>
      } @else if (resumen()?.porMoneda?.length === 0) {
        <div class="tarjeta vacio">
          <h2>Empieza creando tu primera cuenta</h2>
          <p>Registra una cuenta de ahorro con su saldo inicial y su moneda.</p>
          <a class="boton" routerLink="/cuentas">Crear cuenta</a>
        </div>
      } @else if (datos(); as d) {
        @if (resumen()!.porMoneda.length > 1) {
          <div class="chips" role="tablist" aria-label="Moneda">
            @for (m of resumen()!.porMoneda; track m.moneda) {
              <button class="chip" role="tab" type="button" [class.activo]="m.moneda === d.moneda"
                      [attr.aria-selected]="m.moneda === d.moneda" (click)="monedaElegida.set(m.moneda)">{{ m.moneda }}</button>
            }
          </div>
        }

        <section class="rejilla-stats" aria-label="Totales">
          <div class="stat">
            <div class="etiqueta">Saldo total</div>
            <div class="valor">{{ d.saldoTotal | dinero: d.moneda }}</div>
            <div class="nota">{{ d.cuentas.length }} {{ d.cuentas.length === 1 ? 'cuenta activa' : 'cuentas activas' }}</div>
          </div>
          <div class="stat">
            <div class="etiqueta">Ingresos del mes</div>
            <div class="valor">{{ d.totalIngresos | dinero: d.moneda }}</div>
          </div>
          <div class="stat">
            <div class="etiqueta">Pagos del mes</div>
            <div class="valor">{{ d.totalPagos | dinero: d.moneda }}</div>
          </div>
          <div class="stat">
            <div class="etiqueta">Balance del mes</div>
            <div class="valor" [class.positivo]="d.balance > 0" [class.negativo]="d.balance < 0">
              {{ d.balance > 0 ? '+' : '' }}{{ d.balance | dinero: d.moneda }}
            </div>
            <div class="nota">Ingresos menos pagos</div>
          </div>
        </section>

        <section class="tarjeta" aria-labelledby="titulo-grafico">
          <h2 id="titulo-grafico">Ingresos y pagos de los últimos 6 meses</h2>
          <div class="grafico">
            <canvas #lienzo role="img"
                    [attr.aria-label]="'Gráfico de barras de ingresos y pagos por mes en ' + d.moneda + '. La tabla siguiente tiene los mismos datos.'"></canvas>
          </div>
          <details>
            <summary>Ver como tabla</summary>
            <div class="tabla-contenedor">
              <table>
                <thead><tr><th>Mes</th><th class="monto">Ingresos</th><th class="monto">Pagos</th><th class="monto">Depósitos</th><th class="monto">Retiros</th></tr></thead>
                <tbody>
                  @for (p of d.ultimosMeses; track p.anio * 100 + p.mes) {
                    <tr>
                      <td>{{ etiquetaMes(p.anio, p.mes) }}</td>
                      <td class="monto">{{ p.ingresos | dinero: d.moneda }}</td>
                      <td class="monto">{{ p.pagos | dinero: d.moneda }}</td>
                      <td class="monto">{{ p.depositos | dinero: d.moneda }}</td>
                      <td class="monto">{{ p.retiros | dinero: d.moneda }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </details>
        </section>

        <div class="rejilla-2">
          <section class="tarjeta">
            <h2>Pagos por categoría</h2>
            @if (d.pagosPorCategoria.length === 0) {
              <p class="secundario">Sin pagos este mes. <a routerLink="/pagos">Registrar un pago</a></p>
            } @else {
              <div class="barras">
                @for (c of d.pagosPorCategoria; track c.categoriaId) {
                  <div class="barra-fila">
                    <span class="nombre" [title]="c.nombre">{{ c.nombre }}</span>
                    <div class="pista"><div class="relleno" [style.width.%]="anchoBarra(c.total, d)"></div></div>
                    <span class="cifra">{{ c.total | dinero: d.moneda }} · {{ c.porcentaje | porcentaje }}</span>
                  </div>
                }
              </div>
            }
          </section>

          <section class="tarjeta">
            <h2>Saldo por cuenta</h2>
            <ul class="lista">
              @for (c of d.cuentas; track c.id) {
                <li>
                  <a [routerLink]="['/cuentas', c.id]">{{ c.nombre }}</a>
                  <span class="numero">{{ c.saldoActual | dinero: d.moneda }}</span>
                </li>
              } @empty {
                <li class="secundario">No hay cuentas activas en {{ d.moneda }}.</li>
              }
            </ul>
          </section>
        </div>

        <section class="tarjeta">
          <div class="encabezado"><h2>Metas de ahorro</h2><a routerLink="/metas">Ver todas</a></div>
          @for (m of metasDeLaMoneda(); track m.id) {
            <div class="meta">
              <div class="meta-linea">
                <strong>{{ m.nombre }}</strong>
                <span class="insignia" [class]="'insignia ' + estiloEstado(m.estado)">{{ nombreTipo(m.estado) }}</span>
              </div>
              <div class="progreso" [class.bien]="m.estado === 'Cumplida'" [class.critico]="m.estado === 'Vencida'"
                   role="progressbar" [attr.aria-valuenow]="m.porcentaje" aria-valuemin="0" aria-valuemax="100"
                   [attr.aria-label]="'Progreso de ' + m.nombre">
                <div [style.width.%]="m.porcentaje"></div>
              </div>
              <div class="meta-linea terciario">
                <span>{{ m.montoAcumulado | dinero: m.moneda }} de {{ m.montoObjetivo | dinero: m.moneda }} ({{ m.porcentaje | porcentaje }})</span>
                <span>{{ textoDias(m) }}</span>
              </div>
            </div>
          } @empty {
            <p class="secundario">No tienes metas en {{ d.moneda }}. <a routerLink="/metas">Crear una meta</a></p>
          }
        </section>
      }
    </div>
  `,
})
export class Dashboard implements OnDestroy {
  private readonly api = inject(Api);
  private readonly lienzo = viewChild<ElementRef<HTMLCanvasElement>>('lienzo');
  private grafico: Chart<'bar'> | null = null;

  private readonly hoy = new Date();
  readonly anio = signal(this.hoy.getFullYear());
  readonly mes = signal(this.hoy.getMonth() + 1);
  readonly resumen = signal<ResumenGeneral | null>(null);
  readonly metas = signal<Meta[]>([]);
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  readonly monedaElegida = signal<string | null>(null);

  readonly tituloMes = computed(() => `${nombreMes(this.mes())} ${this.anio()}`);

  /** Datos de la moneda elegida (o la primera). */
  readonly datos = computed<ResumenPorMoneda | null>(() => {
    const porMoneda = this.resumen()?.porMoneda ?? [];
    return porMoneda.find(m => m.moneda === this.monedaElegida()) ?? porMoneda[0] ?? null;
  });

  readonly metasDeLaMoneda = computed(() => this.metas().filter(m => m.moneda === this.datos()?.moneda));

  constructor() {
    this.cargar();
    // Redibuja el gráfico cuando cambian los datos o aparece el <canvas>.
    effect(() => this.dibujar(this.datos(), this.lienzo()?.nativeElement));
  }

  ngOnDestroy(): void {
    this.grafico?.destroy();
  }

  moverMes(delta: number): void {
    const fecha = new Date(this.anio(), this.mes() - 1 + delta, 1);
    this.anio.set(fecha.getFullYear());
    this.mes.set(fecha.getMonth() + 1);
    this.cargar();
  }

  etiquetaMes(anio: number, mes: number): string {
    return `${nombreMes(mes).slice(0, 3)} ${String(anio).slice(2)}`;
  }

  anchoBarra(total: number, d: ResumenPorMoneda): number {
    const maximo = Math.max(...d.pagosPorCategoria.map(c => c.total));
    return maximo > 0 ? (total / maximo) * 100 : 0;
  }

  estiloEstado(estado: EstadoMeta): string {
    return ESTILO_ESTADO[estado];
  }

  nombreTipo(clave: string): string {
    return NOMBRES_TIPO[clave] ?? clave;
  }

  textoDias(m: Meta): string {
    if (m.estado === 'Cumplida') return '¡Objetivo alcanzado!';
    if (m.diasRestantes < 0) return `Venció hace ${-m.diasRestantes} días`;
    if (m.diasRestantes === 0) return 'Vence hoy';
    return `Quedan ${m.diasRestantes} días`;
  }

  private cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    forkJoin({
      resumen: this.api.resumenGeneral(this.anio(), this.mes(), zonaDelNavegador()),
      metas: this.api.metas(),
    }).subscribe({
      next: ({ resumen, metas }) => {
        this.resumen.set(resumen);
        this.metas.set(metas);
        this.cargando.set(false);
      },
      error: e => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  private dibujar(d: ResumenPorMoneda | null, canvas: HTMLCanvasElement | undefined): void {
    if (!d || !canvas) {
      this.grafico?.destroy();
      this.grafico = null;
      return;
    }
    const estilos = getComputedStyle(document.documentElement);
    const color = (variable: string) => estilos.getPropertyValue(variable).trim();
    const etiquetas = d.ultimosMeses.map(p => this.etiquetaMes(p.anio, p.mes));
    const series = [
      { label: 'Ingresos', data: d.ultimosMeses.map(p => p.ingresos), backgroundColor: color('--serie-ingresos') },
      { label: 'Pagos', data: d.ultimosMeses.map(p => p.pagos), backgroundColor: color('--serie-pagos') },
    ].map(s => ({ ...s, borderRadius: 4, borderSkipped: 'start' as const, maxBarThickness: 26 }));

    if (this.grafico && this.grafico.canvas === canvas) {
      this.grafico.data.labels = etiquetas;
      this.grafico.data.datasets = series;
      this.grafico.update();
      return;
    }

    this.grafico?.destroy();
    const moneda = d.moneda;
    this.grafico = new Chart(canvas, {
      type: 'bar',
      data: { labels: etiquetas, datasets: series },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation: { duration: 250 },
        interaction: { mode: 'index', intersect: false },
        datasets: { bar: { categoryPercentage: 0.6, barPercentage: 0.92 } },
        plugins: {
          legend: {
            position: 'top', align: 'start',
            labels: { usePointStyle: true, pointStyle: 'rectRounded', boxWidth: 10, color: color('--texto-2') },
          },
          tooltip: {
            callbacks: { label: c => `${c.dataset.label}: ${formatearDinero(c.parsed.y ?? 0, moneda)}` },
          },
        },
        scales: {
          x: { grid: { display: false }, ticks: { color: color('--texto-2') }, border: { color: color('--borde') } },
          y: {
            beginAtZero: true,
            grid: { color: color('--superficie-2') },
            border: { display: false },
            ticks: {
              color: color('--texto-2'),
              maxTicksLimit: 5,
              callback: v => new Intl.NumberFormat('es-BO', { notation: 'compact' }).format(Number(v)),
            },
          },
        },
      },
    });
  }
}
