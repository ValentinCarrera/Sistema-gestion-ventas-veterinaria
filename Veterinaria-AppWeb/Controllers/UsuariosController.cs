using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Veterinaria_AppWeb.Models;
using Veterinaria_AppWeb.Seguridad;
using Veterinaria_AppWeb.ViewModels;

namespace Veterinaria_AppWeb.Controllers
{
    // Cada usuario tiene un solo rol. Un administrador no puede desactivarse ni quitarse
    // el rol a sí mismo: así siempre queda al menos un administrador activo.
    [Authorize(Roles = Roles.Administrador)]
    public class UsuariosController : Controller
    {
        private readonly UserManager<Usuario> _userManager;

        public UsuariosController(UserManager<Usuario> userManager)
        {
            _userManager = userManager;
        }

        // GET: Usuarios
        public async Task<IActionResult> Index()
        {
            var usuarios = await _userManager.Users
                .OrderByDescending(u => u.Activo)
                .ThenBy(u => u.NombreCompleto)
                .ToListAsync();

            var idActual = _userManager.GetUserId(User);
            var lista = new List<UsuarioListadoViewModel>();
            foreach (var u in usuarios)
            {
                var roles = await _userManager.GetRolesAsync(u);
                lista.Add(new UsuarioListadoViewModel
                {
                    Id = u.Id,
                    UserName = u.UserName ?? string.Empty,
                    NombreCompleto = u.NombreCompleto,
                    Email = u.Email,
                    Rol = roles.FirstOrDefault() ?? "(sin rol)",
                    Activo = u.Activo,
                    Bloqueado = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.UtcNow,
                    EsUsuarioActual = u.Id == idActual
                });
            }

            return View(lista);
        }

        // GET: Usuarios/Create
        public IActionResult Create()
        {
            var vm = new UsuarioCrearViewModel { Rol = Roles.Empleado };
            vm.RolesDisponibles = ObtenerRoles();
            return View(vm);
        }

        // POST: Usuarios/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(UsuarioCrearViewModel vm)
        {
            if (!Roles.Todos.Contains(vm.Rol))
            {
                ModelState.AddModelError(nameof(vm.Rol), "El rol no es válido.");
            }

            if (ModelState.IsValid)
            {
                var usuario = new Usuario
                {
                    UserName = vm.UserName!.Trim(),
                    NombreCompleto = vm.NombreCompleto!.Trim(),
                    Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim(),
                    DebeCambiarPassword = true
                };

                var resultado = await _userManager.CreateAsync(usuario, vm.Password!);
                if (resultado.Succeeded)
                {
                    await _userManager.AddToRoleAsync(usuario, vm.Rol!);
                    TempData["SuccessMessage"] = $"Se creó el usuario '{usuario.UserName}'. Deberá cambiar la contraseña al ingresar.";
                    return RedirectToAction(nameof(Index));
                }

                AgregarErrores(resultado);
            }

            vm.RolesDisponibles = ObtenerRoles();
            return View(vm);
        }

        // GET: Usuarios/Edit/5
        public async Task<IActionResult> Edit(string id)
        {
            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(usuario);
            var vm = new UsuarioEditarViewModel
            {
                Id = usuario.Id,
                UserName = usuario.UserName ?? string.Empty,
                NombreCompleto = usuario.NombreCompleto,
                Email = usuario.Email,
                Rol = roles.FirstOrDefault(),
                EsUsuarioActual = usuario.Id == _userManager.GetUserId(User),
                RolesDisponibles = ObtenerRoles()
            };
            return View(vm);
        }

        // POST: Usuarios/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, UsuarioEditarViewModel vm)
        {
            if (id != vm.Id)
            {
                return NotFound();
            }

            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
            {
                return NotFound();
            }

            var esUsuarioActual = usuario.Id == _userManager.GetUserId(User);
            var rolesActuales = await _userManager.GetRolesAsync(usuario);

            if (!Roles.Todos.Contains(vm.Rol))
            {
                ModelState.AddModelError(nameof(vm.Rol), "El rol no es válido.");
            }
            else if (esUsuarioActual && !rolesActuales.Contains(vm.Rol!))
            {
                ModelState.AddModelError(nameof(vm.Rol), "No podés cambiar tu propio rol.");
            }

            if (ModelState.IsValid)
            {
                usuario.NombreCompleto = vm.NombreCompleto!.Trim();
                usuario.Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim();

                var resultado = await _userManager.UpdateAsync(usuario);
                if (resultado.Succeeded && !rolesActuales.Contains(vm.Rol!))
                {
                    await _userManager.RemoveFromRolesAsync(usuario, rolesActuales);
                    resultado = await _userManager.AddToRoleAsync(usuario, vm.Rol!);
                    // Fuerza a que las sesiones abiertas del usuario tomen el rol nuevo.
                    await _userManager.UpdateSecurityStampAsync(usuario);
                }

                if (resultado.Succeeded)
                {
                    TempData["SuccessMessage"] = $"Se actualizó el usuario '{usuario.UserName}'.";
                    return RedirectToAction(nameof(Index));
                }

                AgregarErrores(resultado);
            }

            vm.UserName = usuario.UserName ?? string.Empty;
            vm.EsUsuarioActual = esUsuarioActual;
            vm.RolesDisponibles = ObtenerRoles();
            return View(vm);
        }

        // GET: Usuarios/BlanquearPassword/5
        public async Task<IActionResult> BlanquearPassword(string id)
        {
            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
            {
                return NotFound();
            }

            return View(new UsuarioBlanquearPasswordViewModel { Id = usuario.Id, UserName = usuario.UserName ?? string.Empty });
        }

        // POST: Usuarios/BlanquearPassword/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BlanquearPassword(UsuarioBlanquearPasswordViewModel vm)
        {
            var usuario = await _userManager.FindByIdAsync(vm.Id);
            if (usuario == null)
            {
                return NotFound();
            }

            vm.UserName = usuario.UserName ?? string.Empty;
            if (!ModelState.IsValid)
            {
                return View(vm);
            }

            // Valida la contraseña nueva contra la política antes de quitar la actual.
            foreach (var validador in _userManager.PasswordValidators)
            {
                var validacion = await validador.ValidateAsync(_userManager, usuario, vm.Password);
                if (!validacion.Succeeded)
                {
                    foreach (var error in validacion.Errors)
                    {
                        ModelState.AddModelError(nameof(vm.Password), error.Description);
                    }
                    return View(vm);
                }
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(usuario);
            var resultado = await _userManager.ResetPasswordAsync(usuario, token, vm.Password!);
            if (!resultado.Succeeded)
            {
                AgregarErrores(resultado);
                return View(vm);
            }

            usuario.DebeCambiarPassword = true;
            usuario.LockoutEnd = null;
            usuario.AccessFailedCount = 0;
            await _userManager.UpdateAsync(usuario);

            TempData["SuccessMessage"] = $"Se blanqueó la contraseña de '{usuario.UserName}'. Deberá cambiarla al ingresar.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Usuarios/Desactivar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Desactivar(string id)
        {
            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
            {
                return NotFound();
            }

            if (usuario.Id == _userManager.GetUserId(User))
            {
                TempData["ErrorMessage"] = "No podés desactivar tu propio usuario.";
                return RedirectToAction(nameof(Index));
            }

            usuario.Activo = false;
            await _userManager.UpdateAsync(usuario);
            // Cierra las sesiones abiertas del usuario en la próxima validación de la cookie.
            await _userManager.UpdateSecurityStampAsync(usuario);

            TempData["SuccessMessage"] = $"Se desactivó el usuario '{usuario.UserName}'.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Usuarios/Reactivar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reactivar(string id)
        {
            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
            {
                return NotFound();
            }

            usuario.Activo = true;
            await _userManager.UpdateAsync(usuario);

            TempData["SuccessMessage"] = $"Se reactivó el usuario '{usuario.UserName}'.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Usuarios/Desbloquear/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Desbloquear(string id)
        {
            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
            {
                return NotFound();
            }

            await _userManager.SetLockoutEndDateAsync(usuario, null);
            await _userManager.ResetAccessFailedCountAsync(usuario);

            TempData["SuccessMessage"] = $"Se desbloqueó el usuario '{usuario.UserName}'.";
            return RedirectToAction(nameof(Index));
        }

        private static List<SelectListItem> ObtenerRoles()
        {
            return Roles.Todos.Select(r => new SelectListItem(r, r)).ToList();
        }

        private void AgregarErrores(IdentityResult resultado)
        {
            foreach (var error in resultado.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }
    }
}
