namespace Veterinaria_AppWeb.Tests
{
    // Reloj detenido en una fecha y hora local, con una zona propia (UTC-3) para que el
    // resultado no dependa del equipo que ejecuta los tests.
    public sealed class RelojFijo : TimeProvider
    {
        private static readonly TimeZoneInfo Zona = TimeZoneInfo.CreateCustomTimeZone(
            "Prueba UTC-3", TimeSpan.FromHours(-3), "Prueba UTC-3", "Prueba UTC-3");

        private readonly DateTimeOffset _ahora;

        public RelojFijo(DateTime horaLocal) =>
            _ahora = new DateTimeOffset(horaLocal, Zona.BaseUtcOffset).ToUniversalTime();

        public override DateTimeOffset GetUtcNow() => _ahora;

        public override TimeZoneInfo LocalTimeZone => Zona;
    }
}
