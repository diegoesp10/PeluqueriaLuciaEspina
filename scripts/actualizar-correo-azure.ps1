# Guarda la contraseña de aplicación de Gmail de PRODUCCIÓN («Peluqueria Prod») en Key Vault (secreto correo-smtp),
# desactiva las versiones anteriores del secreto y reinicia la Web App para que la use.
# La contraseña se pide oculta y nunca se escribe en el repositorio: pasa por un fichero temporal que se borra al terminar.
# Si se deja vacía (Enter) se conserva la que ya está en Key Vault: sirve para rehacer el resto del secreto (p. ej. el
# nombre del remitente) sin crear otra contraseña en Google.
# Requiere «az login» con permiso para leer y escribir secretos en el Key Vault.
#   powershell -ExecutionPolicy Bypass -File scripts/actualizar-correo-azure.ps1
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$Almacen,
    [string]$Secreto = 'correo-smtp',
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$Grupo,
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$WebApp,
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$Cuenta
)
$ErrorActionPreference = 'Stop'

$segura = Read-Host 'Contraseña de aplicación «Peluqueria Prod» (se puede pegar con espacios; Enter conserva la actual)' -AsSecureString
$puntero = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($segura)
try { $clave = ([Runtime.InteropServices.Marshal]::PtrToStringBSTR($puntero)) -replace '\s', '' }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($puntero) }
if (-not $clave) {
    $actual = az keyvault secret show --vault-name $Almacen --name $Secreto --query value -o tsv
    if ($LASTEXITCODE -ne 0 -or -not $actual) { throw 'No se ha podido leer el secreto actual de Key Vault. Comprueba «az login»; no se ha cambiado nada.' }
    $clave = (($actual -join "`n") | ConvertFrom-Json).Contrasena; $actual = $null
}
if ($clave -notmatch '^[a-zA-Z]{16}$') { throw 'Una contraseña de aplicación de Google tiene 16 letras. Cópiala de nuevo; no se ha cambiado nada.' }

$json = [ordered]@{
    Servidor = 'smtp.gmail.com'; Puerto = 587; Seguridad = 'StartTls'; Usuario = $Cuenta; Contrasena = $clave
    Remitente = $Cuenta; NombreRemitente = 'Lucía Peluquería Ecológica'
} | ConvertTo-Json -Compress
# La CLI de Azure lee el fichero con la codificación de Windows (cp1252) aunque esté en UTF-8, y «Lucía» acabaría en
# Key Vault como «LucÃ­a». Con las letras no ASCII escapadas en JSON (í) el fichero es ASCII puro: se lee igual con
# cualquier codificación y la aplicación lo deserializa con sus tildes.
$json = [regex]::Replace($json, '[^\x00-\x7F]', { param($letra) '\u{0:x4}' -f [int][char]$letra.Value })
$fichero = Join-Path ([IO.Path]::GetTempPath()) ('correo-smtp-' + [guid]::NewGuid() + '.json')
try {
    # Sin BOM: así Key Vault guarda el JSON tal cual, con sus comillas
    [IO.File]::WriteAllText($fichero, $json, [Text.Encoding]::ASCII)
    $nueva = az keyvault secret set --vault-name $Almacen --name $Secreto --file $fichero --query id -o tsv
    if ($LASTEXITCODE -ne 0 -or -not $nueva) { throw 'No se ha podido guardar el secreto en Key Vault. Comprueba «az login».' }
    $guardado = az keyvault secret show --id $nueva --query value -o tsv
    if ($LASTEXITCODE -eq 0 -and $guardado -cne $json) { throw 'Key Vault no ha guardado el JSON tal cual: revisa el secreto antes de reiniciar la Web App.' }
}
finally { Remove-Item $fichero -ErrorAction SilentlyContinue; $clave = $null; $json = $null; $guardado = $null }
Write-Host 'Secreto guardado en Key Vault (versión nueva).'

# Las versiones anteriores ya no se usan: se desactivan (no se borran; se podrían reactivar)
$anteriores = az keyvault secret list-versions --vault-name $Almacen --name $Secreto --query '[?attributes.enabled].id' -o tsv
foreach ($id in $anteriores) {
    if ($id -and $id -ne $nueva) {
        az keyvault secret set-attributes --id $id --enabled false --output none
        if ($LASTEXITCODE -eq 0) { Write-Host 'Desactivada una versión anterior del secreto.' }
    }
}

# Las referencias a Key Vault se guardan en caché: el reinicio hace que la Web App lea ya la versión nueva
az webapp restart -g $Grupo -n $WebApp --output none
if ($LASTEXITCODE -ne 0) { throw 'El secreto está guardado, pero no se ha podido reiniciar la Web App. Reiníciala desde el portal.' }
Write-Host 'Web App reiniciada. En un par de minutos enviará con la configuración nueva.'
