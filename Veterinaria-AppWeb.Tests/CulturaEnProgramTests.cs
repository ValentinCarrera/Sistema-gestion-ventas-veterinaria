using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Veterinaria_AppWeb.Data;

namespace Veterinaria_AppWeb.Tests
{
    // Integración: la cultura con la que Program.cs atiende las peticiones.
    // No usa CulturaDePrueba a propósito: la cultura tiene que ponerla la app.
    public sealed class CulturaEnProgramTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("en-US")]
        [InlineData("es-AR")]
        public async Task Peticion_SeAtiendeConComaEnMonedaYPuntoEnNumeros(string? idioma)
        {
            using var fabrica = new FabricaDeAppDePrueba();
            using var cliente = fabrica.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
            VerificarQueLaBaseEsSqlite(fabrica.Services);
            if (idioma != null)
            {
                cliente.DefaultRequestHeaders.Add("Accept-Language", idioma);
            }

            var respuesta = await cliente.GetAsync("/Cuenta/Login");

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.NotNull(fabrica.Captura.Moneda);
            Assert.Equal("$ 1.500,25", TextoHtml.Normalizar(fabrica.Captura.Moneda));
            Assert.Equal("1500.25", fabrica.Captura.Numero);
        }

        private static void VerificarQueLaBaseEsSqlite(IServiceProvider servicios)
        {
            using var alcance = servicios.CreateScope();
            var contexto = alcance.ServiceProvider.GetRequiredService<VeterinariaContext>();

            Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", contexto.Database.ProviderName);
            Assert.Equal("DataSource=:memory:", contexto.Database.GetConnectionString());
            Assert.Equal(FabricaDeAppDePrueba.CadenaInvalida,
                alcance.ServiceProvider.GetRequiredService<IConfiguration>()
                    .GetConnectionString("VeterinariaConnection"));
        }
    }
}
