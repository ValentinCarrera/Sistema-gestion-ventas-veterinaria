using Microsoft.AspNetCore.Authorization;
using Veterinaria_AppWeb.Seguridad;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Inventario;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;
using System.Linq;
using System.Threading.Tasks;

namespace Veterinaria_AppWeb.Controllers
{
    public class ProductosController : Controller
    {
        private const int MovimientosPorPagina = 25;

        private readonly VeterinariaContext _context;
        private readonly StockService _stockService;

        public ProductosController(VeterinariaContext context, StockService stockService)
        {
            _context = context;
            _stockService = stockService;
        }

        // GET: Producto
        // estado: "activos" (por defecto), "inactivos" o "todos"
        public async Task<IActionResult> Index(string? search, string? estado)
        {
            var query = _context.Productos.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(p =>
                    p.Nombre.Contains(search) ||
                    p.Categoria.Contains(search) ||
                    (p.Codigo != null && p.Codigo.Contains(search)));
            }

            switch (estado)
            {
                case "inactivos":
                    query = query.Where(p => !p.Activo);
                    break;
                case "todos":
                    break;
                default:
                    estado = "activos";
                    query = query.Where(p => p.Activo);
                    break;
            }

            var productos = await query
                .Select(p => new ProductoViewModel
                {
                    Id_Producto = p.Id_Producto,
                    Codigo = p.Codigo,
                    Nombre = p.Nombre,
                    Categoria = p.Categoria,
                    Stock = p.Stock,
                    StockMinimo = p.StockMinimo,
                    CostoNeto = p.CostoNeto,
                    AlicuotaIVA = p.AlicuotaIVA,
                    Precio = p.Precio,
                    Activo = p.Activo
                })
                .ToListAsync();

            // Para mantener el texto en la caja de búsqueda y el filtro elegido
            ViewBag.Search = search;
            ViewBag.Estado = estado;

            return View(productos);
        }

        // GET: Producto/Create
        [Authorize(Roles = Roles.Administrador)]
        public IActionResult Create()
        {
            return View(new ProductoViewModel());
        }

        // POST: Producto/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Create(ProductoViewModel viewModel)
        {
            if (!ModelState.IsValid) return View(viewModel);

            var nombreNormalizado = viewModel.Nombre?.Trim().ToUpper();
            var existente = await _context.Productos
                                          .AsNoTracking()
                                          .FirstOrDefaultAsync(p => p.Nombre.ToUpper() == nombreNormalizado);

            if (existente != null)
            {
                ModelState.AddModelError("Nombre", existente.Activo
                    ? "Ya existe un producto con ese nombre."
                    : "Ya existe un producto inactivo con ese nombre. Podés reactivarlo desde Productos, filtrando por Inactivos.");
                return View(viewModel);
            }

            var codigo = NormalizarCodigo(viewModel.Codigo);
            var productoConCodigo = await BuscarPorCodigoAsync(codigo);
            if (productoConCodigo != null)
            {
                ModelState.AddModelError("Codigo", productoConCodigo.Activo
                    ? "Ya existe un producto con ese código."
                    : "Ya existe un producto inactivo con ese código. Podés reactivarlo desde Productos, filtrando por Inactivos.");
                return View(viewModel);
            }

            try
            {
                // Si algo falla, al salir del try se revierten el producto y su movimiento
                await using var transaccion = await _context.Database.BeginTransactionAsync();

                var producto = new Producto
                {
                    Codigo = codigo,
                    Nombre = viewModel.Nombre!, // [Required]: ya validado por ModelState
                    Categoria = viewModel.Categoria!,
                    Stock = 0, // el stock inicial lo carga StockService
                    StockMinimo = viewModel.StockMinimo,
                    CostoNeto = viewModel.CostoNeto,
                    AlicuotaIVA = viewModel.AlicuotaIVA,
                    Precio = viewModel.Precio
                };

                _context.Productos.Add(producto);
                await _context.SaveChangesAsync();

                if (viewModel.Stock > 0)
                {
                    var resultado = await _stockService.RegistrarEntradaAsync(
                        producto.Id_Producto, viewModel.Stock, TipoMovimientoStock.Inicial, "Stock inicial");
                    if (!resultado.Exitoso)
                    {
                        throw new InvalidOperationException("No se pudo registrar el stock inicial.");
                    }
                }

                await transaccion.CommitAsync();

                return RedirectToAction(nameof(Index));
            }
            catch (System.Exception ex)
            {
                ModelState.AddModelError("", $"Error al crear el producto: {ex.Message}");
                return View(viewModel);
            }
        }

        // GET: Producto/Edit
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var producto = await _context.Productos.FindAsync(id);
            if (producto == null)
            {
                return NotFound();
            }

            var viewModel = new ProductoViewModel
            {
                Id_Producto = producto.Id_Producto,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                Categoria = producto.Categoria,
                Stock = producto.Stock,
                StockMinimo = producto.StockMinimo,
                CostoNeto = producto.CostoNeto,
                AlicuotaIVA = producto.AlicuotaIVA,
                Precio = producto.Precio
            };

            return View(viewModel);
        }

        // POST: Producto/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Edit(int id, ProductoViewModel viewModel)
        {
            if (id != viewModel.Id_Producto)
            {
                return NotFound();
            }

            // El stock no se edita acá: se ignora lo recibido, aunque sea inválido,
            // y si se vuelve a mostrar el formulario se ve el de la base
            var stockEnBase = await _context.Productos
                                            .Where(p => p.Id_Producto == id)
                                            .Select(p => (int?)p.Stock)
                                            .FirstOrDefaultAsync();
            if (stockEnBase == null)
            {
                return NotFound();
            }

            ModelState.Remove(nameof(ProductoViewModel.Stock));
            viewModel.Stock = stockEnBase.Value;

            if (!ModelState.IsValid)
                return View(viewModel);

            var nombreNormalizado = viewModel.Nombre?.Trim().ToUpper();
            var existe = await _context.Productos
                                       .AnyAsync(p => p.Id_Producto != id &&
                                                      p.Nombre.ToUpper() == nombreNormalizado);

            if (existe)
            {
                ModelState.AddModelError("Nombre", "Ya existe otro producto con ese nombre.");
                return View(viewModel);
            }

            var codigo = NormalizarCodigo(viewModel.Codigo);
            var productoConCodigo = await BuscarPorCodigoAsync(codigo, id);
            if (productoConCodigo != null)
            {
                ModelState.AddModelError("Codigo", productoConCodigo.Activo
                    ? "Ya existe otro producto con ese código."
                    : "Ya existe otro producto con ese código, que está inactivo. Podés verlo desde Productos, filtrando por Inactivos.");
                return View(viewModel);
            }

            try
            {
                var producto = await _context.Productos.FindAsync(id);
                if (producto == null)
                {
                    return NotFound();
                }

                producto.Codigo = codigo;
                producto.Nombre = viewModel.Nombre!;
                producto.Categoria = viewModel.Categoria!;
                producto.StockMinimo = viewModel.StockMinimo;
                producto.CostoNeto = viewModel.CostoNeto;
                producto.AlicuotaIVA = viewModel.AlicuotaIVA;
                producto.Precio = viewModel.Precio;

                // Sin Productos.Update(): marcaría todas las columnas y podría pisar el stock
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ProductoExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
        }

        // GET: Productos/Details
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var producto = await _context.Productos.FirstOrDefaultAsync(p => p.Id_Producto == id);

            if (producto == null)
                return NotFound();

            var viewModel = new ProductoViewModel
            {
                Id_Producto = producto.Id_Producto,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                Categoria = producto.Categoria,
                Stock = producto.Stock,
                StockMinimo = producto.StockMinimo,
                CostoNeto = producto.CostoNeto,
                AlicuotaIVA = producto.AlicuotaIVA,
                Precio = producto.Precio,
                Activo = producto.Activo
            };

            return View(viewModel);
        }

        // GET: Productos/Delete
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var producto = await _context.Productos.FirstOrDefaultAsync(m => m.Id_Producto == id);
            if (producto == null)
                return NotFound();

            var viewModel = new ProductoViewModel
            {
                Id_Producto = producto.Id_Producto,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                Categoria = producto.Categoria,
                Stock = producto.Stock,
                StockMinimo = producto.StockMinimo,
                CostoNeto = producto.CostoNeto,
                AlicuotaIVA = producto.AlicuotaIVA,
                Precio = producto.Precio
            };

            return View(viewModel);
        }

        // POST: Producto/Delete
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var producto = await _context.Productos.FindAsync(id);
            if (producto == null)
                return NotFound();

            // 🔒 En lugar de eliminar, lo desactivamos
            producto.Activo = false;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "✅ Producto desactivado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Productos/Reactivar
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Reactivar(int id, string? search, string? estado)
        {
            var producto = await _context.Productos.FindAsync(id);
            if (producto == null)
                return NotFound();

            producto.Activo = true;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"✅ {producto.Nombre} se reactivó correctamente.";
            // Volver al mismo filtro para poder seguir reactivando
            return RedirectToAction(nameof(Index), new { search, estado });
        }

        private bool ProductoExists(int id)
        {
            return _context.Productos.Any(e => e.Id_Producto == id);
        }

        // Sin espacios alrededor; vacío se guarda como null para no chocar con el índice único
        private static string? NormalizarCodigo(string? codigo) =>
            string.IsNullOrWhiteSpace(codigo) ? null : codigo.Trim();

        // Busca también entre los inactivos: su código no se puede reutilizar
        private async Task<Producto?> BuscarPorCodigoAsync(string? codigo, int? idExcluido = null)
        {
            if (codigo == null) return null;

            var codigoNormalizado = codigo.ToUpper();
            return await _context.Productos
                                 .AsNoTracking()
                                 .FirstOrDefaultAsync(p => p.Id_Producto != idExcluido &&
                                                           p.Codigo != null &&
                                                           p.Codigo.ToUpper() == codigoNormalizado);
        }

        // GET: Productos/Movimientos
        // Un filtro ilegible llega como null: se trata como sin filtro
        public async Task<IActionResult> Movimientos(
            int id, TipoMovimientoStock? tipo, DateTime? desde, DateTime? hasta, int pagina = 1)
        {
            var producto = await LeerProductoAsync(id);
            if (producto == null) return NotFound();

            if (tipo != null && !Enum.IsDefined(tipo.Value)) tipo = null;
            desde = desde?.Date;
            hasta = hasta?.Date;

            var query = _context.MovimientosStock.Where(m => m.Id_Producto == id);

            if (tipo != null) query = query.Where(m => m.Tipo == tipo);
            if (desde != null) query = query.Where(m => m.Fecha >= desde);

            // Incluye el día completo. El último día posible no tiene siguiente ni necesita límite
            if (hasta != null && hasta < DateTime.MaxValue.Date)
            {
                var diaSiguiente = hasta.Value.AddDays(1);
                query = query.Where(m => m.Fecha < diaSiguiente);
            }

            var total = await query.CountAsync();
            var totalPaginas = Math.Max(1, (total + MovimientosPorPagina - 1) / MovimientosPorPagina);
            pagina = Math.Clamp(pagina, 1, totalPaginas);

            var movimientos = await query
                .OrderByDescending(m => m.Fecha)
                .ThenByDescending(m => m.Id_MovimientoStock)
                .Skip((pagina - 1) * MovimientosPorPagina)
                .Take(MovimientosPorPagina)
                .Select(m => new MovimientoStockViewModel
                {
                    Id_MovimientoStock = m.Id_MovimientoStock,
                    Fecha = m.Fecha,
                    Tipo = m.Tipo,
                    Cantidad = m.Cantidad,
                    StockResultante = m.StockResultante,
                    Motivo = m.Motivo,
                    ReferenciaTipo = m.ReferenciaTipo,
                    ReferenciaId = m.ReferenciaId,
                    // Se resuelve en la misma consulta, no una por fila
                    VentaExiste = m.ReferenciaTipo == ReferenciasStock.Venta &&
                                  _context.Ventas.Any(v => v.Id_venta == m.ReferenciaId),
                    UsuarioNombre = m.UsuarioNombre
                })
                .ToListAsync();

            return View(new MovimientosProductoViewModel
            {
                Id_Producto = producto.Id_Producto,
                Nombre = producto.Nombre,
                Activo = producto.Activo,
                Stock = producto.Stock,
                StockMinimo = producto.StockMinimo,
                Tipo = tipo,
                Desde = desde,
                Hasta = hasta,
                Pagina = pagina,
                TotalPaginas = totalPaginas,
                TotalMovimientos = total,
                Movimientos = movimientos
            });
        }

        // GET: Productos/AjustarStock
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> AjustarStock(int id)
        {
            var producto = await LeerProductoAsync(id);
            if (producto == null) return NotFound();

            return View(new AjusteStockViewModel
            {
                Id_Producto = producto.Id_Producto,
                Nombre = producto.Nombre,
                StockActual = producto.Stock,
                Modo = ModoAjusteStock.SumarORestar
            });
        }

        // POST: Productos/AjustarStock
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> AjustarStock(AjusteStockViewModel vm)
        {
            var producto = await LeerProductoAsync(vm.Id_Producto);
            if (producto == null) return NotFound();

            ValidarCantidadDelAjuste(vm, producto.Stock);
            var motivo = ValidarMotivoDelAjuste(vm);

            if (!ModelState.IsValid) return VistaAjustarStock(vm, producto);

            var resultado = vm.Modo == ModoAjusteStock.Inventario
                ? await FijarStockContadoAsync(producto.Id_Producto, vm.StockActual!.Value, vm.Contado!.Value, motivo)
                : await SumarORestarStockAsync(producto.Id_Producto, vm.Cantidad!.Value, motivo);

            if (!resultado.Exitoso)
            {
                // Otra operación cambió el producto después de validar
                producto = await LeerProductoAsync(vm.Id_Producto);
                if (producto == null) return NotFound();

                if (vm.Modo == ModoAjusteStock.Inventario)
                    AgregarErrorStockCambiado(producto.Stock);
                else
                    AgregarErrorStockNegativo(producto.Stock, vm.Cantidad!.Value);

                return VistaAjustarStock(vm, producto);
            }

            var sinDiferencia = vm.Modo == ModoAjusteStock.Inventario && vm.Contado == vm.StockActual;
            TempData["SuccessMessage"] = sinDiferencia
                ? $"✅ El stock de {producto.Nombre} coincide con lo contado: {resultado.StockResultante}."
                : $"✅ Se ajustó el stock de {producto.Nombre}. Stock actual: {resultado.StockResultante}";
            return RedirectToAction(nameof(Index));
        }

        // Sin seguimiento: siempre trae los valores de la base
        private Task<Producto?> LeerProductoAsync(int id) =>
            _context.Productos.AsNoTracking().FirstOrDefaultAsync(p => p.Id_Producto == id);

        // Vuelve a mostrar el formulario con el nombre y el stock de la base
        private ViewResult VistaAjustarStock(AjusteStockViewModel vm, Producto producto)
        {
            vm.Nombre = producto.Nombre;
            vm.StockActual = producto.Stock;
            // Si no se quita, el campo oculto repetiría el stock recibido en lugar del nuevo
            ModelState.Remove(nameof(vm.StockActual));
            return View(nameof(AjustarStock), vm);
        }

        // Valida solo el campo del modo elegido
        private void ValidarCantidadDelAjuste(AjusteStockViewModel vm, int stock)
        {
            // Un valor ilegible equivale a no haber recibido el stock: en Inventario se trata como un cambio
            ModelState.Remove(nameof(vm.StockActual));

            if (vm.Modo != ModoAjusteStock.SumarORestar) ModelState.Remove(nameof(vm.Cantidad));
            if (vm.Modo != ModoAjusteStock.Inventario) ModelState.Remove(nameof(vm.Contado));

            switch (vm.Modo)
            {
                case ModoAjusteStock.SumarORestar:
                    if (vm.Cantidad == null)
                        AgregarErrorNumeroFaltante(nameof(vm.Cantidad), "Ingresá la cantidad a sumar o restar.");
                    else if (vm.Cantidad == 0)
                        ModelState.AddModelError(nameof(vm.Cantidad), "La cantidad no puede ser 0.");
                    else if ((long)stock + vm.Cantidad.Value < 0)
                        AgregarErrorStockNegativo(stock, vm.Cantidad.Value);
                    else if ((long)stock + vm.Cantidad.Value > int.MaxValue)
                        ModelState.AddModelError(nameof(vm.Cantidad), $"El stock no puede superar {int.MaxValue}.");
                    break;

                case ModoAjusteStock.Inventario:
                    if (vm.Contado == null)
                        AgregarErrorNumeroFaltante(nameof(vm.Contado), "Ingresá la cantidad contada (puede ser 0).");
                    else if (vm.Contado < 0)
                        ModelState.AddModelError(nameof(vm.Contado), "La cantidad contada debe ser 0 o mayor.");

                    if (vm.StockActual != stock)
                        AgregarErrorStockCambiado(stock);
                    break;

                default:
                    ModelState.Remove(nameof(vm.Modo));
                    ModelState.AddModelError(nameof(vm.Modo), "Elegí un modo de ajuste válido.");
                    break;
            }
        }

        // Devuelve el motivo como se guarda en el movimiento
        private string? ValidarMotivoDelAjuste(AjusteStockViewModel vm)
        {
            if (string.IsNullOrWhiteSpace(vm.Motivo))
            {
                ModelState.AddModelError(nameof(vm.Motivo), "El motivo es obligatorio.");
                return null;
            }

            if (!MotivosAjusteStock.Todos.Contains(vm.Motivo))
            {
                ModelState.AddModelError(nameof(vm.Motivo), "Elegí un motivo de la lista.");
                return null;
            }

            if (vm.Motivo != MotivosAjusteStock.Otro) return vm.Motivo;

            var detalle = vm.MotivoOtro?.Trim();
            if (string.IsNullOrEmpty(detalle))
            {
                ModelState.AddModelError(nameof(vm.MotivoOtro), "Escribí el motivo.");
            }
            else if (detalle.Length > MotivosAjusteStock.LargoMaximoOtro)
            {
                ModelState.AddModelError(nameof(vm.MotivoOtro),
                    $"El motivo no puede superar los {MotivosAjusteStock.LargoMaximoOtro} caracteres.");
            }

            return MotivosAjusteStock.PrefijoOtro + detalle;
        }

        // Sin valor puede ser que esté vacío o que no se haya podido leer (con decimales o fuera de rango).
        // En ese caso se reemplaza el mensaje de MVC, que está en inglés.
        private void AgregarErrorNumeroFaltante(string campo, string mensajeVacio)
        {
            var ilegible = ModelState.TryGetValue(campo, out var entrada) && entrada.Errors.Count > 0;
            ModelState.Remove(campo);
            ModelState.AddModelError(campo, ilegible ? "Ingresá un número entero válido." : mensajeVacio);
        }

        private void AgregarErrorStockNegativo(int stock, int cantidad) =>
            ModelState.AddModelError(nameof(AjusteStockViewModel.Cantidad),
                $"No se pueden restar {-(long)cantidad} unidades: el stock actual es {stock}.");

        private void AgregarErrorStockCambiado(int stock) =>
            ModelState.AddModelError("",
                $"El stock cambió desde que se abrió la pantalla: ahora es {stock}. Revisá la cantidad contada y volvé a confirmar.");

        private Task<ResultadoStock> SumarORestarStockAsync(int idProducto, int cantidad, string? motivo) =>
            cantidad > 0
                ? _stockService.RegistrarEntradaAsync(idProducto, cantidad, TipoMovimientoStock.Ajuste, motivo)
                : _stockService.RegistrarSalidaAsync(idProducto, -cantidad, TipoMovimientoStock.Ajuste, motivo);

        // Falla si el stock de la base ya no es el que mostraba la pantalla
        private async Task<ResultadoStock> FijarStockContadoAsync(
            int idProducto, int stockMostrado, int contado, string? motivo)
        {
            await using var transaccion = await _context.Database.BeginTransactionAsync();

            // No cambia ningún valor: comprueba el stock y bloquea la fila en un solo paso,
            // para que no pueda cambiar antes de fijarlo
            var bloqueados = await _context.Productos
                .Where(p => p.Id_Producto == idProducto && p.Stock == stockMostrado)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Nombre, p => p.Nombre));
            if (bloqueados == 0) return ResultadoStock.Fallido;

            var resultado = await _stockService.FijarStockAsync(idProducto, contado, motivo);
            if (resultado.Exitoso) await transaccion.CommitAsync();
            return resultado;
        }
    }
}
