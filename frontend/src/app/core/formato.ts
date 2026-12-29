import { HttpErrorResponse } from '@angular/common/http';
import { Pipe, PipeTransform } from '@angular/core';

const LOCALE = 'es-BO';

/** Zona horaria del navegador (por ejemplo America/La_Paz), para que los meses empiecen a medianoche local. */
export function zonaDelNavegador(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
}

/** Fecha de hoy en formato YYYY-MM-DD, en hora local. */
export function hoyIso(): string {
  return fechaLocalIso(new Date());
}

export function fechaLocalIso(fecha: Date): string {
  const d = String(fecha.getDate()).padStart(2, '0');
  const m = String(fecha.getMonth() + 1).padStart(2, '0');
  return `${fecha.getFullYear()}-${m}-${d}`;
}

/**
 * Fecha de una operación a partir de un <input type="date">. Si es hoy o está vacía, no se envía
 * (la API usa el momento actual); si es otro día, se envía ese día a las 12:00 locales, lejos de los
 * bordes del día para que no cambie de fecha al pasar a UTC.
 */
export function fechaParaOperacion(dia: string | null | undefined): string | undefined {
  if (!dia || dia === hoyIso()) return undefined;
  return new Date(`${dia}T12:00:00`).toISOString();
}

/** Inicio y fin de un día local, en ISO, para filtros de rango. */
export function inicioDelDia(dia: string): string {
  return new Date(`${dia}T00:00:00`).toISOString();
}

export function finDelDia(dia: string): string {
  return new Date(`${dia}T23:59:59.999`).toISOString();
}

export function formatearDinero(monto: number, moneda: string): string {
  try {
    return new Intl.NumberFormat(LOCALE, { style: 'currency', currency: moneda }).format(monto);
  } catch {
    return `${monto.toFixed(2)} ${moneda}`;
  }
}

const NOMBRES_MES = ['enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio', 'julio', 'agosto',
  'septiembre', 'octubre', 'noviembre', 'diciembre'];

export function nombreMes(mes: number): string {
  return NOMBRES_MES[mes - 1] ?? String(mes);
}

/** 1234.5 BOB -> "Bs 1.234,50" (según el formato del país). */
@Pipe({ name: 'dinero' })
export class DineroPipe implements PipeTransform {
  transform(monto: number | null | undefined, moneda: string): string {
    return monto === null || monto === undefined ? '' : formatearDinero(monto, moneda);
  }
}

/** Fecha ISO -> "23 dic 2026". */
@Pipe({ name: 'fecha' })
export class FechaPipe implements PipeTransform {
  transform(iso: string | null | undefined, conHora = false): string {
    if (!iso) return '';
    // Las fechas "YYYY-MM-DD" (fechas límite) se muestran tal cual, sin convertir de zona horaria.
    const fecha = /^\d{4}-\d{2}-\d{2}$/.test(iso) ? new Date(`${iso}T00:00:00`) : new Date(iso);
    return new Intl.DateTimeFormat(LOCALE, {
      day: 'numeric', month: 'short', year: 'numeric',
      ...(conHora ? { hour: '2-digit', minute: '2-digit' } : {}),
    }).format(fecha);
  }
}

export const NOMBRES_TIPO: Record<string, string> = {
  Deposito: 'Depósito', Retiro: 'Retiro', Ingreso: 'Ingreso', Pago: 'Pago',
  EnCurso: 'En curso', Cumplida: 'Cumplida', Vencida: 'Vencida',
};

/**
 * Mensaje para el usuario a partir de un error de la API (ProblemDetails de ASP.NET Core).
 * Prioriza los errores de validación por campo; si no hay, usa el título.
 */
export function mensajeDeError(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) return 'Ocurrió un error inesperado.';
  if (error.status === 0) return 'No se pudo conectar con el servidor. Verifica que la API esté en marcha.';
  if (error.status === 429) return 'Demasiados intentos. Espera un minuto y vuelve a intentar.';

  const problema = error.error as { title?: string; detail?: string; errors?: Record<string, string[]> } | null;
  const errores = problema?.errors ? Object.values(problema.errors).flat() : [];
  if (errores.length > 0) return errores.join(' ');
  if (problema?.title) return problema.detail ? `${problema.title} ${problema.detail}` : problema.title;
  if (error.status >= 500) return 'El servidor tuvo un problema. Intenta de nuevo en un momento.';
  return 'No se pudo completar la operación.';
}

/** 75.95 -> "75,95 %" (el porcentaje ya viene de 0 a 100 desde la API). */
@Pipe({ name: 'porcentaje' })
export class PorcentajePipe implements PipeTransform {
  transform(valor: number | null | undefined): string {
    if (valor === null || valor === undefined) return '';
    return new Intl.NumberFormat(LOCALE, { style: 'percent', maximumFractionDigits: 2 }).format(valor / 100);
  }
}
