using System.ComponentModel.DataAnnotations;
using AhorroPersonal.Api.Comun;
using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Funcionalidades.Metas;

public record SolicitudCrearMeta(
    [Required(ErrorMessage = "La cuenta es obligatoria.")]
    Guid? CuentaId,

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre admite hasta 100 caracteres.")]
    string Nombre,

    [Monto(Positivo = true)]
    decimal MontoObjetivo,

    [Required(ErrorMessage = "La fecha límite es obligatoria.")]
    DateOnly? FechaLimite);

/// <summary>La cuenta vinculada no se cambia: para otra cuenta, se crea otra meta.</summary>
public record SolicitudActualizarMeta(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre admite hasta 100 caracteres.")]
    string Nombre,

    [Monto(Positivo = true)]
    decimal MontoObjetivo,

    [Required(ErrorMessage = "La fecha límite es obligatoria.")]
    DateOnly? FechaLimite);

public record MetaDto(
    Guid Id,
    string Nombre,
    Guid CuentaId,
    string CuentaNombre,
    string Moneda,
    decimal MontoObjetivo,
    DateOnly FechaLimite,
    decimal MontoAcumulado,
    decimal MontoFaltante,
    decimal Porcentaje,
    int DiasRestantes,
    EstadoMeta Estado,
    DateTimeOffset FechaCreacion);
