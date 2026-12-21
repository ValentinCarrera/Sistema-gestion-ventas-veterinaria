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
    }
}
