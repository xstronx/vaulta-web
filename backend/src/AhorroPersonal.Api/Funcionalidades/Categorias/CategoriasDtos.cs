using System.ComponentModel.DataAnnotations;
using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Funcionalidades.Categorias;

public record SolicitudCrearCategoria(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(50, ErrorMessage = "El nombre admite hasta 50 caracteres.")]
    string Nombre,

    [Required(ErrorMessage = "El tipo es obligatorio (Ingreso o Pago).")]
    TipoCategoria? Tipo);

public record SolicitudActualizarCategoria(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(50, ErrorMessage = "El nombre admite hasta 50 caracteres.")]
    string Nombre);

public record CategoriaDto(Guid Id, string Nombre, TipoCategoria Tipo, bool EsPredefinida)
{
    public static CategoriaDto Desde(Categoria c) => new(c.Id, c.Nombre, c.Tipo, c.EsPredefinida);
}
