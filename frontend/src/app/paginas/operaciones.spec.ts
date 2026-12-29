import { errorMontoPago, totalizarOperacionesPorMoneda } from './operaciones';

describe('validación del monto de pago', () => {
  it('requiere un monto mayor que cero', () => {
    expect(errorMontoPago(0, 100)).toBe('El monto debe ser mayor que cero.');
    expect(errorMontoPago(-1, 100)).toBe('El monto debe ser mayor que cero.');
  });

  it('rechaza un monto mayor que el saldo disponible', () => {
    expect(errorMontoPago(100.01, 100)).toBe('El monto supera el saldo disponible.');
    expect(errorMontoPago(100, 100)).toBeNull();
  });
});

describe('totalizarOperacionesPorMoneda', () => {
  it('suma por moneda sin mezclar monedas y ordena el resultado', () => {
    expect(totalizarOperacionesPorMoneda([
      { moneda: 'USD', monto: 8 },
      { moneda: 'BOB', monto: 10 },
      { moneda: 'USD', monto: 2.5 },
      { moneda: 'BOB', monto: 4 },
    ])).toEqual([
      { moneda: 'BOB', total: 14 },
      { moneda: 'USD', total: 10.5 },
    ]);
  });
});
