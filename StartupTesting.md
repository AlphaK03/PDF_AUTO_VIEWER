# Validación de inicio automático en Wyse / VM

Actualizado el 16 de octubre de 2026. El procedimiento habitual no requiere comandos:
**clic derecho en el EXE publicado nuevo → Ejecutar como administrador** y esperar
la confirmación. Después iniciar una sesión nueva como Operador.
Consultar [la guía completa](deployment/Inicio_Administrador_Operador.txt).

## Qué debe ocurrir

Se copia el EXE a `C:\Program Files\PdfAutoViewer\PdfAutoViewer.exe` (Program Files
nativo del equipo), se aplican permisos de lectura/ejecución para Usuarios y se
registra su ruta entre comillas en HKLM Run para todos los usuarios. El original
permanece intacto. No hace falta una entrada HKCU previa.

Las entradas anteriores PdfAutoViewer de perfiles cargados se retiran. Si Administrador
lo abrió primero normalmente, volver a abrir el EXE como administrador corrige ese
perfil. Los perfiles desconectados no se cargan ni editan: revisar restos si existían.

Operador solo usa la copia de Program Files. Al abrirla manualmente, la app consulta
HKLM con prioridad y no escribe el inicio de HKCU. Sin preparación HKLM, se permite
uso portable por usuario con HKCU y sin copia compartida. Un HKLM roto o deshabilitado
se informa; la app diaria no lo repara ni fuerza otra entrada HKCU.

## Prueba en orden

1. Administrador ejecuta el paquete nuevo con elevación y confirma éxito. Si se
   actualiza una copia compartida en uso, salir primero de ella desde la bandeja.
2. Cerrar sesión y entrar como Operador. Una sesión existente retomada no prueba
   un inicio nuevo. No abrir manualmente el EXE antes de recoger la evidencia.
3. Comprobar ventana/bandeja, proceso y ruta compartida. Windows puede retrasar
   la ejecución de Run: el tiempo de espera debe registrarse en cada prueba.
4. Descargar un PDF prescindible: debe abrirse y eliminarse al cerrar el visor.
5. Reiniciar, entrar como el mismo Operador y repetir sin apertura manual.
6. Repetir tres reinicios; anotar equipo, usuario, ruta, fecha y resultados.

## Comandos opcionales de diagnóstico para TI

Ejecutar las consultas de usuario como **Operador**; si se abre PowerShell con otra
cuenta administradora, HKCU y LocalAppData pasan a pertenecer a esa otra cuenta.

```powershell
whoami
Test-Path -LiteralPath 'C:\Program Files\PdfAutoViewer\PdfAutoViewer.exe'
Get-Process -Name PdfAutoViewer -ErrorAction SilentlyContinue | Select-Object Id,Path
icacls.exe 'C:\Program Files\PdfAutoViewer\PdfAutoViewer.exe'
```

Esperado: usuario Operador, `True`, proceso desde Program Files y Usuarios con RX.
Administradores y SYSTEM deben tener control total. Los nombres pueden variar
según el idioma de Windows.

En Windows de 64 bits (incluso para nuestro EXE x86):

```powershell
reg query "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v PdfAutoViewer /reg:64
```

En Windows de 32 bits, usar `/reg:32`. Ejemplo esperado:

```text
PdfAutoViewer    REG_SZ    "C:\Program Files\PdfAutoViewer\PdfAutoViewer.exe"
```

```powershell
reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v PdfAutoViewer
reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run" /v PdfAutoViewer
reg query "HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run" /v PdfAutoViewer
$logApp = Join-Path $env:LOCALAPPDATA 'PdfAutoViewer\app-error.log'
if (Test-Path -LiteralPath $logApp) { Get-Content -LiteralPath $logApp -Tail 30 }
```

En modo compartido no se necesita una entrada HKCU; un error de valor no encontrado
en esa consulta puede ser esperado. Si apunta a una versión antigua, seguir la
migración de la guía tras confirmar que HKLM apunta a la copia correcta.
Los marcadores StartupApproved que empiezan por 02/06 se interpretan como habilitados,
y 03/07 como deshabilitados. La ausencia del marcador no demuestra un inicio real.
Para registros HKLM de 32 bits en Windows x64, la app también consulta la vista
alternativa y los marcadores Run32. La preparación nueva usa la vista nativa.

## Interpretación y dependencias

| Observación | Siguiente comprobación |
|---|---|
| No se preparó HKLM | Confirmar EXE nuevo y elevación real, no solo cuenta administradora. |
| Archivo existe pero HKLM desaparece al reiniciar | TI revisa filtro de escritura, restauración de VM y políticas. |
| HKLM existe pero archivo no es accesible | Revisar ruta, permisos efectivos y persistencia del archivo. |
| Registro y archivo correctos, sin proceso | Revisar StartupApproved, shell, políticas, runtime y errores. |
| Proceso existe pero PDF no abre | Revisar WebView2 y viewer-error.log del Operador. |

Fixed incluye .NET; Light necesita .NET 8 Desktop Runtime x86. Ambas requieren
WebView2 disponible para Operador. Edge instalado no sustituye la comprobación
del runtime. Ver la guía para consultas concretas de dependencias.

TI puede consultar filtros en una consola administrativa, sin modificarlos:

```powershell
uwfmgr.exe get-config
uwfmgr.exe registry get-exclusions
uwfmgr.exe file get-exclusions C:
fbwfmgr.exe /displayconfig
```

Usar solo la herramienta presente en esa imagen. Un comando inexistente no demuestra
ausencia de filtros. No cambiar el filtro, las ACL o las políticas por diagnóstico
sin el procedimiento de TI. Conservar tanto EXE como HKLM es imprescindible.

## Evidencia y límites

Anotar: equipo, Operador, fecha, tipo de paquete, ruta, resultado de preparación,
HKLM y proceso después de cada inicio nuevo, permisos, errores y estado del filtro.
La prueba anterior en Wyse que falló tras reiniciar no establece por sí sola una
causa; la ubicación privada y el HKCU de Administrador son hipótesis que este
despliegue aborda, no un diagnóstico confirmado de la VM.

Las pruebas xUnit validan decisiones de inicio y permisos declarados, no un inicio
real de Windows ni la persistencia del filtro. La ventana ya no muestra el indicador
de registro de inicio; comprobarlo con esta guía. No hay reinicio automático del
proceso si la aplicación se cae después de arrancar.
