using System.Net;
using System.Net.Http.Json;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Cuentas;
using AhorroPersonal.Api.Funcionalidades.Metas;
using AhorroPersonal.Api.Funcionalidades.Movimientos;
using AhorroPersonal.Api.Tests.Infraestructura;

namespace AhorroPersonal.Api.Tests.Metas;

[Collection(ColeccionPostgres.Nombre)]
public class MetasTests(PostgresFixture postgres)
{
    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.UtcNow);

    // ---------- Crear ----------

    [Fact]
    public async Task Crear_una_meta_devuelve_201_con_el_progreso_de_la_cuenta()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, "Ahorro viaje", saldo: 250m);

        var respuesta = await cliente.PostAsJsonAsync("/api/metas",
            new SolicitudCrearMeta(cuenta.Id, " Viaje a Cusco ", 1000m, Hoy.AddDays(90)));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var meta = await respuesta.Content.ReadFromJsonAsync<MetaDto>();
        Assert.Equal("Viaje a Cusco", meta!.Nombre);
        Assert.Equal("Ahorro viaje", meta.CuentaNombre);
        Assert.Equal("BOB", meta.Moneda);
        Assert.Equal(250m, meta.MontoAcumulado);
        Assert.Equal(750m, meta.MontoFaltante);
        Assert.Equal(25m, meta.Porcentaje);
        Assert.Equal(90, meta.DiasRestantes);
        Assert.Equal(EstadoMeta.EnCurso, meta.Estado);
        Assert.Equal($"/api/metas/{meta.Id}", respuesta.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task El_estado_viaja_como_texto_en_el_json()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await cliente.PostAsJsonAsync("/api/metas", new SolicitudCrearMeta(cuenta.Id, "Meta", 500m, Hoy.AddDays(1)));

        Assert.Contains("\"estado\":\"EnCurso\"", await respuesta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("", 100, 10)]        // sin nombre
    [InlineData("Meta", 0, 10)]      // monto objetivo cero
    [InlineData("Meta", 10.001, 10)] // más de 2 decimales
    [InlineData("Meta", 100, -1)]    // fecha límite en el pasado
    public async Task Crear_con_datos_invalidos_devuelve_400(string nombre, decimal monto, int diasHastaLimite)
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await cliente.PostAsJsonAsync("/api/metas",
            new SolicitudCrearMeta(cuenta.Id, nombre, monto, Hoy.AddDays(diasHastaLimite)));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Se_puede_crear_una_meta_que_vence_hoy()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);

        var respuesta = await cliente.PostAsJsonAsync("/api/metas", new SolicitudCrearMeta(cuenta.Id, "Hoy", 500m, Hoy));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    [Fact]
    public async Task No_se_puede_crear_una_meta_en_la_cuenta_de_otro_usuario()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaAna = await CrearCuenta(ana);

        var respuesta = await intruso.PostAsJsonAsync("/api/metas",
            new SolicitudCrearMeta(cuentaAna.Id, "Meta ajena", 100m, Hoy.AddDays(10)));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task No_se_puede_crear_una_meta_en_una_cuenta_archivada()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        await cliente.PostAsync($"/api/cuentas/{cuenta.Id}/archivar", null);

        var respuesta = await cliente.PostAsJsonAsync("/api/metas", new SolicitudCrearMeta(cuenta.Id, "Meta", 100m, Hoy.AddDays(10)));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    // ---------- Progreso en vivo ----------

    [Fact]
    public async Task El_progreso_sigue_al_saldo_de_la_cuenta()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 400m);
        var meta = await CrearMeta(cliente, cuenta.Id, 1000m);

        await Mover(cliente, cuenta.Id, TipoMovimiento.Deposito, 600m);
        var cumplida = await Obtener(cliente, meta.Id);

        await Mover(cliente, cuenta.Id, TipoMovimiento.Retiro, 300m);
        var deNuevoEnCurso = await Obtener(cliente, meta.Id);

        Assert.Equal(EstadoMeta.Cumplida, cumplida.Estado);
        Assert.Equal(100m, cumplida.Porcentaje);
        Assert.Equal(EstadoMeta.EnCurso, deNuevoEnCurso.Estado);
        Assert.Equal(70m, deNuevoEnCurso.Porcentaje);
        Assert.Equal(300m, deNuevoEnCurso.MontoFaltante);
    }

    [Fact]
    public async Task Una_meta_con_fecha_pasada_y_sin_alcanzar_figura_como_vencida()
    {
        var (cliente, usuario) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 100m);

        // La API no deja crear metas con fecha pasada: se simula una que venció ayer.
        var metaId = Guid.CreateVersion7();
        await using (var db = postgres.CrearContexto())
        {
            db.Metas.Add(new Meta
            {
                Id = metaId, UsuarioId = usuario.Id, CuentaId = cuenta.Id,
                Nombre = "Vencida", MontoObjetivo = 1000m, FechaLimite = Hoy.AddDays(-1),
            });
            await db.SaveChangesAsync();
        }

        var meta = await Obtener(cliente, metaId);

        Assert.Equal(EstadoMeta.Vencida, meta.Estado);
        Assert.Equal(-1, meta.DiasRestantes);
    }

    // ---------- Listar ----------

    [Fact]
    public async Task Listar_ordena_por_fecha_limite_y_filtra_por_estado()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var rica = await CrearCuenta(cliente, "Rica", saldo: 5000m);
        var pobre = await CrearCuenta(cliente, "Pobre", saldo: 10m);
        await CrearMeta(cliente, pobre.Id, 1000m, "Lejana", dias: 60);
        await CrearMeta(cliente, rica.Id, 1000m, "Cumplida", dias: 30);
        await CrearMeta(cliente, pobre.Id, 1000m, "Cercana", dias: 5);

        var todas = await cliente.GetFromJsonAsync<List<MetaDto>>("/api/metas");
        var cumplidas = await cliente.GetFromJsonAsync<List<MetaDto>>("/api/metas?estado=Cumplida");

        Assert.Equal(["Cercana", "Cumplida", "Lejana"], todas!.Select(m => m.Nombre));
        Assert.Equal(["Cumplida"], cumplidas!.Select(m => m.Nombre));
    }

    [Fact]
    public async Task Un_usuario_no_ve_ni_modifica_las_metas_de_otro()
    {
        var (ana, _) = await postgres.Api.CrearClienteAutenticado();
        var (intruso, _) = await postgres.Api.CrearClienteAutenticado();
        var cuentaAna = await CrearCuenta(ana);
        var metaAna = await CrearMeta(ana, cuentaAna.Id, 500m);

        var listado = await intruso.GetFromJsonAsync<List<MetaDto>>("/api/metas");
        var ver = await intruso.GetAsync($"/api/metas/{metaAna.Id}");
        var editar = await intruso.PutAsJsonAsync($"/api/metas/{metaAna.Id}",
            new SolicitudActualizarMeta("Hackeada", 1m, Hoy.AddDays(1)));
        var eliminar = await intruso.DeleteAsync($"/api/metas/{metaAna.Id}");

        Assert.Empty(listado!);
        Assert.Equal(HttpStatusCode.NotFound, ver.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, editar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, eliminar.StatusCode);
        Assert.Equal(metaAna.Nombre, (await Obtener(ana, metaAna.Id)).Nombre);
    }

    // ---------- Actualizar y eliminar ----------

    [Fact]
    public async Task Actualizar_cambia_nombre_monto_y_fecha_y_recalcula_el_progreso()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 300m);
        var meta = await CrearMeta(cliente, cuenta.Id, 1000m);

        var respuesta = await cliente.PutAsJsonAsync($"/api/metas/{meta.Id}",
            new SolicitudActualizarMeta("Más modesta", 600m, Hoy.AddDays(15)));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var actualizada = await respuesta.Content.ReadFromJsonAsync<MetaDto>();
        Assert.Equal("Más modesta", actualizada!.Nombre);
        Assert.Equal(50m, actualizada.Porcentaje);
        Assert.Equal(15, actualizada.DiasRestantes);
    }

    [Fact]
    public async Task Actualizar_a_una_fecha_pasada_devuelve_400()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente);
        var meta = await CrearMeta(cliente, cuenta.Id, 1000m);

        var respuesta = await cliente.PutAsJsonAsync($"/api/metas/{meta.Id}",
            new SolicitudActualizarMeta(meta.Nombre, 1000m, Hoy.AddDays(-3)));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Eliminar_una_meta_no_afecta_la_cuenta()
    {
        var (cliente, _) = await postgres.Api.CrearClienteAutenticado();
        var cuenta = await CrearCuenta(cliente, saldo: 300m);
        var meta = await CrearMeta(cliente, cuenta.Id, 1000m);

        var respuesta = await cliente.DeleteAsync($"/api/metas/{meta.Id}");

        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync($"/api/metas/{meta.Id}")).StatusCode);
        Assert.Equal(300m, (await cliente.GetFromJsonAsync<CuentaDto>($"/api/cuentas/{cuenta.Id}"))!.SaldoActual);
    }

    // ---------- Utilidades ----------

    private static async Task<CuentaDto> CrearCuenta(HttpClient cliente, string nombre = "Ahorro", decimal saldo = 100m)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/cuentas", new SolicitudCrearCuenta(nombre, "BOB", saldo));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CuentaDto>())!;
    }

    private static async Task<MetaDto> CrearMeta(HttpClient cliente, Guid cuentaId, decimal objetivo,
        string nombre = "Meta", int dias = 30)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/metas",
            new SolicitudCrearMeta(cuentaId, nombre, objetivo, Hoy.AddDays(dias)));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<MetaDto>())!;
    }

    private static async Task<MetaDto> Obtener(HttpClient cliente, Guid metaId) =>
        (await cliente.GetFromJsonAsync<MetaDto>($"/api/metas/{metaId}"))!;

    private static async Task Mover(HttpClient cliente, Guid cuentaId, TipoMovimiento tipo, decimal monto) =>
        (await cliente.PostAsJsonAsync($"/api/cuentas/{cuentaId}/movimientos",
            new SolicitudMovimiento(tipo, monto, null, null))).EnsureSuccessStatusCode();
}
