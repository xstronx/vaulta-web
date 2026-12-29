using System.Threading.RateLimiting;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using AhorroPersonal.Api.Funcionalidades.Autenticacion;
using AhorroPersonal.Api.Funcionalidades.Movimientos;
using AhorroPersonal.Api.Funcionalidades.PagosRecurrentes;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// ---- Base de datos ----
// La cadena se lee al crear el contexto (no al arrancar) para que las pruebas puedan reemplazarla.
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")
        ?? throw new InvalidOperationException(
            "Falta la cadena de conexión 'ConnectionStrings:Default'. " +
            "En local configúrala con 'dotnet user-secrets'; en Docker llega desde el archivo .env.");
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
});

// ---- Salud ----
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("postgresql");

// ---- Autenticación JWT (Fase 3) ----
builder.Services.AddOptions<OpcionesJwt>()
    .Bind(builder.Configuration.GetSection(OpcionesJwt.Seccion))
    .ValidateDataAnnotations()
    .Validate(o => o.ClaveEsSuficientementeLarga(), "Jwt:Clave debe tener al menos 32 bytes.")
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<GeneradorToken>();
builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<OpcionesJwt>>((options, jwt) =>
    {
        // Los claims se leen con sus nombres originales ("sub", "email"), sin traducirlos.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Value.Emisor,
            ValidateAudience = true,
            ValidAudience = jwt.Value.Audiencia,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = GeneradorToken.CrearClave(jwt.Value.Clave),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });

// Todo endpoint exige token salvo que diga [AllowAnonymous] explícitamente.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// ---- Límite de intentos en registro y login ----
builder.Services.AddRateLimiter(_ => { });
builder.Services.AddOptions<RateLimiterOptions>()
    .Configure<IConfiguration>((options, config) =>
    {
        var intentosPorMinuto = config.GetValue("Autenticacion:IntentosPorMinuto", 10);
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(PoliticasLimite.Autenticacion, http =>
            RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = intentosPorMinuto,
                    Window = TimeSpan.FromMinutes(1),
                }));
    });

// ---- CORS (frontend Angular) ----
const string PoliticaCors = "Frontend";
var origenesPermitidos = builder.Configuration.GetSection("Cors:OrigenesPermitidos").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy(PoliticaCors, policy => policy
        .WithOrigins(origenesPermitidos)
        .AllowAnyHeader()
        .AllowAnyMethod()));

// ---- Servicios de negocio ----
builder.Services.AddScoped<ServicioMovimientos>();
builder.Services.AddScoped<ServicioPagosRecurrentes>();

builder.Services.AddProblemDetails();
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// ---- Migraciones al iniciar (solo si está habilitado por configuración) ----
if (app.Configuration.GetValue<bool>("BaseDeDatos:AplicarMigracionesAlIniciar"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseCors(PoliticaCors);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

app.Run();

// Necesario para las pruebas de integración (WebApplicationFactory).
public partial class Program;
