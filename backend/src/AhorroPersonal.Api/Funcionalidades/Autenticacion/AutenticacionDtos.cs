using System.ComponentModel.DataAnnotations;

namespace AhorroPersonal.Api.Funcionalidades.Autenticacion;

public record SolicitudRegistro(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre admite hasta 100 caracteres.")]
    string Nombre,

    [Required(ErrorMessage = "El email es obligatorio.")]
    [EmailAddress(ErrorMessage = "El email no es válido.")]
    [StringLength(254)]
    string Email,

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "La contraseña debe tener entre 8 y 128 caracteres.")]
    string Password);

public record SolicitudLogin(
    [Required(ErrorMessage = "El email es obligatorio.")]
    string Email,

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    string Password);

public record UsuarioDto(Guid Id, string Nombre, string Email);

public record RespuestaAutenticacion(string Token, DateTimeOffset ExpiraEn, UsuarioDto Usuario);
