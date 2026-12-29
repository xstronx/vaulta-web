using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Data.Configuraciones;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AhorroPersonal.Api.Tests.Datos;

/// <summary>
/// Verifica que las reglas del modelo de datos las aplique PostgreSQL,
/// aunque la API tenga un error en sus validaciones.
/// </summary>
[Collection(ColeccionPostgres.Nombre)]
public class ModeloDeDatosTests(PostgresFixture postgres)
{
    private const string ViolacionCheck = "23514";
    private const string ViolacionUnica = "23505";

    // ---------- Categorías predefinidas ----------

    [Fact]
    public async Task Las_categorias_predefinidas_se_cargan_con_la_migracion()
    {
        await using var db = postgres.CrearContexto();

        var predefinidas = await db.Categorias.Where(c => c.UsuarioId == null).ToListAsync();

        Assert.Equal(CategoriasPredefinidas.Todas.Length, predefinidas.Count);
        Assert.Contains(predefinidas, c => c.Nombre == "Luz" && c.Tipo == TipoCategoria.Pago);
        Assert.Contains(predefinidas, c => c.Nombre == "Sueldo" && c.Tipo == TipoCategoria.Ingreso);
    }

    [Fact]
    public async Task No_se_puede_duplicar_una_categoria_predefinida()
    {
        await using var db = postgres.CrearContexto();
        db.Categorias.Add(new Categoria { Nombre = "Luz", Tipo = TipoCategoria.Pago, UsuarioId = null });

        await AssertViolacion(db, ViolacionUnica, "ix_categorias_usuario_id_tipo_nombre");
    }

    [Fact]
    public async Task Un_usuario_puede_crear_una_categoria_con_el_nombre_de_una_predefinida()
    {
        await using var db = postgres.CrearContexto();
        var usuario = await CrearUsuario(db);
        db.Categorias.Add(new Categoria { Nombre = "Luz", Tipo = TipoCategoria.Pago, UsuarioId = usuario.Id });

        await db.SaveChangesAsync();
    }

    // ---------- Usuarios ----------

    [Fact]
    public async Task No_se_puede_repetir_el_email()
    {
        await using var db = postgres.CrearContexto();
        var usuario = await CrearUsuario(db);
        db.Usuarios.Add(new Usuario { Nombre = "Otro", Email = usuario.Email, PasswordHash = "x" });

        await AssertViolacion(db, ViolacionUnica, "ix_usuarios_email");
    }

    [Fact]
    public async Task El_email_debe_estar_en_minusculas()
    {
        await using var db = postgres.CrearContexto();
        db.Usuarios.Add(new Usuario { Nombre = "Ana", Email = $"Ana{Guid.NewGuid():N}@Correo.com", PasswordHash = "x" });

        await AssertViolacion(db, ViolacionCheck, "ck_usuarios_email_minusculas");
    }

    // ---------- Cuentas ----------

    [Fact]
    public async Task El_saldo_actual_no_puede_ser_negativo()
    {
        await using var db = postgres.CrearContexto();
        var usuario = await CrearUsuario(db);
        db.Cuentas.Add(new Cuenta { UsuarioId = usuario.Id, Nombre = "Ahorro", Moneda = "USD", SaldoActual = -0.01m });

        await AssertViolacion(db, ViolacionCheck, "ck_cuentas_saldo_actual_no_negativo");
    }

    [Theory]
    [InlineData("usd")]
    [InlineData("US1")]
    public async Task La_moneda_debe_ser_un_codigo_ISO_en_mayusculas(string moneda)
    {
        await using var db = postgres.CrearContexto();
        var usuario = await CrearUsuario(db);
        db.Cuentas.Add(new Cuenta { UsuarioId = usuario.Id, Nombre = "Ahorro", Moneda = moneda });

        await AssertViolacion(db, ViolacionCheck, "ck_cuentas_moneda_iso");
    }

    [Fact]
    public async Task Los_montos_se_guardan_sin_errores_de_redondeo()
    {
        Guid cuentaId;
        await using (var db = postgres.CrearContexto())
        {
            var cuenta = await CrearCuenta(db);
            cuenta.SaldoActual = 0.10m + 0.20m;
            await db.SaveChangesAsync();
            cuentaId = cuenta.Id;
        }

        await using var lectura = postgres.CrearContexto();
        var guardada = await lectura.Cuentas.SingleAsync(c => c.Id == cuentaId);
        Assert.Equal(0.30m, guardada.SaldoActual);
    }

    [Fact]
    public async Task Dos_actualizaciones_simultaneas_de_una_cuenta_generan_conflicto()
    {
        Guid cuentaId;
        await using (var db = postgres.CrearContexto())
        {
            cuentaId = (await CrearCuenta(db, saldo: 100m)).Id;
        }

        await using var primera = postgres.CrearContexto();
        await using var segunda = postgres.CrearContexto();
        var cuentaA = await primera.Cuentas.SingleAsync(c => c.Id == cuentaId);
        var cuentaB = await segunda.Cuentas.SingleAsync(c => c.Id == cuentaId);

        cuentaA.SaldoActual -= 80m;
        await primera.SaveChangesAsync();

        cuentaB.SaldoActual -= 80m;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => segunda.SaveChangesAsync());
    }

    // ---------- Movimientos ----------

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task El_monto_de_un_movimiento_debe_ser_positivo(decimal monto)
    {
        await using var db = postgres.CrearContexto();
        var cuenta = await CrearCuenta(db);
        db.Movimientos.Add(new Movimiento
        {
            CuentaId = cuenta.Id, Tipo = TipoMovimiento.Deposito, Monto = monto, Fecha = DateTimeOffset.UtcNow,
        });

        await AssertViolacion(db, ViolacionCheck, "ck_movimientos_monto_positivo");
    }

    [Fact]
    public async Task Un_pago_sin_categoria_se_rechaza()
    {
        await using var db = postgres.CrearContexto();
        var cuenta = await CrearCuenta(db);
        db.Movimientos.Add(new Movimiento
        {
            CuentaId = cuenta.Id, Tipo = TipoMovimiento.Pago, Monto = 10m, Fecha = DateTimeOffset.UtcNow,
        });

        await AssertViolacion(db, ViolacionCheck, "ck_movimientos_categoria_segun_tipo");
    }

    [Fact]
    public async Task Un_deposito_con_categoria_se_rechaza()
    {
        await using var db = postgres.CrearContexto();
        var cuenta = await CrearCuenta(db);
        db.Movimientos.Add(new Movimiento
        {
            CuentaId = cuenta.Id, Tipo = TipoMovimiento.Deposito, Monto = 10m, Fecha = DateTimeOffset.UtcNow,
            CategoriaId = CategoriasPredefinidas.Todas[0].Id,
        });

        await AssertViolacion(db, ViolacionCheck, "ck_movimientos_categoria_segun_tipo");
    }

    [Fact]
    public async Task Un_pago_de_servicio_con_categoria_se_guarda()
    {
        await using var db = postgres.CrearContexto();
        var cuenta = await CrearCuenta(db, saldo: 500m);
        var luz = CategoriasPredefinidas.Todas.Single(c => c.Nombre == "Luz");
        db.Movimientos.Add(new Movimiento
        {
            CuentaId = cuenta.Id, Tipo = TipoMovimiento.Pago, Monto = 85.50m, Fecha = DateTimeOffset.UtcNow,
            CategoriaId = luz.Id, Contraparte = "Empresa eléctrica", Referencia = "F-0001",
        });

        await db.SaveChangesAsync();
    }

    // ---------- Metas ----------

    [Fact]
    public async Task El_monto_objetivo_de_una_meta_debe_ser_positivo()
    {
        await using var db = postgres.CrearContexto();
        var cuenta = await CrearCuenta(db);
        db.Metas.Add(new Meta
        {
            UsuarioId = cuenta.UsuarioId, CuentaId = cuenta.Id, Nombre = "Viaje",
            MontoObjetivo = 0m, FechaLimite = new DateOnly(2027, 12, 31),
        });

        await AssertViolacion(db, ViolacionCheck, "ck_metas_monto_objetivo_positivo");
    }

    // ---------- Utilidades ----------

    private static async Task<Usuario> CrearUsuario(AppDbContext db)
    {
        var usuario = new Usuario
        {
            Nombre = "Usuario de prueba",
            Email = $"prueba-{Guid.NewGuid():N}@correo.com",
            PasswordHash = "hash-de-prueba",
        };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return usuario;
    }

    private static async Task<Cuenta> CrearCuenta(AppDbContext db, decimal saldo = 0m)
    {
        var usuario = await CrearUsuario(db);
        var cuenta = new Cuenta
        {
            UsuarioId = usuario.Id, Nombre = "Ahorro", Moneda = "USD", SaldoInicial = saldo, SaldoActual = saldo,
        };
        db.Cuentas.Add(cuenta);
        await db.SaveChangesAsync();
        return cuenta;
    }

    private static async Task AssertViolacion(AppDbContext db, string sqlState, string restriccion)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pg = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(sqlState, pg.SqlState);
        Assert.Equal(restriccion, pg.ConstraintName);
    }
}
