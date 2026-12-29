using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AhorroPersonal.Api.Data.Configuraciones;

public class PagoRecurrenteConfiguracion : IEntityTypeConfiguration<PagoRecurrente>
{
    public void Configure(EntityTypeBuilder<PagoRecurrente> builder)
    {
        builder.ToTable("pagos_recurrentes", t =>
        {
            t.HasCheckConstraint("ck_pagos_recurrentes_monto_positivo", "monto > 0");
            t.HasCheckConstraint("ck_pagos_recurrentes_dia_valido", "dia_vencimiento BETWEEN 1 AND 31");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Monto).HasPrecision(18, 2);

        builder.HasOne(p => p.Usuario).WithMany(u => u.PagosRecurrentes)
            .HasForeignKey(p => p.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Cuenta).WithMany(c => c.PagosRecurrentes)
            .HasForeignKey(p => p.CuentaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Categoria).WithMany()
            .HasForeignKey(p => p.CategoriaId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.UsuarioId);
        builder.HasIndex(p => p.CuentaId);
        builder.HasIndex(p => new { p.UsuarioId, p.Activa });
    }
}
