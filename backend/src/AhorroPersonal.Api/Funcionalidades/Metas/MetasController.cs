using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.Metas;

/// <summary>
/// Metas de ahorro del usuario autenticado, vinculadas a una de sus cuentas (decisión 2.6).
/// El progreso se calcula al consultar con el saldo actual de la cuenta.
/// </summary>
[ApiController]
[Route("api/metas")]
public class MetasController(AppDbContext db, TimeProvider reloj) : ControllerBase
{
    private Guid UsuarioId => User.ObtenerUsuarioId();

    private DateOnly Hoy => DateOnly.FromDateTime(reloj.GetUtcNow().UtcDateTime);

    /// <summary>Metas ordenadas por fecha límite. Filtro opcional por estado.</summary>
    [HttpGet]
    [ProducesResponseType<List<MetaDto>>(StatusCodes.Status200OK)]
    public async Task<List<MetaDto>> Listar([FromQuery] EstadoMeta? estado, CancellationToken ct)
    {
        var metas = await MetasDelUsuario()
            .OrderBy(m => m.FechaLimite).ThenBy(m => m.Nombre)
            .ToListAsync(ct);

        // El estado depende de la fecha de hoy y del saldo: se filtra después de calcularlo.
        var hoy = Hoy;
        return metas
            .Select(m => ADto(m, hoy))
            .Where(m => estado is null || m.Estado == estado)
            .ToList();
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<MetaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var meta = await MetasDelUsuario().SingleOrDefaultAsync(m => m.Id == id, ct);
        return meta is null ? MetaNoEncontrada() : Ok(ADto(meta, Hoy));
    }

    [HttpPost]
    [ProducesResponseType<MetaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(SolicitudCrearMeta solicitud, CancellationToken ct)
    {
        if (solicitud.FechaLimite < Hoy)
        {
            ModelState.AddModelError(nameof(solicitud.FechaLimite), "La fecha límite no puede estar en el pasado.");
            return ValidationProblem();
        }

        // La cuenta debe ser del mismo usuario de la meta.
        var cuenta = await db.Cuentas
            .SingleOrDefaultAsync(c => c.Id == solicitud.CuentaId && c.UsuarioId == UsuarioId, ct);
        if (cuenta is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "La cuenta no existe.");
        if (cuenta.Archivada)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "No se puede crear una meta en una cuenta archivada.");

        var meta = new Meta
        {
            UsuarioId = UsuarioId,
            CuentaId = cuenta.Id,
            Cuenta = cuenta,
            Nombre = solicitud.Nombre.Trim(),
            MontoObjetivo = solicitud.MontoObjetivo,
            FechaLimite = solicitud.FechaLimite!.Value,
        };
        db.Metas.Add(meta);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Obtener), new { id = meta.Id }, ADto(meta, Hoy));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<MetaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Actualizar(Guid id, SolicitudActualizarMeta solicitud, CancellationToken ct)
    {
        var meta = await db.Metas.Include(m => m.Cuenta)
            .SingleOrDefaultAsync(m => m.Id == id && m.UsuarioId == UsuarioId, ct);
        if (meta is null) return MetaNoEncontrada();

        // Una meta vencida se puede renombrar sin tocar su fecha; solo una fecha nueva debe ser futura.
        var nuevaFecha = solicitud.FechaLimite!.Value;
        if (nuevaFecha != meta.FechaLimite && nuevaFecha < Hoy)
        {
            ModelState.AddModelError(nameof(solicitud.FechaLimite), "La fecha límite no puede estar en el pasado.");
            return ValidationProblem();
        }

        meta.Nombre = solicitud.Nombre.Trim();
        meta.MontoObjetivo = solicitud.MontoObjetivo;
        meta.FechaLimite = nuevaFecha;
        await db.SaveChangesAsync(ct);
        return Ok(ADto(meta, Hoy));
    }

    /// <summary>Una meta no es un registro de dinero: se puede eliminar sin afectar la cuenta.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        var eliminadas = await db.Metas
            .Where(m => m.Id == id && m.UsuarioId == UsuarioId)
            .ExecuteDeleteAsync(ct);
        return eliminadas == 0 ? MetaNoEncontrada() : NoContent();
    }

    private IQueryable<Meta> MetasDelUsuario() =>
        db.Metas.AsNoTracking().Include(m => m.Cuenta).Where(m => m.UsuarioId == UsuarioId);

    private static MetaDto ADto(Meta meta, DateOnly hoy)
    {
        var cuenta = meta.Cuenta ?? throw new InvalidOperationException("La meta debe cargarse con su cuenta.");
        var progreso = ProgresoMeta.Calcular(meta.MontoObjetivo, cuenta.SaldoActual, meta.FechaLimite, hoy);
        return new MetaDto(
            meta.Id, meta.Nombre, cuenta.Id, cuenta.Nombre, cuenta.Moneda,
            meta.MontoObjetivo, meta.FechaLimite,
            progreso.MontoAcumulado, progreso.MontoFaltante, progreso.Porcentaje, progreso.DiasRestantes, progreso.Estado,
            meta.FechaCreacion);
    }

    private ObjectResult MetaNoEncontrada() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "La meta no existe.");
}
