using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Controllers
{
    public class CuentaController : Controller
    {
        private readonly SignInManager<Usuario> _signInManager;
        private readonly UserManager<Usuario> _userManager;
        private readonly ILogger<CuentaController> _logger;

        public CuentaController(SignInManager<Usuario> signInManager, UserManager<Usuario> userManager, ILogger<CuentaController> logger)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
        }

        // GET: Cuenta/Login
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        // POST: Cuenta/Login
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                return View(vm);
            }

            var resultado = await _signInManager.PasswordSignInAsync(
                vm.UserName!, vm.Password!, vm.Recordarme, lockoutOnFailure: true);

            if (resultado.Succeeded)
            {
                _logger.LogInformation("El usuario {Usuario} inició sesión.", vm.UserName);

                if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
                {
                    return LocalRedirect(vm.ReturnUrl);
                }
                return RedirectToAction("Index", "Home");
            }

            if (resultado.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "La cuenta está bloqueada por demasiados intentos fallidos. Probá de nuevo en unos minutos.");
            }
            else if (resultado.IsNotAllowed)
            {
                ModelState.AddModelError(string.Empty, "La cuenta está desactivada. Consultá con un administrador.");
            }
            else
            {
                ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
            }

            return View(vm);
        }

        // POST: Cuenta/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        // GET: Cuenta/CambiarPassword
        public async Task<IActionResult> CambiarPassword()
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario == null)
            {
                return RedirectToAction(nameof(Login));
            }

            return View(new CambiarPasswordViewModel { Obligatorio = usuario.DebeCambiarPassword });
        }

        // POST: Cuenta/CambiarPassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarPassword(CambiarPasswordViewModel vm)
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario == null)
            {
                return RedirectToAction(nameof(Login));
            }

            vm.Obligatorio = usuario.DebeCambiarPassword;

            if (!ModelState.IsValid)
            {
                return View(vm);
            }

            if (vm.PasswordNueva == vm.PasswordActual)
            {
                ModelState.AddModelError(nameof(vm.PasswordNueva), "La contraseña nueva debe ser distinta de la actual.");
                return View(vm);
            }

            var resultado = await _userManager.ChangePasswordAsync(usuario, vm.PasswordActual!, vm.PasswordNueva!);
            if (!resultado.Succeeded)
            {
                foreach (var error in resultado.Errors)
                {
                    var campo = error.Code == nameof(IdentityErrorDescriber.PasswordMismatch)
                        ? nameof(vm.PasswordActual)
                        : nameof(vm.PasswordNueva);
                    ModelState.AddModelError(campo, error.Description);
                }
                return View(vm);
            }

            usuario.DebeCambiarPassword = false;
            await _userManager.UpdateAsync(usuario);

            // ChangePasswordAsync renueva el SecurityStamp: se vuelve a emitir la cookie
            // para que esta sesión no se cierre en la próxima validación.
            await _signInManager.RefreshSignInAsync(usuario);

            TempData["SuccessMessage"] = "La contraseña se cambió correctamente.";
            return RedirectToAction("Index", "Home");
        }

        // GET: Cuenta/AccesoDenegado
        public IActionResult AccesoDenegado()
        {
            return View();
        }
    }
}
