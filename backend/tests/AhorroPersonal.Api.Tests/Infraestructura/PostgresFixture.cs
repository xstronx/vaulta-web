using AhorroPersonal.Api.Data;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace AhorroPersonal.Api.Tests.Infraestructura;

/// <summary>
/// Levanta un PostgreSQL real en Docker (la misma versión que docker-compose.yml),
/// aplica las migraciones una vez y lo comparte entre las pruebas de la colección.
/// También expone la API en memoria conectada a esa base.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder("postgres:18-alpine").Build();

    public string ConnectionString => _contenedor.GetConnectionString();

    public ApiFactory Api { get; private set; } = null!;

    public AppDbContext CrearContexto()
    {
        var opciones = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AppDbContext(opciones);
    }

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        await using (var db = CrearContexto())
        {
            await db.Database.MigrateAsync();
        }
        Api = new ApiFactory(ConnectionString);
    }

    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await _contenedor.DisposeAsync();
    }
}

[CollectionDefinition(Nombre)]
public sealed class ColeccionPostgres : ICollectionFixture<PostgresFixture>
{
    public const string Nombre = "PostgreSQL";
}
