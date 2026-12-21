namespace Veterinaria_AppWeb.Seguridad
{
    public static class Roles
    {
        public const string Administrador = "Administrador";
        public const string Empleado = "Empleado";

        public static readonly string[] Todos = [Administrador, Empleado];
    }
}
