using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.Cuentas;

/// <summary>
/// Cuentas de ahorro del usuario autenticado. Toda consulta filtra por el usuario del token:
/// la cuenta de otro usuario responde 404, igual que una que no existe.
/// </summary>
[ApiController]
[Route("api/cuentas")]
public class CuentasController(AppDbContext db) : ControllerBase
{
    private Guid UsuarioId => User.ObtenerUsuarioId();

    private IQueryable<Cuenta> CuentasDelUsuario => db.Cuentas.Where(c => c.UsuarioId == UsuarioId);

    [HttpGet]
    [ProducesResponseType<List<CuentaDto>>(StatusCodes.Status200OK)]
    public async Task<List<CuentaDto>> Listar([FromQuery] bool incluirArchivadas, CancellationToken ct)
    {
        var consulta = CuentasDelUsuario.AsNoTracking();
        if (!incluirArchivadas)
            consulta = consulta.Where(c => !c.Archivada);

        var cuentas = await consulta.OrderBy(c => c.Nombre).ThenBy(c => c.Id).ToListAsync(ct);
        return cuentas.Select(CuentaDto.Desde).ToList();
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CuentaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var cuenta = await CuentasDelUsuario.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        return cuenta is null ? CuentaNoEncontrada() : Ok(CuentaDto.Desde(cuenta));
    }

    [HttpPost]
    [ProducesResponseType<CuentaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Crear(SolicitudCrearCuenta solicitud, CancellationToken ct)
    {
        var cuenta = new Cuenta
        {
            UsuarioId = UsuarioId,
            Nombre = solicitud.Nombre.Trim(),
            Moneda = Monedas.Normalizar(solicitud.Moneda),
            SaldoInicial = solicitud.SaldoInicial,
            SaldoActual = solicitud.SaldoInicial,
        };
        db.Cuentas.Add(cuenta);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Obtener), new { id = cuenta.Id }, CuentaDto.Desde(cuenta));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<CuentaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Actualizar(Guid id, SolicitudActualizarCuenta solicitud, CancellationToken ct)
    {
        var cuenta = await CuentasDelUsuario.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (cuenta is null) return CuentaNoEncontrada();

        cuenta.Nombre = solicitud.Nombre.Trim();
        await db.SaveChangesAsync(ct);
        return Ok(CuentaDto.Desde(cuenta));
    }

    /// <summary>Las cuentas no se borran: se archivan (decisión 2.10). Una cuenta archivada no admite movimientos.</summary>
    [HttpPost("{id:guid}/archivar")]
    [ProducesResponseType<CuentaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Archivar(Guid id, CancellationToken ct) => CambiarArchivada(id, true, ct);

    [HttpPost("{id:guid}/desarchivar")]
    [ProducesResponseType<CuentaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Desarchivar(Guid id, CancellationToken ct) => CambiarArchivada(id, false, ct);

    private async Task<IActionResult> CambiarArchivada(Guid id, bool archivada, CancellationToken ct)
    {
        var cuenta = await CuentasDelUsuario.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (cuenta is null) return CuentaNoEncontrada();
        if (archivada && await db.PagosRecurrentes.AnyAsync(p => p.CuentaId == id && p.UsuarioId == UsuarioId && p.Activa, ct))
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: "Desactiva las plantillas de pago recurrente antes de archivar la cuenta.");

        cuenta.Archivada = archivada;
        await db.SaveChangesAsync(ct);
        return Ok(CuentaDto.Desde(cuenta));
    }

    private ObjectResult CuentaNoEncontrada() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "La cuenta no existe.");
}
