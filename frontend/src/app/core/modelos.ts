// Tipos que reflejan los DTO de la API (backend/src/AhorroPersonal.Api/Funcionalidades).

export interface Usuario {
  id: string;
  nombre: string;
  email: string;
}

export interface RespuestaAutenticacion {
  token: string;
  expiraEn: string;
  usuario: Usuario;
}

export interface Cuenta {
  id: string;
  nombre: string;
  moneda: string;
  saldoInicial: number;
  saldoActual: number;
  archivada: boolean;
  fechaCreacion: string;
}

export type TipoMovimiento = 'Deposito' | 'Retiro' | 'Ingreso' | 'Pago';
export type TipoCategoria = 'Ingreso' | 'Pago';

export interface Movimiento {
  id: string;
  cuentaId: string;
  tipo: TipoMovimiento;
  monto: number;
  fecha: string;
  categoriaId: string | null;
  descripcion: string | null;
  contraparte: string | null;
  referencia: string | null;
  fechaRegistro: string;
}

export interface RespuestaMovimiento {
  movimiento: Movimiento;
  saldoActualCuenta: number;
}

export interface Categoria {
  id: string;
  nombre: string;
  tipo: TipoCategoria;
  esPredefinida: boolean;
}

/** Ingreso o pago con los nombres de cuenta y categoría. */
export interface Operacion {
  id: string;
  tipo: TipoMovimiento;
  cuentaId: string;
  cuentaNombre: string;
  moneda: string;
  categoriaId: string;
  categoriaNombre: string;
  monto: number;
  fecha: string;
  contraparte: string | null;
  referencia: string | null;
  descripcion: string | null;
  fechaRegistro: string;
}

export interface RespuestaOperacion {
  operacion: Operacion;
  saldoActualCuenta: number;
}

export interface TotalOperacionPorMoneda {
  moneda: string;
  total: number;
}

export interface RespuestaEliminarOperacion {
  saldoActualCuenta: number;
}

export interface SolicitudPagoRecurrente {
  cuentaId: string;
  categoriaId: string;
  monto: number;
  diaVencimiento: number;
}

export interface PagoRecurrente {
  id: string;
  cuentaId: string;
  cuentaNombre: string;
  moneda: string;
  categoriaId: string;
  categoriaNombre: string;
  monto: number;
  diaVencimiento: number;
  activa: boolean;
  fechaCreacion: string;
}

export type EstadoVencimientoPago = 'Pendiente' | 'Procesando' | 'Pagado' | 'Cancelado';

export interface VencimientoPagoRecurrente {
  id: string;
  pagoRecurrenteId: string;
  cuentaId: string;
  cuentaNombre: string;
  moneda: string;
  categoriaId: string;
  categoriaNombre: string;
  monto: number;
  anio: number;
  mes: number;
  fechaVencimiento: string;
  estado: EstadoVencimientoPago;
  fechaPago: string | null;
  movimientoId: string | null;
}

export interface RespuestaConfirmarPagoRecurrente {
  vencimiento: VencimientoPagoRecurrente;
  saldoActualCuenta: number;
}

export interface ResultadoPaginado<T> {
  items: T[];
  pagina: number;
  tamanoPagina: number;
  total: number;
  totalPaginas: number;
}

export type EstadoMeta = 'EnCurso' | 'Cumplida' | 'Vencida';

export interface Meta {
  id: string;
  nombre: string;
  cuentaId: string;
  cuentaNombre: string;
  moneda: string;
  montoObjetivo: number;
  fechaLimite: string;
  montoAcumulado: number;
  montoFaltante: number;
  porcentaje: number;
  diasRestantes: number;
  estado: EstadoMeta;
  fechaCreacion: string;
}

export interface TotalPorCategoria {
  categoriaId: string;
  nombre: string;
  total: number;
  cantidad: number;
  porcentaje: number;
}

export interface ResumenMensual {
  cuentaId: string;
  cuentaNombre: string;
  moneda: string;
  anio: number;
  mes: number;
  zonaHoraria: string;
  saldoInicial: number;
  totalDepositos: number;
  totalRetiros: number;
  totalIngresos: number;
  totalPagos: number;
  variacionNeta: number;
  saldoFinal: number;
  cantidadMovimientos: number;
  ingresosPorCategoria: TotalPorCategoria[];
  pagosPorCategoria: TotalPorCategoria[];
}

export interface PuntoMensual {
  anio: number;
  mes: number;
  ingresos: number;
  pagos: number;
  depositos: number;
  retiros: number;
}

export interface ResumenPorMoneda {
  moneda: string;
  saldoTotal: number;
  cuentas: { id: string; nombre: string; saldoActual: number }[];
  totalDepositos: number;
  totalRetiros: number;
  totalIngresos: number;
  totalPagos: number;
  balance: number;
  ingresosPorCategoria: TotalPorCategoria[];
  pagosPorCategoria: TotalPorCategoria[];
  ultimosMeses: PuntoMensual[];
}

export interface ResumenGeneral {
  anio: number;
  mes: number;
  zonaHoraria: string;
  porMoneda: ResumenPorMoneda[];
}
