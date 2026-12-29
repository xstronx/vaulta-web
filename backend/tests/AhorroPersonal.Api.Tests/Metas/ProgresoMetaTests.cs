using AhorroPersonal.Api.Dominio;

namespace AhorroPersonal.Api.Tests.Metas;

/// <summary>Pruebas unitarias del cálculo de progreso: no necesitan base de datos.</summary>
public class ProgresoMetaTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 23);

    [Fact]
    public void A_mitad_de_camino_y_con_tiempo_esta_en_curso()
    {
        var p = ProgresoMeta.Calcular(1000m, 500m, Hoy.AddDays(30), Hoy);

        Assert.Equal(500m, p.MontoAcumulado);
        Assert.Equal(500m, p.MontoFaltante);
        Assert.Equal(50m, p.Porcentaje);
        Assert.Equal(30, p.DiasRestantes);
        Assert.Equal(EstadoMeta.EnCurso, p.Estado);
    }

    [Fact]
    public void Alcanzar_exactamente_el_objetivo_la_cumple()
    {
        var p = ProgresoMeta.Calcular(1000m, 1000m, Hoy.AddDays(30), Hoy);

        Assert.Equal(EstadoMeta.Cumplida, p.Estado);
        Assert.Equal(0m, p.MontoFaltante);
        Assert.Equal(100m, p.Porcentaje);
    }

    [Fact]
    public void Superar_el_objetivo_deja_el_porcentaje_en_100_y_el_acumulado_real()
    {
        var p = ProgresoMeta.Calcular(1000m, 1500m, Hoy.AddDays(30), Hoy);

        Assert.Equal(100m, p.Porcentaje);
        Assert.Equal(1500m, p.MontoAcumulado);
        Assert.Equal(0m, p.MontoFaltante);
    }

    [Fact]
    public void Una_meta_cumplida_sigue_cumplida_aunque_pase_la_fecha()
    {
        var p = ProgresoMeta.Calcular(1000m, 1200m, Hoy.AddDays(-10), Hoy);

        Assert.Equal(EstadoMeta.Cumplida, p.Estado);
    }

    [Fact]
    public void Pasada_la_fecha_sin_alcanzar_el_objetivo_esta_vencida()
    {
        var p = ProgresoMeta.Calcular(1000m, 999.99m, Hoy.AddDays(-1), Hoy);

        Assert.Equal(EstadoMeta.Vencida, p.Estado);
        Assert.Equal(-1, p.DiasRestantes);
    }

    [Fact]
    public void El_dia_de_la_fecha_limite_todavia_esta_en_curso()
    {
        var p = ProgresoMeta.Calcular(1000m, 10m, Hoy, Hoy);

        Assert.Equal(EstadoMeta.EnCurso, p.Estado);
        Assert.Equal(0, p.DiasRestantes);
    }

    [Fact]
    public void El_porcentaje_se_trunca_y_no_redondea_hacia_arriba()
    {
        // 999.99 / 1000 = 99.999 %: no debe mostrarse como 100 % si falta un centavo.
        var p = ProgresoMeta.Calcular(1000m, 999.99m, Hoy.AddDays(1), Hoy);

        Assert.Equal(99.99m, p.Porcentaje);
        Assert.Equal(0.01m, p.MontoFaltante);
        Assert.Equal(EstadoMeta.EnCurso, p.Estado);
    }

    [Fact]
    public void Un_saldo_en_cero_da_progreso_cero()
    {
        var p = ProgresoMeta.Calcular(1000m, 0m, Hoy.AddDays(1), Hoy);

        Assert.Equal(0m, p.Porcentaje);
        Assert.Equal(1000m, p.MontoFaltante);
    }

    [Fact]
    public void Un_monto_objetivo_no_positivo_es_un_error_de_programacion()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProgresoMeta.Calcular(0m, 10m, Hoy, Hoy));
    }
}
