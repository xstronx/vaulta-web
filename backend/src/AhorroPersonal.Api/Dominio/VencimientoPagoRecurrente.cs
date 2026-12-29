using System.Text.Json.Serialization;

namespace AhorroPersonal.Api.Dominio;

/// <summary>Ocurrencia mensual con una copia inmutable de los datos de la plantilla.</summary>
public class VencimientoPagoRecurrente
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid PagoRecurrenteId { get; set; }
    public PagoRecurrente? PagoRecurrente { get; set; }
    public Guid CuentaId { get; set; }
    public Cuenta? Cuenta { get; set; }
    public Guid CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public decimal Monto { get; set; }
    public int Anio { get; set; }
    public int Mes { get; set; }
    public DateOnly FechaVencimiento { get; set; }
    public EstadoVencimientoPago Estado { get; set; } = EstadoVencimientoPago.Pendiente;
    public Guid? MovimientoId { get; set; }
    public Movimiento? Movimiento { get; set; }
    public DateTimeOffset FechaCreacion { get; set; } = FechaUtc.Ahora();
    public DateTimeOffset? FechaPago { get; set; }
}

[JsonConverter(typeof(JsonStringEnumConverter<EstadoVencimientoPago>))]
public enum EstadoVencimientoPago
{
    Pendiente,
    Procesando,
    Pagado,
    Cancelado,
}
