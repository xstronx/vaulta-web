using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Categorias;
using AhorroPersonal.Api.Funcionalidades.Movimientos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Funcionalidades.IngresosYPagos;

/// <summary>
/// Lógica común de ingresos y pagos (decisión 2.14): son movimientos de una cuenta con categoría.
/// Un ingreso suma al saldo y un pago resta, con la misma regla de saldo no negativo de la Fase 5.
/// </summary>
[ApiController]
public abstract class OperacionesControllerBase(AppDbContext db, ServicioMovimientos servicio, TimeProvider reloj)
    : ControllerBase
{
    protected abstract TipoMovimiento Tipo { get; }
    protected abstract TipoCategoria TipoCategoria { get; }
    protected abstract string NombreEnPlural { get; }

    private Guid UsuarioId => User.ObtenerUsuarioId();

    [HttpPost]
    [ProducesResponseType<RespuestaOperacion>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Registrar(SolicitudOperacion solicitud, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var fecha = solicitud.Fecha ?? ahora;
        if (ServicioMovimientos.EsFutura(fecha, ahora))
            ModelState.AddModelError(nameof(solicitud.Fecha), "La fecha no puede ser futura.");

        var categoria = await db.Categorias.AsNoTracking().VisiblesPara(UsuarioId)
            .SingleOrDefaultAsync(c => c.Id == solicitud.CategoriaId, ct);
        if (categoria is null)
            ModelState.AddModelError(nameof(solicitud.CategoriaId), "La categoría no existe.");
        else if (categoria.Tipo != TipoCategoria)
            ModelState.AddModelError(nameof(solicitud.CategoriaId),
                $"La categoría '{categoria.Nombre}' no sirve para {NombreEnPlural}.");
        if (categoria?.Nombre == "Otros" && string.IsNullOrWhiteSpace(solicitud.Descripcion))
            ModelState.AddModelError(nameof(solicitud.Descripcion), "La descripción es obligatoria para la categoría Otros.");

        if (!ModelState.IsValid) return ValidationProblem();

        var movimiento = new Movimiento
        {
            CuentaId = solicitud.CuentaId!.Value,
            Tipo = Tipo,
            Monto = solicitud.Monto,
            Fecha = FechaUtc.Truncar(fecha),
            CategoriaId = categoria!.Id,
            Contraparte = Limpiar(solicitud.Contraparte),
            Referencia = Limpiar(solicitud.Referencia),
            Descripcion = Limpiar(solicitud.Descripcion),
        };

        var resultado = await servicio.Registrar(UsuarioId, movimiento, ct);
        if (resultado.Estado != EstadoRegistro.Registrado)
        {
            return resultado.Estado switch
            {
                EstadoRegistro.CuentaNoEncontrada =>
                    Problem(statusCode: StatusCodes.Status404NotFound, title: "La cuenta no existe."),
                EstadoRegistro.CuentaArchivada =>
                    Problem(statusCode: StatusCodes.Status409Conflict, title: "La cuenta está archivada y no admite movimientos."),
                EstadoRegistro.SaldoInsuficiente =>
                    Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Saldo insuficiente.",
                        detail: "El pago dejaría la cuenta con saldo negativo."),
                _ => throw new InvalidOperationException($"Estado no contemplado: {resultado.Estado}"),
            };
        }

        var operacion = await AOperacionDto(MovimientosDelUsuario().Where(m => m.Id == movimiento.Id)).SingleAsync(ct);
        return CreatedAtAction(nameof(Obtener), new { id = movimiento.Id },
            new RespuestaOperacion(operacion, resultado.SaldoActual));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<RespuestaOperacion>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Actualizar(Guid id, SolicitudOperacion solicitud, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var fecha = solicitud.Fecha ?? ahora;
        if (ServicioMovimientos.EsFutura(fecha, ahora))
            ModelState.AddModelError(nameof(solicitud.Fecha), "La fecha no puede ser futura.");

        var categoria = await db.Categorias.AsNoTracking().VisiblesPara(UsuarioId)
            .SingleOrDefaultAsync(c => c.Id == solicitud.CategoriaId, ct);
        if (categoria is null)
            ModelState.AddModelError(nameof(solicitud.CategoriaId), "La categoría no existe.");
        else if (categoria.Tipo != TipoCategoria)
            ModelState.AddModelError(nameof(solicitud.CategoriaId),
                $"La categoría '{categoria.Nombre}' no sirve para {NombreEnPlural}.");
        if (categoria?.Nombre == "Otros" && string.IsNullOrWhiteSpace(solicitud.Descripcion))
            ModelState.AddModelError(nameof(solicitud.Descripcion), "La descripción es obligatoria para la categoría Otros.");
        if (!ModelState.IsValid) return ValidationProblem();

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var movimiento = await db.Movimientos.SingleOrDefaultAsync(m => m.Id == id && m.Tipo == Tipo
            && m.Cuenta!.UsuarioId == UsuarioId, ct);
        if (movimiento is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "La operación no existe.");
        if (movimiento.CuentaId != solicitud.CuentaId)
        {
            ModelState.AddModelError(nameof(solicitud.CuentaId), "No se puede cambiar la cuenta de una operación.");
            return ValidationProblem();
        }

        var diferenciaSaldo = Tipo.SumaAlSaldo()
            ? solicitud.Monto - movimiento.Monto
            : movimiento.Monto - solicitud.Monto;
        var filas = await db.Cuentas.Where(c => c.Id == movimiento.CuentaId && c.UsuarioId == UsuarioId
                && c.SaldoActual + diferenciaSaldo >= 0)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.SaldoActual, c => c.SaldoActual + diferenciaSaldo), ct);
        if (filas == 0)
            return Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Saldo insuficiente.",
                detail: "El cambio dejaría la cuenta con saldo negativo.");

        movimiento.Monto = solicitud.Monto;
        movimiento.Fecha = FechaUtc.Truncar(fecha);
        movimiento.CategoriaId = categoria!.Id;
        movimiento.Contraparte = Limpiar(solicitud.Contraparte);
        movimiento.Referencia = Limpiar(solicitud.Referencia);
        movimiento.Descripcion = Limpiar(solicitud.Descripcion);
        var vencimientoRecurrente = await db.VencimientosPagosRecurrentes
            .SingleOrDefaultAsync(v => v.MovimientoId == id, ct);
        if (vencimientoRecurrente is not null)
        {
            vencimientoRecurrente.Monto = solicitud.Monto;
            vencimientoRecurrente.CategoriaId = categoria.Id;
        }
        await db.SaveChangesAsync(ct);
        var saldo = await db.Cuentas.Where(c => c.Id == movimiento.CuentaId).Select(c => c.SaldoActual).SingleAsync(ct);
        var operacion = await AOperacionDto(MovimientosDelUsuario().Where(m => m.Id == id)).SingleAsync(ct);
        await transaccion.CommitAsync(ct);
        return Ok(new RespuestaOperacion(operacion, saldo));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType<RespuestaEliminarOperacion>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var movimiento = await db.Movimientos.SingleOrDefaultAsync(m => m.Id == id && m.Tipo == Tipo
            && m.Cuenta!.UsuarioId == UsuarioId, ct);
        if (movimiento is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "La operación no existe.");

        var reverso = Tipo.SumaAlSaldo() ? -movimiento.Monto : movimiento.Monto;
        var filas = await db.Cuentas.Where(c => c.Id == movimiento.CuentaId && c.UsuarioId == UsuarioId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.SaldoActual, c => c.SaldoActual + reverso), ct);
        if (filas == 0)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "La cuenta no existe.");

        var vencimientoRecurrente = await db.VencimientosPagosRecurrentes
            .SingleOrDefaultAsync(v => v.MovimientoId == id, ct);
        if (vencimientoRecurrente is not null)
        {
            vencimientoRecurrente.Estado = EstadoVencimientoPago.Pendiente;
            vencimientoRecurrente.MovimientoId = null;
            vencimientoRecurrente.FechaPago = null;
        }
        db.Movimientos.Remove(movimiento);
        await db.SaveChangesAsync(ct);
        var saldo = await db.Cuentas.Where(c => c.Id == movimiento.CuentaId).Select(c => c.SaldoActual).SingleAsync(ct);
        await transaccion.CommitAsync(ct);
        return Ok(new RespuestaEliminarOperacion(saldo));
    }

    /// <summary>Operaciones de todas las cuentas del usuario, de la más reciente a la más antigua.</summary>
    [HttpGet]
    [ProducesResponseType<ResultadoPaginado<OperacionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Listar(
        [FromQuery] Guid? cuentaId,
        [FromQuery] Guid? categoriaId,
        [FromQuery] DateTimeOffset? desde,
        [FromQuery] DateTimeOffset? hasta,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        if (pagina < 1) ModelState.AddModelError(nameof(pagina), "La página empieza en 1.");
        if (tamanoPagina is < 1 or > 100) ModelState.AddModelError(nameof(tamanoPagina), "El tamaño de página va de 1 a 100.");
        if (desde > hasta) ModelState.AddModelError(nameof(desde), "'desde' no puede ser posterior a 'hasta'.");
        if (!ModelState.IsValid) return ValidationProblem();

        // Se filtra, ordena y pagina sobre la entidad; la proyección al DTO va al final para que EF la traduzca a SQL.
        var consulta = MovimientosDelUsuario();
        if (cuentaId is not null) consulta = consulta.Where(m => m.CuentaId == cuentaId);
        if (categoriaId is not null) consulta = consulta.Where(m => m.CategoriaId == categoriaId);
        if (desde is not null) consulta = consulta.Where(m => m.Fecha >= desde.Value.ToUniversalTime());
        if (hasta is not null) consulta = consulta.Where(m => m.Fecha <= hasta.Value.ToUniversalTime());

        var total = await consulta.CountAsync(ct);
        var items = await AOperacionDto(consulta
                .OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id)
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina))
            .ToListAsync(ct);

        return Ok(new ResultadoPaginado<OperacionDto>(items, pagina, tamanoPagina, total));
    }

    [HttpGet("totales")]
    [ProducesResponseType<List<TotalOperacionPorMonedaDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Totales(
        [FromQuery] Guid? cuentaId,
        [FromQuery] Guid? categoriaId,
        [FromQuery] DateTimeOffset? desde,
        [FromQuery] DateTimeOffset? hasta,
        CancellationToken ct)
    {
        if (desde > hasta) ModelState.AddModelError(nameof(desde), "'desde' no puede ser posterior a 'hasta'.");
        if (!ModelState.IsValid) return ValidationProblem();

        var consulta = MovimientosDelUsuario();
        if (cuentaId is not null) consulta = consulta.Where(m => m.CuentaId == cuentaId);
        if (categoriaId is not null) consulta = consulta.Where(m => m.CategoriaId == categoriaId);
        if (desde is not null) consulta = consulta.Where(m => m.Fecha >= desde.Value.ToUniversalTime());
        if (hasta is not null) consulta = consulta.Where(m => m.Fecha <= hasta.Value.ToUniversalTime());

        var totales = await consulta.GroupBy(m => m.Cuenta!.Moneda)
            .Select(g => new { Moneda = g.Key, Total = g.Sum(m => m.Monto) })
            .OrderBy(t => t.Moneda).ToListAsync(ct);
        return Ok(totales.Select(t => new TotalOperacionPorMonedaDto(t.Moneda, t.Total)).ToList());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<OperacionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var operacion = await AOperacionDto(MovimientosDelUsuario().Where(m => m.Id == id)).SingleOrDefaultAsync(ct);
        return operacion is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "La operación no existe.")
            : Ok(operacion);
    }

    /// <summary>Movimientos de este tipo (ingreso o pago) en cuentas del usuario autenticado.</summary>
    private IQueryable<Movimiento> MovimientosDelUsuario()
    {
        var usuarioId = UsuarioId;
        var tipo = Tipo;
        return db.Movimientos
            .AsNoTracking()
            .Where(m => m.Tipo == tipo && m.Cuenta!.UsuarioId == usuarioId);
    }

    /// <summary>Agrega los nombres de cuenta y categoría. Va al final de la consulta.</summary>
    private static IQueryable<OperacionDto> AOperacionDto(IQueryable<Movimiento> movimientos) =>
        movimientos.Select(m => new OperacionDto(
                m.Id, m.Tipo,
                m.CuentaId, m.Cuenta!.Nombre, m.Cuenta.Moneda,
                m.CategoriaId!.Value, m.Categoria!.Nombre,
                m.Monto, m.Fecha, m.Contraparte, m.Referencia, m.Descripcion, m.FechaRegistro));

    private static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

[Route("api/ingresos")]
public class IngresosController(AppDbContext db, ServicioMovimientos servicio, TimeProvider reloj)
    : OperacionesControllerBase(db, servicio, reloj)
{
    protected override TipoMovimiento Tipo => TipoMovimiento.Ingreso;
    protected override TipoCategoria TipoCategoria => TipoCategoria.Ingreso;
    protected override string NombreEnPlural => "ingresos";
}

[Route("api/pagos")]
public class PagosController(AppDbContext db, ServicioMovimientos servicio, TimeProvider reloj)
    : OperacionesControllerBase(db, servicio, reloj)
{
    protected override TipoMovimiento Tipo => TipoMovimiento.Pago;
    protected override TipoCategoria TipoCategoria => TipoCategoria.Pago;
    protected override string NombreEnPlural => "pagos";
}
