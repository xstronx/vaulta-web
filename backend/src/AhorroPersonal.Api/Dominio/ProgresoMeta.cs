using System.Text.Json.Serialization;

namespace AhorroPersonal.Api.Dominio;

[JsonConverter(typeof(JsonStringEnumConverter<EstadoMeta>))]
public enum EstadoMeta
{
    /// <summary>Aún no alcanza el objetivo y la fecha límite no pasó.</summary>
    EnCurso,

    /// <summary>El saldo de la cuenta alcanza o supera el objetivo.</summary>
    Cumplida,

    /// <summary>Pasó la fecha límite sin alcanzar el objetivo.</summary>
    Vencida,
}

/// <summary>
/// Progreso de una meta vinculada a una cuenta (decisión 2.6): el monto acumulado es el saldo actual
/// de la cuenta. Se calcula siempre al consultar, nunca se guarda, así que refleja cada depósito,
/// retiro, ingreso o pago al instante (y una meta cumplida vuelve a "en curso" si el saldo baja).
/// </summary>
public record ProgresoMeta(
    decimal MontoAcumulado,
    decimal MontoFaltante,
    decimal Porcentaje,
    int DiasRestantes,
    EstadoMeta Estado)
{
    /// <param name="hoy">Fecha de hoy (UTC). La fecha límite cuenta como día válido: vence al día siguiente.</param>
    public static ProgresoMeta Calcular(decimal montoObjetivo, decimal saldoCuenta, DateOnly fechaLimite, DateOnly hoy)
    {
        if (montoObjetivo <= 0)
            throw new ArgumentOutOfRangeException(nameof(montoObjetivo), "El monto objetivo debe ser mayor que 0.");

        var acumulado = Math.Max(0m, saldoCuenta);
        var faltante = Math.Max(0m, montoObjetivo - acumulado);
        // Para barras de progreso: tope en 100 aunque el saldo supere el objetivo.
        var porcentaje = Math.Min(100m, Math.Round(acumulado / montoObjetivo * 100m, 2, MidpointRounding.ToZero));
        var diasRestantes = fechaLimite.DayNumber - hoy.DayNumber;

        var estado = faltante == 0m ? EstadoMeta.Cumplida
            : diasRestantes < 0 ? EstadoMeta.Vencida
            : EstadoMeta.EnCurso;

        return new ProgresoMeta(acumulado, faltante, porcentaje, diasRestantes, estado);
    }
}
