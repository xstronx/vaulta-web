using System.ComponentModel.DataAnnotations;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Funcionalidades.PagosRecurrentes;

public record SolicitudPagoRecurrente(
    [Required(ErrorMessage = "La cuenta es obligatoria.")]
    Guid? CuentaId,
    [Required(ErrorMessage = "La categoría es obligatoria.")]
    Guid? CategoriaId,
    [Monto(Positivo = true)] decimal Monto,
    [Range(1, 31, ErrorMessage = "El día de vencimiento debe estar entre 1 y 31.")]
    int DiaVencimiento);

public record PagoRecurrenteDto(
    Guid Id,
    Guid CuentaId,
    string CuentaNombre,
    string Moneda,
    Guid CategoriaId,
    string CategoriaNombre,
    decimal Monto,
    int DiaVencimiento,
    bool Activa,
    DateTimeOffset FechaCreacion);

public record VencimientoPagoRecurrenteDto(
    Guid Id,
    Guid PagoRecurrenteId,
    Guid CuentaId,
    string CuentaNombre,
    string Moneda,
    Guid CategoriaId,
    string CategoriaNombre,
    decimal Monto,
    int Anio,
    int Mes,
    DateOnly FechaVencimiento,
    EstadoVencimientoPago Estado,
    DateTimeOffset? FechaPago,
    Guid? MovimientoId);

public record RespuestaConfirmarPagoRecurrente(
    VencimientoPagoRecurrenteDto Vencimiento,
    decimal SaldoActualCuenta);
