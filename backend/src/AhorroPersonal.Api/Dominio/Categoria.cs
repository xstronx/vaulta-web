using System.Text.Json.Serialization;

namespace AhorroPersonal.Api.Dominio;

/// <summary>
/// Categoría de ingreso o de pago (decisión 2.15).
/// Si UsuarioId es null, es una categoría predefinida visible para todos.
/// </summary>
public class Categoria
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    public required string Nombre { get; set; }

    public TipoCategoria Tipo { get; set; }

    public bool EsPredefinida => UsuarioId is null;
}

[JsonConverter(typeof(JsonStringEnumConverter<TipoCategoria>))]
public enum TipoCategoria
{
    Ingreso,
    Pago,
}
