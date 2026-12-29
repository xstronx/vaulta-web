using System.ComponentModel.DataAnnotations;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Funcionalidades.Movimientos;

public record SolicitudMovimiento(
    [Required(ErrorMessage = "El tipo es obligatorio.")]
    TipoMovimiento? Tipo,

    [Monto(Positivo = true)]
    decimal Monto,

    // Fecha de la operación. Si se omite, es ahora. No puede ser futura.
    DateTimeOffset? Fecha,

    [StringLength(250, ErrorMessage = "La descripción admite hasta 250 caracteres.")]
    string? Descripcion);

public record MovimientoDto(
    Guid Id,
    Guid CuentaId,
    TipoMovimiento Tipo,
    decimal Monto,
    DateTimeOffset Fecha,
    Guid? CategoriaId,
    string? Descripcion,
    string? Contraparte,
    string? Referencia,
    DateTimeOffset FechaRegistro)
{
    public static MovimientoDto Desde(Movimiento m) => new(
        m.Id, m.CuentaId, m.Tipo, m.Monto, m.Fecha, m.CategoriaId,
        m.Descripcion, m.Contraparte, m.Referencia, m.FechaRegistro);
}

public record RespuestaMovimiento(MovimientoDto Movimiento, decimal SaldoActualCuenta);
