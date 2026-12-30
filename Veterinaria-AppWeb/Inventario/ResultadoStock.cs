namespace Veterinaria_AppWeb.Inventario
{
    // StockResultante solo tiene valor si la operación fue exitosa.
    public sealed record ResultadoStock(bool Exitoso, int? StockResultante)
    {
        public static readonly ResultadoStock Fallido = new(false, null);

        public static ResultadoStock Correcto(int stockResultante) => new(true, stockResultante);
    }
}
