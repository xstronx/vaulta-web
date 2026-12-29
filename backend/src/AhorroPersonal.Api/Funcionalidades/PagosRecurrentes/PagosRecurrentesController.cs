using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Categorias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.PagosRecurrentes;

[ApiController]
[Route("api/pagos-recurrentes")]
public class PagosRecurrentesController(AppDbContext db, ServicioPagosRecurrentes servicio) : ControllerBase
{
    private Guid UsuarioId => User.ObtenerUsuarioId();

    [HttpGet]
    [ProducesResponseType<List<PagoRecurrenteDto>>(StatusCodes.Status200OK)]
    public async Task<List<PagoRecurrenteDto>> Listar([FromQuery] bool? activa, CancellationToken ct)
    {
        var consulta = PlantillasDelUsuario().AsNoTracking();
        if (activa is not null) consulta = consulta.Where(p => p.Activa == activa);
        return await consulta.OrderBy(p => p.DiaVencimiento).ThenBy(p => p.Id)
            .Select(p => new PagoRecurrenteDto(p.Id, p.CuentaId, p.Cuenta!.Nombre, p.Cuenta.Moneda,
                p.CategoriaId, p.Categoria!.Nombre, p.Monto, p.DiaVencimiento, p.Activa, p.FechaCreacion))
            .ToListAsync(ct);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PagoRecurrenteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var plantilla = await PlantillaDto(PlantillasDelUsuario().Where(p => p.Id == id)).SingleOrDefaultAsync(ct);
        return plantilla is null ? NoEncontrada() : Ok(plantilla);
    }

    [HttpPost]
    [ProducesResponseType<PagoRecurrenteDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(SolicitudPagoRecurrente solicitud, CancellationToken ct)
    {
        var errorCuenta = await ValidarReferencias(solicitud, ct);
        if (errorCuenta is not null) return errorCuenta;

        var plantilla = new PagoRecurrente
        {
            UsuarioId = UsuarioId,
            CuentaId = solicitud.CuentaId!.Value,
            CategoriaId = solicitud.CategoriaId!.Value,
            Monto = solicitud.Monto,
            DiaVencimiento = solicitud.DiaVencimiento,
        };
        db.PagosRecurrentes.Add(plantilla);
        await db.SaveChangesAsync(ct);
        var dto = await PlantillaDto(PlantillasDelUsuario().Where(p => p.Id == plantilla.Id)).SingleAsync(ct);
        return CreatedAtAction(nameof(Obtener), new { id = plantilla.Id }, dto);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<PagoRecurrenteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Actualizar(Guid id, SolicitudPagoRecurrente solicitud, CancellationToken ct)
    {
        var plantilla = await PlantillasDelUsuario().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (plantilla is null) return NoEncontrada();
        var errorCuenta = await ValidarReferencias(solicitud, ct);
        if (errorCuenta is not null) return errorCuenta;

        plantilla.CuentaId = solicitud.CuentaId!.Value;
        plantilla.CategoriaId = solicitud.CategoriaId!.Value;
        plantilla.Monto = solicitud.Monto;
        plantilla.DiaVencimiento = solicitud.DiaVencimiento;
        await db.SaveChangesAsync(ct);
        return Ok(await PlantillaDto(PlantillasDelUsuario().Where(p => p.Id == id)).SingleAsync(ct));
    }

    [HttpPost("{id:guid}/activar")]
    [ProducesResponseType<PagoRecurrenteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Activar(Guid id, CancellationToken ct) => CambiarEstado(id, true, ct);

    [HttpPost("{id:guid}/desactivar")]
    [ProducesResponseType<PagoRecurrenteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Desactivar(Guid id, CancellationToken ct) => CambiarEstado(id, false, ct);

    /// <summary>Devuelve los vencimientos pendientes ya generados para el mes.</summary>
    [HttpGet("pendientes")]
    [ProducesResponseType<List<VencimientoPagoRecurrenteDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Pendientes([FromQuery] int anio, [FromQuery] int mes, CancellationToken ct)
    {
        if (anio is < 1 or > 9999) ModelState.AddModelError(nameof(anio), "El año debe estar entre 1 y 9999.");
        if (mes is < 1 or > 12) ModelState.AddModelError(nameof(mes), "El mes debe estar entre 1 y 12.");
        if (!ModelState.IsValid) return ValidationProblem();

        var pendientes = await VencimientosDelUsuario().AsNoTracking()
            .Where(v => v.Anio == anio && v.Mes == mes && v.Estado == EstadoVencimientoPago.Pendiente)
            .OrderBy(v => v.FechaVencimiento).ThenBy(v => v.Id)
            .Select(v => new VencimientoPagoRecurrenteDto(v.Id, v.PagoRecurrenteId,
                v.CuentaId, v.Cuenta!.Nombre, v.Cuenta.Moneda,
                v.CategoriaId, v.Categoria!.Nombre, v.Monto, v.Anio, v.Mes,
                v.FechaVencimiento, v.Estado, v.FechaPago, v.MovimientoId))
            .ToListAsync(ct);
        return Ok(pendientes);
    }

    /// <summary>Genera una sola ocurrencia por plantilla para el mes solicitado; se puede reintentar con seguridad.</summary>
    [HttpPost("generar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Generar([FromQuery] int anio, [FromQuery] int mes, CancellationToken ct)
    {
        if (anio is < 1 or > 9999) ModelState.AddModelError(nameof(anio), "El año debe estar entre 1 y 9999.");
        if (mes is < 1 or > 12) ModelState.AddModelError(nameof(mes), "El mes debe estar entre 1 y 12.");
        if (!ModelState.IsValid) return ValidationProblem();
        await servicio.AsegurarOcurrenciasDelMes(UsuarioId, anio, mes, ct);
        return NoContent();
    }

    [HttpPost("pendientes/{id:guid}/pagar")]
    [ProducesResponseType<RespuestaConfirmarPagoRecurrente>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Pagar(Guid id, CancellationToken ct)
    {
        var resultado = await servicio.Confirmar(UsuarioId, id, ct);
        if (resultado.Estado != EstadoConfirmacionPagoRecurrente.Pagado)
        {
            return resultado.Estado switch
            {
                EstadoConfirmacionPagoRecurrente.NoEncontrado => Problem(statusCode: 404, title: "El pago pendiente no existe."),
                EstadoConfirmacionPagoRecurrente.YaPagado => Problem(statusCode: 409, title: "El pago ya fue confirmado."),
                EstadoConfirmacionPagoRecurrente.NoPendiente => Problem(statusCode: 409, title: "El pago ya no está pendiente."),
                EstadoConfirmacionPagoRecurrente.CuentaNoEncontrada => Problem(statusCode: 404, title: "La cuenta no existe."),
                EstadoConfirmacionPagoRecurrente.CuentaArchivada => Problem(statusCode: 409, title: "La cuenta está archivada y no admite pagos."),
                EstadoConfirmacionPagoRecurrente.SaldoInsuficiente => Problem(statusCode: 422, title: "Saldo insuficiente.",
                    detail: "El pago dejaría la cuenta con saldo negativo."),
                _ => throw new InvalidOperationException($"Estado no contemplado: {resultado.Estado}"),
            };
        }

        var vencimiento = await VencimientosDelUsuario().AsNoTracking().Where(v => v.Id == id)
            .Select(v => new VencimientoPagoRecurrenteDto(v.Id, v.PagoRecurrenteId,
                v.CuentaId, v.Cuenta!.Nombre, v.Cuenta.Moneda,
                v.CategoriaId, v.Categoria!.Nombre, v.Monto, v.Anio, v.Mes,
                v.FechaVencimiento, v.Estado, v.FechaPago, v.MovimientoId))
            .SingleAsync(ct);
        return Ok(new RespuestaConfirmarPagoRecurrente(vencimiento, resultado.SaldoActual));
    }

    [HttpDelete("pendientes/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancelar(Guid id, CancellationToken ct)
    {
        if (await servicio.Cancelar(UsuarioId, id, ct)) return NoContent();
        var existe = await VencimientosDelUsuario().AnyAsync(v => v.Id == id, ct);
        return existe
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "Solo se pueden cancelar pagos pendientes.")
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "El pago pendiente no existe.");
    }

    private async Task<IActionResult> CambiarEstado(Guid id, bool activa, CancellationToken ct)
    {
        var plantilla = await PlantillasDelUsuario().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (plantilla is null) return NoEncontrada();
        if (activa && await db.Cuentas.AnyAsync(c => c.Id == plantilla.CuentaId && c.Archivada, ct))
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Reactiva la cuenta antes de activar la plantilla.");
        plantilla.Activa = activa;
        await db.SaveChangesAsync(ct);
        return Ok(await PlantillaDto(PlantillasDelUsuario().Where(p => p.Id == id)).SingleAsync(ct));
    }

    private async Task<ObjectResult?> ValidarReferencias(SolicitudPagoRecurrente solicitud, CancellationToken ct)
    {
        var cuenta = await db.Cuentas.AsNoTracking().SingleOrDefaultAsync(c =>
            c.Id == solicitud.CuentaId && c.UsuarioId == UsuarioId, ct);
        if (cuenta is null) return Problem(statusCode: 404, title: "La cuenta no existe.");
        if (cuenta.Archivada) return Problem(statusCode: 409, title: "La cuenta está archivada y no admite plantillas activas.");

        var categoria = await db.Categorias.AsNoTracking().VisiblesPara(UsuarioId)
            .SingleOrDefaultAsync(c => c.Id == solicitud.CategoriaId, ct);
        if (categoria is null || categoria.Tipo != TipoCategoria.Pago)
            return Problem(statusCode: 400, title: "La categoría no existe o no es una categoría de pago.");
        return null;
    }

    private IQueryable<PagoRecurrente> PlantillasDelUsuario() =>
        db.PagosRecurrentes.Where(p => p.UsuarioId == UsuarioId);

    private IQueryable<VencimientoPagoRecurrente> VencimientosDelUsuario() =>
        db.VencimientosPagosRecurrentes.Where(v => v.PagoRecurrente!.UsuarioId == UsuarioId);

    private static IQueryable<PagoRecurrenteDto> PlantillaDto(IQueryable<PagoRecurrente> plantillas) =>
        plantillas.Select(p => new PagoRecurrenteDto(p.Id, p.CuentaId, p.Cuenta!.Nombre, p.Cuenta.Moneda,
            p.CategoriaId, p.Categoria!.Nombre, p.Monto, p.DiaVencimiento, p.Activa, p.FechaCreacion));

    private ObjectResult NoEncontrada() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "La plantilla no existe.");
}
