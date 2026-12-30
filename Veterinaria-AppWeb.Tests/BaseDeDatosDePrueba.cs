using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Veterinaria_AppWeb.Data;

namespace Veterinaria_AppWeb.Tests
{
    // Base SQLite en memoria, aislada por instancia: existe mientras la conexión esté abierta.
    // xUnit crea una instancia de la clase de tests por cada test, así que alcanza con
    // tenerla como campo y liberarla en Dispose.
    public sealed class BaseDeDatosDePrueba : IDisposable
    {
        private readonly SqliteConnection _conexion;
        private readonly List<VeterinariaContext> _contextos = new();

        public BaseDeDatosDePrueba()
        {
            _conexion = new SqliteConnection("DataSource=:memory:");
            _conexion.Open();
            CrearContexto().Database.EnsureCreated();
        }

        // Cada llamada devuelve un contexto sin entidades rastreadas sobre la misma base.
        // Usar uno para preparar, otro para ejecutar y otro para verificar.
        public VeterinariaContext CrearContexto(params IInterceptor[] interceptores)
        {
            var opciones = new DbContextOptionsBuilder<VeterinariaContext>()
                .UseSqlite(_conexion)
                .AddInterceptors(interceptores)
                .Options;

            var contexto = new VeterinariaContext(opciones);
            _contextos.Add(contexto);
            return contexto;
        }

        public void Dispose()
        {
            foreach (var contexto in _contextos)
            {
                contexto.Dispose();
            }
            _conexion.Dispose();
        }
    }
}
