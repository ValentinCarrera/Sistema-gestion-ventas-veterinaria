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
        private const string MotivoReposicion = "Reposición manual";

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


        // GET: Productos/Reponer
        public async Task<IActionResult> Reponer(int id)
        {
            var producto = await _context.Productos.FindAsync(id);
            if (producto == null) return NotFound();

            var vm = new ReposicionStockViewModel
            {
                Id_Producto = producto.Id_Producto,
                Nombre = producto.Nombre,
                StockActual = producto.Stock
            };
            return View(vm);
        }

        // POST: Productos/Reponer
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reponer(ReposicionStockViewModel vm)
        {
            // Repoblar campos que la vista necesita si volvemos a mostrarla
            if (!ModelState.IsValid)
            {
                // Traer nombre/stock actual por si cambiaron en BD 
                var productoTmp = await _context.Productos.FindAsync(vm.Id_Producto);
                if (productoTmp != null)
                {
                    vm.Nombre = productoTmp.Nombre;
                    vm.StockActual = productoTmp.Stock;
                }
                return View(vm);
            }

            var producto = await _context.Productos.FindAsync(vm.Id_Producto);
            if (producto == null) return NotFound();

            // Suma la cantidad o reemplaza el stock por ella
            var resultado = vm.Sumar
                ? await _stockService.RegistrarEntradaAsync(
                    producto.Id_Producto, vm.Cantidad, TipoMovimientoStock.Ajuste, MotivoReposicion)
                : await _stockService.FijarStockAsync(
                    producto.Id_Producto, vm.Cantidad, MotivoReposicion);

            if (!resultado.Exitoso) return NotFound();

            TempData["SuccessMessage"] = $"✅ Se actualizó el stock de {producto.Nombre}. Stock actual: {resultado.StockResultante}";
            return RedirectToAction(nameof(Index));
        }

    }
}