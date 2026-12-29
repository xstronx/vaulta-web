using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using AhorroPersonal.Api.Funcionalidades.Autenticacion;
using AhorroPersonal.Api.Tests.Infraestructura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AhorroPersonal.Api.Tests.Autenticacion;

[Collection(ColeccionPostgres.Nombre)]
public class AutenticacionTests(PostgresFixture postgres)
{
    private const string PasswordValida = "Ahorro2026!";
    private readonly HttpClient _cliente = postgres.Api.CreateClient();

    // ---------- Registro ----------

    [Fact]
    public async Task Registro_valido_devuelve_201_con_token_y_email_normalizado()
    {
        var email = EmailUnico();

        var respuesta = await _cliente.PostAsJsonAsync("/api/auth/registro",
            new SolicitudRegistro("  Ana Pérez ", $"  {email.ToUpperInvariant()} ", PasswordValida));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaAutenticacion>();
        Assert.NotNull(cuerpo);
        Assert.False(string.IsNullOrWhiteSpace(cuerpo.Token));
        Assert.Equal(email, cuerpo.Usuario.Email);
        Assert.Equal("Ana Pérez", cuerpo.Usuario.Nombre);
        Assert.True(cuerpo.ExpiraEn > DateTimeOffset.UtcNow.AddMinutes(55));
    }

    [Fact]
    public async Task La_contraseña_no_se_guarda_en_texto_plano()
    {
        var email = EmailUnico();
        await Registrar(email);

        await using var db = postgres.CrearContexto();
        var usuario = await db.Usuarios.SingleAsync(u => u.Email == email);
        Assert.NotEqual(PasswordValida, usuario.PasswordHash);
        Assert.DoesNotContain(PasswordValida, usuario.PasswordHash);
    }

    [Fact]
    public async Task Registro_con_email_ya_usado_devuelve_409_aunque_cambien_las_mayusculas()
    {
        var email = EmailUnico();
        await Registrar(email);

        var respuesta = await _cliente.PostAsJsonAsync("/api/auth/registro",
            new SolicitudRegistro("Otra persona", email.ToUpperInvariant(), PasswordValida));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("Ana", "no-es-un-email", PasswordValida)]
    [InlineData("Ana", "ana@correo.com", "corta")]
    [InlineData("", "ana@correo.com", PasswordValida)]
    public async Task Registro_con_datos_invalidos_devuelve_400(string nombre, string email, string password)
    {
        var respuesta = await _cliente.PostAsJsonAsync("/api/auth/registro",
            new SolicitudRegistro(nombre, email, password));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- Login ----------

    [Fact]
    public async Task Login_correcto_devuelve_200_con_token()
    {
        var email = EmailUnico();
        await Registrar(email);

        var respuesta = await _cliente.PostAsJsonAsync("/api/auth/login",
            new SolicitudLogin(email.ToUpperInvariant(), PasswordValida));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaAutenticacion>();
        Assert.Equal(email, cuerpo!.Usuario.Email);
    }

    [Fact]
    public async Task Login_con_contraseña_incorrecta_devuelve_401()
    {
        var email = EmailUnico();
        await Registrar(email);

        var respuesta = await _cliente.PostAsJsonAsync("/api/auth/login",
            new SolicitudLogin(email, "otra-contraseña"));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Login_con_email_inexistente_devuelve_401_con_el_mismo_mensaje()
    {
        var email = EmailUnico();
        await Registrar(email);

        var malaPassword = await _cliente.PostAsJsonAsync("/api/auth/login", new SolicitudLogin(email, "otra-contraseña"));
        var emailInexistente = await _cliente.PostAsJsonAsync("/api/auth/login", new SolicitudLogin(EmailUnico(), PasswordValida));

        Assert.Equal(HttpStatusCode.Unauthorized, emailInexistente.StatusCode);
        // No se revela si el email existe: mismo código y mismo mensaje.
        var errorPassword = await malaPassword.Content.ReadFromJsonAsync<ProblemDetails>();
        var errorEmail = await emailInexistente.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(errorPassword!.Title, errorEmail!.Title);
    }

    // ---------- Endpoints protegidos ----------

    [Fact]
    public async Task Endpoint_protegido_sin_token_devuelve_401()
    {
        var respuesta = await _cliente.GetAsync("/api/auth/yo");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Endpoint_protegido_con_token_devuelve_los_datos_del_usuario_del_token()
    {
        var ana = await Registrar(EmailUnico());
        var luis = await Registrar(EmailUnico());

        var respuestaAna = await GetConToken("/api/auth/yo", ana.Token);
        var respuestaLuis = await GetConToken("/api/auth/yo", luis.Token);

        Assert.Equal(ana.Usuario, await respuestaAna.Content.ReadFromJsonAsync<UsuarioDto>());
        Assert.Equal(luis.Usuario, await respuestaLuis.Content.ReadFromJsonAsync<UsuarioDto>());
    }

    [Fact]
    public async Task Token_firmado_con_otra_clave_devuelve_401()
    {
        var ana = await Registrar(EmailUnico());
        var falso = CrearToken(ana.Usuario.Id, "otra-clave-que-no-es-la-de-la-api-0123456789", DateTime.UtcNow.AddMinutes(30));

        var respuesta = await GetConToken("/api/auth/yo", falso);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Token_vencido_devuelve_401()
    {
        var ana = await Registrar(EmailUnico());
        var vencido = CrearToken(ana.Usuario.Id, ApiFactory.ClaveJwtDePrueba, DateTime.UtcNow.AddMinutes(-5));

        var respuesta = await GetConToken("/api/auth/yo", vencido);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Health_no_requiere_token()
    {
        var respuesta = await _cliente.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    // ---------- Límite de intentos ----------

    [Fact]
    public async Task Demasiados_intentos_de_login_devuelven_429()
    {
        await using var apiConLimite = postgres.Api.WithWebHostBuilder(b =>
            b.UseSetting("Autenticacion:IntentosPorMinuto", "3"));
        var cliente = apiConLimite.CreateClient();
        var solicitud = new SolicitudLogin(EmailUnico(), PasswordValida);

        for (var i = 0; i < 3; i++)
        {
            var permitido = await cliente.PostAsJsonAsync("/api/auth/login", solicitud);
            Assert.Equal(HttpStatusCode.Unauthorized, permitido.StatusCode);
        }

        var bloqueado = await cliente.PostAsJsonAsync("/api/auth/login", solicitud);
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueado.StatusCode);
    }

    // ---------- Utilidades ----------

    private static string EmailUnico() => $"prueba-{Guid.NewGuid():N}@correo.com";

    private async Task<RespuestaAutenticacion> Registrar(string email)
    {
        var respuesta = await _cliente.PostAsJsonAsync("/api/auth/registro",
            new SolicitudRegistro("Usuario de prueba", email, PasswordValida));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<RespuestaAutenticacion>())!;
    }

    private Task<HttpResponseMessage> GetConToken(string url, string token)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Get, url);
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _cliente.SendAsync(solicitud);
    }

    private static string CrearToken(Guid usuarioId, string clave, DateTime expira) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = ApiFactory.Emisor,
            Audience = ApiFactory.Audiencia,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, usuarioId.ToString())]),
            IssuedAt = expira.AddMinutes(-60),
            NotBefore = expira.AddMinutes(-60),
            Expires = expira,
            SigningCredentials = new SigningCredentials(GeneradorToken.CrearClave(clave), SecurityAlgorithms.HmacSha256),
        });
}
