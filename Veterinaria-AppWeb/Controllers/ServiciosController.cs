using Microsoft.AspNetCore.Authorization;
using Veterinaria_AppWeb.Seguridad;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Controllers
{
    public class ServiciosController : Controller
    {
        private readonly VeterinariaContext _context;

        public ServiciosController(VeterinariaContext context)
        {
            _context = context;
        }

        // GET: Servicios
        // estado: "activos" (por defecto), "inactivos" o "todos"
        public async Task<IActionResult> Index(string? search, string? estado)
        {
            var query = _context.Servicio.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(s =>
                    s.Nombre!.Contains(search) ||
                    (s.Descripcion != null && s.Descripcion.Contains(search)));
            }

            switch (estado)
            {
                case "inactivos":
                    query = query.Where(s => !s.Activo);
                    break;
                case "todos":
                    break;
                default:
                    estado = "activos";
                    query = query.Where(s => s.Activo);
                    break;
            }

            var servicios = await query
                .Select(s => new ServicioViewModel
                {
                    Id_Servicio = s.Id_Servicio,
                    Nombre = s.Nombre,
                    Descripcion = s.Descripcion,
                    PrecioFinal = s.PrecioFinal,
                    AlicuotaIVA = s.AlicuotaIVA,
                    Activo = s.Activo
                })
                .ToListAsync();

            // Para mantener el texto en la caja de búsqueda y el filtro elegido
            ViewBag.Search = search;
            ViewBag.Estado = estado;

            return View(servicios);
        }

        // GET: Servicios/Details
        public async Task<IActionResult> Details(int id)
        {
            var servicio = await _context.Servicio.FindAsync(id);
            if (servicio == null) return NotFound();

            return View(MapearViewModel(servicio));
        }

        // GET: Servicios/Create
        [Authorize(Roles = Roles.Administrador)]
        public IActionResult Create()
        {
            return View(new ServicioViewModel());
        }

        // POST: Servicios/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Create(ServicioViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var nombreNormalizado = model.Nombre!.Trim().ToUpper();
            var existente = await _context.Servicio
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Nombre!.ToUpper() == nombreNormalizado);

            if (existente != null)
            {
                ModelState.AddModelError("Nombre", existente.Activo
                    ? "Ya existe un servicio con ese nombre."
                    : "Ya existe un servicio inactivo con ese nombre. Podés reactivarlo desde Servicios, filtrando por Inactivos.");
                return View(model);
            }

            _context.Servicio.Add(new Servicio
            {
                Nombre = model.Nombre.Trim(),
                Descripcion = model.Descripcion,
                PrecioFinal = model.PrecioFinal,
                AlicuotaIVA = model.AlicuotaIVA
            });
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // GET: Servicios/Edit
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Edit(int id)
        {
            var servicio = await _context.Servicio.FindAsync(id);
            if (servicio == null) return NotFound();

            return View(MapearViewModel(servicio));
        }

        // POST: Servicios/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Edit(int id, ServicioViewModel model)
        {
            if (id != model.Id_Servicio) return NotFound();
            if (!ModelState.IsValid) return View(model);

            var nombreNormalizado = model.Nombre!.Trim().ToUpper();
            var existe = await _context.Servicio
                .AnyAsync(s => s.Id_Servicio != id && s.Nombre!.ToUpper() == nombreNormalizado);

            if (existe)
            {
                ModelState.AddModelError("Nombre", "Ya existe otro servicio con ese nombre.");
                return View(model);
            }

            var servicio = await _context.Servicio.FindAsync(id);
            if (servicio == null) return NotFound();

            servicio.Nombre = model.Nombre.Trim();
            servicio.Descripcion = model.Descripcion;
            servicio.PrecioFinal = model.PrecioFinal;
            servicio.AlicuotaIVA = model.AlicuotaIVA;
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // GET: Servicios/Delete
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Delete(int id)
        {
            var servicio = await _context.Servicio.FindAsync(id);
            if (servicio == null) return NotFound();

            return View(MapearViewModel(servicio));
        }

        // POST: Servicios/Delete
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var servicio = await _context.Servicio.FindAsync(id);
            if (servicio == null) return NotFound();

            // En lugar de eliminar, lo desactivamos: se conservan sus ventas y turnos
            servicio.Activo = false;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "✅ Servicio desactivado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Servicios/Reactivar
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Reactivar(int id, string? search, string? estado)
        {
            var servicio = await _context.Servicio.FindAsync(id);
            if (servicio == null) return NotFound();

            servicio.Activo = true;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"✅ {servicio.Nombre} se reactivó correctamente.";
            // Volver al mismo filtro para poder seguir reactivando
            return RedirectToAction(nameof(Index), new { search, estado });
        }

        private static ServicioViewModel MapearViewModel(Servicio servicio) => new()
        {
            Id_Servicio = servicio.Id_Servicio,
            Nombre = servicio.Nombre,
            Descripcion = servicio.Descripcion,
            PrecioFinal = servicio.PrecioFinal,
            AlicuotaIVA = servicio.AlicuotaIVA,
            Activo = servicio.Activo
        };
    }
}
