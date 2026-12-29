namespace AhorroPersonal.Api.Funcionalidades.Resumen;

/// <summary>
/// Límites de un mes calendario en una zona horaria, expresados en UTC para consultar la base
/// (las fechas se guardan en UTC, decisión 2.7).
/// </summary>
public record PeriodoMensual(int Anio, int Mes, TimeZoneInfo Zona, DateTimeOffset Desde, DateTimeOffset Hasta)
{
    public static PeriodoMensual Crear(int anio, int mes, TimeZoneInfo zona)
    {
        var inicioLocal = new DateTime(anio, mes, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var finLocal = inicioLocal.AddMonths(1);
        return new PeriodoMensual(anio, mes, zona, AUtc(inicioLocal, zona), AUtc(finLocal, zona));
    }

    /// <summary>Mes actual en la zona dada.</summary>
    public static (int Anio, int Mes) MesActual(DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var local = TimeZoneInfo.ConvertTime(ahora, zona);
        return (local.Year, local.Month);
    }

    /// <summary>Acepta identificadores IANA ("America/La_Paz") y también "UTC".</summary>
    public static bool IntentarObtenerZona(string? id, out TimeZoneInfo zona)
    {
        zona = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(id)) return true;
        return TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out zona!);
    }

    private static DateTimeOffset AUtc(DateTime local, TimeZoneInfo zona)
    {
        // En zonas que adelantan el reloj a medianoche (por ejemplo America/Santiago), las 00:00
        // no existen ese día: el mes empieza en el primer minuto válido.
        while (zona.IsInvalidTime(local))
            local = local.AddMinutes(1);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zona), TimeSpan.Zero);
    }
}
