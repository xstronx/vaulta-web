using AhorroPersonal.Api.Funcionalidades.Resumen;

namespace AhorroPersonal.Api.Tests.Resumen;

/// <summary>Pruebas unitarias de los límites del mes: no necesitan base de datos.</summary>
public class PeriodoMensualTests
{
    [Fact]
    public void En_UTC_el_mes_va_de_medianoche_a_medianoche()
    {
        var p = PeriodoMensual.Crear(2026, 11, TimeZoneInfo.Utc);

        Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), p.Desde);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), p.Hasta);
    }

    [Fact]
    public void Diciembre_termina_en_enero_del_año_siguiente()
    {
        var p = PeriodoMensual.Crear(2026, 12, TimeZoneInfo.Utc);

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), p.Hasta);
    }

    [Fact]
    public void En_La_Paz_el_mes_empieza_a_las_4_UTC()
    {
        Assert.True(PeriodoMensual.IntentarObtenerZona("America/La_Paz", out var laPaz));

        var p = PeriodoMensual.Crear(2026, 12, laPaz);

        Assert.Equal(new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero), p.Desde);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 4, 0, 0, TimeSpan.Zero), p.Hasta);
    }

    [Fact]
    public void Los_meses_que_empiezan_en_una_hora_inexistente_no_fallan()
    {
        // Algunas zonas adelantan el reloj a las 00:00 (por ejemplo Paraguay o Chile). Cuando eso cae
        // un día 1, la medianoche de ese día no existe. Se buscan todos esos casos en vez de adivinarlos.
        var casos = (
            from zona in TimeZoneInfo.GetSystemTimeZones()
            from anio in Enumerable.Range(2000, 31)
            from mes in Enumerable.Range(1, 12)
            where zona.IsInvalidTime(new DateTime(anio, mes, 1))
            select (zona, anio, mes)).ToList();

        Assert.NotEmpty(casos);
        foreach (var (zona, anio, mes) in casos)
        {
            var p = PeriodoMensual.Crear(anio, mes, zona);
            Assert.True(p.Hasta > p.Desde, $"{zona.Id} {anio}-{mes}");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("UTC")]
    public void Sin_zona_o_con_UTC_se_usa_UTC(string? id)
    {
        Assert.True(PeriodoMensual.IntentarObtenerZona(id, out var zona));
        Assert.Equal(TimeSpan.Zero, zona.BaseUtcOffset);
    }

    [Fact]
    public void Una_zona_inexistente_se_rechaza()
    {
        Assert.False(PeriodoMensual.IntentarObtenerZona("Marte/Olympus_Mons", out _));
    }

    [Fact]
    public void El_mes_actual_depende_de_la_zona()
    {
        Assert.True(PeriodoMensual.IntentarObtenerZona("America/La_Paz", out var laPaz));
        var ahora = new DateTimeOffset(2026, 12, 1, 2, 0, 0, TimeSpan.Zero); // 30-nov 22:00 en La Paz

        Assert.Equal((2026, 12), PeriodoMensual.MesActual(ahora, TimeZoneInfo.Utc));
        Assert.Equal((2026, 11), PeriodoMensual.MesActual(ahora, laPaz));
    }
}
