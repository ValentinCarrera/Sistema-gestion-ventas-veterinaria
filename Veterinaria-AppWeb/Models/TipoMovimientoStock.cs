namespace Veterinaria_AppWeb.Models
{
    // Se guarda como int: no cambiar los números de los valores existentes.
    public enum TipoMovimientoStock
    {
        Inicial = 0,
        Venta = 1,
        AnulacionVenta = 2,
        Ajuste = 3,
        Compra = 4,
        AnulacionCompra = 5
    }
}
