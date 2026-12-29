using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

namespace Veterinaria_AppWeb.Inventario
{
    // Cambia Producto.Stock y registra el movimiento como una sola operación.
    // Si quien llama ya abrió una transacción, trabaja dentro de ella y no la confirma ni la
    // revierte; si no, abre y confirma la suya.
    // Al registrar el movimiento llama a SaveChanges: también guarda lo que quien llama tenga
    // pendiente en el contexto.
    public class StockService
    {
        private const string Savepoint = "MovimientoStock";
        private const string UsuarioSistema = "Sistema";

        private readonly VeterinariaContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public StockService(VeterinariaContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        // Suma stock. Falla si el producto no existe.
        public Task<ResultadoStock> RegistrarEntradaAsync(
            int idProducto,
            int cantidad,
            TipoMovimientoStock tipo,
            string? motivo = null,
            string? referenciaTipo = null,
            int? referenciaId = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cantidad);

            var producto = _context.Productos.Where(p => p.Id_Producto == idProducto);

            return RegistrarAsync(producto, CrearMovimiento(
                idProducto, cantidad, tipo, motivo, referenciaTipo, referenciaId));
        }

        // Resta stock. Falla si el producto no existe, si no alcanza el stock
        // o, en una venta, si está inactivo.
        public Task<ResultadoStock> RegistrarSalidaAsync(
            int idProducto,
            int cantidad,
            TipoMovimientoStock tipo,
            string? motivo = null,
            string? referenciaTipo = null,
            int? referenciaId = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cantidad);

            var producto = _context.Productos.Where(p => p.Id_Producto == idProducto && p.Stock >= cantidad);
            if (tipo == TipoMovimientoStock.Venta)
            {
                producto = producto.Where(p => p.Activo);
            }

            return RegistrarAsync(producto, CrearMovimiento(
                idProducto, -cantidad, tipo, motivo, referenciaTipo, referenciaId));
        }

        private async Task<ResultadoStock> RegistrarAsync(IQueryable<Producto> producto, MovimientoStock movimiento)
        {
            var transaccionExterna = _context.Database.CurrentTransaction;
            if (transaccionExterna == null)
            {
                // Si no se llega al commit, al liberarla se revierte
                await using var transaccion = await _context.Database.BeginTransactionAsync();
                return await AplicarAsync(producto, movimiento, () => transaccion.CommitAsync());
            }

            // Con el savepoint, si falla el movimiento también se deshace el cambio de stock,
            // aunque quien llama capture la excepción y confirme su transacción
            await transaccionExterna.CreateSavepointAsync(Savepoint);
            try
            {
                return await AplicarAsync(producto, movimiento, () => Task.CompletedTask);
            }
            catch
            {
                await VolverAlSavepointAsync(transaccionExterna);
                throw;
            }
        }

        private async Task<ResultadoStock> AplicarAsync(
            IQueryable<Producto> producto, MovimientoStock movimiento, Func<Task> confirmar)
        {
            // Las condiciones van en el mismo UPDATE, por si otra operación cambió el stock recién
            var cantidad = movimiento.Cantidad;
            var actualizados = await producto
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Stock, p => p.Stock + cantidad));

            if (actualizados == 0)
            {
                return ResultadoStock.Fallido;
            }

            // Se lee de la base: la fila sigue bloqueada por el UPDATE hasta el fin de la transacción
            movimiento.StockResultante = await _context.Productos
                .Where(p => p.Id_Producto == movimiento.Id_Producto)
                .Select(p => p.Stock)
                .SingleAsync();

            var restaurarRastreado = SincronizarProductoRastreado(movimiento);
            try
            {
                _context.MovimientosStock.Add(movimiento);
                await _context.SaveChangesAsync();
                await confirmar();
            }
            catch
            {
                restaurarRastreado();
                throw;
            }
            finally
            {
                // Que no quede pendiente si falló ni acumulado en el contexto si salió bien
                _context.Entry(movimiento).State = EntityState.Detached;
            }

            return ResultadoStock.Correcto(movimiento.StockResultante);
        }

        // ExecuteUpdate no actualiza las entidades rastreadas: si el producto ya estaba en el contexto,
        // se le pone el stock nuevo para que un SaveChanges no lo pise con el anterior.
        // Devuelve la acción que lo deja como estaba, por si la operación falla.
        private Action SincronizarProductoRastreado(MovimientoStock movimiento)
        {
            var entrada = _context.Productos.Local.FindEntry(movimiento.Id_Producto);
            if (entrada == null || entrada.State is not (EntityState.Unchanged or EntityState.Modified))
            {
                return () => { };
            }

            var stock = entrada.Property(p => p.Stock);
            var (original, actual, modificado) = (stock.OriginalValue, stock.CurrentValue, stock.IsModified);

            AsignarStock(stock, movimiento.StockResultante, movimiento.StockResultante, false);
            return () => AsignarStock(stock, original, actual, modificado);
        }

        private static void AsignarStock(
            PropertyEntry<Producto, int> stock, int original, int actual, bool modificado)
        {
            stock.OriginalValue = original;
            stock.CurrentValue = actual;
            stock.IsModified = modificado;
        }

        private static async Task VolverAlSavepointAsync(IDbContextTransaction transaccion)
        {
            try
            {
                await transaccion.RollbackToSavepointAsync(Savepoint);
            }
            catch
            {
                // La base ya anuló la transacción completa: no hay nada que deshacer,
                // y lo que tiene que llegar a quien llama es el error original
            }
        }

        private MovimientoStock CrearMovimiento(
            int idProducto,
            int cantidadConSigno,
            TipoMovimientoStock tipo,
            string? motivo,
            string? referenciaTipo,
            int? referenciaId)
        {
            var (usuarioId, usuarioNombre) = ObtenerUsuario();

            return new MovimientoStock
            {
                Id_Producto = idProducto,
                Fecha = DateTime.Now,
                Tipo = tipo,
                Cantidad = cantidadConSigno,
                Motivo = motivo,
                ReferenciaTipo = referenciaTipo,
                ReferenciaId = referenciaId,
                UsuarioId = usuarioId,
                UsuarioNombre = usuarioNombre
            };
        }

        private (string? Id, string Nombre) ObtenerUsuario()
        {
            var usuario = _httpContextAccessor.HttpContext?.User;
            if (usuario?.Identity?.IsAuthenticated != true)
            {
                return (null, UsuarioSistema);
            }

            var nombre = usuario.FindFirstValue(VeterinariaClaimsPrincipalFactory.ClaimNombreCompleto);
            if (string.IsNullOrWhiteSpace(nombre))
            {
                nombre = usuario.Identity.Name;
            }

            return (usuario.FindFirstValue(ClaimTypes.NameIdentifier), nombre ?? UsuarioSistema);
        }
    }
}
