using System.ComponentModel.DataAnnotations;
using System.Text;

namespace AhorroPersonal.Api.Funcionalidades.Autenticacion;

/// <summary>Sección "Jwt" de la configuración.</summary>
public class OpcionesJwt
{
    public const string Seccion = "Jwt";

    /// <summary>Clave secreta para firmar (HMAC-SHA256). Nunca en appsettings: va en .env o user-secrets.</summary>
    [Required(ErrorMessage = "Falta Jwt:Clave. En local usa 'dotnet user-secrets'; en Docker, JWT_CLAVE en .env.")]
    public string Clave { get; set; } = "";

    [Required]
    public string Emisor { get; set; } = "";

    [Required]
    public string Audiencia { get; set; } = "";

    /// <summary>Duración del token (decisión 2.8: 60 minutos, sin refresh token).</summary>
    [Range(1, 1440)]
    public int MinutosDeExpiracion { get; set; } = 60;

    public bool ClaveEsSuficientementeLarga() => Encoding.UTF8.GetByteCount(Clave) >= 32;
}
