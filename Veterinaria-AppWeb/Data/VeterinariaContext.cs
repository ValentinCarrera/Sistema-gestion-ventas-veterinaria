using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.Data
{
    // Hereda de IdentityDbContext: incluye las tablas AspNetUsers, AspNetRoles, etc.
    public class VeterinariaContext : IdentityDbContext<Usuario>
    {
        public VeterinariaContext(DbContextOptions<VeterinariaContext> options) : base(options) { }

        public DbSet<Producto> Productos { get; set; }
        public DbSet<Servicio> Servicio { get; set; }
        public DbSet<Turno> Turnos { get; set; }
        public DbSet<Venta> Ventas { get; set; }
        public DbSet<DetalleVenta> DetallesVenta { get; set; }
        public DbSet<MovimientoStock> MovimientosStock { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // El código es opcional: solo es único entre los productos que lo tienen cargado
            modelBuilder.Entity<Producto>()
                .HasIndex(p => p.Codigo)
                .IsUnique()
                .HasFilter("[Codigo] IS NOT NULL");

            // Un producto con historial no se puede borrar físicamente
            modelBuilder.Entity<MovimientoStock>(movimiento =>
            {
                movimiento.HasOne(m => m.Producto)
                    .WithMany()
                    .HasForeignKey(m => m.Id_Producto)
                    .OnDelete(DeleteBehavior.Restrict);

                movimiento.HasIndex(m => new { m.Id_Producto, m.Fecha });
            });
        }
    }
}
