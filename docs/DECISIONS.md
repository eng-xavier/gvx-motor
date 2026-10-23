# Registro de decisiones técnicas

Cada decisión indica su contexto, lo que se decidió y sus consecuencias. Si una decisión cambia,
no se borra: se añade una nueva que la reemplaza.

---

## D-001 · SDK de .NET 10 en modo privado (2026-10-23)

**Contexto.** El único SDK del equipo era el 8.0.400, y .NET 8 pierde soporte el 2026-11-10. Instalar el
SDK 10 en `C:\Program Files\dotnet` lo convertiría en el SDK por defecto de todo el equipo, y Visual Studio
2022 17.11 no puede cargar el SDK 10.0.4xx (requiere Visual Studio 18.0 o posterior).

**Decisión.** El SDK 10.0.402 (runtime 10.0.13) se extrae del zip oficial en `C:\Users\PC\sdks\dotnet10`. Antes
de usarlo se verificaron su huella SHA-512 y la firma digital de Microsoft. No se usó instalador, no se cambió
el registro y no se tocaron variables de entorno globales.

**Consecuencias.**
- El resto del equipo y Visual Studio 2022 siguen con el SDK 8.0.400, sin cambios.
- VS Code se abre con `tools\abrir-vscode.cmd`, que fija el SDK solo para esa sesión.
- Para ejecutar el `.exe` directamente hace falta `DOTNET_ROOT`; con `dotnet run` no.
- Las actualizaciones son manuales: se revisan con `dotnet sdk check` al empezar cada fase.
- Para desinstalarlo basta con borrar `C:\Users\PC\sdks\dotnet10`.

## D-002 · Se mantiene Windows 10 Pro 22H2 (2026-10-23)

**Contexto.** .NET 10 solo da soporte oficial a las ediciones Enterprise LTSC e IoT de Windows 10. La 22H2
(build 19045) comparte base con Windows 10 Enterprise LTSC 2021 (build 19044), que sí está soportada.

**Decisión.** El proyecto no exige Windows 11 ni se actualiza el sistema.

**Consecuencias.** .NET 10 funciona (prueba de humo superada), pero sin soporte oficial de Microsoft en esta
edición. Si apareciera un fallo del runtime específico del sistema, se documentará aquí.

## D-003 · Ubicación del repositorio (2026-10-23)

**Decisión.** El repositorio vive en `C:\Users\PC\source\repos\GVXMotor`.

**Motivos.** Está fuera de OneDrive, que sincronizaría `bin/` y `obj/` y podría bloquear archivos durante la
compilación. Además es una ruta corta: Windows tiene `LongPathsEnabled = 0`, así que ninguna ruta puede
superar 260 caracteres.

## D-004 · Formato de solución `.slnx` (2026-10-23)

El SDK 10 crea `.slnx` por defecto. Es XML legible, se edita fácilmente a mano y lo soporta la extensión C# de VS Code.

## D-005 · OpenGL 4.5 Core con comprobación al iniciar (2026-10-23)

OpenGL 4.5 incluye la depuración integrada (KHR_debug, en el núcleo desde 4.3) y el acceso directo a estado (DSA).
El código seguirá el estilo clásico de LearnOpenGL por claridad. Al iniciar, el editor comprobará la versión y,
si es menor que 4.5, terminará con un mensaje claro.

## D-006 · VS Code y la CLI de .NET (2026-10-23)

Visual Studio 2022 17.11 no puede compilar proyectos `net10.0`, y no se actualiza. Se usan VS Code con la
extensión C# y los comandos `dotnet`.

## D-007 · Cinco módulos con dependencias explícitas (2026-10-23)

Engine, Rendering, Assets, Editor y Tests, con las reglas de [ARCHITECTURE.md](ARCHITECTURE.md).

## D-008 · `System.Numerics` para las matemáticas (2026-10-23)

Viene incluido en .NET, aprovecha SIMD, mantiene a Engine libre de OpenTK y coincide con los tipos de ImGui.NET.

## D-009 · ImGui.NET 1.91.6.1 para la interfaz del editor (2026-10-23)

Incluye docking (verificado en su código generado). Limitaciones: no publica versiones desde enero de 2025 y no
trae integración con OpenTK, así que la escribiremos nosotros en `GVX.Editor/ImGuiBackend`. La alternativa es
Hexa.NET.ImGui, que incluye ImGuizmo; se revisará en la Fase 7. Se añadirá en la Fase 5.

## D-010 · xUnit v3 con Microsoft Testing Platform (2026-10-23)

**Contexto.** xunit.v3 4.x usa Microsoft Testing Platform v2. En el SDK 10, esa versión ya no admite el modo
VSTest de `dotnet test` (error "Testing with VSTest target is no longer supported...").

**Decisión.** `global.json` activa `"test": { "runner": "Microsoft.Testing.Platform" }`, como indica la
documentación oficial. Las pruebas se ejecutan con `dotnet test --solution GVXMotor.slnx`.

**Consecuencias.** `Microsoft.NET.Test.Sdk` y `xunit.runner.visualstudio` solo sirven para herramientas basadas
en VSTest. Se mantienen por compatibilidad, pero son candidatos a retirarse si no se necesitan.

## D-011 · Advertencias tratadas como errores (2026-10-23)

`TreatWarningsAsErrors` está activo desde el primer día: ninguna advertencia se oculta ni se acumula.

## D-012 · Idioma (2026-10-23)

Identificadores del código en inglés (convención de C#). Comentarios, documentación y mensajes de commit en español.

## D-013 · Dependencias solo cuando se necesitan (2026-10-23)

Gestión central de paquetes en `Directory.Packages.props`. Cada biblioteca se añade en la fase que la usa:
OpenTK en la Fase 2 e ImGui.NET en la Fase 5.

## D-014 · Git local con rama `main` (2026-10-23)

Por ahora no hay repositorio remoto. Cada fase terminada genera al menos un commit como punto de recuperación.

## D-015 · Subpaquetes de OpenTK 4.9.4 (2026-10-23)

`OpenTK.Windowing.Desktop` solo en `GVX.Editor` (ventana, entrada y GLFW 3.4) y `OpenTK.Graphics` solo en
`GVX.Rendering` (funciones de OpenGL). No se usa el metapaquete `OpenTK`, que añadiría audio y OpenCL.
OpenTK 5 sigue en versión preliminar y se descartó.

## D-016 · Contexto de depuración de OpenGL solo en Debug (2026-10-23)

En Debug se pide un contexto con la marca `Debug` y se activa `GLDebug`, con mensajes síncronos para que la
pila de llamadas señale el origen del error. En Release no se pide, porque puede ser más lento.

**Consecuencia.** Los errores de OpenGL solo se detectan automáticamente en Debug, así que las pruebas de
la ventana deben ejecutarse también en Debug.

## D-017 · Arranque verificable y códigos de salida (2026-10-23)

La ventana se crea oculta y solo se muestra si el contexto cumple OpenGL 4.5. El editor termina con códigos
definidos (0 correcto, 1 arranque fallido, 2 errores de OpenGL, 3 argumentos no válidos). La opción
`--exit-after-frames N` permite comprobar sin intervención humana que la ventana abre y cierra bien.

**Nota.** El driver de AMD devuelve exactamente la versión pedida (`4.5.0 Core Profile`). GLSL 4.60 indica que
la GPU admitiría 4.6, pero el motor se limita a 4.5 a propósito.

## D-018 · Textos visibles en español (2026-10-23)

Los mensajes que lee una persona (registro, errores, ayuda de la línea de comandos) van en español, como la
documentación. Los niveles del registro son `INFO`, `AVISO` y `ERROR`.
