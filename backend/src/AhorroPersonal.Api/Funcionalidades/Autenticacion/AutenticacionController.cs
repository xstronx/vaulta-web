using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Data;
using AhorroPersonal.Api.Dominio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AhorroPersonal.Api.Funcionalidades.Autenticacion;

[ApiController]
[Route("api/auth")]
public class AutenticacionController(
    AppDbContext db,
    IPasswordHasher<Usuario> hasher,
    GeneradorToken generadorToken) : ControllerBase
{
    private const string MensajeCredencialesInvalidas = "Email o contraseña incorrectos.";

    /// <summary>Hash de una contraseña cualquiera, para que el login tarde lo mismo exista o no el email.</summary>
    private static readonly string HashFicticio =
        new PasswordHasher<Usuario>().HashPassword(null!, "contraseña-ficticia-para-igualar-tiempos");

    [HttpPost("registro")]
    [AllowAnonymous]
    [EnableRateLimiting(PoliticasLimite.Autenticacion)]
    [ProducesResponseType<RespuestaAutenticacion>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Registrar(SolicitudRegistro solicitud, CancellationToken ct)
    {
        var email = NormalizarEmail(solicitud.Email);

        if (await db.Usuarios.AnyAsync(u => u.Email == email, ct))
            return EmailYaRegistrado();

        var usuario = new Usuario
        {
            Nombre = solicitud.Nombre.Trim(),
            Email = email,
            PasswordHash = "",
        };
        usuario.PasswordHash = hasher.HashPassword(usuario, solicitud.Password);
        db.Usuarios.Add(usuario);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Dos registros simultáneos con el mismo email: el índice único decide.
            return EmailYaRegistrado();
        }

        return StatusCode(StatusCodes.Status201Created, CrearRespuesta(usuario));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(PoliticasLimite.Autenticacion)]
    [ProducesResponseType<RespuestaAutenticacion>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(SolicitudLogin solicitud, CancellationToken ct)
    {
        var email = NormalizarEmail(solicitud.Email);
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == email, ct);

        if (usuario is null)
        {
            hasher.VerifyHashedPassword(null!, HashFicticio, solicitud.Password);
            return CredencialesInvalidas();
        }

        var resultado = hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, solicitud.Password);
        if (resultado == PasswordVerificationResult.Failed)
            return CredencialesInvalidas();

        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.PasswordHash = hasher.HashPassword(usuario, solicitud.Password);
            await db.SaveChangesAsync(ct);
        }

        return Ok(CrearRespuesta(usuario));
    }

    /// <summary>Datos del usuario autenticado. Sirve para comprobar que el token es válido.</summary>
    [HttpGet("yo")]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Yo(CancellationToken ct)
    {
        var usuarioId = User.ObtenerUsuarioId();
        var usuario = await db.Usuarios
            .Where(u => u.Id == usuarioId)
            .Select(u => new UsuarioDto(u.Id, u.Nombre, u.Email))
            .SingleOrDefaultAsync(ct);

        // El token es válido pero el usuario ya no existe.
        return usuario is null ? Unauthorized() : Ok(usuario);
    }

    private RespuestaAutenticacion CrearRespuesta(Usuario usuario)
    {
        var (token, expiraEn) = generadorToken.Generar(usuario);
        return new RespuestaAutenticacion(token, expiraEn, new UsuarioDto(usuario.Id, usuario.Nombre, usuario.Email));
    }

    private static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();

    private ObjectResult EmailYaRegistrado() =>
        Problem(statusCode: StatusCodes.Status409Conflict, title: "Ya existe una cuenta con ese email.");

    private ObjectResult CredencialesInvalidas() =>
        Problem(statusCode: StatusCodes.Status401Unauthorized, title: MensajeCredencialesInvalidas);
}
