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
public class ResumenMensualTests(PostgresFixture postgres)
{
    private static readonly Guid Luz = Categoria("Luz", TipoCategoria.Pago);
    private static readonly Guid Agua = Categoria("Agua", TipoCategoria.Pago);
    private static readonly Guid Sueldo = Categoria("Sueldo", TipoCategoria.Ingreso);

    private static DateTimeOffset Utc(int anio, int mes, int dia, int hora = 12) =>
        new(anio, mes, dia, hora, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Un_mes_completo_cuadra_saldos_totales_y_categorias()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 1000m);

        // Antes del mes: cambian el saldo inicial de noviembre.
        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 500m, Utc(2026, 10, 15));
        // Durante noviembre.
        await Operar(cliente, "ingresos", cuenta.Id, Sueldo, 3000m, Utc(2026, 11, 1));
        await Operar(cliente, "pagos", cuenta.Id, Luz, 150m, Utc(2026, 11, 5));
        await Operar(cliente, "pagos", cuenta.Id, Luz, 50m, Utc(2026, 11, 6));
        await Operar(cliente, "pagos", cuenta.Id, Agua, 100m, Utc(2026, 11, 7));
        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 200m, Utc(2026, 11, 10));
        await Mover(cliente, cuenta.Id, TipoMovimiento.Retiro, 400m, Utc(2026, 11, 20));
        // Después del mes: no deben contar.
        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 999m, Utc(2026, 12, 2));

        var r = await Resumen(cliente, cuenta.Id, "anio=2026&mes=11");

        Assert.Equal(1500m, r.SaldoInicial);
        Assert.Equal(200m, r.TotalDepositos);
        Assert.Equal(400m, r.TotalRetiros);
        Assert.Equal(3000m, r.TotalIngresos);
        Assert.Equal(300m, r.TotalPagos);
        Assert.Equal(2500m, r.VariacionNeta);
        Assert.Equal(4000m, r.SaldoFinal);
        Assert.Equal(6, r.CantidadMovimientos);

        var sueldo = Assert.Single(r.IngresosPorCategoria);
        Assert.Equal(("Sueldo", 3000m, 1, 100m), (sueldo.Nombre, sueldo.Total, sueldo.Cantidad, sueldo.Porcentaje));

        Assert.Equal(["Luz", "Agua"], r.PagosPorCategoria.Select(c => c.Nombre));
        var luz = r.PagosPorCategoria[0];
        Assert.Equal((200m, 2, 66.67m), (luz.Total, luz.Cantidad, luz.Porcentaje));
        Assert.Equal(33.33m, r.PagosPorCategoria[1].Porcentaje);
    }

    [Fact]
    public async Task El_saldo_final_de_un_mes_es_el_saldo_inicial_del_siguiente()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);
        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 40m, Utc(2026, 10, 10));
        await Mover(cliente, cuenta.Id, TipoMovimiento.Retiro, 15m, Utc(2026, 11, 10));

        var octubre = await Resumen(cliente, cuenta.Id, "anio=2026&mes=10");
        var noviembre = await Resumen(cliente, cuenta.Id, "anio=2026&mes=11");

        Assert.Equal(octubre.SaldoFinal, noviembre.SaldoInicial);
        Assert.Equal(125m, noviembre.SaldoFinal);
    }

    [Fact]
    public async Task El_mes_actual_termina_con_el_saldo_actual_de_la_cuenta()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 300m);
        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 70m, Utc(2026, 10, 1));
        await Mover(cliente, cuenta.Id, TipoMovimiento.Retiro, 20m);  // ahora

        var r = await Resumen(cliente, cuenta.Id, "");  // sin año ni mes: mes actual
        var saldoActual = (await cliente.GetFromJsonAsync<CuentaDto>($"/api/cuentas/{cuenta.Id}"))!.SaldoActual;

        Assert.Equal(DateTime.UtcNow.Month, r.Mes);
        Assert.Equal(saldoActual, r.SaldoFinal);
    }

    [Fact]
    public async Task Un_mes_sin_movimientos_tiene_totales_en_cero()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 250m);

        var r = await Resumen(cliente, cuenta.Id, "anio=2026&mes=3");

        Assert.Equal(250m, r.SaldoInicial);
        Assert.Equal(250m, r.SaldoFinal);
        Assert.Equal(0, r.CantidadMovimientos);
        Assert.Empty(r.IngresosPorCategoria);
        Assert.Empty(r.PagosPorCategoria);
    }

    [Fact]
    public async Task Los_movimientos_en_el_limite_caen_en_el_mes_correcto()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 0m);
        var ultimoMicrosegundoDeOctubre = Utc(2026, 11, 1, 0).AddTicks(-TimeSpan.TicksPerMicrosecond);
        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 1m, ultimoMicrosegundoDeOctubre);
        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 10m, Utc(2026, 11, 1, 0));   // 00:00 del 1-nov
        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 100m, Utc(2026, 12, 1, 0));  // 00:00 del 1-dic

        var octubre = await Resumen(cliente, cuenta.Id, "anio=2026&mes=10");
        var noviembre = await Resumen(cliente, cuenta.Id, "anio=2026&mes=11");

        Assert.Equal(1m, octubre.TotalDepositos);
        Assert.Equal(10m, noviembre.TotalDepositos);
    }

    [Fact]
    public async Task Con_zona_horaria_un_pago_del_30_a_la_noche_cuenta_en_ese_mes()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 500m);
        // 1-dic 02:00 UTC = 30-nov 22:00 en La Paz (UTC-4).
        await Operar(cliente, "pagos", cuenta.Id, Luz, 80m, Utc(2026, 12, 1, 2));

        var noviembreUtc = await Resumen(cliente, cuenta.Id, "anio=2026&mes=11");
        var noviembreLaPaz = await Resumen(cliente, cuenta.Id, "anio=2026&mes=11&zona=America/La_Paz");

        Assert.Equal(0m, noviembreUtc.TotalPagos);
        Assert.Equal(80m, noviembreLaPaz.TotalPagos);
        Assert.Equal("America/La_Paz", noviembreLaPaz.ZonaHoraria);
        Assert.Equal(Utc(2026, 11, 1, 4), noviembreLaPaz.Desde);
    }

    [Fact]
    public async Task No_se_puede_ver_el_resumen_de_la_cuenta_de_otro_usuario()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaAna = await CrearCuenta(ana, saldo: 100m);

        var respuesta = await intruso.GetAsync($"/api/cuentas/{cuentaAna.Id}/resumen?anio=2026&mes=11");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("anio=2026&mes=13")]
    [InlineData("anio=2026&mes=0")]
    [InlineData("anio=1999&mes=5")]
    [InlineData("anio=2026")]
    [InlineData("mes=5")]
    [InlineData("zona=Marte/Olympus_Mons")]
    public async Task Parametros_invalidos_devuelven_400(string query)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await cliente.GetAsync($"/api/cuentas/{cuenta.Id}/resumen?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- Utilidades ----------

    private static Guid Categoria(string nombre, TipoCategoria tipo) =>
        CategoriasPredefinidas.Todas.Single(c => c.Nombre == nombre && c.Tipo == tipo).Id;

    private static async Task<CuentaDto> CrearCuenta(HttpClient cliente, decimal saldo = 100m)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta("Ahorro", "BOB", saldo));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CuentaDto>())!;
    }

    private static async Task Mover(HttpClient cliente, Guid cuentaId, TipoMovimiento tipo, decimal monto,
        DateTimeOffset? fecha = null) =>
        (await cliente.PostAsJsonAsync($"/api/cuentas/{cuentaId}/movimientos",
            new SolicitudMovimiento(tipo, monto, fecha, null))).EnsureSuccessStatusCode();

    private static async Task Operar(HttpClient cliente, string recurso, Guid cuentaId, Guid categoriaId,
        decimal monto, DateTimeOffset fecha) =>
        (await cliente.PostAsJsonAsync($"/api/{recurso}",
            new SolicitudOperacion(cuentaId, categoriaId, monto, fecha, null, null, null))).EnsureSuccessStatusCode();

    private static async Task<ResumenMensualDto> Resumen(HttpClient cliente, Guid cuentaId, string query) =>
        (await cliente.GetFromJsonAsync<ResumenMensualDto>($"/api/cuentas/{cuentaId}/resumen?{query}"))!;
}
