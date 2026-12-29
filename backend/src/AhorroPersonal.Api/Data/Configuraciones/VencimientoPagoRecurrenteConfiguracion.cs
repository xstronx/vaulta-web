using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AhorroPersonal.Api.Data.Configuraciones;

public class VencimientoPagoRecurrenteConfiguracion : IEntityTypeConfiguration<VencimientoPagoRecurrente>
{
    public void Configure(EntityTypeBuilder<VencimientoPagoRecurrente> builder)
    {
        builder.ToTable("vencimientos_pagos_recurrentes", t =>
        {
            t.HasCheckConstraint("ck_vencimientos_pagos_recurrentes_monto_positivo", "monto > 0");
            t.HasCheckConstraint("ck_vencimientos_pagos_recurrentes_mes_valido", "mes BETWEEN 1 AND 12");
            t.HasCheckConstraint("ck_vencimientos_pagos_recurrentes_estado_valido", "estado IN ('Pendiente', 'Procesando', 'Pagado', 'Cancelado')");
        });

        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Monto).HasPrecision(18, 2);
        builder.Property(v => v.Estado).HasConversion<string>().HasMaxLength(20);

        builder.HasOne(v => v.PagoRecurrente).WithMany(p => p.Vencimientos)
            .HasForeignKey(v => v.PagoRecurrenteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Cuenta).WithMany(c => c.VencimientosPagosRecurrentes)
            .HasForeignKey(v => v.CuentaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Categoria).WithMany()
            .HasForeignKey(v => v.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Movimiento).WithMany()
            .HasForeignKey(v => v.MovimientoId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => new { v.PagoRecurrenteId, v.Anio, v.Mes }).IsUnique();
        builder.HasIndex(v => new { v.CuentaId, v.FechaVencimiento });
        builder.HasIndex(v => v.CategoriaId);
    }
}
