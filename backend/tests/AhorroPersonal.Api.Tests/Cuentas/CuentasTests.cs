using System.Net;
using System.Net.Http.Json;
using AhorroPersonal.Api.Funcionalidades.Cuentas;
using AhorroPersonal.Api.Tests.Infraestructura;

namespace AhorroPersonal.Api.Tests.Cuentas;

[Collection(ColeccionPostgres.Nombre)]
public class CuentasTests(PostgresFixture postgres)
{
    // ---------- Crear ----------

    [Fact]
    public async Task Crear_cuenta_devuelve_201_con_saldo_actual_igual_al_inicial()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();

        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta("  Ahorro viaje ", "usd", 150.50m));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cuenta = await respuesta.Content.ReadFromJsonAsync<CuentaDto>();
        Assert.Equal("Ahorro viaje", cuenta!.Nombre);
        Assert.Equal("USD", cuenta.Moneda);
        Assert.Equal(150.50m, cuenta.SaldoInicial);
        Assert.Equal(150.50m, cuenta.SaldoActual);
        Assert.False(cuenta.Archivada);
        Assert.Equal($"/api/cuentas/{cuenta.Id}", respuesta.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task Se_puede_crear_una_cuenta_con_saldo_inicial_cero()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();

        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta("Nueva", "BOB", 0m));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("", "USD", 0)]          // nombre vacío
    [InlineData("   ", "USD", 0)]       // nombre en blanco
    [InlineData("Ahorro", "", 0)]       // sin moneda
    [InlineData("Ahorro", "XYZ", 0)]    // moneda que no existe
    [InlineData("Ahorro", "DOLAR", 0)]  // no es un código ISO
    [InlineData("Ahorro", "USD", -1)]   // saldo negativo
    [InlineData("Ahorro", "USD", 10.005)] // más de 2 decimales
    public async Task Crear_cuenta_con_datos_invalidos_devuelve_400(string nombre, string moneda, decimal saldo)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();

        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta(nombre, moneda, saldo));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Sin_token_no_se_puede_usar_ningun_endpoint_de_cuentas()
    {
        var anonimo = postgres.Api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/cuentas")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonimo.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta("X", "USD", 0))).StatusCode);
    }

    // ---------- Listar y obtener ----------

    [Fact]
    public async Task Listar_devuelve_solo_las_cuentas_del_usuario_ordenadas_por_nombre()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (luis, _) = await postgres.Api.CrearClienteAutenticado();
        await Crear(ana, "Zeta");
        await Crear(ana, "Alfa");
        await Crear(luis, "Cuenta de Luis");

        var cuentasAna = await ana.GetFromJsonAsync<List<CuentaDto>>("/api/cuentas");

        Assert.Equal(["Alfa", "Zeta"], cuentasAna!.Select(c => c.Nombre));
    }

    [Fact]
    public async Task Obtener_una_cuenta_propia_devuelve_200()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var creada = await Crear(cliente, "Ahorro");

        var cuenta = await cliente.GetFromJsonAsync<CuentaDto>($"/api/cuentas/{creada.Id}");

        Assert.Equal(creada, cuenta);
    }

    [Fact]
    public async Task Obtener_una_cuenta_inexistente_devuelve_404()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();

        var respuesta = await cliente.GetAsync($"/api/cuentas/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    // ---------- Aislamiento entre usuarios ----------

    [Fact]
    public async Task Un_usuario_no_puede_ver_editar_ni_archivar_la_cuenta_de_otro()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaAna = await Crear(ana, "Cuenta de Ana");

        var ver = await intruso.GetAsync($"/api/cuentas/{cuentaAna.Id}");
        var editar = await intruso.PutAsJsonAsync($"/api/cuentas/{cuentaAna.Id}", new SolicitudActualizarCuenta("Hackeada"));
        var archivar = await intruso.PostAsync($"/api/cuentas/{cuentaAna.Id}/archivar", null);

        // 404 y no 403: no se revela que la cuenta existe.
        Assert.Equal(HttpStatusCode.NotFound, ver.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, editar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, archivar.StatusCode);

        var sinCambios = await ana.GetFromJsonAsync<CuentaDto>($"/api/cuentas/{cuentaAna.Id}");
        Assert.Equal("Cuenta de Ana", sinCambios!.Nombre);
        Assert.False(sinCambios.Archivada);
    }

    // ---------- Actualizar ----------

    [Fact]
    public async Task Actualizar_cambia_solo_el_nombre()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var creada = await Crear(cliente, "Viejo nombre", saldo: 80m);

        var respuesta = await cliente.PutAsJsonAsync($"/api/cuentas/{creada.Id}", new SolicitudActualizarCuenta(" Nuevo nombre "));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var actualizada = await cliente.GetFromJsonAsync<CuentaDto>($"/api/cuentas/{creada.Id}");
        Assert.Equal(creada with { Nombre = "Nuevo nombre" }, actualizada);
    }

    [Fact]
    public async Task Actualizar_con_nombre_vacio_devuelve_400()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var creada = await Crear(cliente, "Ahorro");

        var respuesta = await cliente.PutAsJsonAsync($"/api/cuentas/{creada.Id}", new SolicitudActualizarCuenta(""));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- Archivar ----------

    [Fact]
    public async Task Una_cuenta_archivada_no_aparece_en_el_listado_salvo_que_se_pida()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var activa = await Crear(cliente, "Activa");
        var vieja = await Crear(cliente, "Vieja");

        var archivar = await cliente.PostAsync($"/api/cuentas/{vieja.Id}/archivar", null);
        Assert.Equal(HttpStatusCode.OK, archivar.StatusCode);

        var activas = await cliente.GetFromJsonAsync<List<CuentaDto>>("/api/cuentas");
        var todas = await cliente.GetFromJsonAsync<List<CuentaDto>>("/api/cuentas?incluirArchivadas=true");

        Assert.Equal([activa.Id], activas!.Select(c => c.Id));
        Assert.Equal(2, todas!.Count);
        Assert.True(todas.Single(c => c.Id == vieja.Id).Archivada);
    }

    [Fact]
    public async Task Desarchivar_vuelve_a_mostrar_la_cuenta()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await Crear(cliente, "Ahorro");
        await cliente.PostAsync($"/api/cuentas/{cuenta.Id}/archivar", null);

        var respuesta = await cliente.PostAsync($"/api/cuentas/{cuenta.Id}/desarchivar", null);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var activas = await cliente.GetFromJsonAsync<List<CuentaDto>>("/api/cuentas");
        Assert.Contains(activas!, c => c.Id == cuenta.Id);
    }

    // ---------- Utilidades ----------

    private static async Task<CuentaDto> Crear(HttpClient cliente, string nombre, string moneda = "USD", decimal saldo = 100m)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta(nombre, moneda, saldo));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CuentaDto>())!;
    }
}
