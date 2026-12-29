using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AhorroPersonal.Api.Data.Configuraciones;

public class MovimientoConfiguracion : IEntityTypeConfiguration<Movimiento>
{
    public void Configure(EntityTypeBuilder<Movimiento> builder)
    {
        builder.ToTable("movimientos", t =>
        {
            t.HasCheckConstraint("ck_movimientos_monto_positivo", "monto > 0");
            t.HasCheckConstraint("ck_movimientos_tipo_valido",
                "tipo IN ('Deposito', 'Retiro', 'Ingreso', 'Pago')");
            // Ingresos y pagos llevan categoría; depósitos y retiros no.
            t.HasCheckConstraint("ck_movimientos_categoria_segun_tipo",
                "(tipo IN ('Ingreso', 'Pago') AND categoria_id IS NOT NULL) OR " +
                "(tipo IN ('Deposito', 'Retiro') AND categoria_id IS NULL)");
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Monto).HasPrecision(18, 2);
        builder.Property(m => m.Descripcion).HasMaxLength(250);
        builder.Property(m => m.Contraparte).HasMaxLength(150);
        builder.Property(m => m.Referencia).HasMaxLength(100);

        builder.HasOne(m => m.Cuenta)
            .WithMany(c => c.Movimientos)
            .HasForeignKey(m => m.CuentaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.Categoria)
            .WithMany()
            .HasForeignKey(m => m.CategoriaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Listados por cuenta ordenados por fecha y resumen mensual.
        builder.HasIndex(m => new { m.CuentaId, m.Fecha });
        builder.HasIndex(m => m.CategoriaId);
    }
}
