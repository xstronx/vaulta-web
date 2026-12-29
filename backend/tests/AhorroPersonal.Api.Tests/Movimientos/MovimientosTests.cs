using System.Net;
using System.Net.Http.Json;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Cuentas;
using AhorroPersonal.Api.Funcionalidades.Movimientos;
using AhorroPersonal.Api.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Tests.Movimientos;

[Collection(ColeccionPostgres.Nombre)]
public class MovimientosTests(PostgresFixture postgres)
{
    // ---------- Depósitos y retiros ----------

    [Fact]
    public async Task Un_deposito_suma_al_saldo()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, 50.25m, descripcion: " Aguinaldo ");

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaMovimiento>();
        Assert.Equal(150.25m, cuerpo!.SaldoActualCuenta);
        Assert.Equal(TipoMovimiento.Deposito, cuerpo.Movimiento.Tipo);
        Assert.Equal("Aguinaldo", cuerpo.Movimiento.Descripcion);
        Assert.Equal(150.25m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Un_retiro_resta_del_saldo()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Retiro, 40m);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Equal(60m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Se_puede_retirar_todo_el_saldo()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Retiro, 100m);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Equal(0m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Un_retiro_mayor_al_saldo_devuelve_422_y_no_cambia_nada()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Retiro, 100.01m);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Equal(100m, await SaldoDe(cliente, cuenta.Id));
        Assert.Equal(0, await ContarMovimientos(cuenta.Id));
    }

    // ---------- Concurrencia ----------

    [Fact]
    public async Task Retiros_simultaneos_nunca_dejan_el_saldo_negativo()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);

        // 10 retiros de 30 a la vez sobre un saldo de 100: solo caben 3.
        var respuestas = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => Registrar(cliente, cuenta.Id, TipoMovimiento.Retiro, 30m)));

        Assert.Equal(3, respuestas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(7, respuestas.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(10m, await SaldoDe(cliente, cuenta.Id));
        Assert.Equal(3, await ContarMovimientos(cuenta.Id));
    }

    [Fact]
    public async Task Depositos_simultaneos_no_pierden_ninguna_actualizacion()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 0m);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, 1.10m)));

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal(22.00m, await SaldoDe(cliente, cuenta.Id));
    }

    // ---------- Reglas de la cuenta ----------

    [Fact]
    public async Task Una_cuenta_archivada_no_admite_movimientos()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);
        await cliente.PostAsync($"/api/cuentas/{cuenta.Id}/archivar", null);

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, 10m);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    [Fact]
    public async Task Un_usuario_no_puede_mover_ni_ver_los_movimientos_de_la_cuenta_de_otro()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaAna = await CrearCuenta(ana, saldo: 100m);
        var movimientoAna = await (await Registrar(ana, cuentaAna.Id, TipoMovimiento.Deposito, 5m))
            .Content.ReadFromJsonAsync<RespuestaMovimiento>();

        var retiro = await Registrar(intruso, cuentaAna.Id, TipoMovimiento.Retiro, 100m);
        var listado = await intruso.GetAsync($"/api/cuentas/{cuentaAna.Id}/movimientos");
        var detalle = await intruso.GetAsync($"/api/cuentas/{cuentaAna.Id}/movimientos/{movimientoAna!.Movimiento.Id}");

        Assert.Equal(HttpStatusCode.NotFound, retiro.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, listado.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, detalle.StatusCode);
        Assert.Equal(105m, await SaldoDe(ana, cuentaAna.Id));
    }

    // ---------- Validaciones ----------

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(10.001)]
    public async Task Montos_invalidos_devuelven_400(decimal monto)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, monto);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(TipoMovimiento.Ingreso)]
    [InlineData(TipoMovimiento.Pago)]
    public async Task Ingresos_y_pagos_no_se_registran_en_este_endpoint(TipoMovimiento tipo)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await Registrar(cliente, cuenta.Id, tipo, 10m);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("""{ "tipo": "Regalo", "monto": 10 }""")]
    [InlineData("""{ "monto": 10 }""")]
    public async Task Tipo_desconocido_o_ausente_devuelve_400(string json)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await cliente.PostAsync($"/api/cuentas/{cuenta.Id}/movimientos",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Una_fecha_futura_devuelve_400()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, 10m, fecha: DateTimeOffset.UtcNow.AddDays(1));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Se_puede_registrar_un_movimiento_con_fecha_pasada()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        var ayer = new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.FromHours(-4));

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, 10m, fecha: ayer);

        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaMovimiento>();
        Assert.Equal(ayer, cuerpo!.Movimiento.Fecha);
        Assert.Equal(TimeSpan.Zero, cuerpo.Movimiento.Fecha.Offset);  // se guarda en UTC
    }

    [Fact]
    public async Task El_tipo_viaja_como_texto_en_el_json()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, 10m);

        Assert.Contains("\"tipo\":\"Deposito\"", await respuesta.Content.ReadAsStringAsync());
    }

    // ---------- Listado ----------

    [Fact]
    public async Task El_listado_ordena_por_fecha_descendente_y_pagina()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 1000m);
        var inicio = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        for (var dia = 0; dia < 5; dia++)
            await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, dia + 1, fecha: inicio.AddDays(dia));

        var pagina1 = await Listar(cliente, cuenta.Id, "pagina=1&tamanoPagina=2");
        var pagina3 = await Listar(cliente, cuenta.Id, "pagina=3&tamanoPagina=2");

        Assert.Equal(5, pagina1.Total);
        Assert.Equal(3, pagina1.TotalPaginas);
        Assert.Equal([5m, 4m], pagina1.Items.Select(m => m.Monto));
        Assert.Equal([1m], pagina3.Items.Select(m => m.Monto));
    }

    [Fact]
    public async Task El_listado_filtra_por_tipo_y_por_rango_de_fechas()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 1000m);
        var noviembre = new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);
        var diciembre = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, 1m, fecha: noviembre);
        await Registrar(cliente, cuenta.Id, TipoMovimiento.Retiro, 2m, fecha: noviembre);
        await Registrar(cliente, cuenta.Id, TipoMovimiento.Deposito, 3m, fecha: diciembre);

        var soloRetiros = await Listar(cliente, cuenta.Id, "tipo=Retiro");
        var soloDiciembre = await Listar(cliente, cuenta.Id, "desde=2026-12-01T00:00:00Z&hasta=2026-12-31T23:59:59Z");

        Assert.Equal([2m], soloRetiros.Items.Select(m => m.Monto));
        Assert.Equal([3m], soloDiciembre.Items.Select(m => m.Monto));
    }

    [Theory]
    [InlineData("pagina=0")]
    [InlineData("tamanoPagina=101")]
    [InlineData("desde=2026-12-31T00:00:00Z&hasta=2026-12-01T00:00:00Z")]
    public async Task Parametros_de_listado_invalidos_devuelven_400(string query)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await cliente.GetAsync($"/api/cuentas/{cuenta.Id}/movimientos?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- Utilidades ----------

    private static async Task<CuentaDto> CrearCuenta(HttpClient cliente, decimal saldo = 100m)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta("Ahorro", "USD", saldo));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CuentaDto>())!;
    }

    private static Task<HttpResponseMessage> Registrar(HttpClient cliente, Guid cuentaId, TipoMovimiento tipo,
        decimal monto, DateTimeOffset? fecha = null, string? descripcion = null) =>
        cliente.PostAsJsonAsync($"/api/cuentas/{cuentaId}/movimientos",
            new SolicitudMovimiento(tipo, monto, fecha, descripcion));

    private static async Task<ResultadoPaginado<MovimientoDto>> Listar(HttpClient cliente, Guid cuentaId, string query) =>
        (await cliente.GetFromJsonAsync<ResultadoPaginado<MovimientoDto>>($"/api/cuentas/{cuentaId}/movimientos?{query}"))!;

    private static async Task<decimal> SaldoDe(HttpClient cliente, Guid cuentaId) =>
        (await cliente.GetFromJsonAsync<CuentaDto>($"/api/cuentas/{cuentaId}"))!.SaldoActual;

    private async Task<int> ContarMovimientos(Guid cuentaId)
    {
        await using var db = postgres.CrearContexto();
        return await db.Movimientos.CountAsync(m => m.CuentaId == cuentaId);
    }
}
