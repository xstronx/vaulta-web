namespace AhorroPersonal.Api.Funcionalidades.Resumen;

/// <summary>Total por categoría ya agrupado, antes de calcular porcentajes.</summary>
public record TotalCategoria(Guid CategoriaId, string Nombre, decimal Total, int Cantidad);

public static class DesgloseCategorias
{
    /// <summary>Agrega el porcentaje de cada categoría sobre el total y ordena de mayor a menor.</summary>
    public static List<TotalPorCategoriaDto> Calcular(IEnumerable<TotalCategoria> totales)
    {
        var lista = totales
            .GroupBy(t => (t.CategoriaId, t.Nombre))
            .Select(g => new TotalCategoria(g.Key.CategoriaId, g.Key.Nombre, g.Sum(t => t.Total), g.Sum(t => t.Cantidad)))
            .ToList();
        var total = lista.Sum(t => t.Total);

        return lista
            .Select(t => new TotalPorCategoriaDto(t.CategoriaId, t.Nombre, t.Total, t.Cantidad,
                total == 0 ? 0 : Math.Round(t.Total / total * 100m, 2)))
            .OrderByDescending(c => c.Total).ThenBy(c => c.Nombre)
            .ToList();
    }
}
