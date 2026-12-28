using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Tests
{
    public sealed class VentaViewModelTests
    {
        [Fact]
        public async Task Formulario_VariosRenglonesConPunto_SeLeenTodosSinPerderLosDecimales()
        {
            var lectura = await LectorDeFormularios.LeerAsync<VentaViewModel>(
                ("FormaDePago", "Efectivo"),
                ("Detalles[0].Id_producto", "1"), ("Detalles[0].Id_servicio", ""),
                ("Detalles[0].Cantidad", "2"), ("Detalles[0].PrecioUnitario", "1500.25"),
                ("Detalles[1].Id_producto", ""), ("Detalles[1].Id_servicio", "4"),
                ("Detalles[1].Cantidad", "1"), ("Detalles[1].PrecioUnitario", "1234567.89"),
                ("__Invariant", "Detalles[0].Cantidad"), ("__Invariant", "Detalles[0].PrecioUnitario"),
                ("__Invariant", "Detalles[1].Cantidad"), ("__Invariant", "Detalles[1].PrecioUnitario"));

            Assert.True(lectura.Estado.IsValid, string.Join(", ", lectura.CamposConError()));
            Assert.Collection(lectura.Modelo.Detalles,
                d =>
                {
                    Assert.Equal(1, d.Id_producto);
                    Assert.Null(d.Id_servicio);
                    Assert.Equal(2, d.Cantidad);
                    Assert.Equal(1500.25m, d.PrecioUnitario);
                },
                d =>
                {
                    Assert.Null(d.Id_producto);
                    Assert.Equal(4, d.Id_servicio);
                    Assert.Equal(1, d.Cantidad);
                    Assert.Equal(1234567.89m, d.PrecioUnitario);
                });
        }

        // Se agregaron dos renglones y se quitó el primero: el script de Ventas/Create renumera
        // los name, pero no el value de los __Invariant, que siguen apuntando a los índices viejos.
        [Fact]
        public async Task Formulario_InvariantDesfasadosTrasQuitarUnRenglon_SeLeenBienLosDecimales()
        {
            var lectura = await LectorDeFormularios.LeerAsync<VentaViewModel>(
                ("FormaDePago", "Débito"),
                ("Detalles[0].Id_producto", "1"),
                ("Detalles[0].Cantidad", "3"), ("Detalles[0].PrecioUnitario", "99.99"),
                ("Detalles[1].Id_producto", "2"),
                ("Detalles[1].Cantidad", "1"), ("Detalles[1].PrecioUnitario", "1500.25"),
                ("__Invariant", "Detalles[1].Cantidad"), ("__Invariant", "Detalles[1].PrecioUnitario"),
                ("__Invariant", "Detalles[2].Cantidad"), ("__Invariant", "Detalles[2].PrecioUnitario"));

            Assert.True(lectura.Estado.IsValid, string.Join(", ", lectura.CamposConError()));
            Assert.Equal(new[] { 99.99m, 1500.25m }, lectura.Modelo.Detalles.Select(d => d.PrecioUnitario));
            Assert.Equal(new[] { 3, 1 }, lectura.Modelo.Detalles.Select(d => d.Cantidad));
        }
    }
}
