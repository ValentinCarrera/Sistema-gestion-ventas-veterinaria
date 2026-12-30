using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.Tests
{
    // Ayudas para probar la app real por HTTP: cliente, login, token y acceso a la base
    public static class SesionDePrueba
    {
        private const string Clave = "clave1234";

        public static HttpClient CrearCliente(this FabricaDeAppDePrueba fabrica) =>
            fabrica.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        public static async Task<HttpClient> IniciarSesion(this FabricaDeAppDePrueba fabrica, string rol)
        {
            var cliente = fabrica.CrearCliente();
            using (var alcance = fabrica.Services.CreateScope())
            {
                var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
                var usuario = new Usuario { UserName = "prueba", NombreCompleto = "Usuario de prueba" };
                Assert.True((await usuarios.CreateAsync(usuario, Clave)).Succeeded);
                Assert.True((await usuarios.AddToRoleAsync(usuario, rol)).Succeeded);
            }

            var token = Token(await cliente.GetStringAsync("/Cuenta/Login"));
            var respuesta = await cliente.PostAsync("/Cuenta/Login", new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["UserName"] = "prueba",
                    ["Password"] = Clave,
                    ["__RequestVerificationToken"] = token
                }));
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            return cliente;
        }

        // La página puede tener otros formularios con el mismo token (cerrar sesión)
        public static string Token(string html) =>
            TextoHtml.Inputs(html)
                .First(i => i.GetValueOrDefault("name") == "__RequestVerificationToken")["value"];

        public static void EnBase(this FabricaDeAppDePrueba fabrica, Action<VeterinariaContext> accion)
        {
            using var alcance = fabrica.Services.CreateScope();
            accion(alcance.ServiceProvider.GetRequiredService<VeterinariaContext>());
        }

        public static int Guardar(this FabricaDeAppDePrueba fabrica, Producto producto)
        {
            fabrica.EnBase(contexto =>
            {
                contexto.Productos.Add(producto);
                contexto.SaveChanges();
            });
            return producto.Id_Producto;
        }
    }
}
