using System.Security.Claims;
using System.Text;
using AhorroPersonal.Api.Dominio;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AhorroPersonal.Api.Funcionalidades.Autenticacion;

public class GeneradorToken(IOptions<OpcionesJwt> opciones, TimeProvider reloj)
{
    private readonly OpcionesJwt _jwt = opciones.Value;

    public (string Token, DateTimeOffset ExpiraEn) Generar(Usuario usuario)
    {
        var ahora = reloj.GetUtcNow();
        var expiraEn = ahora.AddMinutes(_jwt.MinutosDeExpiracion);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _jwt.Emisor,
            Audience = _jwt.Audiencia,
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = expiraEn.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, usuario.Email),
                new Claim(JwtRegisteredClaimNames.Name, usuario.Nombre),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            SigningCredentials = new SigningCredentials(
                CrearClave(_jwt.Clave), SecurityAlgorithms.HmacSha256),
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expiraEn);
    }

    public static SymmetricSecurityKey CrearClave(string clave) => new(Encoding.UTF8.GetBytes(clave));
}
