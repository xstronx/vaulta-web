namespace AhorroPersonal.Api.Dominio;

/// <summary>Plantilla de pago mensual. Sus datos se copian a cada vencimiento generado.</summary>
public class PagoRecurrente
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public Guid CuentaId { get; set; }
    public Cuenta? Cuenta { get; set; }
    public Guid CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public decimal Monto { get; set; }
    public int DiaVencimiento { get; set; }
    public bool Activa { get; set; } = true;
    public DateTimeOffset FechaCreacion { get; set; } = FechaUtc.Ahora();
    public List<VencimientoPagoRecurrente> Vencimientos { get; set; } = [];
}
