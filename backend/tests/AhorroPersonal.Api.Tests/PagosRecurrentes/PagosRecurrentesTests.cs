using System.Net;
using System.Net.Http.Json;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data.Configuraciones;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Cuentas;
using AhorroPersonal.Api.Funcionalidades.Movimientos;
using AhorroPersonal.Api.Funcionalidades.PagosRecurrentes;
using AhorroPersonal.Api.Tests.Infraestructura;

namespace AhorroPersonal.Api.Tests.PagosRecurrentes;

[Collection(ColeccionPostgres.Nombre)]
public class PagosRecurrentesTests(PostgresFixture postgres)
{
    private static readonly Guid Internet = CategoriasPredefinidas.Todas.Single(c => c.Nombre == "Internet" && c.Tipo == TipoCategoria.Pago).Id;
    private static readonly Guid Agua = CategoriasPredefinidas.Todas.Single(c => c.Nombre == "Agua" && c.Tipo == TipoCategoria.Pago).Id;

    [Fact]
    public async Task Crear_plantilla_devuelve_sus_datos_y_vencimientos_duplicados_no_se_generan()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 500m);
        var creada = await CrearPlantilla(cliente, cuenta.Id, 85m, 31);

        var primera = await Pendientes(cliente, 2028, 2);
        var segunda = await Pendientes(cliente, 2028, 2);

        Assert.Equal(Internet, creada.CategoriaId);
        Assert.Equal(31, creada.DiaVencimiento);
        var vencimiento = Assert.Single(primera!);
        Assert.Equal(new DateOnly(2028, 2, 29), vencimiento.FechaVencimiento);
        Assert.Equal(EstadoVencimientoPago.Pendiente, vencimiento.Estado);
        Assert.Equal(vencimiento.Id, Assert.Single(segunda!).Id);
        Assert.Equal(500m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Generacion_concurrente_del_mismo_mes_es_idempotente()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        await CrearPlantilla(cliente, cuenta.Id, 20m, 10);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Pendientes(cliente, 2027, 7)));

        Assert.All(respuestas, items => Assert.Single(items));
    }

    [Fact]
    public async Task Marcar_como_pagado_crea_el_retiro_y_descuenta_en_una_transaccion()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);
        await CrearPlantilla(cliente, cuenta.Id, 35m, 12);
        var pendiente = Assert.Single(await Pendientes(cliente, 2027, 8));

        var respuesta = await cliente.PostAsync($"/api/pagos-recurrentes/pendientes/{pendiente.Id}/pagar", null);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaConfirmarPagoRecurrente>();
        var movimientos = await cliente.GetFromJsonAsync<ResultadoPaginado<MovimientoDto>>($"/api/cuentas/{cuenta.Id}/movimientos");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(65m, cuerpo!.SaldoActualCuenta);
        Assert.Equal(EstadoVencimientoPago.Pagado, cuerpo.Vencimiento.Estado);
        Assert.NotNull(cuerpo.Vencimiento.MovimientoId);
        var movimiento = Assert.Single(movimientos!.Items);
        Assert.Equal(TipoMovimiento.Pago, movimiento.Tipo);
        Assert.Equal(35m, movimiento.Monto);
        Assert.Equal(Internet, movimiento.CategoriaId);
    }

    [Fact]
    public async Task Un_pago_sin_saldo_suficiente_se_mantiene_pendiente()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 10m);
        await CrearPlantilla(cliente, cuenta.Id, 25m, 4);
        var pendiente = Assert.Single(await Pendientes(cliente, 2027, 9));

        var respuesta = await cliente.PostAsync($"/api/pagos-recurrentes/pendientes/{pendiente.Id}/pagar", null);
        var pendientesLuego = await Pendientes(cliente, 2027, 9);
        var movimientos = await cliente.GetFromJsonAsync<ResultadoPaginado<MovimientoDto>>($"/api/cuentas/{cuenta.Id}/movimientos");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Equal(EstadoVencimientoPago.Pendiente, Assert.Single(pendientesLuego).Estado);
        Assert.Empty(movimientos!.Items);
        Assert.Equal(10m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Confirmar_dos_veces_no_crea_dos_retiros()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);
        await CrearPlantilla(cliente, cuenta.Id, 40m, 5);
        var pendiente = Assert.Single(await Pendientes(cliente, 2027, 10));

        var respuestas = await Task.WhenAll(
            cliente.PostAsync($"/api/pagos-recurrentes/pendientes/{pendiente.Id}/pagar", null),
            cliente.PostAsync($"/api/pagos-recurrentes/pendientes/{pendiente.Id}/pagar", null));
        var movimientos = await cliente.GetFromJsonAsync<ResultadoPaginado<MovimientoDto>>($"/api/cuentas/{cuenta.Id}/movimientos");

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Single(movimientos!.Items);
        Assert.Equal(60m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Desactivar_plantilla_no_genera_meses_futuros_y_conserva_pendientes_existentes()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        var plantilla = await CrearPlantilla(cliente, cuenta.Id, 18m, 8);
        var pendienteAnterior = Assert.Single(await Pendientes(cliente, 2027, 11));

        Assert.Equal(HttpStatusCode.OK, (await cliente.PostAsync($"/api/pagos-recurrentes/{plantilla.Id}/desactivar", null)).StatusCode);
        Assert.Empty(await Pendientes(cliente, 2027, 12));
        Assert.Equal(pendienteAnterior.Id, Assert.Single(await Pendientes(cliente, 2027, 11)).Id);
    }

    [Fact]
    public async Task Editar_plantilla_no_cambia_un_vencimiento_ya_generado()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        var plantilla = await CrearPlantilla(cliente, cuenta.Id, 25m, 9);
        var pendiente = Assert.Single(await Pendientes(cliente, 2028, 1));

        var respuesta = await cliente.PutAsJsonAsync($"/api/pagos-recurrentes/{plantilla.Id}",
            new SolicitudPagoRecurrente(cuenta.Id, Agua, 40m, 20));
        var pendienteExistente = Assert.Single(await Pendientes(cliente, 2028, 1));
        var pendienteFuturo = Assert.Single(await Pendientes(cliente, 2028, 2));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(25m, pendienteExistente.Monto);
        Assert.Equal(9, pendienteExistente.FechaVencimiento.Day);
        Assert.Equal(40m, pendienteFuturo.Monto);
        Assert.Equal(Agua, pendienteFuturo.CategoriaId);
        Assert.NotEqual(pendiente.Id, pendienteFuturo.Id);
    }

    [Fact]
    public async Task Se_puede_cancelar_un_pendiente_sin_afectar_el_saldo()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 80m);
        await CrearPlantilla(cliente, cuenta.Id, 30m, 15);
        var pendiente = Assert.Single(await Pendientes(cliente, 2028, 3));

        var respuesta = await cliente.DeleteAsync($"/api/pagos-recurrentes/pendientes/{pendiente.Id}");

        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        Assert.Empty(await Pendientes(cliente, 2028, 3));
        Assert.Equal(80m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Eliminar_el_pago_confirmado_lo_devuelve_a_pendiente_y_reintegra_el_saldo()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);
        await CrearPlantilla(cliente, cuenta.Id, 30m, 6);
        var pendiente = Assert.Single(await Pendientes(cliente, 2028, 4));
        var confirmacion = await (await cliente.PostAsync($"/api/pagos-recurrentes/pendientes/{pendiente.Id}/pagar", null))
            .Content.ReadFromJsonAsync<RespuestaConfirmarPagoRecurrente>();

        var eliminacion = await cliente.DeleteAsync($"/api/pagos/{confirmacion!.Vencimiento.MovimientoId}");
        var pendienteRestaurado = Assert.Single(await Pendientes(cliente, 2028, 4));

        Assert.Equal(HttpStatusCode.OK, eliminacion.StatusCode);
        Assert.Equal(EstadoVencimientoPago.Pendiente, pendienteRestaurado.Estado);
        Assert.Equal(100m, await SaldoDe(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Otros_usuarios_no_pueden_ver_ni_confirmar_plantillas_o_pendientes_ajenos()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(ana);
        var plantilla = await CrearPlantilla(ana, cuenta.Id, 20m, 3);
        var pendiente = Assert.Single(await Pendientes(ana, 2028, 5));

        var plantillaAjena = await intruso.GetAsync($"/api/pagos-recurrentes/{plantilla.Id}");
        var vencimientoAjeno = await intruso.PostAsync($"/api/pagos-recurrentes/pendientes/{pendiente.Id}/pagar", null);

        Assert.Equal(HttpStatusCode.NotFound, plantillaAjena.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, vencimientoAjeno.StatusCode);
        Assert.Equal(100m, await SaldoDe(ana, cuenta.Id));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(32, 20)]
    [InlineData(10, 0)]
    [InlineData(10, -1)]
    public async Task Plantillas_rechazan_dia_o_monto_invalidos(int dia, decimal monto)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await cliente.PostAsJsonAsync("/api/pagos-recurrentes",
            new SolicitudPagoRecurrente(cuenta.Id, Internet, monto, dia));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task No_se_archiva_una_cuenta_con_plantilla_activa_hasta_desactivarla()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        var plantilla = await CrearPlantilla(cliente, cuenta.Id, 15m, 2);

        var archivo = await cliente.PostAsync($"/api/cuentas/{cuenta.Id}/archivar", null);
        await cliente.PostAsync($"/api/pagos-recurrentes/{plantilla.Id}/desactivar", null);
        var archivoTrasDesactivar = await cliente.PostAsync($"/api/cuentas/{cuenta.Id}/archivar", null);

        Assert.Equal(HttpStatusCode.Conflict, archivo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, archivoTrasDesactivar.StatusCode);
    }

    private static Guid IdCategoria(string nombre) =>
        CategoriasPredefinidas.Todas.Single(c => c.Nombre == nombre && c.Tipo == TipoCategoria.Pago).Id;

    private static async Task<CuentaDto> CrearCuenta(HttpClient cliente, decimal saldo = 100m)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta("Ahorro", "BOB", saldo));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CuentaDto>())!;
    }

    private static async Task<PagoRecurrenteDto> CrearPlantilla(HttpClient cliente, Guid cuentaId, decimal monto, int dia)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/pagos-recurrentes",
            new SolicitudPagoRecurrente(cuentaId, Internet, monto, dia));
        return await respuesta.EnsureCreada<PagoRecurrenteDto>();
    }

    private static async Task<List<VencimientoPagoRecurrenteDto>> Pendientes(HttpClient cliente, int anio, int mes)
    {
        var generar = await cliente.PostAsync($"/api/pagos-recurrentes/generar?anio={anio}&mes={mes}", null);
        generar.EnsureSuccessStatusCode();
        return (await cliente.GetFromJsonAsync<List<VencimientoPagoRecurrenteDto>>(
            $"/api/pagos-recurrentes/pendientes?anio={anio}&mes={mes}"))!;
    }

    private static async Task<decimal> SaldoDe(HttpClient cliente, Guid cuentaId) =>
        (await cliente.GetFromJsonAsync<CuentaDto>($"/api/cuentas/{cuentaId}"))!.SaldoActual;
}

internal static class RespuestaHttpExtensiones
{
    public static async Task<T> EnsureCreada<T>(this HttpResponseMessage respuesta)
    {
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<T>())!;
    }
}
