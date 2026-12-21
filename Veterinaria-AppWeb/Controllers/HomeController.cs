using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Veterinaria_AppWeb.ViewModels;
using Veterinaria_AppWeb.Models;
using System.Diagnostics;

namespace Veterinaria_AppWeb.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;       

        private readonly VeterinariaContext _context;
        public HomeController(ILogger<HomeController> logger, VeterinariaContext context)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            // Productos con menor stock
            var productos = await _context.Productos
                .OrderBy(p => p.Stock)
                .Take(10)
                .ToListAsync();

            // Semana actual, de lunes a domingo. DayOfWeek cuenta el domingo como 0:
            // con (día + 6) % 7 el lunes queda en 0 y el domingo en 6.
            var hoy = DateTime.Today;
            var diasDesdeLunes = ((int)hoy.DayOfWeek + 6) % 7;
            var inicioSemana = hoy.AddDays(-diasDesdeLunes);
            var inicioSemanaSiguiente = inicioSemana.AddDays(7);

            var turnos = await _context.Turnos
                .Include(t => t.Servicio)   // Mostramos el servicio
                .Where(t => t.Dia >= inicioSemana && t.Dia < inicioSemanaSiguiente)
                .OrderBy(t => t.Dia)
                .ThenBy(t => t.Horario)
                .ToListAsync();

            var vm = new HomeViewModel
            {
                ProductosBajoStock = productos,
                TurnosSemana = turnos
            };

            return View(vm);
        }


        public IActionResult Privacy()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
