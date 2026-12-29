using System.Net;
using System.Net.Http.Json;
using AhorroPersonal.Api.Data.Configuraciones;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Cuentas;
using AhorroPersonal.Api.Funcionalidades.IngresosYPagos;
using AhorroPersonal.Api.Funcionalidades.Movimientos;
using AhorroPersonal.Api.Funcionalidades.Resumen;
using AhorroPersonal.Api.Tests.Infraestructura;

namespace AhorroPersonal.Api.Tests.Resumen;

[Collection(ColeccionPostgres.Nombre)]
public class ResumenGeneralTests(PostgresFixture postgres)
{
    private static readonly Guid Luz = Categoria("Luz", TipoCategoria.Pago);
    private static readonly Guid Agua = Categoria("Agua", TipoCategoria.Pago);
    private static readonly Guid Sueldo = Categoria("Sueldo", TipoCategoria.Ingreso);

    private static DateTimeOffset Utc(int anio, int mes, int dia) => new(anio, mes, dia, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Agrupa_por_moneda_sin_mezclar_montos()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var bob1 = await CrearCuenta(cliente, "Ahorro", "BOB", 1000m);
        var bob2 = await CrearCuenta(cliente, "Corriente", "BOB", 500m);
        var usd = await CrearCuenta(cliente, "Dólares", "USD", 200m);
        await Operar(cliente, "ingresos", bob1.Id, Sueldo, 3000m, Utc(2026, 11, 1));
        await Operar(cliente, "pagos", bob2.Id, Luz, 150m, Utc(2026, 11, 5));
        await Operar(cliente, "pagos", bob1.Id, Agua, 50m, Utc(2026, 11, 6));
        await Operar(cliente, "pagos", usd.Id, Luz, 20m, Utc(2026, 11, 7));

        var r = await Resumen(cliente, "anio=2026&mes=11");

        Assert.Equal(["BOB", "USD"], r.PorMoneda.Select(m => m.Moneda));
        var enBob = r.PorMoneda[0];
        Assert.Equal(4300m, enBob.SaldoTotal);   // 1000 + 3000 - 50 + 500 - 150
        Assert.Equal(["Ahorro", "Corriente"], enBob.Cuentas.Select(c => c.Nombre));
        Assert.Equal(3000m, enBob.TotalIngresos);
        Assert.Equal(200m, enBob.TotalPagos);
        Assert.Equal(2800m, enBob.Balance);
        Assert.Equal(["Luz", "Agua"], enBob.PagosPorCategoria.Select(c => c.Nombre));
        Assert.Equal(75m, enBob.PagosPorCategoria[0].Porcentaje);

        var enUsd = r.PorMoneda[1];
        Assert.Equal(180m, enUsd.SaldoTotal);
        Assert.Equal(20m, enUsd.TotalPagos);
    }

    [Fact]
    public async Task La_serie_tiene_seis_meses_terminando_en_el_mes_pedido()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, "Ahorro", "BOB", 1000m);
        await Operar(cliente, "ingresos", cuenta.Id, Sueldo, 100m, Utc(2026, 6, 10));   // primer mes de la serie
        await Operar(cliente, "pagos", cuenta.Id, Luz, 30m, Utc(2026, 9, 10));
        await Operar(cliente, "ingresos", cuenta.Id, Sueldo, 400m, Utc(2026, 11, 10));  // mes pedido
        await Operar(cliente, "ingresos", cuenta.Id, Sueldo, 999m, Utc(2026, 5, 10));   // fuera de la serie

        var r = await Resumen(cliente, "anio=2026&mes=11");

        var serie = Assert.Single(r.PorMoneda).UltimosMeses;
        Assert.Equal([6, 7, 8, 9, 10, 11], serie.Select(p => p.Mes));
        Assert.Equal([100m, 0m, 0m, 0m, 0m, 400m], serie.Select(p => p.Ingresos));
        Assert.Equal(30m, serie.Single(p => p.Mes == 9).Pagos);
    }

    [Fact]
    public async Task La_serie_cruza_el_cambio_de_año()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        await CrearCuenta(cliente, "Ahorro", "BOB", 10m);

        var r = await Resumen(cliente, "anio=2026&mes=2");

        Assert.Equal([(2025, 9), (2025, 10), (2025, 11), (2025, 12), (2026, 1), (2026, 2)],
            Assert.Single(r.PorMoneda).UltimosMeses.Select(p => (p.Anio, p.Mes)));
    }

    [Fact]
    public async Task Una_cuenta_archivada_no_suma_al_saldo_pero_sus_movimientos_del_mes_si_cuentan()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        await CrearCuenta(cliente, "Activa", "BOB", 100m);
        var vieja = await CrearCuenta(cliente, "Vieja", "BOB", 500m);
        await Operar(cliente, "pagos", vieja.Id, Luz, 40m, Utc(2026, 11, 3));
        await cliente.PostAsync($"/api/cuentas/{vieja.Id}/archivar", null);

        var enBob = Assert.Single((await Resumen(cliente, "anio=2026&mes=11")).PorMoneda);

        Assert.Equal(100m, enBob.SaldoTotal);
        Assert.Equal(["Activa"], enBob.Cuentas.Select(c => c.Nombre));
        Assert.Equal(40m, enBob.TotalPagos);
    }

    [Fact]
    public async Task Un_usuario_sin_cuentas_recibe_un_resumen_vacio()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();

        var r = await Resumen(cliente, "");

        Assert.Empty(r.PorMoneda);
        Assert.Equal(DateTime.UtcNow.Month, r.Mes);
    }

    [Fact]
    public async Task Solo_incluye_las_cuentas_y_movimientos_del_usuario()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (luis, _) = await postgres.Api.CrearClienteAutenticado();
        await CrearCuenta(ana, "Ana", "BOB", 100m);
        var cuentaLuis = await CrearCuenta(luis, "Luis", "BOB", 9999m);
        await Operar(luis, "pagos", cuentaLuis.Id, Luz, 500m, Utc(2026, 11, 3));

        var enBob = Assert.Single((await Resumen(ana, "anio=2026&mes=11")).PorMoneda);

        Assert.Equal(100m, enBob.SaldoTotal);
        Assert.Equal(0m, enBob.TotalPagos);
    }

    [Theory]
    [InlineData("anio=2026")]
    [InlineData("anio=2026&mes=13")]
    [InlineData("zona=Marte/Olympus_Mons")]
    public async Task Parametros_invalidos_devuelven_400(string query)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();

        var respuesta = await cliente.GetAsync($"/api/resumen?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Sin_token_devuelve_401()
    {
        var respuesta = await postgres.Api.CreateClient().GetAsync("/api/resumen");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---------- Utilidades ----------

    private static Guid Categoria(string nombre, TipoCategoria tipo) =>
        CategoriasPredefinidas.Todas.Single(c => c.Nombre == nombre && c.Tipo == tipo).Id;

    private static async Task<CuentaDto> CrearCuenta(HttpClient cliente, string nombre, string moneda, decimal saldo)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta(nombre, moneda, saldo));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CuentaDto>())!;
    }

    private static async Task Operar(HttpClient cliente, string recurso, Guid cuentaId, Guid categoriaId,
        decimal monto, DateTimeOffset fecha) =>
        (await cliente.PostAsJsonAsync($"/api/{recurso}",
            new SolicitudOperacion(cuentaId, categoriaId, monto, fecha, null, null, null))).EnsureSuccessStatusCode();

    private static async Task<ResumenGeneralDto> Resumen(HttpClient cliente, string query) =>
        (await cliente.GetFromJsonAsync<ResumenGeneralDto>($"/api/resumen?{query}"))!;
}
