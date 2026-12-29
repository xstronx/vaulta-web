namespace AhorroPersonal.Api.Dominio;

public class Cuenta
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    public required string Nombre { get; set; }

    /// <summary>Código ISO 4217 en mayúsculas (por ejemplo, USD, BOB, EUR). Una moneda por cuenta (decisión 2.3).</summary>
    public required string Moneda { get; set; }

    public decimal SaldoInicial { get; set; }

    /// <summary>
    /// Saldo vigente. Se actualiza en la misma transacción que cada movimiento (decisión 2.4).
    /// La base de datos rechaza valores negativos.
    /// </summary>
    public decimal SaldoActual { get; set; }

    /// <summary>Las cuentas no se borran: se archivan (decisión 2.10).</summary>
    public bool Archivada { get; set; }

    public DateTimeOffset FechaCreacion { get; set; } = FechaUtc.Ahora();

    /// <summary>Token de concurrencia, mapeado a la columna de sistema xmin de PostgreSQL.</summary>
    public uint Version { get; set; }

    public List<Movimiento> Movimientos { get; set; } = [];
    public List<Meta> Metas { get; set; } = [];
    public List<PagoRecurrente> PagosRecurrentes { get; set; } = [];
    public List<VencimientoPagoRecurrente> VencimientosPagosRecurrentes { get; set; } = [];
}
