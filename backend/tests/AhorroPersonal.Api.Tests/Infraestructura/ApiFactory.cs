using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AhorroPersonal.Api.Tests.Infraestructura;

/// <summary>La API completa en memoria, conectada al PostgreSQL de Testcontainers.</summary>
public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public const string ClaveJwtDePrueba = "clave-de-prueba-solo-para-tests-0123456789abcdef";
    public const string Emisor = "AhorroPersonal.Api";
    public const string Audiencia = "AhorroPersonal.Web";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Jwt:Clave", ClaveJwtDePrueba);
        builder.UseSetting("BaseDeDatos:AplicarMigracionesAlIniciar", "false");
        // Las pruebas hacen muchos logins seguidos: el límite real se prueba aparte.
        builder.UseSetting("Autenticacion:IntentosPorMinuto", "10000");
    }
}
