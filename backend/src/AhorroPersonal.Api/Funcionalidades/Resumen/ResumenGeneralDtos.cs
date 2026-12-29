namespace AhorroPersonal.Api.Funcionalidades.Resumen;

/// <summary>
/// Datos del dashboard: todas las cuentas del usuario, agrupadas por moneda
/// (no se suman monedas distintas, decisión 2.3).
/// </summary>
public record ResumenGeneralDto(
    int Anio,
    int Mes,
    string ZonaHoraria,
    DateTimeOffset Desde,
    DateTimeOffset Hasta,
    IReadOnlyList<ResumenPorMonedaDto> PorMoneda);

public record ResumenPorMonedaDto(
    string Moneda,
    decimal SaldoTotal,                      // suma del saldo actual de las cuentas activas
    IReadOnlyList<SaldoCuentaDto> Cuentas,   // cuentas activas, de mayor a menor saldo
    decimal TotalDepositos,                  // del mes, en todas las cuentas (también archivadas)
    decimal TotalRetiros,
    decimal TotalIngresos,
    decimal TotalPagos,
    decimal Balance,                         // ingresos - pagos del mes
    IReadOnlyList<TotalPorCategoriaDto> IngresosPorCategoria,
    IReadOnlyList<TotalPorCategoriaDto> PagosPorCategoria,
    IReadOnlyList<PuntoMensualDto> UltimosMeses);  // del más antiguo al mes pedido

public record SaldoCuentaDto(Guid Id, string Nombre, decimal SaldoActual);

public record PuntoMensualDto(int Anio, int Mes, decimal Ingresos, decimal Pagos, decimal Depositos, decimal Retiros);
