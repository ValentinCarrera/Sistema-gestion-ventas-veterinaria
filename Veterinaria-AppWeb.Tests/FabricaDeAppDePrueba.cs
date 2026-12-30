using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Veterinaria_AppWeb.Data;

namespace Veterinaria_AppWeb.Tests
{
    // Levanta la app real (Program.cs) sobre SQLite en memoria.
    // Al arrancar, Program.cs escribe en la base (roles y administrador inicial), así que
    // nunca puede llegar a SQL Server:
    //  1. VeterinariaContext y sus opciones se reemplazan por SQLite.
    //  2. La cadena VeterinariaConnection se pisa con un texto que SqlClient no puede ni
    //     interpretar: si el reemplazo fallara, el arranque falla sin conectarse a nada.
    public sealed class FabricaDeAppDePrueba : WebApplicationFactory<Program>
    {
        public const string CadenaInvalida = "cadena-invalida-para-tests";

        private readonly SqliteConnection _conexion = new("DataSource=:memory:");

        public CapturaDeCultura Captura { get; } = new();

        private TimeProvider? _reloj;
        private bool _arrancada;

        // Opcional. Se asigna antes de usar la app: cualquier acceso a Services o a la base la arranca.
        public TimeProvider? Reloj
        {
            get => _reloj;
            set => _reloj = _arrancada
                ? throw new InvalidOperationException("La app ya arrancó: el reloj no se puede cambiar.")
                : value;
        }

        // Opcional. Se puede asignar en cualquier momento: se leen al crear cada contexto.
        public IInterceptor[] Interceptores { get; set; } = Array.Empty<IInterceptor>();

        public FabricaDeAppDePrueba()
        {
            // La base y su esquema existen antes de que arranque el host
            _conexion.Open();
            var opciones = new DbContextOptionsBuilder<VeterinariaContext>()
                .UseSqlite(_conexion)
                .ReplaceService<IModelCustomizer, HorarioEnSqlite>()
                .Options;
            using var contexto = new VeterinariaContext(opciones);
            contexto.Database.EnsureCreated();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:VeterinariaConnection", CadenaInvalida);

            // Corre después de los registros de Program.cs
            builder.ConfigureTestServices(services =>
            {
                _arrancada = true;

                services.RemoveAll<DbContextOptions<VeterinariaContext>>();
                services.RemoveAll<DbContextOptions>();
                services.RemoveAll<VeterinariaContext>();
                services.AddDbContext<VeterinariaContext>(options => options
                    .UseSqlite(_conexion)
                    .ReplaceService<IModelCustomizer, HorarioEnSqlite>()
                    .AddInterceptors(Interceptores));

                if (Reloj != null)
                {
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton(Reloj);
                }

                // Sin claves guardadas en el perfil de Windows
                services.AddDataProtection().UseEphemeralDataProtectionProvider();

                services.Configure<MvcOptions>(options => options.Filters.Add(Captura));
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                _conexion.Dispose();
            }
        }

        // Anota cómo se formatea un importe dentro de la petición. Es un filtro de MVC: corre
        // después de todo el middleware de Program.cs. Solo lee la cultura, no la cambia.
        public sealed class CapturaDeCultura : IResultFilter
        {
            public string? Moneda { get; private set; }
            public string? Numero { get; private set; }

            public void OnResultExecuting(ResultExecutingContext context)
            {
                Moneda = 1500.25m.ToString("C");
                Numero = 1500.25m.ToString();
            }

            public void OnResultExecuted(ResultExecutedContext context)
            {
            }
        }
    }
}
