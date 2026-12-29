namespace AhorroPersonal.Api.Funcionalidades.Resumen;

/// <summary>
/// Resumen de un mes de una cuenta. Se cumple siempre:
/// SaldoFinal = SaldoInicial + TotalDepositos + TotalIngresos - TotalRetiros - TotalPagos.
/// </summary>
public record ResumenMensualDto(
    Guid CuentaId,
    string CuentaNombre,
    string Moneda,
    int Anio,
    int Mes,
    string ZonaHoraria,
    DateTimeOffset Desde,          // inicio del mes en UTC (incluido)
    DateTimeOffset Hasta,          // inicio del mes siguiente en UTC (excluido)
    decimal SaldoInicial,          // saldo al empezar el mes
    decimal TotalDepositos,
    decimal TotalRetiros,
    decimal TotalIngresos,
    decimal TotalPagos,
    decimal VariacionNeta,         // SaldoFinal - SaldoInicial
    decimal SaldoFinal,            // saldo al terminar el mes
    int CantidadMovimientos,
    IReadOnlyList<TotalPorCategoriaDto> IngresosPorCategoria,
    IReadOnlyList<TotalPorCategoriaDto> PagosPorCategoria);

/// <param name="Porcentaje">Parte del total de ingresos (o de pagos) del mes, de 0 a 100.</param>
public record TotalPorCategoriaDto(Guid CategoriaId, string Nombre, decimal Total, int Cantidad, decimal Porcentaje);
