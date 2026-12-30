# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Proyecto

Aplicación web de gestión para una veterinaria: productos y stock, servicios, turnos, ventas y reportes mensuales. ASP.NET Core MVC (.NET 8), EF Core 8 y SQL Server. El código, la interfaz y los mensajes de commit están en español.

## Comandos

Desde la raíz del repositorio (la ruta contiene espacios: usar comillas):

```powershell
dotnet build Veterinaria-AppWeb.sln
dotnet test Veterinaria-AppWeb.sln
dotnet run --project Veterinaria-AppWeb --launch-profile https   # https://localhost:7015, http://localhost:5067
```

Los tests están en `Veterinaria-AppWeb.Tests/`. No hay linter. El build muestra advertencias de nulabilidad (CS8618, CS8602, CS8601) que ya existían.

Migraciones (requieren `dotnet tool install --global dotnet-ef --version 8.*`):

```powershell
dotnet ef migrations add NombreEnEspañol --project Veterinaria-AppWeb
dotnet ef database update --project Veterinaria-AppWeb
```

En la Consola del Administrador de paquetes de Visual Studio, los equivalentes son `Add-Migration` y `Update-Database`.

La app usa la base `NewDBVeterinaria` en `localhost\SQLEXPRESS` con autenticación de Windows (`VeterinariaConnection` en `appsettings.json`). Las migraciones no se aplican al iniciar.

Si `git` no está en el PATH, Visual Studio 2022 incluye uno en `Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Team Explorer\Git\cmd\git.exe`, dentro de su carpeta de instalación.

## Arquitectura

No hay repositorios ni una capa de servicios general: los controladores usan `VeterinariaContext` directamente y contienen las reglas de negocio. La excepción es `StockService` (`Inventario/`), para los cambios de stock.

- Los formularios usan ViewModels, con mapeo manual hacia las entidades. Algunas vistas de lectura (Ventas, Turnos) reciben la entidad directamente. Al agregar un campo a una entidad hay que revisar cada mapeo del controlador.
- Los formularios de Create y Edit comparten un parcial sin guion bajo inicial (`ProductoForm`, `ServicioForm`, `TurnoForm`).
- Los ViewModels con combos (`SelectListItem`) deben recargarlos antes de volver a mostrar la vista por un error de validación.
- Las claves siguen el patrón `Id_Xxx`, con mayúsculas inconsistentes (`Id_Producto` en `Producto`, `Id_producto` en `DetalleVenta`). El DbSet de servicios es `Servicio`, en singular.
- `HomeController` toma la fecha de un `TimeProvider` inyectado (registrado en `Program.cs`), para que los tests puedan fijarla. El resto del código usa `DateTime.Now` y `DateTime.Today`.

### Usuarios y permisos

ASP.NET Core Identity con vistas propias (no se usa Identity UI). `VeterinariaContext` hereda de `IdentityDbContext<Usuario>`; el código de seguridad está en `Seguridad/`.

- **Todo requiere login:** `Program.cs` agrega un `AuthorizeFilter` global. Lo público lleva `[AllowAnonymous]` (`Cuenta/Login`, `Home/Error`).
- **Roles:** `Administrador` y `Empleado`, constantes en `Seguridad/Roles.cs`. Cada usuario tiene un solo rol. Solo el administrador puede crear, editar, desactivar y reactivar productos y servicios, ajustar stock, eliminar ventas, ver reportes y administrar usuarios (`[Authorize(Roles = Roles.Administrador)]` por acción). Las vistas ocultan esos botones con `User.IsInRole(Roles.Administrador)`. Una acción nueva de ese tipo necesita las dos cosas.
- **Altas:** no hay registro público; el administrador crea las cuentas en `Usuarios`. Si no hay ningún administrador, `InicializadorSeguridad` crea uno al iniciar con la sección `AdminInicial` de la configuración (en desarrollo, `admin` / `Admin1234` en `appsettings.Development.json`).
- **Contraseña provisoria:** el alta y el blanqueo marcan `DebeCambiarPassword`; `CambioPasswordObligatorioFilter` redirige a `Cuenta/CambiarPassword` hasta que la cambie.
- **Baja de usuarios:** `Activo = false` (lógica). `VeterinariaSignInManager` impide el login, y renovar el `SecurityStamp` cierra las sesiones abiertas en hasta 1 minuto (`ValidationInterval`). Un administrador no puede desactivarse ni cambiarse el rol a sí mismo, así siempre queda uno activo.
- **Cookies:** la de login y la antiforgery son `Secure` fuera de Development. En Development aceptan http, para que funcione el perfil `http`, que no tiene puerto https.
- El nombre completo viaja como claim (`VeterinariaClaimsPrincipalFactory`) para mostrarlo en el layout. Los mensajes de error de Identity están traducidos en `IdentityErrorDescriberEs`.

### Reglas que abarcan varios archivos

- **Baja lógica de productos y servicios:** la acción Delete pone `Activo = false`; `Reactivar` lo revierte. Los combos de ventas y turnos deben filtrar por `Activo`, y el POST lo vuelve a validar. Al editar un turno se conserva su servicio aunque esté inactivo. No borrar servicios físicamente: la FK de `Turno` borra en cascada. Los turnos y ventas sí se borran físicamente.
- **Stock y ventas:** `VentasController.Create` suma las cantidades por producto, valida y, dentro de una transacción, guarda la venta y descuenta con `StockService` (movimientos `Venta` con referencia a la venta). Eliminar una venta repone el stock con movimientos `AnulacionVenta`, en la misma transacción que el borrado. Si dos peticiones eliminan a la vez la misma venta, la segunda revierte todo (el stock se repone una sola vez) y vuelve a `Ventas/Index` con un aviso en `TempData["ErrorMessage"]`. Cualquier cambio en ventas debe mantener ambas partes consistentes.
- **Movimientos de stock:** todo cambio de stock pasa por `StockService`; los controladores nunca asignan `Producto.Stock` (el alta guarda 0 y registra un movimiento `Inicial`; la edición ignora el stock recibido). `RegistrarEntradaAsync` (tipos `Inicial`, `Compra`, `AnulacionVenta`, `Ajuste`), `RegistrarSalidaAsync` (`Venta`, `AnulacionCompra`, `Ajuste`) y `FijarStockAsync` (deja un valor exacto y registra la diferencia como `Ajuste`; si no hay diferencia, no registra nada) cambian `Producto.Stock` y guardan el `MovimientoStock` como una sola operación, sin dejar nunca stock negativo. Un tipo que no corresponde al sentido o un motivo de más de 200 caracteres lanza `ArgumentException`. El servicio usa la transacción abierta por quien lo llama, sin confirmarla ni revertirla, o abre la suya. Si no se puede (sin stock, producto inexistente o inactivo en una venta) devuelve `Exitoso = false` y no cambia nada. Al registrar un movimiento llama a `SaveChanges`, así que también guarda lo pendiente en el contexto. No usar `Productos.Update()`: marca todas las columnas y puede pisar el stock con un valor viejo. La pantalla `Productos/AjustarStock` tiene dos modos: "Sumar o restar" (cantidad con signo, sobre el stock vigente) e "Inventario" (fija lo contado, y no guarda si el stock cambió desde que se abrió la pantalla). El motivo elegido se guarda tal cual en el movimiento, salvo "Otro", que se guarda como `Otro: {texto}` (200 caracteres en total).
- **Historial de stock:** cada `MovimientoStock` guarda fecha, tipo, cantidad con signo (entradas positivas, salidas negativas), stock resultante, motivo, referencia opcional al origen (`ReferenciaTipo` y `ReferenciaId`, sin FK: la venta puede estar eliminada) y usuario (id y nombre del momento, sin FK; "Sistema" si no hay sesión). La pantalla `Productos/Movimientos` la ven los dos roles.
- **Bajo el mínimo:** un producto lo está si está activo, `StockMinimo > 0` y `Stock <= StockMinimo`. La regla está en `ReglaBajoMinimo` (`ViewModels/`), en dos formas que deben coincidir: `Filtro` para consultas (`Home/Index`) y `Cumple` para datos ya cargados (`Productos/Index`).
- **Detalle de venta:** cada renglón es un producto o un servicio; las dos FK son opcionales y la exclusión solo se aplica en el JavaScript de `Views/Ventas/Create.cshtml`. El precio unitario se ingresa a mano, y el total se calcula en el servidor.
- **Renglones dinámicos:** `Views/Ventas/Create.cshtml` clona una plantilla con `Detalles[__index__]` y reindexa los `name` e `id` al agregar o quitar, para que funcione el model binding. Al cambiar `DetalleVentaForm.cshtml` hay que conservar las clases que usa ese script (`detalle-venta`, `producto-select`, `servicio-select`, `btn-remove-item`).
- **Formas de pago:** son strings literales ("Efectivo", "Débito", "Crédito", "Transferencia") repetidos en `VentasController`, `ReportesController` y los ViewModels de reportes. Agregar una requiere actualizar todos.
- **Turnos:** debe haber al menos 60 minutos entre turnos del mismo día (`BUFFER_MINUTOS`), y no se agendan en fecha u horario pasados. Las dos reglas están en `ValidarFechaYHorarioAsync`, que usan Create y Edit. Un turno pasado se puede editar si no cambian su fecha ni su horario. El `min` del input de fecha en `TurnoForm` solo se pone en turnos nuevos.
- **Cultura:** `CulturaApp` define la `es-AR` que usa `Program.cs`: coma decimal en moneda (`$ 1.500,25`) y punto decimal en números. El punto en números hace falta para que coincida con los `<input type="number">`, el combo de alícuota y los límites de `[Range]`; cambiarlo rompe el binding de precios. Los importes se muestran siempre con `ToString("C")`, nunca con `"N"`: ahí el punto sería decimal y de miles a la vez.

### Problemas conocidos

- Las ventas no se editan: para corregir una se elimina y se vuelve a cargar, y la nueva queda con la fecha actual.
- La migración `AgregarCampoActivoProducto` usaba `defaultValue: false` (ya corregido a `true`). En las bases donde se aplicó con el valor viejo, los productos que existían quedaron inactivos y hay que reactivarlos a mano, desde la pestaña Inactivos o con un `UPDATE`. Editar la migración no cambia las bases donde ya se aplicó.
- La migración `CrearMovimientosStock` solo crea el movimiento `Inicial` de los productos con stock mayor que 0. Si alguno tuviera stock negativo, se corrige con `Productos/AjustarStock` en modo "Inventario".
- Antes de aplicar `CrearMovimientosStock` hay que detener la app, y después levantar la versión nueva: la anterior cambia el stock sin registrar movimientos.

## Decisiones del negocio

Acordadas con el dueño del proyecto. Describen el sistema al que se apunta: parte todavía no está implementada.

- La veterinaria es Responsable Inscripto en IVA.
- Los precios de productos y servicios son siempre finales (IVA incluido) y no cambian si la venta se factura o no.
- El IVA nunca se suma al vender: se extrae del precio final. Por renglón: `neto = total del renglón / (1 + alícuota / 100)` e `IVA = total − neto`, con `decimal` y redondeo a 2 decimales (`MidpointRounding.AwayFromZero`). Los descuentos se aplican antes de separar el IVA.
- Productos y servicios tienen alícuota de IVA (21% por defecto). El costo del producto se guarda neto, sin IVA.
- Cada renglón de venta guarda los valores del momento (precio, alícuota, neto, IVA y costo). Los reportes suman esos valores: nunca recalculan con los datos actuales del producto.
- El cliente es opcional en una venta (consumidor final). Vender a cuenta corriente o facturar a nombre de alguien exige un cliente cargado.
- La factura electrónica (ARCA) es opcional por venta y se puede emitir más tarde. Una venta sin factura queda como "sin facturar" y puede entregar un comprobante interno, no fiscal. Anular una venta facturada requiere nota de crédito.
- Hay cuenta corriente de clientes y de proveedores.
- No se manejan lote ni vencimiento.
- Todo cambio de stock debe quedar registrado en un movimiento de stock.

## Equipo de agentes

Los agentes están en `.claude/agents/` y sus hooks en `.claude/hooks/` (PowerShell). Se trabaja desde la raíz del repositorio con `claude --agent orchestrator`, que reparte entre `implementer`, `tester` y `reviewer`.

- Solo la persona aplica migraciones, hace commit y push, y prueba la app en el navegador.
- Los tests van en `Veterinaria-AppWeb.Tests/` (xUnit con SQLite en memoria). Es la única carpeta donde puede escribir el tester; si se renombra, hay que cambiarla también en `solo_tests.ps1`.
