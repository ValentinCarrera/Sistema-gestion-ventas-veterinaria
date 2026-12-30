using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class FalloSimuladoAlGuardarException : Exception
    {
    }

    // Hace fallar el primer SaveChanges que cumpla la condición. Antes de fallar permite mirar
    // la base, para comprobar hasta dónde había llegado la operación.
    public sealed class FallaAlGuardarCuando : SaveChangesInterceptor
    {
        private readonly Func<DbContext, bool> _condicion;
        private readonly Action<DbContext>? _antesDeFallar;

        public FallaAlGuardarCuando(Func<DbContext, bool> condicion, Action<DbContext>? antesDeFallar = null)
        {
            _condicion = condicion;
            _antesDeFallar = antesDeFallar;
        }

        public bool SeEjecuto { get; private set; }

        public static bool SeAgregaUnMovimiento(DbContext contexto) =>
            contexto.ChangeTracker.Entries<MovimientoStock>().Any(e => e.State == EntityState.Added);

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (_condicion(eventData.Context!))
            {
                SeEjecuto = true;
                _antesDeFallar?.Invoke(eventData.Context!);
                throw new FalloSimuladoAlGuardarException();
            }
            return ValueTask.FromResult(result);
        }
    }

    // Cambia el stock por SQL una sola vez, justo antes del primer SaveChanges:
    // después de que quien guarda ya leyó el producto.
    public sealed class CambioDeStockAntesDeGuardar : SaveChangesInterceptor
    {
        private readonly int _idProducto;
        private readonly int _stockNuevo;

        public CambioDeStockAntesDeGuardar(int idProducto, int stockNuevo)
        {
            _idProducto = idProducto;
            _stockNuevo = stockNuevo;
        }

        public bool SeEjecuto { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!SeEjecuto)
            {
                SeEjecuto = true;
                StockPorSql.Cambiar(eventData.Context!, _idProducto, _stockNuevo);
            }
            return ValueTask.FromResult(result);
        }
    }

    // Cambia el stock por SQL una sola vez, justo antes de que se ejecute el primer UPDATE de
    // Productos (de ExecuteUpdate o de SaveChanges), en la misma transacción.
    public sealed class CambioDeStockAntesDelUpdate : DbCommandInterceptor
    {
        private readonly int _idProducto;
        private readonly int _stockNuevo;

        public CambioDeStockAntesDelUpdate(int idProducto, int stockNuevo)
        {
            _idProducto = idProducto;
            _stockNuevo = stockNuevo;
        }

        public bool SeEjecuto { get; private set; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Cambiar(command);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Cambiar(command);
            return ValueTask.FromResult(result);
        }

        private void Cambiar(DbCommand command)
        {
            if (SeEjecuto || !command.CommandText.Contains("UPDATE \"Productos\""))
            {
                return;
            }
            SeEjecuto = true;
            StockPorSql.Cambiar(command.Connection!, command.Transaction, _idProducto, _stockNuevo);
        }
    }

    // Cambia el stock una sola vez, justo antes de abrir la primera transacción: como otra
    // operación ya confirmada, que no se deshace aunque quien guarda revierta lo suyo.
    public sealed class CambioDeStockAntesDeLaTransaccion : DbTransactionInterceptor
    {
        private readonly int _idProducto;
        private readonly int _stockNuevo;

        public CambioDeStockAntesDeLaTransaccion(int idProducto, int stockNuevo)
        {
            _idProducto = idProducto;
            _stockNuevo = stockNuevo;
        }

        public bool SeEjecuto { get; private set; }

        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
        {
            if (!SeEjecuto)
            {
                SeEjecuto = true;
                StockPorSql.Cambiar(connection, null, _idProducto, _stockNuevo);
            }
            return ValueTask.FromResult(result);
        }
    }

    // Ejecuta una operación una sola vez, justo antes de abrir la primera transacción: como otra
    // petición que se confirma entre la lectura y la escritura de quien tiene el interceptor.
    public sealed class AntesDeLaTransaccion : DbTransactionInterceptor
    {
        private readonly Func<Task> _operacion;

        public AntesDeLaTransaccion(Func<Task> operacion) => _operacion = operacion;

        public bool SeEjecuto { get; private set; }

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
        {
            if (!SeEjecuto)
            {
                SeEjecuto = true;
                await _operacion();
            }
            return result;
        }
    }

    // Lee y cambia el stock sin pasar por EF, con la conexión y la transacción en curso
    public static class StockPorSql
    {
        public static int Leer(DbContext contexto, int idProducto)
        {
            using var comando = Comando(
                contexto.Database.GetDbConnection(), contexto.Database.CurrentTransaction?.GetDbTransaction(),
                $"SELECT Stock FROM Productos WHERE Id_Producto = {idProducto}");
            return Convert.ToInt32(comando.ExecuteScalar());
        }

        public static void Cambiar(DbContext contexto, int idProducto, int stock) =>
            Cambiar(contexto.Database.GetDbConnection(),
                contexto.Database.CurrentTransaction?.GetDbTransaction(), idProducto, stock);

        public static void Cambiar(DbConnection conexion, DbTransaction? transaccion, int idProducto, int stock)
        {
            using var comando = Comando(conexion, transaccion,
                $"UPDATE Productos SET Stock = {stock} WHERE Id_Producto = {idProducto}");
            Assert.Equal(1, comando.ExecuteNonQuery());
        }

        private static DbCommand Comando(DbConnection conexion, DbTransaction? transaccion, string sql)
        {
            var comando = conexion.CreateCommand();
            comando.Transaction = transaccion;
            comando.CommandText = sql;
            return comando;
        }
    }
}
