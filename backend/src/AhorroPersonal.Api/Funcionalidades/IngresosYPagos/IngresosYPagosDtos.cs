using System.ComponentModel.DataAnnotations;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Funcionalidades.IngresosYPagos;

/// <summary>Datos de un ingreso o un pago.</summary>
public record SolicitudOperacion(
    [Required(ErrorMessage = "La cuenta es obligatoria.")]
    Guid? CuentaId,

    [Required(ErrorMessage = "La categoría es obligatoria.")]
    Guid? CategoriaId,

    [Monto(Positivo = true)]
    decimal Monto,

    // Fecha de la operación. Si se omite, es ahora. No puede ser futura.
    DateTimeOffset? Fecha,

    // En pagos: proveedor o servicio (por ejemplo, la empresa eléctrica).
    // En ingresos: origen o pagador (por ejemplo, el empleador).
    [StringLength(150, ErrorMessage = "La contraparte admite hasta 150 caracteres.")]
    string? Contraparte,

    // Número de comprobante, factura o referencia.
    [StringLength(100, ErrorMessage = "La referencia admite hasta 100 caracteres.")]
    string? Referencia,

    [StringLength(250, ErrorMessage = "La descripción admite hasta 250 caracteres.")]
    string? Descripcion);

/// <summary>Ingreso o pago con los nombres de su cuenta y categoría, listo para mostrar.</summary>
public record OperacionDto(
    Guid Id,
    TipoMovimiento Tipo,
    Guid CuentaId,
    string CuentaNombre,
    string Moneda,
    Guid CategoriaId,
    string CategoriaNombre,
    decimal Monto,
    DateTimeOffset Fecha,
    string? Contraparte,
    string? Referencia,
    string? Descripcion,
    DateTimeOffset FechaRegistro);

public record RespuestaOperacion(OperacionDto Operacion, decimal SaldoActualCuenta);

public record TotalOperacionPorMonedaDto(string Moneda, decimal Total);

public record RespuestaEliminarOperacion(decimal SaldoActualCuenta);
