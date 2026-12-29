using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AhorroPersonal.Api.Funcionalidades.Categorias;

/// <summary>
/// Categorías de ingreso y de pago (decisión 2.15). Cada usuario ve las predefinidas y las suyas.
/// Las predefinidas no se pueden editar ni eliminar.
/// </summary>
[ApiController]
[Route("api/categorias")]
public class CategoriasController(AppDbContext db) : ControllerBase
{
    private Guid UsuarioId => User.ObtenerUsuarioId();

    [HttpGet]
    [ProducesResponseType<List<CategoriaDto>>(StatusCodes.Status200OK)]
    public async Task<List<CategoriaDto>> Listar([FromQuery] TipoCategoria? tipo, CancellationToken ct)
    {
        var consulta = db.Categorias.AsNoTracking().VisiblesPara(UsuarioId);
        if (tipo is not null) consulta = consulta.Where(c => c.Tipo == tipo);

        // Primero las predefinidas, después las propias; cada grupo por nombre.
        var categorias = await consulta
            .OrderBy(c => c.Tipo)
            .ThenBy(c => c.UsuarioId != null)
            .ThenBy(c => c.Nombre)
            .ToListAsync(ct);
        return categorias.Select(CategoriaDto.Desde).ToList();
    }

    [HttpPost]
    [ProducesResponseType<CategoriaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(SolicitudCrearCategoria solicitud, CancellationToken ct)
    {
        var nombre = solicitud.Nombre.Trim();
        var tipo = solicitud.Tipo!.Value;

        if (await NombreEnUso(nombre, tipo, excluirId: null, ct))
            return NombreRepetido();

        var categoria = new Categoria { UsuarioId = UsuarioId, Nombre = nombre, Tipo = tipo };
        db.Categorias.Add(categoria);
        if (!await GuardarSinRepetidos(ct)) return NombreRepetido();

        return StatusCode(StatusCodes.Status201Created, CategoriaDto.Desde(categoria));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<CategoriaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Actualizar(Guid id, SolicitudActualizarCategoria solicitud, CancellationToken ct)
    {
        var categoria = await db.Categorias.VisiblesPara(UsuarioId).SingleOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null) return CategoriaNoEncontrada();
        if (categoria.EsPredefinida) return PredefinidaNoModificable();

        var nombre = solicitud.Nombre.Trim();
        if (await NombreEnUso(nombre, categoria.Tipo, excluirId: id, ct))
            return NombreRepetido();

        categoria.Nombre = nombre;
        if (!await GuardarSinRepetidos(ct)) return NombreRepetido();
        return Ok(CategoriaDto.Desde(categoria));
    }

    /// <summary>Solo se puede eliminar una categoría propia que ningún movimiento use.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        var categoria = await db.Categorias.VisiblesPara(UsuarioId).SingleOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null) return CategoriaNoEncontrada();
        if (categoria.EsPredefinida) return PredefinidaNoModificable();

        if (await db.Movimientos.AnyAsync(m => m.CategoriaId == id, ct)
            || await db.PagosRecurrentes.AnyAsync(p => p.CategoriaId == id, ct)
            || await db.VencimientosPagosRecurrentes.AnyAsync(v => v.CategoriaId == id, ct))
            return CategoriaEnUso();

        db.Categorias.Remove(categoria);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            // Se registró un movimiento con esta categoría entre la verificación y el borrado.
            return CategoriaEnUso();
        }
        return NoContent();
    }

    /// <summary>
    /// Sin distinguir mayúsculas, ni entre las propias ni contra las predefinidas:
    /// evita tener "Luz" predefinida y "luz" propia a la vez.
    /// </summary>
    private Task<bool> NombreEnUso(string nombre, TipoCategoria tipo, Guid? excluirId, CancellationToken ct)
    {
        var nombreMinusculas = nombre.ToLower();
        return db.Categorias.VisiblesPara(UsuarioId).AnyAsync(c =>
            c.Tipo == tipo && c.Nombre.ToLower() == nombreMinusculas && c.Id != excluirId, ct);
    }

    private async Task<bool> GuardarSinRepetidos(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    private ObjectResult CategoriaNoEncontrada() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "La categoría no existe.");

    private ObjectResult PredefinidaNoModificable() =>
        Problem(statusCode: StatusCodes.Status403Forbidden, title: "Las categorías predefinidas no se pueden modificar ni eliminar.");

    private ObjectResult NombreRepetido() =>
        Problem(statusCode: StatusCodes.Status409Conflict, title: "Ya existe una categoría con ese nombre y tipo.");

    private ObjectResult CategoriaEnUso() =>
        Problem(statusCode: StatusCodes.Status409Conflict, title: "La categoría tiene movimientos registrados y no se puede eliminar.");
}
