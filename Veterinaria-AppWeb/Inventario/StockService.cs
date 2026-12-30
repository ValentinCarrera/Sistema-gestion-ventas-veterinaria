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
        private const int LargoMaximoMotivo = 200; // el de MovimientoStock.Motivo

        private static readonly TipoMovimientoStock[] TiposEntrada =
        {
            TipoMovimientoStock.Inicial,
            TipoMovimientoStock.Compra,
            TipoMovimientoStock.AnulacionVenta,
            TipoMovimientoStock.Ajuste
        };

        private static readonly TipoMovimientoStock[] TiposSalida =
        {
            TipoMovimientoStock.Venta,
            TipoMovimientoStock.AnulacionCompra,
            TipoMovimientoStock.Ajuste
        };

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
            ValidarTipo(tipo, TiposEntrada);
            ValidarMotivo(motivo);

            var producto = _context.Productos.Where(p => p.Id_Producto == idProducto);
            var movimiento = CrearMovimiento(
                idProducto, cantidad, tipo, motivo, referenciaTipo, referenciaId);

            return EnTransaccionAsync(confirmar => AplicarAsync(producto, movimiento, confirmar));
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
            ValidarTipo(tipo, TiposSalida);
            ValidarMotivo(motivo);

            var producto = _context.Productos.Where(p => p.Id_Producto == idProducto && p.Stock >= cantidad);
            if (tipo == TipoMovimientoStock.Venta)
            {
                producto = producto.Where(p => p.Activo);
            }

            var movimiento = CrearMovimiento(
                idProducto, -cantidad, tipo, motivo, referenciaTipo, referenciaId);

            return EnTransaccionAsync(confirmar => AplicarAsync(producto, movimiento, confirmar));
        }

        // Deja el stock en un valor exacto y registra la diferencia como Ajuste.
        // Si ya tiene ese valor, no registra nada (ni llama a SaveChanges). Falla si el producto no existe.
        public Task<ResultadoStock> FijarStockAsync(
            int idProducto,
            int stockNuevo,
            string? motivo = null,
            string? referenciaTipo = null,
            int? referenciaId = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(stockNuevo);
            ValidarMotivo(motivo);

            return EnTransaccionAsync(async confirmar =>
            {
                var producto = _context.Productos.Where(p => p.Id_Producto == idProducto);

                // No cambia el valor: bloquea la fila para que nadie modifique el stock
                // entre la lectura y el ajuste
                var bloqueados = await producto
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Stock, p => p.Stock));
                if (bloqueados == 0)
                {
                    return ResultadoStock.Fallido;
                }

                var stockActual = await LeerStockAsync(idProducto);
                if (stockActual == stockNuevo)
                {
                    SincronizarProductoRastreado(idProducto, stockActual);
                    return ResultadoStock.Correcto(stockActual);
                }

                var movimiento = CrearMovimiento(
                    idProducto, stockNuevo - stockActual, TipoMovimientoStock.Ajuste,
                    motivo, referenciaTipo, referenciaId);

                return await AplicarAsync(producto, movimiento, confirmar);
            });
        }

        // Lista de permitidos: un tipo nuevo o desconocido se rechaza hasta agregarlo
        private static void ValidarTipo(TipoMovimientoStock tipo, TipoMovimientoStock[] permitidos)
        {
            if (!permitidos.Contains(tipo))
            {
                throw new ArgumentException(
                    $"El tipo de movimiento {tipo} no corresponde a esta operación de stock.", nameof(tipo));
            }
        }

        private static void ValidarMotivo(string? motivo)
        {
            if (motivo?.Length > LargoMaximoMotivo)
            {
                throw new ArgumentException(
                    $"El motivo no puede superar los {LargoMaximoMotivo} caracteres.", nameof(motivo));
            }
        }

        // La operación recibe la acción que confirma la transacción, si es propia
        private async Task<ResultadoStock> EnTransaccionAsync(
            Func<Func<Task>, Task<ResultadoStock>> operacion)
        {
            var transaccionExterna = _context.Database.CurrentTransaction;
            if (transaccionExterna == null)
            {
                // Si no se llega al commit, al liberarla se revierte
                await using var transaccion = await _context.Database.BeginTransactionAsync();
                return await operacion(() => transaccion.CommitAsync());
            }

            // Con el savepoint, si falla el movimiento también se deshace el cambio de stock,
            // aunque quien llama capture la excepción y confirme su transacción
            await transaccionExterna.CreateSavepointAsync(Savepoint);
            try
            {
                return await operacion(() => Task.CompletedTask);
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

            // Con la fila ya bloqueada, las fechas siguen el orden real de los cambios de stock
            movimiento.Fecha = DateTime.Now;
            movimiento.StockResultante = await LeerStockAsync(movimiento.Id_Producto);

            var restaurarRastreado = SincronizarProductoRastreado(
                movimiento.Id_Producto, movimiento.StockResultante);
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

        // Se lee de la base, nunca de la entidad rastreada. Llamar después de un UPDATE del producto:
        // la fila queda bloqueada hasta el fin de la transacción
        private Task<int> LeerStockAsync(int idProducto) =>
            _context.Productos
                .Where(p => p.Id_Producto == idProducto)
                .Select(p => p.Stock)
                .SingleAsync();

        // ExecuteUpdate no actualiza las entidades rastreadas: si el producto ya estaba en el contexto,
        // se le pone el stock nuevo para que un SaveChanges no lo pise con el anterior.
        // Devuelve la acción que lo deja como estaba, por si la operación falla.
        private Action SincronizarProductoRastreado(int idProducto, int stockEnBase)
        {
            var entrada = _context.Productos.Local.FindEntry(idProducto);
            if (entrada == null || entrada.State is not (EntityState.Unchanged or EntityState.Modified))
            {
                return () => { };
            }

            var stock = entrada.Property(p => p.Stock);
            var (original, actual, modificado) = (stock.OriginalValue, stock.CurrentValue, stock.IsModified);

            AsignarStock(stock, stockEnBase, stockEnBase, false);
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

        // Sin Fecha ni StockResultante: los completa AplicarAsync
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
