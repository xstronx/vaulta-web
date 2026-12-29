namespace AhorroPersonal.Api.Dominio;

/// <summary>
/// Meta de ahorro vinculada a una cuenta: el progreso es el saldo de la cuenta
/// respecto del monto objetivo (decisión 2.6).
/// </summary>
public class Meta
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    public Guid CuentaId { get; set; }
    public Cuenta? Cuenta { get; set; }

    public required string Nombre { get; set; }

    /// <summary>En la moneda de la cuenta vinculada.</summary>
    public decimal MontoObjetivo { get; set; }

    public DateOnly FechaLimite { get; set; }

    public DateTimeOffset FechaCreacion { get; set; } = FechaUtc.Ahora();
}
