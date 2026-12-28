# Hook PreToolUse de implementer y tester: frena comandos que tocan la base de datos,
# levantan la app o cambian el historial de git. Eso lo hace solo la persona.
#
# Codigo 2 = comando bloqueado; stderr le llega al agente como explicacion.
# Es una red contra descuidos, no una barrera de seguridad: no cubre todas las formas posibles.
# Sin tildes a proposito: Windows PowerShell 5.1 las lee mal en archivos sin BOM.

$ErrorActionPreference = 'Stop'

function Bloquear([string]$mensaje) {
    [Console]::Error.WriteLine($mensaje)
    exit 2
}

$reglas = @(
    @{ Patron = '\bef(\.exe)?["'']?\s+database\s+(update|drop)\b'; Motivo = 'las migraciones las aplica la persona' },
    @{ Patron = '\bef(\.exe)?["'']?\s+migrations\s+remove\b.*(--force|\s-f\b)'; Motivo = 'forzarlo puede revertir la base de datos' },
    @{ Patron = '\b(Update-Database|Drop-Database|Invoke-Sqlcmd|sqlcmd|sqllocaldb)\b'; Motivo = 'la base de datos no se toca desde un agente' },
    @{ Patron = '\bdotnet(\.exe)?["'']?\s+(run|watch)\b'; Motivo = 'la app usa la base real y la prueba la persona' },
    @{ Patron = '\bgit(\.exe)?["'']?\s+(-\S+\s+(\S+\s+)?)*(commit|push|reset|checkout|switch|restore|rebase|merge|clean|stash|branch|tag|rm)\b'; Motivo = 'el historial y las ramas de git los maneja la persona' }
)

try {
    $lector = New-Object System.IO.StreamReader([Console]::OpenStandardInput(), [System.Text.Encoding]::UTF8)
    $datos = $lector.ReadToEnd() | ConvertFrom-Json
    $comando = [string]$datos.tool_input.command
}
catch {
    Bloquear "Bloqueado por el hook: error al leer el comando ($($_.Exception.Message))."
}

foreach ($regla in $reglas) {
    if ($comando -match $regla.Patron) {
        Bloquear "Bloqueado por el hook: $($regla.Motivo). No busques otra forma de hacerlo; contalo en tu respuesta."
    }
}

exit 0
