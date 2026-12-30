using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Veterinaria_AppWeb.Tests
{
    // SQLite no sabe ordenar por TimeSpan (Turno.Horario) y SQL Server sí. Solo para los tests,
    // se guarda como ticks, que se ordenan igual. Se usa con ReplaceService sobre las opciones
    // de SQLite: la app y su modelo de SQL Server no cambian.
    public sealed class HorarioEnSqlite : RelationalModelCustomizer
    {
        public HorarioEnSqlite(ModelCustomizerDependencies dependencies) : base(dependencies)
        {
        }

        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);

            foreach (var entidad in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var propiedad in entidad.GetProperties().Where(p => p.ClrType == typeof(TimeSpan)))
                {
                    propiedad.SetValueConverter(new TimeSpanToTicksConverter());
                    propiedad.SetColumnType("INTEGER");
                }
            }
        }
    }
}
