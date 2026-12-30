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
        private const int MaximoBajoMinimo = 10;

        private readonly ILogger<HomeController> _logger;       

        private readonly VeterinariaContext _context;
        private readonly TimeProvider _reloj;

        public HomeController(ILogger<HomeController> logger, VeterinariaContext context, TimeProvider reloj)
        {
            _context = context;
            _logger = logger;
            _reloj = reloj;
        }

        public async Task<IActionResult> Index()
        {
            // Productos bajo el mínimo, primero los de mayor faltante
            var bajoMinimo = _context.Productos.Where(ReglaBajoMinimo.Filtro);
            var totalBajoMinimo = await bajoMinimo.CountAsync();
            var productos = await bajoMinimo
                .OrderByDescending(p => p.StockMinimo - p.Stock)
                .ThenBy(p => p.Nombre)
                .Take(MaximoBajoMinimo)
                .Select(p => new ProductoBajoMinimoViewModel
                {
                    Nombre = p.Nombre,
                    Stock = p.Stock,
                    StockMinimo = p.StockMinimo
                })
                .ToListAsync();

            // Semana actual, de lunes a domingo. DayOfWeek cuenta el domingo como 0:
            // con (día + 6) % 7 el lunes queda en 0 y el domingo en 6.
            var hoy = _reloj.GetLocalNow().Date;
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
                ProductosBajoMinimo = productos,
                TotalBajoMinimo = totalBajoMinimo,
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
