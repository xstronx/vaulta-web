import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  Categoria, Cuenta, Meta, Movimiento, Operacion, RespuestaAutenticacion, RespuestaMovimiento,
  RespuestaEliminarOperacion, RespuestaOperacion, ResultadoPaginado, ResumenGeneral, ResumenMensual,
  PagoRecurrente, RespuestaConfirmarPagoRecurrente, SolicitudPagoRecurrente,
  TipoCategoria, TipoMovimiento, TotalOperacionPorMoneda, VencimientoPagoRecurrente,
} from './modelos';

/** Quita los parámetros vacíos para no enviar "?cuentaId=&...". */
function parametros(valores: Record<string, string | number | boolean | null | undefined>): HttpParams {
  let params = new HttpParams();
  for (const [clave, valor] of Object.entries(valores)) {
    if (valor !== null && valor !== undefined && valor !== '') params = params.set(clave, String(valor));
  }
  return params;
}

export interface FiltrosOperaciones {
  cuentaId?: string;
  categoriaId?: string;
  desde?: string;
  hasta?: string;
  pagina?: number;
  tamanoPagina?: number;
}

export interface DatosOperacion {
  cuentaId: string;
  categoriaId: string;
  monto: number;
  fecha?: string;
  contraparte?: string;
  referencia?: string;
  descripcion?: string;
}

/** Cliente de la API. Las rutas son relativas: en desarrollo las atiende el proxy de Angular. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  // ---- Autenticación ----
  registrar(nombre: string, email: string, password: string): Observable<RespuestaAutenticacion> {
    return this.http.post<RespuestaAutenticacion>('/api/auth/registro', { nombre, email, password });
  }

  login(email: string, password: string): Observable<RespuestaAutenticacion> {
    return this.http.post<RespuestaAutenticacion>('/api/auth/login', { email, password });
  }

  // ---- Cuentas ----
  cuentas(incluirArchivadas = false): Observable<Cuenta[]> {
    return this.http.get<Cuenta[]>('/api/cuentas', { params: parametros({ incluirArchivadas }) });
  }

  cuenta(id: string): Observable<Cuenta> {
    return this.http.get<Cuenta>(`/api/cuentas/${id}`);
  }

  crearCuenta(nombre: string, moneda: string, saldoInicial: number): Observable<Cuenta> {
    return this.http.post<Cuenta>('/api/cuentas', { nombre, moneda, saldoInicial });
  }

  renombrarCuenta(id: string, nombre: string): Observable<Cuenta> {
    return this.http.put<Cuenta>(`/api/cuentas/${id}`, { nombre });
  }

  archivarCuenta(id: string, archivar: boolean): Observable<Cuenta> {
    return this.http.post<Cuenta>(`/api/cuentas/${id}/${archivar ? 'archivar' : 'desarchivar'}`, null);
  }

  // ---- Movimientos (depósitos y retiros) ----
  movimientos(cuentaId: string, pagina: number, tipo?: TipoMovimiento): Observable<ResultadoPaginado<Movimiento>> {
    return this.http.get<ResultadoPaginado<Movimiento>>(`/api/cuentas/${cuentaId}/movimientos`, {
      params: parametros({ pagina, tamanoPagina: 15, tipo }),
    });
  }

  registrarMovimiento(cuentaId: string, tipo: 'Deposito' | 'Retiro', monto: number, fecha?: string,
    descripcion?: string): Observable<RespuestaMovimiento> {
    return this.http.post<RespuestaMovimiento>(`/api/cuentas/${cuentaId}/movimientos`, { tipo, monto, fecha, descripcion });
  }

  // ---- Categorías ----
  categorias(tipo?: TipoCategoria): Observable<Categoria[]> {
    return this.http.get<Categoria[]>('/api/categorias', { params: parametros({ tipo }) });
  }

  crearCategoria(nombre: string, tipo: TipoCategoria): Observable<Categoria> {
    return this.http.post<Categoria>('/api/categorias', { nombre, tipo });
  }

  renombrarCategoria(id: string, nombre: string): Observable<Categoria> {
    return this.http.put<Categoria>(`/api/categorias/${id}`, { nombre });
  }

  eliminarCategoria(id: string): Observable<void> {
    return this.http.delete<void>(`/api/categorias/${id}`);
  }

  // ---- Ingresos y pagos ----
  operaciones(recurso: 'ingresos' | 'pagos', filtros: FiltrosOperaciones): Observable<ResultadoPaginado<Operacion>> {
    return this.http.get<ResultadoPaginado<Operacion>>(`/api/${recurso}`, { params: parametros({ ...filtros }) });
  }

  registrarOperacion(recurso: 'ingresos' | 'pagos', datos: DatosOperacion): Observable<RespuestaOperacion> {
    return this.http.post<RespuestaOperacion>(`/api/${recurso}`, datos);
  }

  actualizarOperacion(recurso: 'ingresos' | 'pagos', id: string, datos: DatosOperacion): Observable<RespuestaOperacion> {
    return this.http.put<RespuestaOperacion>(`/api/${recurso}/${id}`, datos);
  }

  eliminarOperacion(recurso: 'ingresos' | 'pagos', id: string): Observable<RespuestaEliminarOperacion> {
    return this.http.delete<RespuestaEliminarOperacion>(`/api/${recurso}/${id}`);
  }

  totalesOperaciones(recurso: 'ingresos' | 'pagos', filtros: Omit<FiltrosOperaciones, 'pagina' | 'tamanoPagina'>): Observable<TotalOperacionPorMoneda[]> {
    return this.http.get<TotalOperacionPorMoneda[]>(`/api/${recurso}/totales`, { params: parametros({ ...filtros }) });
  }

  pagosRecurrentes(activa?: boolean): Observable<PagoRecurrente[]> {
    return this.http.get<PagoRecurrente[]>('/api/pagos-recurrentes', { params: parametros({ activa }) });
  }

  crearPagoRecurrente(datos: SolicitudPagoRecurrente): Observable<PagoRecurrente> {
    return this.http.post<PagoRecurrente>('/api/pagos-recurrentes', datos);
  }

  actualizarPagoRecurrente(id: string, datos: SolicitudPagoRecurrente): Observable<PagoRecurrente> {
    return this.http.put<PagoRecurrente>(`/api/pagos-recurrentes/${id}`, datos);
  }

  cambiarEstadoPagoRecurrente(id: string, activa: boolean): Observable<PagoRecurrente> {
    return this.http.post<PagoRecurrente>(`/api/pagos-recurrentes/${id}/${activa ? 'activar' : 'desactivar'}`, null);
  }

  generarVencimientosRecurrentes(anio: number, mes: number): Observable<void> {
    return this.http.post<void>('/api/pagos-recurrentes/generar', null, { params: parametros({ anio, mes }) });
  }

  vencimientosRecurrentes(anio: number, mes: number): Observable<VencimientoPagoRecurrente[]> {
    return this.http.get<VencimientoPagoRecurrente[]>('/api/pagos-recurrentes/pendientes', { params: parametros({ anio, mes }) });
  }

  pagarVencimientoRecurrente(id: string): Observable<RespuestaConfirmarPagoRecurrente> {
    return this.http.post<RespuestaConfirmarPagoRecurrente>(`/api/pagos-recurrentes/pendientes/${id}/pagar`, null);
  }

  cancelarVencimientoRecurrente(id: string): Observable<void> {
    return this.http.delete<void>(`/api/pagos-recurrentes/pendientes/${id}`);
  }

  // ---- Metas ----
  metas(): Observable<Meta[]> {
    return this.http.get<Meta[]>('/api/metas');
  }

  crearMeta(cuentaId: string, nombre: string, montoObjetivo: number, fechaLimite: string): Observable<Meta> {
    return this.http.post<Meta>('/api/metas', { cuentaId, nombre, montoObjetivo, fechaLimite });
  }

  actualizarMeta(id: string, nombre: string, montoObjetivo: number, fechaLimite: string): Observable<Meta> {
    return this.http.put<Meta>(`/api/metas/${id}`, { nombre, montoObjetivo, fechaLimite });
  }

  eliminarMeta(id: string): Observable<void> {
    return this.http.delete<void>(`/api/metas/${id}`);
  }

  // ---- Resúmenes ----
  resumenGeneral(anio: number, mes: number, zona: string): Observable<ResumenGeneral> {
    return this.http.get<ResumenGeneral>('/api/resumen', { params: parametros({ anio, mes, zona }) });
  }

  resumenCuenta(cuentaId: string, anio: number, mes: number, zona: string): Observable<ResumenMensual> {
    return this.http.get<ResumenMensual>(`/api/cuentas/${cuentaId}/resumen`, { params: parametros({ anio, mes, zona }) });
  }
}
