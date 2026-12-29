namespace AhorroPersonal.Api.Dominio;

/// <summary>
/// PostgreSQL guarda timestamptz con precisión de microsegundos; .NET usa ticks de 100 ns.
/// Truncar al crear evita que una fecha devuelta al crear difiera de la misma fecha leída después.
/// </summary>
public static class FechaUtc
{
    public static DateTimeOffset Ahora() => Truncar(DateTimeOffset.UtcNow);

    public static DateTimeOffset Truncar(DateTimeOffset fecha)
    {
        var utc = fecha.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
