# Hook PreToolUse del tester: solo le deja escribir dentro de Veterinaria-AppWeb.Tests/.
#
# Claude Code pasa por la entrada estandar un JSON con la herramienta que se va a usar.
# Codigo 2 = accion bloqueada, y lo escrito en stderr le llega al agente como explicacion.
# Cualquier otro error NO bloquea: por eso, ante una falla del script, tambien salimos con 2.
# Sin tildes a proposito: Windows PowerShell 5.1 las lee mal en archivos sin BOM.

$ErrorActionPreference = 'Stop'

function Bloquear([string]$mensaje) {
    [Console]::Error.WriteLine($mensaje)
    exit 2
}

try {
    $lector = New-Object System.IO.StreamReader([Console]::OpenStandardInput(), [System.Text.Encoding]::UTF8)
    $datos = $lector.ReadToEnd() | ConvertFrom-Json

    $ruta = [string]$datos.tool_input.file_path
    if (-not $ruta) { Bloquear 'Bloqueado por el hook: no se pudo leer la ruta del archivo.' }

    $raiz = $env:CLAUDE_PROJECT_DIR
    if (-not $raiz) { $raiz = [string]$datos.cwd }
    $raiz = [System.IO.Path]::GetFullPath($raiz)

    if (-not [System.IO.Path]::IsPathRooted($ruta)) { $ruta = Join-Path ([string]$datos.cwd) $ruta }
    # GetFullPath resuelve los "..", asi no se puede salir de la carpeta con un rodeo
    $ruta = [System.IO.Path]::GetFullPath($ruta)

    # Con la barra final, "Veterinaria-AppWeb.Tests-otra" no pasa por parecida
    $permitida = (Join-Path $raiz 'Veterinaria-AppWeb.Tests') + [System.IO.Path]::DirectorySeparatorChar
    $adentro = $ruta.StartsWith($permitida, [System.StringComparison]::OrdinalIgnoreCase)
}
catch {
    Bloquear "Bloqueado por el hook: error al revisar la ruta ($($_.Exception.Message))."
}

if (-not $adentro) {
    Bloquear "Bloqueado por el hook: el tester solo puede escribir en Veterinaria-AppWeb.Tests/ y quiso escribir en $ruta. Explica el fallo en vez de arreglarlo."
}

exit 0
