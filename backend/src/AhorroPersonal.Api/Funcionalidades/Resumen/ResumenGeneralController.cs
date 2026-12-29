using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.Resumen;

[ApiController]
[Route("api/resumen")]
public class ResumenGeneralController(AppDbContext db, TimeProvider reloj) : ControllerBase
{
    /// <summary>Meses que incluye la serie para el gráfico, contando el mes pedido.</summary>
    public const int MesesDeHistorial = 6;

    /// <summary>
    /// Resumen de todas las cuentas para el dashboard. Sin año ni mes, es el mes actual.
    /// </summary>
    /// <param name="zona">Zona horaria IANA que define los límites de cada mes (por defecto UTC).</param>
    [HttpGet]
    [ProducesResponseType<ResumenGeneralDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Obtener(
        [FromQuery] int? anio,
        [FromQuery] int? mes,
        [FromQuery] string? zona,
        CancellationToken ct)
    {
        if (!PeriodoMensual.IntentarObtenerZona(zona, out var zonaHoraria))
            ModelState.AddModelError(nameof(zona), "Zona horaria desconocida. Usa un identificador IANA, por ejemplo America/La_Paz.");
        if (anio is < 2000 or > 2100)
            ModelState.AddModelError(nameof(anio), "El año debe estar entre 2000 y 2100.");
        if (mes is < 1 or > 12)
            ModelState.AddModelError(nameof(mes), "El mes debe estar entre 1 y 12.");
        if ((anio is null) != (mes is null))
            ModelState.AddModelError(nameof(mes), "Indica año y mes juntos, o ninguno para el mes actual.");
        if (!ModelState.IsValid) return ValidationProblem();

        var (anioActual, mesActual) = PeriodoMensual.MesActual(reloj.GetUtcNow(), zonaHoraria);
        var inicioDelPedido = new DateOnly(anio ?? anioActual, mes ?? mesActual, 1);
        var periodos = Enumerable.Range(0, MesesDeHistorial)
            .Select(i => inicioDelPedido.AddMonths(i - MesesDeHistorial + 1))
            .Select(d => PeriodoMensual.Crear(d.Year, d.Month, zonaHoraria))
            .ToList();
        var periodo = periodos[^1];

        var usuarioId = User.ObtenerUsuarioId();

        var cuentas = await db.Cuentas.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .Select(c => new { c.Id, c.Nombre, c.Moneda, c.SaldoActual, c.Archivada })
            .ToListAsync(ct);

        // Movimientos de la ventana completa (6 meses). Un usuario registra pocos movimientos por mes,
        // así que se agrupan en memoria: agrupar por mes local en SQL dependería de la zona horaria.
        var desde = periodos[0].Desde;
        var movimientos = await db.Movimientos.AsNoTracking()
            .Where(m => m.Cuenta!.UsuarioId == usuarioId && m.Fecha >= desde && m.Fecha < periodo.Hasta)
            .Select(m => new
            {
                m.Cuenta!.Moneda, m.Tipo, m.Monto, m.Fecha, m.CategoriaId,
                CategoriaNombre = m.Categoria != null ? m.Categoria.Nombre : null,
            })
            .ToListAsync(ct);

        var monedas = cuentas.Where(c => !c.Archivada).Select(c => c.Moneda)
            .Concat(movimientos.Select(m => m.Moneda))
            .Distinct()
            .Order();

        var porMoneda = monedas.Select(moneda =>
        {
            var activas = cuentas.Where(c => c.Moneda == moneda && !c.Archivada)
                .OrderByDescending(c => c.SaldoActual).ThenBy(c => c.Nombre)
                .Select(c => new SaldoCuentaDto(c.Id, c.Nombre, c.SaldoActual))
                .ToList();

            var deLaMoneda = movimientos.Where(m => m.Moneda == moneda).ToList();
            var delMes = deLaMoneda.Where(m => m.Fecha >= periodo.Desde).ToList();
            decimal Total(TipoMovimiento tipo) => delMes.Where(m => m.Tipo == tipo).Sum(m => m.Monto);

            List<TotalPorCategoriaDto> Desglose(TipoMovimiento tipo) => DesgloseCategorias.Calcular(delMes
                .Where(m => m.Tipo == tipo && m.CategoriaId is not null)
                .Select(m => new TotalCategoria(m.CategoriaId!.Value, m.CategoriaNombre!, m.Monto, 1)));

            var serie = periodos.Select(p =>
            {
                var enMes = deLaMoneda.Where(m => m.Fecha >= p.Desde && m.Fecha < p.Hasta).ToList();
                decimal Suma(TipoMovimiento tipo) => enMes.Where(m => m.Tipo == tipo).Sum(m => m.Monto);
                return new PuntoMensualDto(p.Anio, p.Mes,
                    Suma(TipoMovimiento.Ingreso), Suma(TipoMovimiento.Pago),
                    Suma(TipoMovimiento.Deposito), Suma(TipoMovimiento.Retiro));
            }).ToList();

            var ingresos = Total(TipoMovimiento.Ingreso);
            var pagos = Total(TipoMovimiento.Pago);
            return new ResumenPorMonedaDto(
                moneda, activas.Sum(c => c.SaldoActual), activas,
                Total(TipoMovimiento.Deposito), Total(TipoMovimiento.Retiro), ingresos, pagos, ingresos - pagos,
                Desglose(TipoMovimiento.Ingreso), Desglose(TipoMovimiento.Pago), serie);
        }).ToList();

        return Ok(new ResumenGeneralDto(periodo.Anio, periodo.Mes, zonaHoraria.Id, periodo.Desde, periodo.Hasta, porMoneda));
    }
}
