using System;
using System.Collections.Generic;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.ViewModels
{
    public class HomeViewModel
    {
        // Los de mayor faltante; TotalBajoMinimo cuenta todos, aunque no se muestren
        public List<ProductoBajoMinimoViewModel> ProductosBajoMinimo { get; set; } = new();
        public int TotalBajoMinimo { get; set; }

        public List<Turno> TurnosSemana { get; set; } = new();
    }

    public class ProductoBajoMinimoViewModel
    {
        public string Nombre { get; set; } = string.Empty;
        public int Stock { get; set; }
        public int StockMinimo { get; set; }
        public int Faltante => StockMinimo - Stock;
    }
}
