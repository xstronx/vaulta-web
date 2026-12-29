using System.Net;
using System.Net.Http.Json;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data.Configuraciones;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Categorias;
using AhorroPersonal.Api.Funcionalidades.Cuentas;
using AhorroPersonal.Api.Funcionalidades.IngresosYPagos;
using AhorroPersonal.Api.Funcionalidades.Movimientos;
using AhorroPersonal.Api.Tests.Infraestructura;

namespace AhorroPersonal.Api.Tests.IngresosYPagos;

[Collection(ColeccionPostgres.Nombre)]
public class IngresosYPagosTests(PostgresFixture postgres)
{
    private static readonly Guid Luz = Predefinida("Luz", TipoCategoria.Pago);
    private static readonly Guid Agua = Predefinida("Agua", TipoCategoria.Pago);
    private static readonly Guid Sueldo = Predefinida("Sueldo", TipoCategoria.Ingreso);

    // ---------- Pagos ----------

    [Fact]
    public async Task Un_pago_de_luz_resta_del_saldo_y_devuelve_los_nombres_de_cuenta_y_categoria()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, "Cuenta corriente", saldo: 500m);

        var respuesta = await cliente.PostAsJsonAsync("/api/pagos", new SolicitudOperacion(
            cuenta.Id, Luz, 185.40m, null, " Empresa eléctrica ", "F-000123", "Factura de noviembre"));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaOperacion>();
        Assert.Equal(314.60m, cuerpo!.SaldoActualCuenta);
        var pago = cuerpo.Operacion;
        Assert.Equal(TipoMovimiento.Pago, pago.Tipo);
        Assert.Equal("Luz", pago.CategoriaNombre);
        Assert.Equal("Cuenta corriente", pago.CuentaNombre);
        Assert.Equal("BOB", pago.Moneda);
        Assert.Equal("Empresa eléctrica", pago.Contraparte);
        Assert.Equal("F-000123", pago.Referencia);
        Assert.Equal($"/api/pagos/{pago.Id}", respuesta.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task Un_pago_mayor_al_saldo_devuelve_422()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 50m);

        var respuesta = await Pagar(cliente, cuenta.Id, Agua, 50.01m);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Equal(50m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Pagos_simultaneos_nunca_dejan_el_saldo_negativo()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Pagar(cliente, cuenta.Id, Luz, 25m)));

        Assert.Equal(4, respuestas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(0m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Un_pago_con_una_categoria_propia_se_registra()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        var colegio = await (await cliente.PostAsJsonAsync("/api/categorias",
            new SolicitudCrearCategoria("Colegio", TipoCategoria.Pago))).Content.ReadFromJsonAsync<CategoriaDto>();

        var respuesta = await Pagar(cliente, cuenta.Id, colegio!.Id, 30m);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    [Fact]
    public async Task Eliminar_pago_devuelve_el_monto_al_saldo_en_el_mismo_recurso()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);
        var pago = await (await Pagar(cliente, cuenta.Id, Agua, 35m)).Content.ReadFromJsonAsync<RespuestaOperacion>();

        var respuesta = await cliente.DeleteAsync($"/api/pagos/{pago!.Operacion.Id}");
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaEliminarOperacion>();
        var listado = await cliente.GetFromJsonAsync<ResultadoPaginado<OperacionDto>>("/api/pagos");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(100m, cuerpo!.SaldoActualCuenta);
        Assert.Empty(listado!.Items);
    }

    [Fact]
    public async Task Actualizar_pago_ajusta_el_saldo_por_la_diferencia()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);
        var pago = await (await Pagar(cliente, cuenta.Id, Agua, 30m)).Content.ReadFromJsonAsync<RespuestaOperacion>();

        var respuesta = await cliente.PutAsJsonAsync($"/api/pagos/{pago!.Operacion.Id}",
            new SolicitudOperacion(cuenta.Id, Luz, 45m, null, null, null, "Factura corregida"));
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaOperacion>();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(55m, cuerpo!.SaldoActualCuenta);
        Assert.Equal(45m, cuerpo.Operacion.Monto);
        Assert.Equal("Luz", cuerpo.Operacion.CategoriaNombre);
    }

    [Fact]
    public async Task Total_de_pagos_filtrado_se_agrupa_por_moneda()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var bob = await CrearCuenta(cliente, "BOB", saldo: 200m);
        var usd = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta("USD", "USD", 200m));
        var cuentaUsd = (await usd.Content.ReadFromJsonAsync<CuentaDto>())!;
        await Pagar(cliente, bob.Id, Luz, 10m);
        await Pagar(cliente, bob.Id, Agua, 5m);
        await Pagar(cliente, cuentaUsd.Id, Luz, 7m);

        var totales = await cliente.GetFromJsonAsync<List<TotalOperacionPorMonedaDto>>("/api/pagos/totales");

        Assert.Equal(new[] { "BOB", "USD" }, totales!.Select(t => t.Moneda));
        Assert.Equal(new[] { 15m, 7m }, totales!.Select(t => t.Total));
    }

    // ---------- Ingresos ----------

    [Fact]
    public async Task Un_ingreso_de_sueldo_suma_al_saldo()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);

        var respuesta = await cliente.PostAsJsonAsync("/api/ingresos",
            new SolicitudOperacion(cuenta.Id, Sueldo, 4500m, null, "Mi empleador", null, null));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaOperacion>();
        Assert.Equal(4600m, cuerpo!.SaldoActualCuenta);
        Assert.Equal(TipoMovimiento.Ingreso, cuerpo.Operacion.Tipo);
        Assert.Equal("Sueldo", cuerpo.Operacion.CategoriaNombre);
    }

    // ---------- Categoría ----------

    [Fact]
    public async Task Un_pago_con_categoria_de_ingreso_devuelve_400()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await Pagar(cliente, cuenta.Id, Sueldo, 10m);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(100m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Categoria_otros_sin_descripcion_devuelve_400()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        var otros = CategoriasPredefinidas.Todas.Single(c => c.Nombre == "Otros" && c.Tipo == TipoCategoria.Pago).Id;

        var respuesta = await Pagar(cliente, cuenta.Id, otros, 10m);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(100m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Un_ingreso_con_categoria_de_pago_devuelve_400()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await cliente.PostAsJsonAsync("/api/ingresos",
            new SolicitudOperacion(cuenta.Id, Luz, 10m, null, null, null, null));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Un_pago_con_la_categoria_propia_de_otro_usuario_devuelve_400()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (luis, _) = await postgres.Api.CrearClienteAutenticado();
        var categoriaLuis = await (await luis.PostAsJsonAsync("/api/categorias",
            new SolicitudCrearCategoria("Privada", TipoCategoria.Pago))).Content.ReadFromJsonAsync<CategoriaDto>();
        var cuentaAna = await CrearCuenta(ana);

        var respuesta = await Pagar(ana, cuentaAna.Id, categoriaLuis!.Id, 10m);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("""{ "cuentaId": "{cuenta}", "monto": 10 }""")]                                       // sin categoría
    [InlineData("""{ "categoriaId": "01940000-0000-7000-8000-000000000001", "monto": 10 }""")]        // sin cuenta
    [InlineData("""{ "cuentaId": "{cuenta}", "categoriaId": "01940000-0000-7000-8000-000000000001", "monto": 0 }""")]
    public async Task Datos_incompletos_o_invalidos_devuelven_400(string plantilla)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        var json = plantilla.Replace("{cuenta}", cuenta.Id.ToString());

        var respuesta = await cliente.PostAsync("/api/pagos",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- Aislamiento ----------

    [Fact]
    public async Task No_se_puede_pagar_desde_la_cuenta_de_otro_usuario()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaAna = await CrearCuenta(ana);

        var respuesta = await Pagar(intruso, cuentaAna.Id, Luz, 10m);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal(100m, await SaldoDe(ana, cuentaAna.Id));
    }

    [Fact]
    public async Task No_se_puede_ver_el_pago_de_otro_usuario()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaAna = await CrearCuenta(ana);
        var pagoAna = await (await Pagar(ana, cuentaAna.Id, Luz, 10m)).Content.ReadFromJsonAsync<RespuestaOperacion>();

        var detalle = await intruso.GetAsync($"/api/pagos/{pagoAna!.Operacion.Id}");
        var listado = await intruso.GetFromJsonAsync<ResultadoPaginado<OperacionDto>>("/api/pagos");

        Assert.Equal(HttpStatusCode.NotFound, detalle.StatusCode);
        Assert.Empty(listado!.Items);
    }

    // ---------- Listados ----------

    [Fact]
    public async Task El_listado_de_pagos_incluye_todas_las_cuentas_y_excluye_ingresos()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaA = await CrearCuenta(cliente, "A", saldo: 1000m);
        var cuentaB = await CrearCuenta(cliente, "B", saldo: 1000m);
        await Pagar(cliente, cuentaA.Id, Luz, 10m);
        await Pagar(cliente, cuentaB.Id, Agua, 20m);
        await cliente.PostAsJsonAsync("/api/ingresos", new SolicitudOperacion(cuentaA.Id, Sueldo, 99m, null, null, null, null));

        var pagos = await cliente.GetFromJsonAsync<ResultadoPaginado<OperacionDto>>("/api/pagos");
        var ingresos = await cliente.GetFromJsonAsync<ResultadoPaginado<OperacionDto>>("/api/ingresos");

        Assert.Equal(2, pagos!.Total);
        Assert.All(pagos.Items, p => Assert.Equal(TipoMovimiento.Pago, p.Tipo));
        Assert.Equal([99m], ingresos!.Items.Select(i => i.Monto));
    }

    [Fact]
    public async Task El_listado_de_pagos_filtra_por_categoria_cuenta_y_fechas()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaA = await CrearCuenta(cliente, "A", saldo: 1000m);
        var cuentaB = await CrearCuenta(cliente, "B", saldo: 1000m);
        var noviembre = new DateTimeOffset(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);
        var diciembre = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        await Pagar(cliente, cuentaA.Id, Luz, 1m, noviembre);
        await Pagar(cliente, cuentaA.Id, Luz, 2m, diciembre);
        await Pagar(cliente, cuentaA.Id, Agua, 3m, diciembre);
        await Pagar(cliente, cuentaB.Id, Luz, 4m, diciembre);

        var luz = await Listar(cliente, $"categoriaId={Luz}");
        var cuentaBSolo = await Listar(cliente, $"cuentaId={cuentaB.Id}");
        var luzDeDiciembreEnA = await Listar(cliente,
            $"categoriaId={Luz}&cuentaId={cuentaA.Id}&desde=2026-12-01T00:00:00Z&hasta=2026-12-31T23:59:59Z");

        Assert.Equal([4m, 2m, 1m], luz.Items.Select(p => p.Monto));
        Assert.Equal([4m], cuentaBSolo.Items.Select(p => p.Monto));
        Assert.Equal([2m], luzDeDiciembreEnA.Items.Select(p => p.Monto));
    }

    [Fact]
    public async Task Los_pagos_tambien_aparecen_en_los_movimientos_de_la_cuenta()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);
        await Pagar(cliente, cuenta.Id, Luz, 10m);

        var movimientos = await cliente.GetFromJsonAsync<ResultadoPaginado<MovimientoDto>>(
            $"/api/cuentas/{cuenta.Id}/movimientos");

        var pago = Assert.Single(movimientos!.Items);
        Assert.Equal(TipoMovimiento.Pago, pago.Tipo);
        Assert.Equal(Luz, pago.CategoriaId);
    }

    // ---------- Utilidades ----------

    private static Guid Predefinida(string nombre, TipoCategoria tipo) =>
        CategoriasPredefinidas.Todas.Single(c => c.Nombre == nombre && c.Tipo == tipo).Id;

    private static async Task<CuentaDto> CrearCuenta(HttpClient cliente, string nombre = "Ahorro", decimal saldo = 100m)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta(nombre, "BOB", saldo));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CuentaDto>())!;
    }

    private static Task<HttpResponseMessage> Pagar(HttpClient cliente, Guid cuentaId, Guid categoriaId, decimal monto,
        DateTimeOffset? fecha = null) =>
        cliente.PostAsJsonAsync("/api/pagos", new SolicitudOperacion(cuentaId, categoriaId, monto, fecha, null, null, null));

    private static async Task<ResultadoPaginado<OperacionDto>> Listar(HttpClient cliente, string query) =>
        (await cliente.GetFromJsonAsync<ResultadoPaginado<OperacionDto>>($"/api/pagos?{query}"))!;

    private static async Task<decimal> SaldoDe(HttpClient cliente, Guid cuentaId) =>
        (await cliente.GetFromJsonAsync<CuentaDto>($"/api/cuentas/{cuentaId}"))!.SaldoActual;
}
