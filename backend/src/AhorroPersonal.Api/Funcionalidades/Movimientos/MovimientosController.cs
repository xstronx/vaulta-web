using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.Movimientos;

/// <summary>
/// Movimientos de una cuenta del usuario autenticado. No se editan ni se borran (decisión 2.5):
/// un error se corrige con un movimiento inverso.
/// </summary>
[ApiController]
[Route("api/cuentas/{cuentaId:guid}/movimientos")]
public class MovimientosController(AppDbContext db, ServicioMovimientos servicio, TimeProvider reloj) : ControllerBase
{
    private Guid UsuarioId => User.ObtenerUsuarioId();

    [HttpPost]
    [ProducesResponseType<RespuestaMovimiento>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Registrar(Guid cuentaId, SolicitudMovimiento solicitud, CancellationToken ct)
    {
        var tipo = solicitud.Tipo!.Value;
        if (tipo.RequiereCategoria())
        {
            ModelState.AddModelError(nameof(solicitud.Tipo),
                "Aquí solo se registran depósitos y retiros. Usa /api/ingresos o /api/pagos.");
            return ValidationProblem();
        }

        var ahora = reloj.GetUtcNow();
        var fecha = solicitud.Fecha ?? ahora;
        if (ServicioMovimientos.EsFutura(fecha, ahora))
        {
            ModelState.AddModelError(nameof(solicitud.Fecha), "La fecha no puede ser futura.");
            return ValidationProblem();
        }

        var movimiento = new Movimiento
        {
            CuentaId = cuentaId,
            Tipo = tipo,
            Monto = solicitud.Monto,
            Fecha = FechaUtc.Truncar(fecha),
            Descripcion = string.IsNullOrWhiteSpace(solicitud.Descripcion) ? null : solicitud.Descripcion.Trim(),
        };

        var resultado = await servicio.Registrar(UsuarioId, movimiento, ct);
        return resultado.Estado switch
        {
            EstadoRegistro.Registrado => CreatedAtAction(nameof(Obtener),
                new { cuentaId, id = movimiento.Id },
                new RespuestaMovimiento(MovimientoDto.Desde(movimiento), resultado.SaldoActual)),
            EstadoRegistro.CuentaNoEncontrada => CuentaNoEncontrada(),
            EstadoRegistro.CuentaArchivada => Problem(statusCode: StatusCodes.Status409Conflict,
                title: "La cuenta está archivada y no admite movimientos."),
            EstadoRegistro.SaldoInsuficiente => Problem(statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "Saldo insuficiente.",
                detail: "El retiro dejaría la cuenta con saldo negativo."),
            _ => throw new InvalidOperationException($"Estado no contemplado: {resultado.Estado}"),
        };
    }

    [HttpGet]
    [ProducesResponseType<ResultadoPaginado<MovimientoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Listar(
        Guid cuentaId,
        [FromQuery] DateTimeOffset? desde,
        [FromQuery] DateTimeOffset? hasta,
        [FromQuery] TipoMovimiento? tipo,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        if (pagina < 1) ModelState.AddModelError(nameof(pagina), "La página empieza en 1.");
        if (tamanoPagina is < 1 or > 100) ModelState.AddModelError(nameof(tamanoPagina), "El tamaño de página va de 1 a 100.");
        if (desde > hasta) ModelState.AddModelError(nameof(desde), "'desde' no puede ser posterior a 'hasta'.");
        if (!ModelState.IsValid) return ValidationProblem();

        if (!await CuentaEsDelUsuario(cuentaId, ct)) return CuentaNoEncontrada();

        var consulta = db.Movimientos.AsNoTracking().Where(m => m.CuentaId == cuentaId);
        if (desde is not null) consulta = consulta.Where(m => m.Fecha >= desde.Value.ToUniversalTime());
        if (hasta is not null) consulta = consulta.Where(m => m.Fecha <= hasta.Value.ToUniversalTime());
        if (tipo is not null) consulta = consulta.Where(m => m.Tipo == tipo);

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(ct);

        return Ok(new ResultadoPaginado<MovimientoDto>(items.Select(MovimientoDto.Desde).ToList(), pagina, tamanoPagina, total));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<MovimientoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid cuentaId, Guid id, CancellationToken ct)
    {
        var movimiento = await db.Movimientos
            .AsNoTracking()
            .Where(m => m.Id == id && m.CuentaId == cuentaId && m.Cuenta!.UsuarioId == UsuarioId)
            .SingleOrDefaultAsync(ct);

        return movimiento is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "El movimiento no existe.")
            : Ok(MovimientoDto.Desde(movimiento));
    }

    private Task<bool> CuentaEsDelUsuario(Guid cuentaId, CancellationToken ct) =>
        db.Cuentas.AnyAsync(c => c.Id == cuentaId && c.UsuarioId == UsuarioId, ct);

    private ObjectResult CuentaNoEncontrada() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "La cuenta no existe.");
}
