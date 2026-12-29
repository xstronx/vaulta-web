namespace AhorroPersonal.Api.Dominio;

/// <summary>
/// Depósito, retiro, ingreso o pago sobre una cuenta (decisiones 2.14 y 2.17).
/// Los movimientos de ingresos y pagos admiten correcciones desde sus pantallas, actualizando el saldo junto con ellos.
/// </summary>
public class Movimiento
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid CuentaId { get; set; }
    public Cuenta? Cuenta { get; set; }

    public TipoMovimiento Tipo { get; set; }

    /// <summary>Siempre positivo; el tipo indica si suma o resta.</summary>
    public decimal Monto { get; set; }

    /// <summary>Fecha en que ocurrió la operación (UTC). Define el mes del resumen.</summary>
    public DateTimeOffset Fecha { get; set; }

    /// <summary>Obligatoria en ingresos y pagos; vacía en depósitos y retiros.</summary>
    public Guid? CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }

    public string? Descripcion { get; set; }

    /// <summary>Proveedor o servicio (en pagos) u origen o pagador (en ingresos).</summary>
    public string? Contraparte { get; set; }

    /// <summary>Número de comprobante o referencia del pago.</summary>
    public string? Referencia { get; set; }

    /// <summary>Momento en que se registró en el sistema (UTC).</summary>
    public DateTimeOffset FechaRegistro { get; set; } = FechaUtc.Ahora();
}
