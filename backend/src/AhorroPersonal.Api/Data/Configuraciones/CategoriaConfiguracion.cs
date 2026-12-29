using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AhorroPersonal.Api.Data.Configuraciones;

public class CategoriaConfiguracion : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> builder)
    {
        builder.ToTable("categorias", t =>
        {
            t.HasCheckConstraint("ck_categorias_tipo_valido", "tipo IN ('Ingreso', 'Pago')");
            t.HasCheckConstraint("ck_categorias_nombre_no_vacio", "length(trim(nombre)) > 0");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Nombre).HasMaxLength(50).IsRequired();
        builder.Property(c => c.Tipo).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(c => c.EsPredefinida);

        builder.HasOne(c => c.Usuario)
            .WithMany(u => u.Categorias)
            .HasForeignKey(c => c.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        // Un usuario no repite nombre dentro del mismo tipo. NULLS NOT DISTINCT hace que
        // tampoco se repitan entre las predefinidas (usuario_id null).
        builder.HasIndex(c => new { c.UsuarioId, c.Tipo, c.Nombre })
            .IsUnique()
            .AreNullsDistinct(false);

        builder.HasData(CategoriasPredefinidas.Todas);
    }
}
