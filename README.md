# Sistema de gestión para veterinaria

Aplicación web para el trabajo diario de una veterinaria: productos y stock, servicios, turnos, ventas y reportes mensuales. Está hecha con ASP.NET Core MVC (.NET 8), Entity Framework Core 8 y SQL Server.

## Contenido

- [Qué hace](#qué-hace)
- [Capturas](#capturas)
- [Tecnologías](#tecnologías)
- [Instalación en Windows](#instalación-en-windows)
- [Primer ingreso](#primer-ingreso)
- [Tests e integración continua](#tests-e-integración-continua)
- [Cómo se trabajó con agentes](#cómo-se-trabajó-con-agentes)

## Qué hace

- **Inicio:** muestra los productos bajo el mínimo y los turnos de la semana.
- **Productos:** código opcional, categoría, precio final con IVA incluido, costo neto, alícuota de IVA y stock mínimo. Se buscan por código, nombre o categoría. No se borran: se desactivan y se pueden reactivar.
- **Stock:** cada cambio queda en un historial por producto, con fecha, tipo, cantidad, stock resultante, motivo y usuario. El ajuste manual permite sumar o restar unidades, o cargar lo contado en un inventario, y siempre pide un motivo. Ninguna operación puede dejar el stock en negativo.
- **Alerta de mínimo:** avisa cuando un producto activo, con un mínimo cargado, llega a ese mínimo o queda por debajo.
- **Servicios:** descripción, precio sugerido y alícuota de IVA. También se desactivan en lugar de borrarse.
- **Turnos:** listado por mes. Exige al menos 60 minutos entre turnos del mismo día y no permite agendar en una fecha u horario pasados.
- **Ventas:** cada venta puede incluir varios productos y servicios, con pago en efectivo, débito, crédito o transferencia. El precio de cada renglón se ingresa a mano. Al guardar la venta se descuenta el stock y, si se elimina, se repone. El listado muestra las ventas de un día y sus totales por forma de pago.
- **Reportes:** totales de ventas de un mes, por día y por forma de pago.
- **Usuarios:** no hay registro público. Las cuentas las crea un administrador, con una contraseña provisoria que hay que cambiar al entrar. Después de 5 intentos fallidos, la cuenta se bloquea durante 5 minutos.

### Roles

Todo el sistema requiere iniciar sesión.

| Acción | Administrador | Empleado |
| --- | :---: | :---: |
| Ver productos, servicios y movimientos de stock | Sí | Sí |
| Ver el costo de los productos | Sí | No |
| Crear, editar, desactivar y reactivar productos y servicios | Sí | No |
| Ajustar el stock | Sí | No |
| Crear, editar y eliminar turnos | Sí | Sí |
| Registrar y consultar ventas | Sí | Sí |
| Eliminar ventas | Sí | No |
| Ver reportes | Sí | No |
| Administrar usuarios | Sí | No |

### Pendiente

Esto forma parte del sistema al que se apunta, pero **todavía no está implementado**:

- Registro de clientes y proveedores, y sus cuentas corrientes.
- Factura electrónica (ARCA), notas de crédito y comprobante interno.
- Desglose de neto e IVA en cada renglón de venta. Hoy la alícuota se guarda en el producto o servicio, pero la venta no la usa.

Las ventas no se pueden editar: para corregir una hay que eliminarla y volver a cargarla.

## Capturas

Las capturas deben hacerse con datos ficticios: algunas pantallas, como el inicio y los turnos, muestran nombres y teléfonos de clientes.

**Inicio** (captura pendiente)
<!-- CAPTURA: inicio con productos bajo el mínimo y turnos de la semana (docs/capturas/inicio.png) -->

**Listado de productos** (captura pendiente)
<!-- CAPTURA: listado de productos (docs/capturas/productos.png) -->

**Historial de movimientos de stock** (captura pendiente)
<!-- CAPTURA: movimientos de un producto (docs/capturas/movimientos.png) -->

**Turnos del mes** (captura pendiente)
<!-- CAPTURA: listado mensual de turnos (docs/capturas/turnos.png) -->

**Registro de una venta** (captura pendiente)
<!-- CAPTURA: formulario de venta con un producto y un servicio (docs/capturas/venta.png) -->

**Reporte mensual** (captura pendiente)
<!-- CAPTURA: reporte mensual (docs/capturas/reporte.png) -->

## Tecnologías

| Uso | Tecnología |
| --- | --- |
| Aplicación web | ASP.NET Core MVC, .NET 8 |
| Acceso a datos | Entity Framework Core 8.0.11 |
| Base de datos | SQL Server (configurado para SQL Server Express) |
| Usuarios y roles | ASP.NET Core Identity 8.0.11 |
| Interfaz | Razor y Bootstrap 5.3.2 (desde un CDN) |
| Tests | xUnit 2.9.3, Microsoft.AspNetCore.Mvc.Testing 8.0.11 y SQLite en memoria |

## Instalación en Windows

### Requisitos

- [SDK de .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0)
- [SQL Server Express](https://www.microsoft.com/sql-server/sql-server-downloads), con la instancia `SQLEXPRESS`
- [Git](https://git-scm.com/downloads)

Los comandos son para PowerShell.

### Pasos

1. Cloná el repositorio y entrá en la carpeta:

   ```powershell
   git clone <URL-del-repositorio> veterinaria
   cd veterinaria
   ```

2. Revisá la cadena de conexión `VeterinariaConnection` en `Veterinaria-AppWeb/appsettings.json`. Usa la base `NewDBVeterinaria` en `localhost\SQLEXPRESS`, con autenticación de Windows. Si tu instancia tiene otro nombre, cambiá el valor de `Server`.

3. Instalá la herramienta de migraciones de EF Core:

   ```powershell
   dotnet tool install --global dotnet-ef --version 8.*
   ```

4. Creá la base de datos aplicando las migraciones:

   ```powershell
   dotnet ef database update --project Veterinaria-AppWeb
   ```

   Hacelo antes de ejecutar la app: las migraciones no se aplican solas y, al arrancar, la app ya necesita las tablas para guardar los roles y el administrador inicial.

5. Definí la contraseña del administrador inicial, como se explica en [Primer ingreso](#primer-ingreso).

6. Si es la primera vez que usás HTTPS con .NET en esta computadora, confiá en el certificado de desarrollo:

   ```powershell
   dotnet dev-certs https --trust
   ```

7. Ejecutá la app:

   ```powershell
   dotnet run --project Veterinaria-AppWeb --launch-profile https
   ```

   Queda disponible en <https://localhost:7015> y <http://localhost:5067>.

## Primer ingreso

Si al arrancar no hay ningún administrador, la app crea uno con la sección `AdminInicial` de la configuración:

| Clave | Contenido |
| --- | --- |
| `Usuario` | Nombre de usuario para ingresar (en la configuración de desarrollo, `admin`) |
| `Password` | Contraseña provisoria |
| `NombreCompleto` | Nombre que se muestra en pantalla |

La configuración de desarrollo del repositorio trae valores para esa sección. **Definí tu propia contraseña antes del primer inicio y no la guardes en el repositorio.** Podés hacerlo con una variable de entorno, en la misma ventana de PowerShell donde vas a ejecutar la app:

```powershell
$env:AdminInicial__Password = Read-Host "Contraseña del administrador inicial"
```

Si la dejás vacía o ejecutás la app desde otra ventana, se usa, sin ningún aviso, la contraseña de la configuración de desarrollo del repositorio.

Tiene que tener al menos 8 caracteres, con una minúscula y un número. Las otras claves se cambian igual, con `AdminInicial__Usuario` y `AdminInicial__NombreCompleto`.

Al entrar por primera vez, el sistema obliga a cambiar la contraseña. Después, el administrador puede crear las demás cuentas en **Usuarios**. Mientras exista un administrador, la sección `AdminInicial` no se usa.

Si no se crea el administrador, revisá la consola: ahí figura si falta un dato o si la contraseña no cumple las reglas.

## Tests e integración continua

```powershell
dotnet test Veterinaria-AppWeb.sln
```

Los tests usan SQLite en memoria: no necesitan SQL Server ni tocan la base real. SQLite no se comporta igual que SQL Server en todo, así que no reemplazan la prueba de la app con su base.

El workflow de GitHub Actions [`ci.yml`](.github/workflows/ci.yml) restaura los paquetes, compila en Release y corre todos los tests en Windows, con cada push y cada pull request. No publica la app ni aplica migraciones.

## Cómo se trabajó con agentes

El repositorio incluye un equipo de agentes de [Claude Code](https://code.claude.com/docs), definido en [`.claude/agents/`](.claude/agents). Las reglas del proyecto y del negocio que comparten están en [`CLAUDE.md`](CLAUDE.md). Para iniciarlo, desde la raíz del repositorio:

```powershell
claude --agent orchestrator
```

| Agente | Qué hace | Límites |
| --- | --- | --- |
| `orchestrator` | Planifica, reparte el trabajo y comprueba el resultado | No escribe código |
| `implementer` | Cambia el código y genera migraciones | No las aplica ni escribe los tests de la funcionalidad |
| `tester` | Escribe y ejecuta los tests | Solo edita archivos en `Veterinaria-AppWeb.Tests/` |
| `reviewer` | Revisa los cambios sin conocer el razonamiento de quien los hizo | Solo lectura; no ejecuta nada |

### Flujo

1. El `orchestrator` presenta un plan y espera la aprobación de la persona.
2. El `implementer` hace el cambio.
3. El `tester` prueba el comportamiento y sus casos borde. Se saltea si no hay lógica que probar.
4. El `reviewer` busca fallos y da un veredicto.
5. Si aparece un problema grave, vuelve al `implementer`, con un máximo de dos vueltas. Si no se resuelve, decide la persona.

### Lo que hace solo la persona

- Aplicar las migraciones.
- Hacer commit y push.
- Probar la app en el navegador.

### Hooks y permisos

Los hooks son scripts de PowerShell que se ejecutan antes de que un agente use ciertas herramientas:

- [`comandos_prohibidos.ps1`](.claude/hooks/comandos_prohibidos.ps1) (`implementer` y `tester`): bloquea comandos que tocan la base de datos, levantan la app o cambian el historial o las ramas de git.
- [`solo_tests.ps1`](.claude/hooks/solo_tests.ps1) (`tester`): bloquea las ediciones de archivos fuera de `Veterinaria-AppWeb.Tests/`.

Además, [`settings.json`](.claude/settings.json) permite compilar, correr tests y consultar git sin preguntar, pide confirmación para aplicar migraciones y hacer push, y prohíbe borrar la base con `dotnet ef database drop`.

Los hooks son una red contra descuidos, no una barrera de seguridad: reconocen los comandos habituales, pero no todas las formas de hacer lo mismo. Por eso la revisión final es de la persona.
