using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AhorroPersonal.Api.Data.Configuraciones;

public class CuentaConfiguracion : IEntityTypeConfiguration<Cuenta>
{
    public void Configure(EntityTypeBuilder<Cuenta> builder)
    {
        builder.ToTable("cuentas", t =>
        {
            t.HasCheckConstraint("ck_cuentas_saldo_inicial_no_negativo", "saldo_inicial >= 0");
            t.HasCheckConstraint("ck_cuentas_saldo_actual_no_negativo", "saldo_actual >= 0");
            t.HasCheckConstraint("ck_cuentas_moneda_iso", "moneda ~ '^[A-Z]{3}$'");
            t.HasCheckConstraint("ck_cuentas_nombre_no_vacio", "length(trim(nombre)) > 0");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Nombre).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Moneda).HasMaxLength(3).IsFixedLength().IsRequired();
        builder.Property(c => c.SaldoInicial).HasPrecision(18, 2);
        builder.Property(c => c.SaldoActual).HasPrecision(18, 2);

        // Concurrencia optimista con la columna de sistema xmin (decisión 2.4).
        builder.Property(c => c.Version).IsRowVersion();

        builder.HasOne(c => c.Usuario)
            .WithMany(u => u.Cuentas)
            .HasForeignKey(c => c.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.UsuarioId);
    }
}
