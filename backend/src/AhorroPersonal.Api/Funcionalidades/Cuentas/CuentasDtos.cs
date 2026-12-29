using System.ComponentModel.DataAnnotations;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Funcionalidades.Cuentas;

public record SolicitudCrearCuenta(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre admite hasta 100 caracteres.")]
    string Nombre,

    [Required(ErrorMessage = "La moneda es obligatoria.")]
    [MonedaIso]
    string Moneda,

    [Monto]
    decimal SaldoInicial);

/// <summary>
/// Solo se puede cambiar el nombre. La moneda y el saldo inicial quedan fijos al crear la cuenta,
/// porque cambiarlos dejaría inconsistentes el saldo actual y el historial de movimientos.
/// </summary>
public record SolicitudActualizarCuenta(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre admite hasta 100 caracteres.")]
    string Nombre);

public record CuentaDto(
    Guid Id,
    string Nombre,
    string Moneda,
    decimal SaldoInicial,
    decimal SaldoActual,
    bool Archivada,
    DateTimeOffset FechaCreacion)
{
    public static CuentaDto Desde(Cuenta c) =>
        new(c.Id, c.Nombre, c.Moneda, c.SaldoInicial, c.SaldoActual, c.Archivada, c.FechaCreacion);
}
