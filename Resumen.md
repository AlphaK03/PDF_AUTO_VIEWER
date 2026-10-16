# Philips Document Flow (PDF): funcionamiento y validación

Actualizado el 16 de octubre de 2026. Versión de ensamblado: 2.2.0.
Referencia operativa: [preparación Administrador/Operador](deployment/Inicio_Administrador_Operador.txt).
Manuales: [español](PdfAutoViewer/docs/Manual_Tecnico.tex) y [inglés](PdfAutoViewer/docs/Technical_Manual.tex).

## Aplicación e interfaz

Aplicación Windows en C#, .NET 8 y Windows Forms, con visor PDF WebView2.
Vigila todos los PDF nuevos de Descargas del usuario, abre la versión seleccionada
y elimina los archivos al terminar la consulta. No necesita backend ni base de datos.

- Nombre fijo: **Philips Document Flow (PDF)**.
- Interfaz predeterminada: **Español**. El switch pequeño ES / EN junto al título
  cambia los textos al momento, incluidos bandeja, historial, errores y advertencias.
  Su tooltip dice «Idioma de la app» / «App language».
- Preferencia de documentos independiente: SPA (predeterminada), ENG o Any.
- Las preferencias se guardan por usuario. Un ajuste antiguo sin idioma de interfaz
  comienza en Español y conserva el idioma de documentos.
- La ventana principal ya no muestra el mensaje de registro de inicio automático.
- X y Ocultar esconden la ventana; **Salir** en la bandeja termina la app.

## Inicio según el usuario y los permisos

| Situación | Resultado |
|---|---|
| Apertura normal sin HKLM preparado | Registra HKCU del usuario actual con la ruta original; no copia a Program Files ni pide elevación. |
| EXE publicado nuevo con «Ejecutar como administrador» | Prepara/actualiza copia compartida, permisos y HKLM. No requiere PowerShell. |
| Operador inicia una sesión nueva después de preparar | Windows debe abrir la copia compartida con permisos normales. |
| Operador abre manualmente esa copia de Program Files | Consulta HKLM; no crea ni modifica su entrada de inicio HKCU. |
| Copia compartida ya registrada, abierta elevada | No repite automáticamente la preparación. |
| Build de desarrollo con DLL adyacente, abierto elevado | No despliega automáticamente. |

La ruta habitual es `C:\Program Files\PdfAutoViewer\PdfAutoViewer.exe`; se resuelve
Program Files nativo del equipo. **El EXE original permanece donde estaba**: no se
mueve ni se elimina. HKLM apunta a la copia compartida; Operador no necesita acceder
al perfil Administrador. Fixed y Light usan el mismo nombre de destino; preparar
otro paquete actualiza esa copia, no crea una segunda instalación.

Usuarios tiene lectura/ejecución; Administradores y SYSTEM tienen control total.
La preparación compara hashes antes de registrar el inicio. Cerrar las copias
compartidas abiertas antes de actualizarlas. No se detienen visores por la fuerza.

Si Administrador abrió normalmente primero, basta con volver a abrir el EXE nuevo
con **Ejecutar como administrador**. Se prepara HKLM y se retira su entrada HKCU
anterior en el perfil cargado. La preparación ocurre antes del mutex, por lo que
una instancia portable abierta no la bloquea. Perfiles desconectados con entradas
previas necesitan la revisión indicada en la guía. No se cargan sus hives automáticamente.

La app consulta ambas vistas HKLM desde x86. Un HKLM roto/deshabilitado se informa;
no se sustituye silenciosamente por HKCU. La configuración compartida se consulta
sin escrituras durante el uso diario. En modo portable sin HKLM, HKCU se refresca
y se puede retirar su marcador deshabilitado.

La preparación no abre procesos en una sesión ajena ya abierta: Operador debe
iniciar una sesión nueva. Cada sesión tiene una instancia mediante el mutex
`Local\PdfAutoViewer_SingleInstance`. No hay supervisor que reinicie un proceso caído.

## Detección y ciclo del PDF

1. `FolderMonitor` usa eventos Created/Renamed de `FileSystemWatcher` y barrido cada
   3 s; no observa subcarpetas. Considera archivos recientes de hasta 3 min desde el
   arranque con margen de 5 s, no un inventario general de archivos anteriores.
2. `Schedule` deduplica rutas en proceso, ciclos terminados hace menos de 5 s y
   archivos ya manejados sin cambio. La marca de versión es el máximo de creación
   y modificación. Cada ciclo usa un hilo dedicado.
3. `WaitForStability` espera hasta 5 min: con 100 bytes intenta abrir sin escritores;
   si hay bloqueo, sondea cada 150 ms y acepta dos tamaños consecutivos estables.
   No comprueba el contenido del PDF.
4. `DocumentCoordinator` registra desde la detección y agrupa durante 400 ms. La
   familia elimina idioma, docx y sufijo de copia `(n)`, normaliza separadores e
   incluye directorio. Prioridad: **idioma preferido → sin etiqueta → otro idioma**;
   dentro de cada nivel, **docx → nativo**, y después **detección más reciente**.
   Any crea un grupo por idioma, incluido el grupo sin etiqueta.
5. Se decide antes de abrir: las versiones descartadas se borran sin visor. Una
   mejor que llega después reemplaza la abierta; si sigue descargándose, la otra
   espera. Reconciliación cada 2 s puede cerrar alternativas al cambiar preferencia,
   pero no recupera archivos ya eliminados.
6. Cada visor tiene hilo STA y entorno propios. Comparten datos WebView2 del usuario;
   un visor invisible mantiene caliente el navegador. Inicialización: máximo 20 s.
   No se valida éxito del renderizado por eventos de navegación. Si falla iniciar
   WebView2, conserva el PDF y muestra error, sin fallback Edge.
7. Aviso a los 15 min y cierre a los 20, mediante ventanas en el idioma de interfaz.
   Al cerrar se elimina el PDF y duplicados no procesados por otros ciclos.
   Reintentos inmediatos: unos 9 s; cola pendiente cada 20 s, protegida frente a
   redescargas con marca de versión diferente.

## Datos, dependencias y distribución

En `%LOCALAPPDATA%\PdfAutoViewer`: settings.json, app-error.log, viewer-error.log y
WebView2. Datos independientes para Administrador y Operador. Los logs pueden no
existir si no hubo errores; no prueban por sí solos el inicio automático.
El historial Registro/Log está en memoria: máximo 200 eventos durante 2 h.

Fixed incluye .NET. Light requiere .NET 8 Desktop Runtime de la misma arquitectura
del EXE (x86 en las Wyse objetivo). Ambas necesitan WebView2 disponible para Operador.
Una instalación de dependencias solo para Administrador puede no cubrir a Operador.
Los EXE de `dist` son artefactos locales ignorados por Git; no se incluyen en commits.
Ver [README](PdfAutoViewer/README.md) para comandos de publicación.

## Validación

```powershell
dotnet test PdfAutoViewer.Tests/PdfAutoViewer.Tests.csproj
```

xUnit cubre idioma/persistencia, actualización de ventanas en STA, coordinación
de variantes y llegadas, historial, decisión de preparación elevada, permisos
declarados, formato del comando y prioridad HKLM/HKCU sin escribir el registro real
en los tests de startup. `e2e/Run-SelectionTests.ps1` prueba selección y limpieza con
ventanas reales; no sustituye la prueba de cierre de sesión/reinicio.

| Prueba manual | Resultado esperado |
|---|---|
| Primera apertura normal de Operador sin HKLM | Funciona para su perfil si dispone de dependencias; HKCU apunta al original. |
| Preparación elevada desde el perfil Administrador | Original intacto; copia y HKLM en ubicación compartida. |
| Apertura normal por error seguida de elevada | Migración del perfil cargado a HKLM sin limpieza manual. |
| Sesión nueva de Operador, sin apertura manual | Proceso ejecutándose desde Program Files, sin UAC. |
| Apertura manual de esa copia por Operador | No crea/modifica HKCU de inicio. |
| Tres reinicios | Archivo, HKLM e inicio real persisten. |
| PDF prescindible | Se abre y se elimina al cerrar. |
| Cambio ES/EN con avisos abiertos | Textos cambian y la preferencia de documentos se conserva. |

## Límites que deben comprobarse en destino

- UWF/FBWF, restauración de VM y políticas pueden perder/bloquear registro aunque
  el archivo sobreviva. No abrir manualmente antes de recoger evidencia tras reinicio.
- Si Descargas no existe al arrancar, crear el watcher puede fallar. El texto
  ACTIVO no mide salud del monitor ni disponibilidad real de la carpeta.
- La inicialización WebView2 correcta no demuestra que un PDF haya renderizado.
- El cierre de la app cancela visores, pero las tareas de limpieza son de fondo:
  comprobar archivos residuales si se sale mientras hay documentos abiertos.
- No hay límite explícito de visores/hilos ni rotación de logs en disco.
- No hay mediciones actuales certificadas de tiempo de arranque, CPU o RAM ni
  validación automática de inicio entre usuarios reales de la Wyse.
