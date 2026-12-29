namespace AhorroPersonal.Api.Dominio;

public class Usuario
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Nombre { get; set; }

    /// <summary>Se guarda siempre en minúsculas y sin espacios; es único.</summary>
    public required string Email { get; set; }

    public required string PasswordHash { get; set; }

    public DateTimeOffset FechaCreacion { get; set; } = FechaUtc.Ahora();

    public List<Cuenta> Cuentas { get; set; } = [];
    public List<Categoria> Categorias { get; set; } = [];
    public List<Meta> Metas { get; set; } = [];
    public List<PagoRecurrente> PagosRecurrentes { get; set; } = [];
}
