using AhorroPersonal.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace AhorroPersonal.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Cuenta> Cuentas => Set<Cuenta>();
    public DbSet<Movimiento> Movimientos => Set<Movimiento>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Meta> Metas => Set<Meta>();
    public DbSet<PagoRecurrente> PagosRecurrentes => Set<PagoRecurrente>();
    public DbSet<VencimientoPagoRecurrente> VencimientosPagosRecurrentes => Set<VencimientoPagoRecurrente>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
