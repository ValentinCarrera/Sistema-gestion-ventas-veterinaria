using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;
using System.Collections.Generic;

namespace Veterinaria_AppWeb.Controllers
{
    public class TurnosController : Controller
    {
        private readonly VeterinariaContext _context;
        
        private const int BUFFER_MINUTOS = 60;

        public TurnosController(VeterinariaContext context)
        {
            _context = context;
        }

        // INDEX: lista mensual con filtro por año y mes
        public async Task<IActionResult> Index(int? year, int? month)
        {
            // Mes y año actual si no se pasan parámetros
            var now = DateTime.Now;
            int selYear = year ?? now.Year;
            int selMonth = month ?? now.Month;

            // Rango: primer y último día del mes seleccionado
            var inicio = new DateTime(selYear, selMonth, 1);
            var fin = inicio.AddMonths(1).AddDays(-1);

            var turnos = await _context.Turnos
                .Include(t => t.Servicio)
                .Where(t => t.Dia >= inicio && t.Dia <= fin)
                .OrderBy(t => t.Dia)
                .ThenBy(t => t.Horario)
                .ToListAsync();

            ViewBag.SelYear = selYear;
            ViewBag.SelMonth = selMonth;

            return View(turnos);
        }

        // GET: Create
        public IActionResult Create()
        {
            var vm = new TurnoViewModel
            {
                Dia = DateTime.Today,
                Horario = TimeSpan.FromHours(9), // horario sugerido
                ServiciosDisponibles = GetServiciosSelectList()
            };
            return View(vm);
        }

        // POST: Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TurnoViewModel vm)
        {
            vm.ServiciosDisponibles = GetServiciosSelectList();

            if (!ModelState.IsValid) return View(vm);

            if (!await _context.Servicio.AnyAsync(s => s.Id_Servicio == vm.Id_Servicio && s.Activo))
            {
                ModelState.AddModelError("Id_Servicio", "El servicio seleccionado no existe o está inactivo.");
                return View(vm);
            }

            if (!await ValidarFechaYHorarioAsync(vm, turnoActual: null))
            {
                return View(vm);
            }

            // Mapear y guardar
            var turno = new Turno
            {
                NombreCliente = vm.NombreCliente,
                Telefono = vm.Telefono,
                Dia = vm.Dia.Date,
                Horario = vm.Horario,
                Id_Servicio = vm.Id_Servicio
            };

            _context.Turnos.Add(turno);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // GET: Details
        public async Task<IActionResult> Details(int id)
        {
            var turno = await _context.Turnos
                .Include(t => t.Servicio)
                .FirstOrDefaultAsync(t => t.Id_Turno == id);

            if (turno == null) return NotFound();
            return View(turno);
        }

        // GET: Edit
        public async Task<IActionResult> Edit(int id)
        {
            var turno = await _context.Turnos.FindAsync(id);
            if (turno == null) return NotFound();

            var vm = new TurnoViewModel
            {
                Id_Turno = turno.Id_Turno,
                NombreCliente = turno.NombreCliente,
                Telefono = turno.Telefono,
                Dia = turno.Dia,
                Horario = turno.Horario,
                Id_Servicio = turno.Id_Servicio,
                ServiciosDisponibles = GetServiciosSelectList(turno.Id_Servicio)
            };
            return View(vm);
        }

        // POST: Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, TurnoViewModel vm)
        {
            if (id != vm.Id_Turno) return NotFound();

            var turno = await _context.Turnos.FindAsync(id);
            if (turno == null) return NotFound();

            vm.ServiciosDisponibles = GetServiciosSelectList(turno.Id_Servicio);

            if (!ModelState.IsValid) return View(vm);

            // Un turno puede conservar su servicio aunque se haya desactivado, pero no pasar a otro inactivo
            if (vm.Id_Servicio != turno.Id_Servicio &&
                !await _context.Servicio.AnyAsync(s => s.Id_Servicio == vm.Id_Servicio && s.Activo))
            {
                ModelState.AddModelError("Id_Servicio", "El servicio seleccionado no existe o está inactivo.");
                return View(vm);
            }

            if (!await ValidarFechaYHorarioAsync(vm, turno))
            {
                return View(vm);
            }

            turno.NombreCliente = vm.NombreCliente;
            turno.Telefono = vm.Telefono;
            turno.Dia = vm.Dia.Date;
            turno.Horario = vm.Horario;
            turno.Id_Servicio = vm.Id_Servicio;

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // GET: Delete
        public async Task<IActionResult> Delete(int id)
        {
            var turno = await _context.Turnos
                .Include(t => t.Servicio)
                .FirstOrDefaultAsync(t => t.Id_Turno == id);

            if (turno == null) return NotFound();
            return View(turno);
        }

        // POST: Delete
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var turno = await _context.Turnos.FindAsync(id);
            if (turno == null) return NotFound();

            _context.Turnos.Remove(turno);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // Valida que el turno no quede en el pasado y que esté a BUFFER_MINUTOS o más de los demás
        // turnos del día. Al editar (turnoActual != null) se excluye el propio turno, y un turno
        // ya pasado se puede corregir (teléfono, servicio) mientras no se cambie su fecha u horario.
        // Agrega el error al ModelState y devuelve false si no pasa.
        private async Task<bool> ValidarFechaYHorarioAsync(TurnoViewModel vm, Turno? turnoActual)
        {
            var dia = vm.Dia.Date;
            var cambioFechaUHorario = turnoActual == null
                || turnoActual.Dia.Date != dia
                || turnoActual.Horario != vm.Horario;

            if (cambioFechaUHorario && dia.Add(vm.Horario) < DateTime.Now)
            {
                ModelState.AddModelError(nameof(vm.Dia), "No se pueden agendar turnos en una fecha u horario pasados.");
                return false;
            }

            var idActual = turnoActual?.Id_Turno ?? 0;
            var turnosDia = await _context.Turnos
                .Include(t => t.Servicio)
                .Where(t => t.Dia == dia && t.Id_Turno != idActual)
                .ToListAsync();

            var buffer = TimeSpan.FromMinutes(BUFFER_MINUTOS);
            var conflicto = turnosDia
                .Where(t => (t.Horario - vm.Horario).Duration() < buffer)
                .OrderBy(t => t.Horario)
                .FirstOrDefault();

            if (conflicto != null)
            {
                ModelState.AddModelError("", $"Conflicto con el turno de las {conflicto.Horario:hh\\:mm} (Servicio: {conflicto.Servicio.Nombre}, cliente: {conflicto.NombreCliente}): debe haber al menos {BUFFER_MINUTOS} minutos de separación.");
                return false;
            }

            return true;
        }

        // Helper: servicios activos para el dropdown, más el que ya tiene el turno al editar
        private List<SelectListItem> GetServiciosSelectList(int? idServicioActual = null)
        {
            return _context.Servicio
                .Where(s => s.Activo || s.Id_Servicio == idServicioActual)
                .OrderBy(s => s.Nombre)
                .Select(s => new SelectListItem
                {
                    Value = s.Id_Servicio.ToString(),
                    Text = $"{s.Nombre} ( {s.Descripcion})"
                }).ToList();
        }
    }
}
