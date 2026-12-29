using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Data.Configuraciones;

/// <summary>
/// Categorías visibles para todos los usuarios (decisión 2.15).
/// Los Id son fijos para que las migraciones no cambien en cada compilación.
/// </summary>
public static class CategoriasPredefinidas
{
    public static readonly Categoria[] Todas =
    [
        // ---- Pagos ----
        Crear("01940000-0000-7000-8000-000000000001", "Luz", TipoCategoria.Pago),
        Crear("01940000-0000-7000-8000-000000000002", "Agua", TipoCategoria.Pago),
        Crear("01940000-0000-7000-8000-000000000003", "Gas", TipoCategoria.Pago),
        Crear("01940000-0000-7000-8000-000000000004", "Internet", TipoCategoria.Pago),
        Crear("01940000-0000-7000-8000-000000000005", "Teléfono", TipoCategoria.Pago),
        Crear("01940000-0000-7000-8000-000000000006", "Alquiler", TipoCategoria.Pago),
        Crear("01940000-0000-7000-8000-000000000007", "Otros", TipoCategoria.Pago),

        // ---- Ingresos ----
        Crear("01940000-0000-7000-8000-000000000101", "Sueldo", TipoCategoria.Ingreso),
        Crear("01940000-0000-7000-8000-000000000102", "Trabajo extra", TipoCategoria.Ingreso),
        Crear("01940000-0000-7000-8000-000000000103", "Ventas", TipoCategoria.Ingreso),
        Crear("01940000-0000-7000-8000-000000000104", "Otros", TipoCategoria.Ingreso),
    ];

    private static Categoria Crear(string id, string nombre, TipoCategoria tipo) =>
        new() { Id = Guid.Parse(id), Nombre = nombre, Tipo = tipo, UsuarioId = null };
}
