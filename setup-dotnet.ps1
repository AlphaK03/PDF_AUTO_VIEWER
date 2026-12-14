<#
.SYNOPSIS
    Instala el .NET 8 SDK de forma LOCAL (sin permisos de administrador) y
    deja listo el entorno para ejecutar y probar PdfAutoViewer.

.DESCRIPTION
    - Descarga el script oficial dotnet-install.ps1 de Microsoft.
    - Instala el SDK 8.0 en %USERPROFILE%\.dotnet (carpeta de usuario).
    - Anade dotnet al PATH de usuario de forma permanente (no requiere admin).
    - Configura el PATH de la sesion actual para usar dotnet de inmediato.

.NOTES
    Ejecutar desde la raiz del proyecto:
        powershell -ExecutionPolicy Bypass -File .\setup-dotnet.ps1
#>

$ErrorActionPreference = 'Stop'

$InstallDir   = Join-Path $env:USERPROFILE '.dotnet'
$InstallerPs1 = Join-Path $env:USERPROFILE 'dotnet-install.ps1'
$Channel      = '8.0'

Write-Host '== Instalacion local de .NET SDK (sin admin) ==' -ForegroundColor Cyan

# 1. Descargar el script oficial de Microsoft.
Write-Host "[1/5] Descargando dotnet-install.ps1..."
Invoke-WebRequest -UseBasicParsing 'https://dot.net/v1/dotnet-install.ps1' -OutFile $InstallerPs1

# 2. Instalar el SDK 8.0 en la carpeta de usuario.
Write-Host "[2/5] Instalando .NET SDK $Channel en $InstallDir ..."
& $InstallerPs1 -Channel $Channel -InstallDir $InstallDir

# 3. PATH y DOTNET_ROOT para la sesion actual.
Write-Host "[3/5] Configurando el entorno de la sesion actual..."
$env:DOTNET_ROOT = $InstallDir
$env:Path        = "$InstallDir;$env:Path"

# 4. PATH y DOTNET_ROOT permanentes a nivel de USUARIO (sin admin).
Write-Host "[4/5] Guardando PATH/DOTNET_ROOT en el perfil de usuario..."
$userPath = [Environment]::GetEnvironmentVariable('Path', 'User')
if ($userPath -notlike "*$InstallDir*") {
    [Environment]::SetEnvironmentVariable('Path', "$InstallDir;$userPath", 'User')
}
[Environment]::SetEnvironmentVariable('DOTNET_ROOT', $InstallDir, 'User')

# 5. Verificar.
Write-Host "[5/5] Verificando instalacion..."
$dotnetExe = Join-Path $InstallDir 'dotnet.exe'
& $dotnetExe --version

Write-Host ''
Write-Host 'Listo. Cierra y reabre la terminal para que el PATH permanente surta efecto.' -ForegroundColor Green
Write-Host 'Luego, desde la raiz del proyecto:' -ForegroundColor Green
Write-Host '    dotnet run  --project PdfAutoViewer        # ejecutar la app'
Write-Host '    dotnet test PdfAutoViewer.Tests            # ejecutar las pruebas'
