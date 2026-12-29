using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AhorroPersonal.Api.Data.Configuraciones;

public class MetaConfiguracion : IEntityTypeConfiguration<Meta>
{
    public void Configure(EntityTypeBuilder<Meta> builder)
    {
        builder.ToTable("metas", t =>
        {
            t.HasCheckConstraint("ck_metas_monto_objetivo_positivo", "monto_objetivo > 0");
            t.HasCheckConstraint("ck_metas_nombre_no_vacio", "length(trim(nombre)) > 0");
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Nombre).HasMaxLength(100).IsRequired();
        builder.Property(m => m.MontoObjetivo).HasPrecision(18, 2);

        builder.HasOne(m => m.Usuario)
            .WithMany(u => u.Metas)
            .HasForeignKey(m => m.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.Cuenta)
            .WithMany(c => c.Metas)
            .HasForeignKey(m => m.CuentaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => m.UsuarioId);
        builder.HasIndex(m => m.CuentaId);
    }
}
