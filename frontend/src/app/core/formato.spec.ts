import { HttpErrorResponse } from '@angular/common/http';
import { fechaLocalIso, fechaParaOperacion, hoyIso, mensajeDeError, nombreMes } from './formato';

describe('mensajeDeError', () => {
  const error = (status: number, cuerpo: unknown = null) => new HttpErrorResponse({ status, error: cuerpo });

  it('sin conexión', () => {
    expect(mensajeDeError(error(0))).toContain('No se pudo conectar');
  });

  it('límite de intentos', () => {
    expect(mensajeDeError(error(429))).toContain('Demasiados intentos');
  });

  it('prioriza los errores de validación por campo', () => {
    const cuerpo = { title: 'One or more validation errors occurred.', errors: { Monto: ['El monto debe ser mayor que 0.'] } };
    expect(mensajeDeError(error(400, cuerpo))).toBe('El monto debe ser mayor que 0.');
  });

  it('usa título y detalle del ProblemDetails', () => {
    const cuerpo = { title: 'Saldo insuficiente.', detail: 'El saldo actual es 10,00.' };
    expect(mensajeDeError(error(422, cuerpo))).toBe('Saldo insuficiente. El saldo actual es 10,00.');
  });

  it('error del servidor sin cuerpo', () => {
    expect(mensajeDeError(error(500))).toContain('El servidor tuvo un problema');
  });

  it('errores que no son HTTP', () => {
    expect(mensajeDeError(new Error('x'))).toBe('Ocurrió un error inesperado.');
  });
});

describe('fechas', () => {
  it('fechaLocalIso usa la fecha local con ceros', () => {
    expect(fechaLocalIso(new Date(2026, 0, 5))).toBe('2026-01-05');
  });

  it('fechaParaOperacion no envía nada si es hoy o está vacía', () => {
    expect(fechaParaOperacion(hoyIso())).toBeUndefined();
    expect(fechaParaOperacion('')).toBeUndefined();
  });

  it('fechaParaOperacion envía otro día a las 12:00 locales', () => {
    const iso = fechaParaOperacion('2026-03-10')!;
    const fecha = new Date(iso);
    expect(fechaLocalIso(fecha)).toBe('2026-03-10');
    expect(fecha.getHours()).toBe(12);
  });

  it('nombreMes', () => {
    expect(nombreMes(1)).toBe('enero');
    expect(nombreMes(12)).toBe('diciembre');
  });
});
