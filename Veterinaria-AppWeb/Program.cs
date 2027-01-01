using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb;
using Veterinaria_AppWeb.Data;
using Veterinaria_AppWeb.Inventario;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;

var builder = WebApplication.CreateBuilder(args);

// es-AR con coma decimal en moneda y punto en números (ver CulturaApp)
var defaultCulture = CulturaApp.Crear();

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    // Todo el sitio requiere sesión iniciada, salvo lo marcado con [AllowAnonymous].
    var politica = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.Filters.Add(new AuthorizeFilter(politica));
    options.Filters.Add<CambioPasswordObligatorioFilter>();

    // El primero genera data-val-number, que usa la validación en el navegador.
    options.ModelBindingMessageProvider.SetValueMustBeANumberAccessor(campo => $"El campo {campo} debe ser un número");
    options.ModelBindingMessageProvider.SetNonPropertyValueMustBeANumberAccessor(() => "El valor debe ser un número");
});
builder.Services.AddDbContext<VeterinariaContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("VeterinariaConnection")));

// StockService registra en cada movimiento el usuario de la petición actual.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<StockService>();

// Reloj inyectable, para que los tests puedan fijar la fecha.
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddIdentity<Usuario, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

        options.User.RequireUniqueEmail = false;
    })
    .AddEntityFrameworkStores<VeterinariaContext>()
    .AddSignInManager<VeterinariaSignInManager>()
    .AddClaimsPrincipalFactory<VeterinariaClaimsPrincipalFactory>()
    .AddErrorDescriber<IdentityErrorDescriberEs>()
    .AddDefaultTokenProviders();

// Al dar de baja un usuario o cambiarle el rol se renueva su SecurityStamp:
// las sesiones abiertas se invalidan en, como máximo, este intervalo.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Cuenta/Login";
    options.LogoutPath = "/Cuenta/Logout";
    options.AccessDeniedPath = "/Cuenta/AccesoDenegado";
    options.Cookie.Name = "Veterinaria.Auth";
    options.Cookie.HttpOnly = true;
    // Fuera de desarrollo la cookie solo viaja por https. En desarrollo se permite http
    // para que funcione el perfil "http" de launchSettings, que no tiene puerto https.
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// Misma política para la cookie antiforgery de los formularios.
builder.Services.AddAntiforgery(options =>
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always);

var app = builder.Build();

await InicializadorSeguridad.InicializarAsync(app.Services);

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(defaultCulture),
    SupportedCultures = [defaultCulture],
    SupportedUICultures = [defaultCulture]
});

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Los tests de integración necesitan acceder a Program (WebApplicationFactory<Program>).
public partial class Program { }
