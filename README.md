# Philips Document Flow (PDF)

Aplicación Windows para abrir automáticamente los PDF nuevos de Descargas y
eliminarlos después de consultarlos. C#, .NET 8, WinForms y WebView2.

## Uso en Administrador / Operador

1. Administrador hace **clic derecho → Ejecutar como administrador** sobre el EXE
   publicado nuevo. No necesita comandos ni PowerShell.
2. La app copia el archivo a `Program Files\PdfAutoViewer\PdfAutoViewer.exe`,
   configura permisos y HKLM. **El original permanece intacto**.
3. Operador inicia una sesión nueva: Windows debe abrir la copia compartida sin UAC.
   Si abre manualmente esa misma copia, la app consulta HKLM sin crear HKCU propio.

Sin preparación compartida, Operador también puede usar el EXE normalmente: registra
solo su HKCU y debe conservar el archivo en esa ubicación. Si Administrador lo abrió
primero sin elevar, puede volver a abrirlo con elevación para preparar el equipo;
se limpian las entradas anteriores de la app en perfiles cargados.

Fixed incluye .NET; Light requiere .NET 8 Desktop Runtime de la arquitectura del
paquete. Ambas requieren WebView2 disponible para Operador. La publicación objetivo
actual para Wyse es x86. Archivo y registro deben persistir en la imagen de la VM.

## Interfaz y documentos

La interfaz inicia en Español y permite English con el switch pequeño ES / EN
junto al título. Ayuda al pasar el cursor: «Idioma de la app» / «App language».
El nombre de la app se mantiene. El idioma de documentos (SPA, ENG o Any) es
independiente y comienza en SPA. La ventana no muestra el antiguo indicador de
registro de inicio automático.

El visor advierte a los 15 minutos y cierra a los 20. Al cerrar elimina el PDF;
no usar documentos irremplazables para probarlo. Cerrar la ventana principal solo
la oculta; para terminar la app, usar **Salir** en la bandeja.

## Documentación

- [Guía de preparación, uso portable y diagnóstico](deployment/Inicio_Administrador_Operador.txt).
- [Pruebas de inicio en Wyse y VM](StartupTesting.md).
- [Arquitectura, flujo y cobertura](Resumen.md).
- [Compilación y publicación](PdfAutoViewer/README.md).
- Manual técnico en [español](PdfAutoViewer/docs/Manual_Tecnico.tex) e
  [inglés](PdfAutoViewer/docs/Technical_Manual.tex), en LaTeX para pdfLaTeX/Overleaf.

## Desarrollo

```powershell
dotnet build PdfAutoViewer.sln
dotnet test PdfAutoViewer.Tests/PdfAutoViewer.Tests.csproj
dotnet run --project PdfAutoViewer
```

Desarrollar normalmente sin elevar. Los builds con DLL adyacente no preparan el
equipo automáticamente. Los paquetes publicados deben validarse en la Wyse con
una sesión real de Operador y reinicios; los tests no demuestran esa persistencia.
La versión de ensamblado sigue siendo 2.2.0. Documentación revisada el 16/10/2026.
`dist` y los ZIP/EXE de distribución son artefactos locales ignorados por Git.
