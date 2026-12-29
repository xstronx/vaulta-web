using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AhorroPersonal.Api.Comun;

public static class ClaimsPrincipalExtensiones
{
    /// <summary>
    /// Id del usuario autenticado, tomado del claim "sub" del token.
    /// Toda consulta de datos del usuario debe filtrar por este valor.
    /// </summary>
    public static Guid ObtenerUsuarioId(this ClaimsPrincipal usuario)
    {
        var sub = usuario.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(sub, out var id)
            ? id
            : throw new InvalidOperationException("El token no contiene un 'sub' válido.");
    }
}
