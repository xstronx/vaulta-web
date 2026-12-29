using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.Resumen;

[ApiController]
[Route("api/cuentas/{cuentaId:guid}/resumen")]
public class ResumenController(AppDbContext db, TimeProvider reloj) : ControllerBase
{
    /// <summary>
    /// Resumen mensual de una cuenta. Sin año ni mes, es el mes actual.
    /// </summary>
    /// <param name="zona">Zona horaria IANA que define dónde empieza y termina el mes (por defecto UTC).</param>
    /// <remarks>
    /// El saldo inicial del mes es el saldo inicial de la cuenta más todos los movimientos anteriores al mes.
    /// Como se aceptan movimientos con fecha pasada, un mes anterior puede mostrar un saldo negativo
    /// aunque el saldo actual nunca lo haya sido (la regla de saldo no negativo se aplica al saldo actual).
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<ResumenMensualDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(
        Guid cuentaId,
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
        var periodo = PeriodoMensual.Crear(anio ?? anioActual, mes ?? mesActual, zonaHoraria);

        var usuarioId = User.ObtenerUsuarioId();
        var cuenta = await db.Cuentas.AsNoTracking()
            .Where(c => c.Id == cuentaId && c.UsuarioId == usuarioId)
            .Select(c => new { c.Id, c.Nombre, c.Moneda, c.SaldoInicial })
            .SingleOrDefaultAsync(ct);
        if (cuenta is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "La cuenta no existe.");

        var movimientos = db.Movimientos.AsNoTracking().Where(m => m.CuentaId == cuentaId);

        // Todo lo anterior al mes, con signo: suma depósitos e ingresos, resta retiros y pagos.
        var netoAnterior = await movimientos
            .Where(m => m.Fecha < periodo.Desde)
            .SumAsync(m => m.Tipo == TipoMovimiento.Deposito || m.Tipo == TipoMovimiento.Ingreso ? m.Monto : -m.Monto, ct);

        // Totales del mes por tipo y categoría, en una sola consulta agrupada.
        var grupos = await movimientos
            .Where(m => m.Fecha >= periodo.Desde && m.Fecha < periodo.Hasta)
            .GroupBy(m => new { m.Tipo, m.CategoriaId, CategoriaNombre = m.Categoria!.Nombre })
            .Select(g => new { g.Key.Tipo, g.Key.CategoriaId, g.Key.CategoriaNombre, Total = g.Sum(m => m.Monto), Cantidad = g.Count() })
            .ToListAsync(ct);

        decimal TotalDe(TipoMovimiento tipo) => grupos.Where(g => g.Tipo == tipo).Sum(g => g.Total);

        List<TotalPorCategoriaDto> DesglosePor(TipoMovimiento tipo) => DesgloseCategorias.Calcular(grupos
            .Where(g => g.Tipo == tipo && g.CategoriaId is not null)
            .Select(g => new TotalCategoria(g.CategoriaId!.Value, g.CategoriaNombre!, g.Total, g.Cantidad)));

        var depositos = TotalDe(TipoMovimiento.Deposito);
        var retiros = TotalDe(TipoMovimiento.Retiro);
        var ingresos = TotalDe(TipoMovimiento.Ingreso);
        var pagos = TotalDe(TipoMovimiento.Pago);
        var saldoInicial = cuenta.SaldoInicial + netoAnterior;
        var variacion = depositos + ingresos - retiros - pagos;

        return Ok(new ResumenMensualDto(
            cuenta.Id, cuenta.Nombre, cuenta.Moneda,
            periodo.Anio, periodo.Mes, zonaHoraria.Id, periodo.Desde, periodo.Hasta,
            saldoInicial, depositos, retiros, ingresos, pagos,
            variacion, saldoInicial + variacion,
            grupos.Sum(g => g.Cantidad),
            DesglosePor(TipoMovimiento.Ingreso),
            DesglosePor(TipoMovimiento.Pago)));
    }
}
