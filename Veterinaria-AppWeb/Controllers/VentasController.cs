using Microsoft.AspNetCore.Authorization;
using Veterinaria_AppWeb.Seguridad;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb.Data;           // <-- tu namespace de DbContext
using Veterinaria_AppWeb.Inventario;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;
using System.Collections.Generic;

namespace Veterinaria_AppWeb.Controllers
{
    public class VentasController : Controller
    {
        private readonly VeterinariaContext _context;
        private readonly StockService _stockService;

        public VentasController(VeterinariaContext context, StockService stockService)
        {
            _context = context;
            _stockService = stockService;
        }

        public async Task<IActionResult> Index(DateTime? fecha)
        {
            // Fecha a filtrar (si no viene, hoy)
            var fechaFiltro = fecha?.Date ?? DateTime.Today;
            var start = fechaFiltro;
            var end = fechaFiltro.AddDays(1);

            // Traer ventas del día 
            var ventas = await _context.Ventas
                .AsNoTracking()
                .Include(v => v.Detalles).ThenInclude(d => d.Producto)
                .Include(v => v.Detalles).ThenInclude(d => d.Servicio)
                .Where(v => v.Fecha >= start && v.Fecha < end)
                .OrderByDescending(v => v.Fecha)
                .ToListAsync();

            // Calcular totales
            var totalDia = ventas.Sum(v => v.MontoTotal);
            var totalEfectivo = ventas.Where(v => v.FormaDePago == "Efectivo").Sum(v => v.MontoTotal);
            var totalDebito = ventas.Where(v => v.FormaDePago == "Débito").Sum(v => v.MontoTotal);
            var totalCredito = ventas.Where(v => v.FormaDePago == "Crédito").Sum(v => v.MontoTotal);
            var totalTransferencia = ventas.Where(v => v.FormaDePago == "Transferencia").Sum(v => v.MontoTotal);

            ViewBag.FechaFiltro = fechaFiltro.ToString("yyyy-MM-dd");
            ViewBag.TotalDia = totalDia;
            ViewBag.TotalEfectivo = totalEfectivo;
            ViewBag.TotalDebito = totalDebito;
            ViewBag.TotalCredito = totalCredito;
            ViewBag.TotalTransferencia = totalTransferencia;

            return View(ventas);

        }
      
        // CREATE  (GET)        
        public IActionResult Create()
        {
            var vm = new VentaViewModel
            {
                Fecha = DateTime.Now,
                MetodosPago = GetMetodosPago(),
                Productos = GetProductosSelectList(),
                Servicios = GetServiciosSelectList(),
                Detalles = new List<DetalleVentaViewModel>
                {
                    new DetalleVentaViewModel
                    {
                        ProductosDisponibles = GetProductosSelectList(),
                        ServiciosDisponibles = GetServiciosSelectList()
                    }
                }
            };
            return View(vm);
        }

        // CREATE  (POST)

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(VentaViewModel vm)
        {
            // 1) Validaciones del formulario
            if (!ModelState.IsValid)
            {
                return RecargarYVolver(vm);
            }

            // 2) Filtrar ítems válidos: un producto o servicio elegido, con cantidad y precio correctos
            var detallesValidos = vm.Detalles
                .Where(d =>
                    (d.Id_producto.HasValue || d.Id_servicio.HasValue) && d.Cantidad > 0 && d.PrecioUnitario >= 0)
                .ToList();

            if (!detallesValidos.Any())
            {
                ModelState.AddModelError("", "Debe agregar al menos un ítem válido.");
                return RecargarYVolver(vm);
            }

            // 3) Validar productos sumando la cantidad de todos los renglones del mismo producto
            var cantidadPorProducto = detallesValidos
                .Where(d => d.Id_producto.HasValue)
                .GroupBy(d => d.Id_producto!.Value)
                .Select(g => new { IdProducto = g.Key, Cantidad = g.Sum(d => (long)d.Cantidad) })
                .OrderBy(x => x.IdProducto)
                .ToList();

            foreach (var item in cantidadPorProducto)
            {
                var producto = await _context.Productos
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id_Producto == item.IdProducto);

                if (producto == null)
                {
                    ModelState.AddModelError("", "El producto seleccionado no existe.");
                }
                else if (!producto.Activo)
                {
                    ModelState.AddModelError("", $"El producto {producto.Nombre} está inactivo y no se puede vender.");
                }
                else if (item.Cantidad > producto.Stock)
                {
                    ModelState.AddModelError("",
                        $"Stock insuficiente para {producto.Nombre}. Pedido: {item.Cantidad}. Disponible: {producto.Stock}");
                }
            }

            // Los servicios no tienen stock: solo se valida que existan y estén activos
            var idsServicios = detallesValidos
                .Where(d => d.Id_servicio.HasValue)
                .Select(d => d.Id_servicio!.Value)
                .Distinct()
                .ToList();

            foreach (var idServicio in idsServicios)
            {
                var servicio = await _context.Servicio
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id_Servicio == idServicio);

                if (servicio == null)
                {
                    ModelState.AddModelError("", "El servicio seleccionado no existe.");
                }
                else if (!servicio.Activo)
                {
                    ModelState.AddModelError("", $"El servicio {servicio.Nombre} está inactivo y no se puede vender.");
                }
            }

            if (!ModelState.IsValid)
            {
                return RecargarYVolver(vm);
            }

            // 4) Guardar todo en una transacción: si algo falla, no queda nada a medias
            await using var transaccion = await _context.Database.BeginTransactionAsync();

            var venta = new Venta
            {
                Fecha = DateTime.Now,
                FormaDePago = vm.FormaDePago,
                MontoTotal = detallesValidos.Sum(d => d.Cantidad * d.PrecioUnitario),
                Detalles = detallesValidos.Select(d => new DetalleVenta
                {
                    Id_producto = d.Id_producto,
                    Id_servicio = d.Id_servicio,
                    Cantidad = d.Cantidad,
                    PrecioUnitario = d.PrecioUnitario,
                    Subtotal = d.Cantidad * d.PrecioUnitario
                }).ToList()
            };

            // Primero la venta: los movimientos de stock guardan su Id
            _context.Ventas.Add(venta);
            await _context.SaveChangesAsync();

            // El descuento se hace solo si todavía alcanza el stock,
            // por si otra venta se registró después de la validación anterior
            foreach (var item in cantidadPorProducto)
            {
                var cantidad = (int)item.Cantidad; // ya validada contra el stock, que es int
                var resultado = await _stockService.RegistrarSalidaAsync(
                    item.IdProducto, cantidad, TipoMovimientoStock.Venta,
                    referenciaTipo: ReferenciasStock.Venta, referenciaId: venta.Id_venta);

                if (!resultado.Exitoso)
                {
                    await transaccion.RollbackAsync();
                    ModelState.AddModelError("",
                        "El stock cambió mientras se registraba la venta. Revise las cantidades e intente de nuevo.");
                    return RecargarYVolver(vm);
                }
            }

            await transaccion.CommitAsync();

            return RedirectToAction(nameof(Index));
        }

        // Helper para recargar combos y volver a la vista
        private IActionResult RecargarYVolver(VentaViewModel vm)
        {
            vm.MetodosPago = GetMetodosPago();
            vm.Productos = GetProductosSelectList();
            vm.Servicios = GetServiciosSelectList();

            foreach (var d in vm.Detalles)
            {
                d.ProductosDisponibles = GetProductosSelectList();
                d.ServiciosDisponibles = GetServiciosSelectList();
            }
            return View("Create", vm);
        }

        //  Details
        public async Task<IActionResult> Details(int id)
        {
            var venta = await _context.Ventas
                .Include(v => v.Detalles)
                    .ThenInclude(d => d.Producto)
                .Include(v => v.Detalles)
                    .ThenInclude(d => d.Servicio)
                .FirstOrDefaultAsync(v => v.Id_venta == id);

            if (venta == null) return NotFound();
            return View(venta);
        }

        // Delete
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Delete(int id)
        {
            var venta = await _context.Ventas
                .Include(v => v.Detalles)
                    .ThenInclude(d => d.Producto)
                .Include(v => v.Detalles)
                    .ThenInclude(d => d.Servicio)
                .FirstOrDefaultAsync(v => v.Id_venta == id);

            if (venta == null) return NotFound();
            return View(venta);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var venta = await _context.Ventas
                .Include(v => v.Detalles)
                .FirstOrDefaultAsync(v => v.Id_venta == id);

            if (venta == null) return NotFound();

            var cantidadPorProducto = venta.Detalles
                .Where(d => d.Id_producto.HasValue)
                .GroupBy(d => d.Id_producto!.Value)
                .Select(g => new { IdProducto = g.Key, Cantidad = g.Sum(d => d.Cantidad) })
                .OrderBy(x => x.IdProducto)
                .ToList();

            // Reponer el stock y eliminar la venta: se guarda todo o nada
            await using var transaccion = await _context.Database.BeginTransactionAsync();

            foreach (var item in cantidadPorProducto)
            {
                var resultado = await _stockService.RegistrarEntradaAsync(
                    item.IdProducto, item.Cantidad, TipoMovimientoStock.AnulacionVenta,
                    referenciaTipo: ReferenciasStock.Venta, referenciaId: venta.Id_venta);

                if (!resultado.Exitoso)
                {
                    throw new InvalidOperationException(
                        $"No se pudo reponer el stock del producto {item.IdProducto} al eliminar la venta {venta.Id_venta}.");
                }
            }

            _context.DetallesVenta.RemoveRange(venta.Detalles);
            _context.Ventas.Remove(venta);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Deshace también la reposición de stock y sus movimientos
                await transaccion.RollbackAsync();

                // AnyAsync consulta la base, no las entidades rastreadas
                if (await _context.Ventas.AnyAsync(v => v.Id_venta == id)) throw;

                // Otra petición eliminó la venta después de la lectura y ya repuso el stock
                TempData["ErrorMessage"] = "La venta ya había sido eliminada. No se hicieron cambios.";
                return RedirectToAction(nameof(Index));
            }

            await transaccion.CommitAsync();

            return RedirectToAction(nameof(Index));
        }

        // Helpers 
        private List<SelectListItem> GetMetodosPago() =>
            new() {
                new SelectListItem { Value = "Efectivo", Text = "Efectivo" },
                new SelectListItem { Value = "Débito", Text = "Débito" },
                new SelectListItem { Value = "Crédito", Text = "Crédito" },
                new SelectListItem { Value = "Transferencia", Text = "Transferencia" }
            };

        private List<SelectListItem> GetProductosSelectList() =>
    _context.Productos
        .Where(p => p.Activo && p.Stock > 0) // 🔥 ACTIVO + CON STOCK
        .Select(p => new SelectListItem
        {
            Value = p.Id_Producto.ToString(),
            Text = $"{p.Nombre} (Stock: {p.Stock} - {p.Precio.ToString("C")})"
        })
        .ToList();

        private List<SelectListItem> GetServiciosSelectList() =>
            _context.Servicio
                .Where(s => s.Activo)
                .Select(s => new SelectListItem
                {
                    Value = s.Id_Servicio.ToString(),
                    Text = $"{s.Nombre} ({s.Descripcion})"
                })
                .ToList();
    }
}