using System.Net;
using System.Net.Http.Json;
using AhorroPersonal.Api.Data.Configuraciones;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Categorias;
using AhorroPersonal.Api.Funcionalidades.Cuentas;
using AhorroPersonal.Api.Funcionalidades.IngresosYPagos;
using AhorroPersonal.Api.Tests.Infraestructura;

namespace AhorroPersonal.Api.Tests.Categorias;

[Collection(ColeccionPostgres.Nombre)]
public class CategoriasTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Listar_muestra_predefinidas_y_propias_pero_no_las_de_otro_usuario()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (luis, _) = await postgres.Api.CrearClienteAutenticado();
        await Crear(ana, "Gimnasio", TipoCategoria.Pago);
        await Crear(luis, "Categoría de Luis", TipoCategoria.Pago);

        var categorias = await ana.GetFromJsonAsync<List<CategoriaDto>>("/api/categorias");

        Assert.Equal(CategoriasPredefinidas.Todas.Length + 1, categorias!.Count);
        Assert.Contains(categorias, c => c is { Nombre: "Gimnasio", EsPredefinida: false });
        Assert.Contains(categorias, c => c is { Nombre: "Luz", EsPredefinida: true });
        Assert.DoesNotContain(categorias, c => c.Nombre == "Categoría de Luis");
    }

    [Fact]
    public async Task Listar_filtra_por_tipo_y_pone_las_predefinidas_primero()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        await Crear(cliente, "Aaa propia", TipoCategoria.Ingreso);

        var ingresos = await cliente.GetFromJsonAsync<List<CategoriaDto>>("/api/categorias?tipo=Ingreso");

        Assert.NotNull(ingresos);
        Assert.All(ingresos, c => Assert.Equal(TipoCategoria.Ingreso, c.Tipo));
        Assert.Equal("Aaa propia", ingresos.Last().Nombre);
        Assert.Equal(["Otros", "Sueldo", "Trabajo extra", "Ventas"], ingresos.Where(c => c.EsPredefinida).Select(c => c.Nombre));
    }

    [Fact]
    public async Task Crear_una_categoria_propia_devuelve_201()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();

        var respuesta = await cliente.PostAsJsonAsync("/api/categorias", new SolicitudCrearCategoria(" Colegio ", TipoCategoria.Pago));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var categoria = await respuesta.Content.ReadFromJsonAsync<CategoriaDto>();
        Assert.Equal("Colegio", categoria!.Nombre);
        Assert.False(categoria.EsPredefinida);
    }

    [Theory]
    [InlineData("colegio")]  // repite una propia, con otras mayúsculas
    [InlineData("LUZ")]      // repite una predefinida
    public async Task Crear_una_categoria_repetida_devuelve_409(string nombre)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        await Crear(cliente, "Colegio", TipoCategoria.Pago);

        var respuesta = await cliente.PostAsJsonAsync("/api/categorias", new SolicitudCrearCategoria(nombre, TipoCategoria.Pago));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    [Fact]
    public async Task El_mismo_nombre_se_puede_usar_en_ingresos_y_en_pagos()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        await Crear(cliente, "Freelance", TipoCategoria.Ingreso);

        var respuesta = await cliente.PostAsJsonAsync("/api/categorias", new SolicitudCrearCategoria("Freelance", TipoCategoria.Pago));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("""{ "nombre": "", "tipo": "Pago" }""")]
    [InlineData("""{ "nombre": "Colegio" }""")]
    [InlineData("""{ "nombre": "Colegio", "tipo": "Deposito" }""")]
    public async Task Crear_con_datos_invalidos_devuelve_400(string json)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();

        var respuesta = await cliente.PostAsync("/api/categorias",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Renombrar_una_categoria_propia_devuelve_200()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var categoria = await Crear(cliente, "Colegio", TipoCategoria.Pago);

        var respuesta = await cliente.PutAsJsonAsync($"/api/categorias/{categoria.Id}", new SolicitudActualizarCategoria("Universidad"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("Universidad", (await respuesta.Content.ReadFromJsonAsync<CategoriaDto>())!.Nombre);
    }

    [Fact]
    public async Task Las_predefinidas_no_se_pueden_renombrar_ni_eliminar()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var luz = CategoriasPredefinidas.Todas.Single(c => c.Nombre == "Luz");

        var renombrar = await cliente.PutAsJsonAsync($"/api/categorias/{luz.Id}", new SolicitudActualizarCategoria("Electricidad"));
        var eliminar = await cliente.DeleteAsync($"/api/categorias/{luz.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, renombrar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, eliminar.StatusCode);
    }

    [Fact]
    public async Task Un_usuario_no_puede_renombrar_ni_eliminar_la_categoria_de_otro()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var categoriaAna = await Crear(ana, "Colegio", TipoCategoria.Pago);

        var renombrar = await intruso.PutAsJsonAsync($"/api/categorias/{categoriaAna.Id}", new SolicitudActualizarCategoria("X"));
        var eliminar = await intruso.DeleteAsync($"/api/categorias/{categoriaAna.Id}");

        Assert.Equal(HttpStatusCode.NotFound, renombrar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, eliminar.StatusCode);
    }

    [Fact]
    public async Task Eliminar_una_categoria_propia_sin_uso_devuelve_204()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var categoria = await Crear(cliente, "Colegio", TipoCategoria.Pago);

        var respuesta = await cliente.DeleteAsync($"/api/categorias/{categoria.Id}");

        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        var categorias = await cliente.GetFromJsonAsync<List<CategoriaDto>>("/api/categorias");
        Assert.DoesNotContain(categorias!, c => c.Id == categoria.Id);
    }

    [Fact]
    public async Task Eliminar_una_categoria_con_pagos_devuelve_409()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var categoria = await Crear(cliente, "Colegio", TipoCategoria.Pago);
        var cuenta = await (await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta("Ahorro", "USD", 100m)))
            .Content.ReadFromJsonAsync<CuentaDto>();
        (await cliente.PostAsJsonAsync("/api/pagos",
            new SolicitudOperacion(cuenta!.Id, categoria.Id, 10m, null, null, null, null))).EnsureSuccessStatusCode();

        var respuesta = await cliente.DeleteAsync($"/api/categorias/{categoria.Id}");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    private static async Task<CategoriaDto> Crear(HttpClient cliente, string nombre, TipoCategoria tipo)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/categorias", new SolicitudCrearCategoria(nombre, tipo));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CategoriaDto>())!;
    }
}
