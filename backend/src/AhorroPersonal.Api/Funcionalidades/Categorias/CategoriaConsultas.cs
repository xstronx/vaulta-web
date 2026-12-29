using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Funcionalidades.Categorias;

public static class CategoriaConsultas
{
    /// <summary>Las predefinidas (sin usuario) y las propias del usuario.</summary>
    public static IQueryable<Categoria> VisiblesPara(this IQueryable<Categoria> categorias, Guid usuarioId) =>
        categorias.Where(c => c.UsuarioId == null || c.UsuarioId == usuarioId);
}
