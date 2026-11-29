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

## D-019 · Shaders embebidos en la DLL y escritos en ASCII (2026-10-24)

**Decisión del usuario.** Los `.vert` y `.frag` del motor son recursos embebidos de `GVX.Rendering`, accesibles
con `ShaderLibrary`. Nunca fallan por la carpeta de trabajo; a cambio, cambiarlos exige recompilar.

Los shaders solo usan caracteres ASCII (comentarios en español sin tildes), porque algunos drivers rechazan otros
caracteres incluso en los comentarios. Una prueba automática lo vigila.

## D-020 · Fase 3 dividida en 3A y 3B (2026-10-24)

**Decisiones del usuario:**
- La Fase 3 se divide en 3A (triángulo 2D: shaders y buffers) y 3B (cubo 3D: matrices y profundidad), para que,
  si algo falla, se sepa en qué pieza.
- En la 3B se usará `glClipControl(ZERO_TO_ONE)`, incluido en OpenGL 4.5, para que las matrices de perspectiva de
  `System.Numerics` (profundidad de 0 a 1, estilo DirectX) funcionen sin matemática propia y con mejor precisión.
- En la 3B el cubo girará despacio según el tiempo transcurrido.

## D-021 · Control de recursos de GPU (2026-10-24)

`GLResources` cuenta los objetos duraderos (programas de shaders, VAO y buffers) que se crean y se liberan. Al
cerrar, si no coinciden, el editor lo registra como `[ERROR]`. El código de salida 2 pasa a significar "problemas
de OpenGL": errores del driver o recursos sin liberar.

## D-022 · Prueba de humo con lectura de píxeles (2026-10-24)

`--smoke-test` dibuja 30 fotogramas (o los que indique `--exit-after-frames`) y, en el último, antes de
`SwapBuffers`, lee el píxel central (debe tener la escena) y el de la esquina inferior izquierda (debe ser el
fondo, con una tolerancia de 2/255 por el redondeo a bytes). Si falla, el editor sale con código 4.

**Limitación.** Si otra ventana tapara la de GVX Motor durante la prueba, los píxeles leídos podrían no ser
fiables. Con la composición de escritorio de Windows esto no ha ocurrido en las pruebas.

**Actualización (Fase 4).** Desde la Fase 4 la esquina que se comprueba es una superior, ver D-035. Desde la 5A, a la
derecha y por debajo de la barra de menús, ver D-041.

## D-023 · Versión 0.&lt;fase&gt;.&lt;subfase&gt; (2026-10-24)

La Fase 3A es la versión 0.3.0 y la 3B será la 0.3.1. Las fases sin subfases mantienen el formato 0.&lt;fase&gt;.0.

## D-024 · Informes de fase en Word (2026-10-24)

**Petición del usuario.** La Fase 3A se documenta también en un documento de Word:
`docs/informes/GVX-Motor-Fase-3A.docx`.

**Cómo se hizo.** El `.docx` se genera escribiendo directamente su formato interno (OOXML) con un script de Node que
no usa paquetes externos, así que no hubo que instalar nada. Se verificó abriéndolo con Microsoft Word (oculto y en
solo lectura) y exportándolo a PDF para revisar cada página. La captura se obtiene con `PrintWindow`, que solo
copia el contenido de la ventana de GVX Motor y nunca el resto de la pantalla.

**Consecuencias.** Los `.docx` se guardan en Git como binarios (`.gitattributes`).

**Actualización (Fase 3B, indicación del usuario).** No se crean informes nuevos: cada fase se añade como una parte
más del documento existente `docs/informes/GVX-Motor-Fase-3A.docx`, que pasa a titularse "Informe de desarrollo".
La Fase 3B es la Parte II; la Parte I (Fase 3A) conserva su contenido. La exportación de verificación a PDF se hace
en un proceso aparte con límite de tiempo, porque una vez Word se atascó al exportar (no se pudo reproducir).
La Fase 4 es la Parte III, la 5A, la Parte IV y la 5B, la Parte V.

## D-025 · Búfer de profundidad de 24 bits, comprobado al arrancar (2026-10-24)

La ventana pide `DepthBits = 24` y `GLInfo` consulta cuántos bits dio realmente el driver (`GL_DEPTH` del framebuffer
por defecto). Si son menos de 24, el editor sale con código 1, porque sin búfer de profundidad el 3D se vería mal sin
que nada fallara de forma visible.

## D-026 · Uniforms validados al arrancar y por un test (2026-10-24)

Los nombres de las matrices (`u_Model`, `u_View`, `u_Projection`) están en `Renderer.RequiredUniforms`. Al arrancar,
`Shader.RequireUniforms` comprueba que el shader los tiene; si falta alguno, el editor sale con código 1 y el mensaje
nombra el uniform. Además, un test comprueba que el código del shader los declara.

## D-027 · Prueba de humo reproducible y específica (2026-10-24)

En `--smoke-test` el tiempo avanza 1/60 s por fotograma, así que la imagen final es siempre la misma, y el píxel
central debe coincidir **exactamente** con el color de una cara del cubo, no solo ser distinto del fondo.

**Limitación conocida.** Si el orden de los vértices se invierte, se ve el cubo por dentro y la prueba sigue pasando.
Ese error lo cubre el test unitario de orientación (ver CONCEPTS.md, sección 12).

**Actualización (Fase 4).** El cubo ya no gira, así que el paso de tiempo fijo desapareció: la imagen es reproducible
porque la escena está quieta y la prueba ignora el ratón y el teclado (ver D-035).

## D-028 · Números con punto decimal en el registro (2026-10-24)

Las coordenadas del registro se formatean con la cultura invariante (`FormattableString.Invariant`). Con la
configuración regional del equipo, "2,4" usaría coma decimal y se confundiría con las comas que separan coordenadas.

## D-029 · Cámara orbital con ángulos y distancia, sobre `Camera` (2026-10-31)

`OrbitCamera` guarda un objetivo, una distancia y dos ángulos, y calcula con ellos la posición de una `Camera` que
contiene. Así orbitar no puede cambiar la distancia ni acumular errores de redondeo, y el ángulo vertical se limita
con una sola comparación. `Camera` sigue siendo una cámara general: `Renderer` no sabe cómo se mueve.

**Límites.** Ángulo vertical de ±89° (a 90° la vista no está definida) y distancia de 1 a 60. Un test comprueba que
con esos valores el cubo no atraviesa el plano cercano ni la cuadrícula el lejano.

**Consecuencia.** El cubo deja de girar: en un editor los objetos están quietos y es la cámara la que se mueve.

## D-030 · De píxeles a movimiento en el Engine (2026-10-31)

`OrbitByPixels` y `PanByPixels` están en `OrbitCamera`, no en la ventana, aunque el arrastre venga del ratón. Reciben
números, así que el Engine sigue sin depender de la ventana, y los tests pueden comprobar lo que de verdad importa: que
la escena sigue a la mano y que un punto a la distancia del objetivo se mueve en pantalla justo lo que se movió el
cursor. La ventana solo decide qué botón hace qué.

## D-031 · El ratón se lee por eventos (2026-10-31)

La ventana usa `OnMouseMove` y `OnMouseWheel` en lugar de leer `MouseState` en cada fotograma. Ambos son correctos en
uso normal, pero `MouseState.Delta` lee la posición real del cursor del sistema, y comprobarlo obligaría a mover el
cursor del usuario. Por eventos, una prueba puede enviar mensajes solo a la ventana del editor con `PostMessage`.

**Cómo se prueba.** Cada arrastre se envía como una ráfaga. Si no, las posiciones enviadas se mezclan con las del cursor
real, que Windows entrega mientras la ventana tiene el ratón capturado, y aparecen saltos que en uso real no existen.

**Limitación.** Mayús + botón derecho no se puede probar así: GLFW consulta el estado físico de la tecla en cada ciclo
y la suelta si no está pulsada de verdad. Queda como prueba manual (4.5).

## D-032 · La tecla F encuadra el centro del cubo y conserva el ángulo (2026-10-31)

Como en Unity, encuadrar cambia el objetivo y la distancia, pero no el ángulo de la vista: el usuario no pierde la
orientación. El punto encuadrado es el centro del cubo, (0; 0,5; 0), que está justo encima del origen, y no el origen
exacto: así se orbita alrededor del objeto y la distancia mínima de 1 impide entrar en el cubo con la rueda. La
propuesta de la fase hablaba de "encuadrar el origen"; este matiz se decidió al implementarla.

## D-033 · Mallas de líneas con `MeshTopology` (2026-10-31)

`MeshData` acepta triángulos o líneas, valida que los índices vengan de 3 en 3 o de 2 en 2, y `GpuMesh` elige el tipo
de dibujo. La cuadrícula usa el mismo shader que el cubo, porque cada vértice ya lleva su color. Las líneas miden un
píxel: el perfil Core no garantiza otros grosores con `glLineWidth`. De lejos se ven dentadas porque aún no hay
suavizado.

## D-034 · `glPolygonOffset` para líneas sobre caras (2026-10-31)

La base del cubo y la cuadrícula están en el mismo plano. Mirando desde abajo, sus profundidades casi coinciden y el
redondeo decide píxel a píxel cuál gana, de modo que los ejes se veían punteados. `Renderer` activa
`GL_POLYGON_OFFSET_FILL` con `glPolygonOffset(1, 1)`, que retira un poco las caras rellenas y no afecta a las líneas.
Desde abajo, la cuadrícula está de verdad delante de la base, así que es la imagen correcta.

## D-035 · La prueba de humo usa la cámara para saber dónde mirar (2026-10-31)

Además del centro, `--smoke-test` calcula con `Camera.WorldToPixel` dónde debe verse cada punto: busca una línea roja
en (2,5; 0; 0), una azul en (0; 0; 2,5) y el fondo en la celda vacía (2,5; 0; −0,5). Así comprueba a la vez la
cuadrícula y las matrices, porque el cálculo en C# debe coincidir con lo que dibuja la GPU.

- **Búsqueda en un cuadrado de 5×5 píxeles:** la línea mide un píxel y el redondeo de la GPU puede desplazarla.
- **Esquina superior en lugar de inferior:** desde esta vista el borde superior queda por encima del horizonte y nunca
  tiene cuadrícula. La inferior ya no es fiable.
- **Sin ratón ni teclado durante la prueba:** así el usuario no puede alterar el resultado sin querer.

## D-036 · ImGui.NET 1.91.6.1 como dependencia (2026-10-31)

**Aprobada explícitamente por el usuario** al aprobar la Fase 5A. Se añade solo a `GVX.Editor`.

| Comprobación | Resultado |
|---|---|
| Firma del paquete | Válida: firmado por el repositorio NuGet.org |
| Vulnerabilidades conocidas | Ninguna (`dotnet list package --vulnerable --include-transitive`) |
| Licencia | MIT, leída en el commit exacto que indica el paquete; su `.nuspec` no la declara |
| Dependencias transitivas en .NET 10 | Ninguna: sus 3 dependencias ya vienen incluidas en .NET |
| `build/net40/ImGui.NET.targets` | Inofensivo: solo copia la DLL; se leyó antes de compilar y no se importa en .NET 10 |
| `cimgui.dll` (win-x64) | **Sin firma digital**, igual que `glfw3.dll` de OpenTK. SHA-256 `60EC992B…FA80B` |
| Compatibilidad con .NET 10 | El paquete llega hasta `net8.0`; se comprobó ejecutándolo en .NET 10 |

## D-037 · `UiRenderer` no conoce ImGui (2026-10-31)

Las reglas de arquitectura dicen que solo Rendering habla con la GPU y solo Editor conoce ImGui. Por eso el dibujo se
parte en dos: `UiRenderer` (Rendering) dibuja triángulos con textura y recorte a partir de direcciones de memoria y
números, e `ImGuiController` (Editor) traduce las listas de dibujo de ImGui a esas llamadas. Un test comprueba que
Rendering no referencia ImGui.

**Disposición de los vértices.** `UiVertex` documenta los bytes que espera la GPU y `ImGuiController` comprueba al
arrancar que `ImDrawVert` coincide. Si no, el editor sale con código 1 en lugar de dibujar basura.

## D-038 · Cada pasada de dibujo fija su propio estado (2026-10-31)

La escena necesita profundidad y descarte de caras; la interfaz, transparencia y recorte. En lugar de que la interfaz
tenga que dejarlo todo como estaba, `Renderer.BeginFrame` y `UiRenderer.Begin` fijan cada uno lo que necesitan. Así un
olvido en una pasada no puede estropear la otra. `BeginFrame` también apaga el recorte **antes** de `glClear`, porque
`glClear` lo respeta.

## D-039 · Decisiones pequeñas de la interfaz (2026-10-31)

- **Sin `imgui.ini`:** por defecto ImGui escribe ese archivo en la carpeta de trabajo. Se desactiva hasta decidir dónde
  guardar la disposición de los paneles. Hacerlo exige un puntero nativo, y es el único motivo de `AllowUnsafeBlocks` en
  `GVX.Editor`.
- **Sin teclado en la interfaz:** ningún elemento lo necesita todavía. Esc y F siguen en la ventana. Se añadirá cuando
  haya campos de texto (Fase 6).
- **"Acerca de" no es modal:** una ventana normal con su X; no hace falta bloquear el resto del editor.
- **`TextUnformatted`:** muestra el texto tal cual, sin interpretar ningún `%` como formato.

## D-040 · El ratón va primero a la interfaz (2026-10-31)

`OnMouseMove` y `OnMouseWheel` entregan el evento a ImGui y solo mueven la cámara si `WantCaptureMouse` es falso.
ImGui recuerda dónde empezó cada pulsación: un arrastre que empieza en la escena sigue siendo de la cámara aunque
cruce un panel, y uno que empieza en un panel nunca mueve la cámara.

**Actualización (Fase 5B).** Sustituida por D-045: ahora los paneles ocupan toda la ventana y `WantCaptureMouse` sería
siempre verdadero.

## D-041 · La prueba de humo comprueba la interfaz y la profundidad (2026-10-31)

- **Barra de menús:** su color exacto en el extremo derecho, donde no hay menús.
- **Letras:** en el primer menú debe haber píxeles del color del texto, pero menos del 15 %. Con transparencia ocupan
  un 8 %; sin ella se ven los rectángulos enteros de cada letra, un 21 %.
- **Panel:** el color de su fondo mezclado con el de la escena, en su margen izquierdo, donde no hay texto.
- **Esquina:** ahora a la derecha y por debajo de la barra de menús. Desde la 5B, una esquina superior del framebuffer.
- **Profundidad:** la cuadrícula se dibuja después del cubo, y un tramo del eje X que queda debajo del cubo no debe verse.
  Antes, sin prueba de profundidad, la imagen salía igual: el cubo convexo, dibujado al final, lo tapaba todo. Se
  descubrió provocando ese error.

## D-042 · Cómo se prueba la interfaz sin mover el cursor (2026-10-31)

Se siguen enviando mensajes solo a la ventana (D-031), pero la interfaz añade un problema: al recibir un
`WM_MOUSEMOVE`, GLFW llama a `TrackMouseEvent` y, como el cursor real no está sobre la ventana, Windows avisa enseguida
de que el ratón "salió". El editor se lo comunica a ImGui, que deja de ver el cursor sobre el panel. En uso real no pasa:
el cursor sí está ahí.

**Decisión.** Las comprobaciones de la interfaz se ejecutan en una compilación temporal sin esa línea, que después se
restaura comprobando su huella. No se añade una opción de prueba al editor ni se mueve el cursor del usuario.

**Consecuencia.** Esa línea concreta y el ratón real sobre la interfaz no quedan cubiertos por el script: son las pruebas
manuales 5A.2 a 5A.9. Que la salida sí funciona se vio de forma indirecta: con ella activa, ImGui dejaba de ver el cursor.

## D-043 · La Fase 5 se divide en 5A y 5B (2026-10-31)

La 5A pone la interfaz sobre la escena (versión 0.5.0). La 5B llevará la escena a un panel con paneles acoplables
(versión 0.5.1), lo que exige dibujar en una textura. Se aprueban por separado.

## D-044 · La escena se dibuja en un framebuffer (2026-10-31)

Para mostrar la escena dentro de un panel hay que dibujarla en una textura. `Framebuffer` tiene una textura RGBA8 y un búfer
de profundidad de 24 bits, y comprueba con `glCheckFramebufferStatus` que el driver los acepta: al arrancar sale con código 1,
y si dejara de ser válido durante el uso, con código 2.

- **Cambiar de tamaño conserva los objetos:** los recursos de GPU no cambian al mover el divisor, y el identificador de la
  textura que ya tiene ImGui sigue siendo válido.
- **Filtro sin suavizado:** cada píxel de la imagen ocupa un píxel del panel; así, además, la prueba de humo puede exigir el
  color exacto.
- **Si el panel no se ve, no se dibuja:** por ejemplo, cuando Estadísticas es la pestaña activa.
- **Se invierte la V al mostrarla:** OpenGL empieza las texturas por abajo e ImGui dibuja desde arriba.

**Consecuencia pendiente.** El búfer de profundidad de la ventana (D-025) ya no se usa, pero se sigue pidiendo y comprobando.
No estorba, y quitarlo no aporta nada ahora mismo.

## D-045 · La pulsación decide si el ratón es de la cámara (2026-10-31)

Con los paneles ocupando toda la ventana, `WantCaptureMouse` sería siempre verdadero. `OrbitCameraInput` (Engine, sin
dependencias y con tests) registra, para cada botón, si la pulsación empezó sobre la imagen de la escena: si es así, el
arrastre es de la cámara hasta soltar, aunque salga del panel; si no, nunca lo es. La rueda solo actúa con el cursor sobre la
imagen. "Sobre la imagen" lo dice `ImGui.IsItemHovered()`, que ya tiene en cuenta si otra ventana o un menú la tapa.

**Desplazar usa la altura del panel,** no la de la ventana: si no, la escena no seguiría exactamente al cursor.

**Los paneles flotantes solo se mueven por su título** (`ConfigWindowsMoveFromTitleBarOnly`): arrastrar sobre la escena flotante
nunca debe mover su ventana.

## D-046 · Disposición inicial con `DockBuilder` (2026-10-31)

ImGui.NET ofrece el acople, pero no las funciones que crean una disposición por código, aunque sí están en `cimgui.dll`. Se
declaran en `ImGuiBackend/DockBuilder.cs`.

- **Títulos en UTF-8:** ImGui identifica las ventanas por los bytes de su título. Con otra codificación, "Estadísticas" no
  coincide y el panel no se acopla. Un error provocado lo confirmó.
- **Un valor interno:** `ImGuiDockNodeFlags_DockSpace` (`1 << 10`) no está en el enumerado público. Si cambiara al actualizar
  ImGui.NET, la prueba de humo avisaría, porque comprueba que los paneles están acoplados y en su sitio.
- **Si faltan las funciones:** aviso en el registro, y los paneles arrancan flotando.
- **No se guarda:** cada arranque empieza igual y `imgui.ini` sigue desactivado hasta la Fase 8.
- **Acople desactivado:** llamar a estas funciones sin `DockingEnable` hace fallar a `cimgui` con un acceso inválido. No se protege,
  porque solo puede ocurrir quitando esa línea del código.

## D-047 · Prueba de humo en dos pasos, en su propia clase (2026-10-31)

`EditorSmokeTest` sale de `EditorWindow`, que crecía demasiado, y comprueba en dos momentos:

1. **La escena, con su framebuffer activo:** lo de siempre, más que la proporción de la cámara coincida con la del panel. Ese error
   no se ve en los píxeles, porque tanto el dibujo como el cálculo usan la misma cámara.
2. **La ventana ya compuesta:** barra, letras y fondo del panel; paneles acoplados, con las estadísticas a la derecha; y que
   cada píxel leído de la escena se vea igual en su lugar del panel. Así se detecta una imagen invertida, desplazada o ausente.

## D-048 · Pruebas con el ratón y el teclado reales (2026-10-31)

El usuario dejó su equipo a disposición para hacer pruebas ("utiliza mi pc"). Eso permitió usar `SetCursorPos`, `mouse_event` y
`keybd_event` en lugar de mensajes a la ventana, y cerrar las limitaciones de D-031 y D-042. Los scripts no forman parte del
repositorio. Salvaguardas:

- Antes de cada pulsación comprueban que la ventana bajo el cursor es la del editor y que está en primer plano.
- Si el cursor no está donde lo dejaron, se detienen: alguien más lo está usando.
- Al terminar sueltan botones y teclas, cierran el editor y devuelven el cursor a su sitio.

**Solo con permiso expreso.** Si el usuario está trabajando en el equipo, se siguen usando mensajes a la ventana (D-031, D-042). El
permiso no cambia las demás reglas: no se instala nada ni se tocan configuraciones globales u otros proyectos.

## D-049 · Modelo de escena: `GameScene`, `GameObject` y `Component` (2026-10-31)

Se sigue el modelo de D-005 (al estilo de Unity): un objeto tiene nombre, `Transform` y componentes. El primer componente,
`MeshRenderer`, dice qué malla se dibuja.

- **`GameScene`, no `Scene`:** el espacio de nombres ya se llama `GVX.Engine.Scene`. Una clase igual obligaría a escribir
  `Scene.Scene`, y desde `GVX.Tests.Engine.Scene` el nombre apuntaría al espacio de nombres de las pruebas.
- **Cada objeto tiene un `Id`:** los nombres se pueden repetir, así que la interfaz distingue las filas por ese número.
- **La cuadrícula no es un objeto.** Es una ayuda del editor: no se selecciona, no se guarda y un juego no la tendría.

## D-050 · `SceneEditor`: un solo camino para crear, seleccionar y eliminar (2026-10-31)

El menú, la tecla Supr y la prueba de humo usan la misma clase, que está en el Engine por la misma razón que `OrbitCameraInput`:
así se puede probar sin ventana. No registra mensajes, porque los tests comparten la consola; eso lo hace la interfaz.

- **Lo nuevo no nace dentro de otro objeto.** `FindFreeSpot` avanza desde el punto que se está mirando hasta encontrar sitio. Si no,
  crear una esfera en el centro de un cubo parecería no hacer nada.
- **Una malla por forma:** `SceneEditor` guarda una `MeshData` de cada forma y `SceneRenderer` sube cada una a la GPU la primera vez
  que hace falta. Eliminar objetos no libera mallas: son tres, y se liberan al cerrar.
- **Limitación conocida:** como solo se avanza en X, tras varios objetos el siguiente queda fuera de la vista. Se selecciona en la
  jerarquía y se pulsa F.

## D-051 · Los cambios de selección esperan al final del fotograma (2026-10-31)

ImGui da por terminado el campo del nombre con el mismo clic que elige otro objeto, y es en ese fotograma cuando el nombre se aplica.
La jerarquía se dibuja antes que el inspector: si la selección cambiara al instante, el nombre escrito para el objeto A acabaría en
el objeto B. Por eso el clic deja la selección pendiente y se aplica al terminar de declarar la interfaz. Un error provocado y la
prueba `nombre-y-cambiar-de-fila` lo comprueban.

Los números de posición, rotación y escala no tienen ese riesgo: se aplican con cada tecla, y la pulsación en otra fila termina
el campo antes de que se dibuje el inspector. La prueba `posicion-y-cambiar-de-fila` lo confirma, y pasa también con ese error provocado.

## D-052 · Rotación en grados en `Transform` (2026-10-31)

El cuaternión sigue siendo la verdad; `RotationDegrees` es la forma de editarlo. El orden de los giros es Z, luego X y luego Y, el de
`CreateFromYawPitchRoll`, que deja Y como giro alrededor de la vertical.

**Se conserva lo escrito.** Convertir a grados en cada fotograma haría que un 200 se volviera −160 mientras se edita. Por eso `Transform`
guarda los grados tal como llegaron, y solo los recalcula si alguien cambia directamente el cuaternión.

## D-053 · Escala negativa: se invierte el sentido de las caras (2026-10-31)

El Inspector admite escalas negativas, y un número impar de ellas refleja el objeto: sus triángulos pasan a verse en sentido
contrario y el descarte de caras eliminaría justo las delanteras. `Renderer.Draw` lo detecta con el signo del determinante y cambia
`glFrontFace`. La prueba de humo dibuja un plano reflejado, que no se vería sin esto. Una escala 0 se admite: el objeto se aplana.

## D-054 · Teclado en la interfaz (2026-10-31)

Cierra la limitación de D-039, porque el campo del nombre lo necesita. `OnKeyDown` y `OnKeyUp` entregan las teclas a ImGui, y
`OnTextInput`, los caracteres, que son cosas distintas: una tecla no dice qué letra sale con cada distribución de teclado.

- **Mientras se escribe, el teclado es del campo** (`WantTextInput`): Esc cancela el texto en lugar de cerrar, F es una letra y Supr borra
  caracteres.
- **El nombre se aplica al terminar:** un nombre a medias no aparece en la jerarquía, y uno vacío se descarta.
- **`%` en los nombres:** `TreeNodeEx` trata el texto como un formato de printf, y "50%d" podría hacerlo fallar. Se duplica cada `%`.
- **Portapapeles:** no se comprobó Ctrl+C ni Ctrl+V, porque probarlo sobrescribiría el portapapeles del usuario. Es una prueba manual.

**Esc sigue cerrando el editor** cuando no se está escribiendo. Sin nada que guardar aún no hay riesgo real de perder trabajo, pero habrá
que revisarlo en la Fase 8.

## D-055 · Padres e hijos: el `Transform` es relativo al padre (2026-10-31)

Cada objeto guarda su posición, rotación y escala respecto a su padre, y `WorldMatrix` las combina con las de sus antepasados. Se
calcula cada vez en lugar de guardarla: con pocos objetos es barato, y así nunca queda desactualizada. Si algún día se mide un problema
de rendimiento, se añadirá una caché.

- **`GameScene.Objects` sigue siendo la lista completa**, y `Roots`, la de los objetos sin padre. El dibujo y el clic recorren la primera;
  la jerarquía, la segunda.
- **Cambiar de padre no mueve el objeto en el mundo:** se recalculan sus valores respecto al nuevo padre. Es lo que se espera al
  reorganizar la jerarquía. Hay dos excepciones, documentadas en `SetParent`. Con un padre de escala 0, esa matriz no tiene inversa y el
  objeto se mueve. Y un objeto girado dentro de un padre con escala desigual queda inclinado, algo que no cabe en una posición, una rotación y
  una escala: conserva su posición, pero su forma puede cambiar.
- **`Matrix4x4.Decompose` falla con la inclinación, no con la escala 0.** Lo descubrió una prueba que daba por hecho lo contrario.
- **Eliminar se lleva la rama entera,** y sin deshacer no se puede recuperar. Deshacer llega en la Fase 7.
- **Objeto vacío en el menú Crear:** no estaba en la propuesta, pero sin él no hay forma de agrupar objetos sin que uno de ellos sea el padre.
- **Soltar en la jerarquía:** ImGui avisa de que se soltó algo devolviendo un puntero, y comprobar si es nulo exige un método `unsafe`. Es el
  segundo uso de `AllowUnsafeBlocks` en el editor, junto con el de desactivar `imgui.ini`.

## D-056 · Selección con un rayo, no con un color por objeto (2026-10-31)

Hay dos formas habituales de saber qué hay bajo el cursor: dibujar cada objeto con un color propio en una textura oculta y leer el píxel,
o lanzar un rayo. Se elige el rayo (`Camera.PixelToRay` y `ScenePicker`, con el algoritmo de Möller-Trumbore): está en el Engine, se puede probar
sin GPU y solo cuesta algo cuando se hace clic. Con mallas muy grandes habrá que añadir una estructura de aceleración, pero hoy no hace falta.

**Sigue las reglas del dibujo:** gana lo más cercano, las caras traseras no cuentan (un plano no se elige por debajo, porque ahí no se ve) y en
objetos reflejados se invierte el sentido. La prueba de humo comprueba que cada punto elige lo que se ve en él. Un objeto vacío no se puede elegir
en la escena, porque no se ve: se elige en la jerarquía.

## D-057 · Resaltado: la caja del objeto, en blanco (2026-10-31)

El objeto seleccionado se rodea con las 12 aristas de su caja. Es un cubo de líneas (`Primitives.CreateWireCube`) y `MeshRenderer.BoundsMatrix`
lo lleva a su sitio, así que no hace falta un shader ni un búfer nuevos.

- **Respeta la profundidad:** las aristas tapadas no se ven, así que no parece una jaula por delante del objeto. A cambio, si otro objeto lo tapa
  por completo, el resaltado tampoco se ve; para eso está la fila de la jerarquía.
- **Blanco** porque el naranja, el color habitual en otros editores, coincide con una cara del cubo.
- **Un objeto vacío no se resalta,** porque no tiene malla.

## D-058 · Deshacer: cada cambio guarda cómo hacerse y cómo revertirse (2026-10-31)

`EditHistory` son dos pilas de `EditCommand`, y cada comando lleva dos acciones: volver a hacer el cambio y revertirlo. Se descartó guardar una
copia de toda la escena en cada paso: es más sencillo, pero gasta memoria sin necesidad y exigiría copiar objetos, lo que rompería las referencias
a ellos.

- **Todo pasa por `SceneEditor`,** así que lo que no pasa por él no se puede deshacer. Es la razón de que exista: el menú, las teclas, los manipuladores
  y la prueba de humo usan el mismo camino.
- **Un objeto eliminado no se destruye:** queda guardado en el comando con todo lo que colgaba de él. Al deshacer vuelve el mismo objeto, con su número
  y en su lugar entre sus hermanos. Por eso el historial tiene un límite de 200 pasos: los más antiguos se olvidan y liberan esa memoria.
- **Un arrastre es un solo paso.** Se guarda cómo estaba el objeto al empezar y se anota al soltar.
- **`TransformState` guarda también los grados:** si no, deshacer convertiría un 200 en −160.
- **Seleccionar no se deshace,** igual que en la mayoría de los editores sencillos. Pero deshacer sí selecciona el objeto afectado, para que se vea qué cambió.
- **El cubo inicial no se puede deshacer:** es el punto de partida.
- **Mientras se escribe, Ctrl+Z es del campo,** que tiene su propio deshacer de texto. Y durante un arrastre no hace nada: cambiaría lo que se está editando.

## D-059 · Manipuladores: la lógica en el Engine y el dibujo con la interfaz (2026-10-31)

`TransformGizmo` no sabe nada de la ventana: recibe rayos y píxeles, y por eso se puede probar sin abrirla. Las asas se dibujan con la lista de dibujo de
ImGui, encima de la imagen de la escena, y no con OpenGL en el framebuffer.

- **Ventaja:** siempre se ven, aunque otro objeto tape al seleccionado, y no hacen falta ni shaders ni mallas nuevos.
- **Inconveniente:** no están en profundidad, así que las partes traseras de un anillo se ven igual que las delanteras.
- **Se ven siempre del mismo tamaño:** su longitud se calcula según la distancia a la cámara.
- **Mover y rotar usan los ejes del mundo; escalar, los del objeto,** porque un objeto solo se puede estirar a lo largo de los suyos sin quedar inclinado. No hay
  opción para mover en los ejes del objeto.
- **Cada paso calcula desde el inicio del arrastre,** y no desde el paso anterior: los errores de redondeo no se acumulan, y volver al punto de partida deja el
  objeto donde estaba.
- **Rayo casi paralelo:** visto un eje de frente o un anillo de canto, un píxel de ratón sería un salto enorme. Ahí el arrastre se detiene hasta que el rayo vuelve a
  dar un valor fiable.
- **Escalar no pasa de cero:** un solo arrastre no baja del 1 %. Aplanar un objeto del todo lo dejaría sin ejes propios. Con el Inspector sí se puede.
- **El asa gana a lo que hay detrás:** un clic sobre un asa la coge, aunque detrás haya otro objeto.
- **Esc cancela el arrastre** y devuelve el objeto a como estaba. No cierra el editor.
- **Teclas W, E y R,** las mismas que en Unity, para que quien venga de allí no tenga que aprender otras.

## D-060 · Formato de escena: JSON legible, con versión (2026-11-07)

Una escena se guarda en un archivo `.gvxscene` de texto JSON, escrito y leído con `System.Text.Json`, que viene con .NET: no hay dependencias
nuevas. Se descartó un formato binario: ocupa menos, pero no se puede leer, editar a mano ni comparar en Git, y hoy las escenas son pequeñas.

- **Cabecera:** `"format": "gvx-scene"` y `"version": 1`. Un archivo de una versión más nueva se rechaza con un mensaje claro en lugar de leerse a medias.
- **Lista plana en el orden de la jerarquía:** cada padre va antes que sus hijos, y los hermanos en su orden. Cada objeto lleva un `id` que solo vale
  dentro del archivo, y sus hijos lo citan en `"parent"`. Como el padre siempre va antes, un archivo no puede describir un ciclo. Se descartó anidar
  los hijos dentro del padre: con jerarquías hondas, el JSON sería igual de hondo.
- **Al abrir, los objetos se crean de nuevo:** reciben números nuevos, y el orden de creación pasa a ser el de la jerarquía. Ninguno de los dos se ve en el editor.
- **Números en una línea** (`"position": [0, 0.5, 0]`) y con el texto más corto que vuelve al mismo `float` (formato `"R"`): ningún valor cambia al
  guardar y abrir, ni en un solo bit. Un test lo comprueba con miles de números al azar.
- **Acentos tal cual** y saltos de línea `\n`, para que el archivo se lea bien y no cambie al pasar por Windows.
- **No se guardan** la cámara, la selección, el historial ni los paneles: son del editor, no de la escena.

## D-061 · Un archivo de escena es un dato que no es de fiar (2026-11-07)

Un archivo se puede editar a mano, estropearse o venir de otra persona. Por eso se lee propiedad a propiedad con `JsonDocument`, sin convertirlo
automáticamente en objetos de C#:

- **Lista cerrada de componentes:** el archivo elige entre los que el motor conoce (hoy, solo `MeshRenderer`). Nunca se crea "la clase que diga el
  archivo": esa función, que tienen algunos serializadores, permite a un archivo malintencionado ejecutar código.
- **Una propiedad desconocida o repetida es un error:** suele ser una errata (`"scael"`) que, si se ignorara, haría perder un valor sin avisar.
- **Límites:** 16 MB, 100 000 objetos, 256 niveles de jerarquía y 127 bytes por nombre, los mismos que admite el campo Nombre. Los niveles importan:
  varias partes del motor recorren la jerarquía de forma recursiva, y una cadena de miles de hijos agotaría la pila y cerraría el programa de golpe.
- **Números finitos, nombres sin caracteres de control, ids únicos y padres existentes.**
- **Nada a medias:** la escena se lee entera aparte y solo sustituye a la actual si todo es correcto. Un error explica qué objeto y qué propiedad fallan.
- **Lo que se guarda se puede abrir:** al guardar se aplican las mismas reglas. Un nombre con un tabulador o un número infinito no se guardan, en lugar de
  producir un archivo que luego no se podría abrir.

## D-062 · Las mallas básicas tienen una clave (2026-11-07)

El archivo no copia los vértices: dice `"mesh": "cube"`. `BuiltinMeshes` guarda las tres mallas compartidas, que antes estaban en `SceneEditor`, y traduce
entre clave y malla. La clave se busca por la instancia: un cubo creado aparte, aunque sea igual, no es una forma básica y no se puede guardar. Cuando lleguen
los modelos (Fase 10), una malla importada necesitará otra clave: la ruta de su archivo.

## D-063 · Se guardan el cuaternión y los grados (2026-11-07)

Si solo se guardara el cuaternión, un 200 escrito en el Inspector volvería como -160 (D-052). Se guardan los dos. **Manda el cuaternión**, que es lo que se
dibuja: si los grados no describen el mismo giro (con medio grado de margen), por ejemplo porque alguien los cambió a mano, se recalculan y queda un aviso
que el editor muestra al abrir. `"rotationDegrees"` es opcional para quien escriba un archivo a mano.

## D-064 · Guardado seguro: un temporal que sustituye al anterior (2026-11-07)

`SafeFile` escribe primero un archivo temporal en la misma carpeta, lo lleva al disco y después lo pone en lugar del anterior con un cambio de nombre, que el
sistema de archivos hace de una vez. Si algo falla a medias (el disco se llena, el programa se cierra, el archivo está abierto en otro programa), el archivo
anterior sigue entero y el temporal se borra. Un test simula un fallo a mitad de la escritura. Lo que no se puede probar es un corte de luz: para eso está
el paso de llevarlo al disco antes de cambiar el nombre.

## D-065 · Cambios sin guardar y "¿Guardar los cambios?" (2026-11-07)

- **El historial sabe si hay cambios:** cada cambio anotado recibe un número que no se repite y que nombra el estado en que deja la escena. Guardar recuerda el
  estado actual. Si se deshace hasta el punto guardado, el `*` del título desaparece; un cambio nuevo lleva un número nuevo, así que nunca se confunde con el
  guardado. Si el estado guardado se olvida por el límite de 200 pasos, ya no se puede volver a él.
- **`SceneDocument` en el Engine:** decide qué hacer con Nuevo, Abrir, Guardar, Guardar como y Salir. Lo que necesita del editor (elegir archivos, leerlos,
  escribirlos y preguntar) lo pide por `ISceneDocumentHost`. Así la parte que evita perder trabajo se prueba sin ventanas ni archivos, con un editor de mentira.
- **Antes de perder cambios se pregunta:** Guardar, No guardar o Cancelar. Si se elige guardar y no se llega a guardar (se cancela el diálogo o falla), no se
  sigue adelante. Mientras se espera la respuesta no se atiende ninguna otra orden.
- **Esc ya no cierra el editor.** Cierra lo que anunciaba D-054: con escenas que guardar, cerrar sin querer perdería trabajo. Esc cancela lo que se esté
  haciendo: un texto, un arrastre o la pregunta. Para cerrar quedan la X de la ventana, Alt+F4 y Archivo → Salir, que pasan por la misma pregunta.
- **Las pruebas automáticas no preguntan:** con `--exit-after-frames` o `--smoke-test`, el editor se cierra sin preguntar, porque nadie puede responder.
- **Nuevo** pone la misma escena que al arrancar (un cubo), y **Nuevo** y **Abrir** devuelven la cámara a la vista inicial.

## D-066 · El diálogo de Windows para elegir archivos (2026-11-07)

Se usan `GetOpenFileNameW` y `GetSaveFileNameW` de `comdlg32`, los diálogos de siempre de Windows, por `DllImport` y sin código `unsafe`. Se descartó un explorador
de archivos propio hecho con ImGui: es más código y más incómodo, aunque no dependería de Windows (D-002 ya fija Windows como sistema).

- **`[STAThread]`:** el diálogo funciona mejor en un hilo STA. Las instrucciones de nivel superior no admiten ese atributo, y por eso `Program.cs` pasó a tener un `Main`.
- **Se abre fuera del fotograma de la interfaz:** el menú solo anota la orden, y el editor la atiende después de presentar la imagen. Mientras el diálogo está abierto,
  el editor espera y no se redibuja.
- **`OFN_NOCHANGEDIR`:** sin ella, el diálogo cambiaría la carpeta de trabajo del programa. **`OFN_DONTADDTORECENT`:** el archivo no se añade a "Recientes".
- **Lo que hace Windows por su cuenta:** recuerda en el perfil del usuario la última carpeta usada en estos diálogos, como con cualquier programa.
- **El editor no crea carpetas ni asocia `.gvxscene` con él:** asociar una extensión cambiaría el registro de Windows. Para abrir una escena al arrancar está
  `--scene <ruta>`; si no se puede abrir, el editor sale con código 1 y explica por qué. No se combina con `--smoke-test`, que prepara su propia escena.

## D-067 · La prueba de humo pasa la escena por el formato de archivo (2026-11-07)

Tras preparar sus objetos, la prueba de humo escribe la escena con el formato de los archivos, la lee en una escena nueva y sigue con la copia. Todas las
comprobaciones de píxeles se hacen sobre lo leído: si guardar o abrir perdiera una escala, un padre o una malla, la imagen no sería la esperada. Además compara
objeto a objeto, con su propio código, el original y la copia. Se hace en memoria; el disco lo prueban los tests.

## D-068 · La Fase 9 se divide en 9A y 9B (2026-11-07)

**9A, luz y materiales de color,** no necesita dependencias nuevas. **9B, texturas,** necesita leer imágenes PNG, y eso exige decidir entre una biblioteca
(StbImageSharp) o un lector propio. Separarlas deja esa decisión para cuando toque y permite verificar la luz antes de añadir imágenes.

## D-069 · Iluminación Blinn-Phong por píxel (2026-11-07)

El color de cada punto es la luz ambiente más, por cada luz, una parte difusa (el coseno del ángulo entre la normal y la luz) y un reflejo (Blinn-Phong: la
dirección intermedia entre la luz y el ojo comparada con la normal). Se descartó PBR, el modelo de Unity y Unreal: más realista, pero bastante más complejo.

- **Por píxel:** el shader de fragmentos hace el cálculo en cada píxel con la normal interpolada y normalizada. Por vértice sería más barato, pero los reflejos
  se verían a trozos en mallas de pocos vértices.
- **Hasta 4 luces,** las primeras en el orden de la jerarquía. Las Estadísticas avisan si hay más. Para más, harían falta otras técnicas (Fase 11 o después).
- **Una escena sin luces usa una luz por defecto,** direccional y blanca, que llega a las tres caras visibles del cubo inicial con fuerzas distintas. Así nada se
  ve negro y la escena de arranque sigue siendo solo el cubo. Una escena con alguna luz, aunque esté a 0, ya no la usa.
- **Luz ambiente por escena,** 0,25 por defecto, editable con el Inspector sin objeto.
- **Atenuación de las puntuales:** `(1 - (d / alcance)²)²`, limitada entre 0 y 1. Llega a 0 justo en el alcance, sin cortes.
- **Sin corrección de gamma:** los colores se escriben tal cual en la imagen. Es más sencillo y la prueba de humo compara números exactos, pero los degradados
  se ven algo más oscuros que en motores con sRGB. Queda como limitación conocida.
- **`Lighting` en el Engine hace el mismo cálculo en C#.** No dibuja nada: sirve para comprobar lo que dibuja la GPU.

## D-070 · Material dentro de cada objeto (2026-11-07)

Cada `MeshRenderer` tiene su `Material`: un color y un brillo de 0 a 1. Cambiar el de un objeto no afecta a otro. Los materiales compartidos en archivos propios,
para que diez objetos usen el mismo, quedan para más adelante.

- **Color final = color del vértice × color del material × luz.** Con el blanco por defecto, el cubo conserva sus caras de colores.
- **Un solo número para el brillo:** decide a la vez la intensidad del reflejo (igual al brillo) y su tamaño (exponente de 2 a 256). Es menos realista que
  separarlos, pero más fácil de ajustar. Por defecto, 0,25.

## D-071 · Las luces son un componente (2026-11-07)

`Light` se añade a un objeto, como `MeshRenderer`. Una direccional ilumina hacia el `-Y` local girado como su objeto: sin girar, hacia abajo. Una puntual está
donde esté su objeto. Así se mueven y se giran con los manipuladores de siempre y pueden colgar de otros objetos.

- **Una direccional nueva nace inclinada** (50° y 35°), para que ilumine lo que se ve desde la vista inicial.
- **Un icono en la escena:** un círculo del color de la luz y, en las direccionales, una flecha hacia donde iluminan. El icono se puede pulsar para elegir la luz,
  porque una luz no tiene malla y no se podría elegir de otro modo. Gana a lo que haya detrás, como las asas.

## D-072 · La matriz de normales se calcula en la CPU (2026-11-07)

Las normales no pueden usar la matriz del modelo: si un objeto se estira en un eje, dejarían de ser perpendiculares a la superficie. Se usa la traspuesta de la
inversa de la parte de giro y escala (`Transform.NormalMatrix`), calculada en C# una vez por objeto y enviada como `mat3`. Calcularla en el shader repetiría la
inversa en cada vértice. Un objeto aplastado (escala 0) no tiene inversa y usa la identidad. La prueba de humo aplasta la esfera para que este error se note.

## D-073 · Dos shaders: con luz y sin luz (2026-11-07)

`lit_color` dibuja los objetos y `vertex_color` lo que no se ilumina: la cuadrícula y el resaltado. El vértice pasa a tener posición, color y normal (36 bytes);
las líneas dejan la normal en cero y el shader sin luz no la lee.

## D-074 · Formato de escena, versión 2 (2026-11-07)

Añade `"ambient"` a la escena, `"color"` y `"glossiness"` al `MeshRenderer` y el componente `Light` (`"kind"`, `"color"`, `"intensity"`, `"range"`). Se escribe siempre
la versión 2; la 1 se sigue leyendo, y lo que le falta toma los valores por defecto. Cada tipo de componente admite solo sus propiedades: un `"range"` en un
`MeshRenderer` es un error, no un dato ignorado. Los colores deben estar entre 0 y 1; el brillo, entre 0 y 1; la intensidad, entre 0 y 100; y el alcance, entre 0
(sin incluir) y 10 000.

## D-075 · Una edición del Inspector es un solo paso de deshacer (2026-11-07)

El color, el brillo, la intensidad, el alcance y la luz ambiente se anotan cuando termina la edición: el ratón está suelto y no se está escribiendo en ningún
campo. Así un arrastre por el selector de color, por largo que sea, se deshace de una vez. No basta con que el campo deje de estar activo, porque el selector de
color es una ventana aparte. Mientras una edición está abierta, los atajos no actúan.

## D-076 · La prueba de humo calcula cada color iluminado aparte (2026-11-07)

Para cada punto que comprueba, lanza el rayo del centro del píxel, lo corta con la cara del objeto (o con la esfera, en su propio espacio) y calcula el color con
`Lighting.Shade`. La GPU lo calcula con el shader. Si no coinciden, falla algo del dibujo: la normal, la matriz de normales, una luz, el material... La escena de prueba
tiene una luz de cada clase, un material teñido y brillante, luz ambiente propia y una esfera aplastada. Además comprueba que la luz puntual cambia de verdad el
color del plano: si no, la prueba no notaría que el shader la ignora.

- **Tolerancia de 3/255** en las caras planas y de 0,03 en la esfera, cuyo color y cuya normal se interpolan entre vértices. En este equipo coinciden byte a byte.
- **Qué no detecta:** un error en `Lighting.Collect` (qué luces se usan), porque lo usan tanto el dibujo como el cálculo. Eso lo cubren los tests.

## D-077 · Lector de PNG propio (2026-11-14)

Las texturas de la Fase 9B necesitan leer imágenes PNG. Se escribe un lector propio en `GVX.Assets` (`Images/PngReader`), sin dependencias nuevas: la
descompresión la hace `ZLibStream`, que viene con .NET. Lo decidió el usuario ("Lector propio") entre estas opciones, comprobadas ese día en NuGet y GitHub:

| Opción | A favor | En contra |
|---|---|---|
| StbImageSharp 2.30.16 | Madura (1,6 millones de descargas), licencia Unlicense o MIT, lee también JPG, BMP y TGA | Es código C traducido que trabaja con punteros (`AllowUnsafeBlocks`): un archivo mal formado podría leer o escribir fuera de su memoria. Su autor recomienda ya otra biblioteca |
| StbImageNext 1.1.0 | Se presenta como la versión segura de la anterior | Dos semanas de vida y unas 1100 descargas; no explica qué cambió |
| **Lector propio** | C# seguro, que comprueba cada acceso; ninguna dependencia; se aprende el formato | Solo PNG; hay que probarlo a fondo (ver D-080) |

- **Lee todo el formato:** gris, color, paleta y transparencia (bloque tRNS), de 1 a 16 bits por muestra, **también con entrelazado** (Adam7). La propuesta de la
  fase dejaba fuera el entrelazado; se incluyó porque eran pocas líneas más y así no hay ningún PNG válido que el motor no abra.
- **Lo que no hace:** no aplica la gamma ni los perfiles de color del archivo (el motor todavía no corrige la gamma, D-069) y de un PNG animado solo lee la
  imagen principal. Los JPG llegarán, si hacen falta, con los modelos glTF (Fase 10), y esa decisión se toma entonces.
- **Un escritor mínimo** (`PngWriter`): siempre color con alfa de 8 bits, sin filtros ni entrelazado. Sirve para las pruebas y para guardar imágenes exactas.
- **`ImageFile`** lee y guarda archivos, con el mismo guardado seguro de las escenas (`SafeFile`) y los mismos mensajes en español. Lo que explicaba los fallos
  del sistema de archivos en `SceneFile` pasó a `FileProblems`, compartido.

## D-078 · Una imagen es un dato que no es de fiar (2026-11-14)

Igual que un archivo de escena (D-061), una imagen llega de fuera: puede estar dañada o preparada para hacer fallar al programa. La regla del lector:
**todo lo que decide el color de un píxel tiene que ser correcto, y lo que no se usa se ignora.**

- **Límites antes de reservar memoria:** 4096 × 4096 píxeles (`ImageData.MaxSize`: 64 MB con 4 bytes por píxel) y 64 MB de archivo. El tamaño lo dice el
  archivo, y puede decir 4000 millones de píxeles de lado.
- **Nunca se descomprime más de lo que la cabecera anuncia.** Se trabaja fila a fila y se pide a zlib justo lo necesario, así que una "bomba de descompresión"
  (100 MB de ceros en 100 KB) se rechaza con solo ver que sobra un byte. Y unos datos comprimidos demasiado pequeños para el tamaño anunciado (zlib comprime como
  mucho 1032 veces) se rechazan antes de reservar la imagen.
- **Es un error, con su explicación:** una suma de comprobación que no cuadra en cualquier bloque (también en los que no se usan), una cabecera imposible, una
  paleta que falta, está repetida o llega tarde, un píxel que nombra un color que la paleta no tiene, un filtro que no existe, datos de menos o de más para el
  tamaño, bloques IDAT que no van seguidos y un bloque "imprescindible" desconocido.
- **Los datos comprimidos tienen que llegar enteros.** Si se cortan justo antes de su suma de comprobación final, .NET no avisa: el lector calcula esa suma
  (Adler-32) y la compara. Lo descubrió una prueba (D-080).
- **Se ignora, porque no decide ningún píxel:** los bloques de información extra (texto, fecha, gamma...), una paleta en una imagen que no la usa, la
  transparencia declarada en una imagen que ya trae alfa, los colores de paleta que ningún píxel puede nombrar, lo que haya detrás del final de los datos
  comprimidos y lo que haya detrás del final del archivo (IEND). Esto último pasa en archivos reales: capturas recortadas y guardadas encima de otra mayor.
- **Un solo tipo de error:** `ImageFileException`, con el motivo en español. Si el archivo es un JPEG, un GIF, un BMP o un WebP con la terminación cambiada, lo
  dice; si la firma del PNG está estropeada por una copia "en modo texto", también.

## D-079 · `ImageData`: siempre 4 bytes por píxel (2026-11-14)

Sea como sea el archivo, el lector entrega `ImageData` (Engine): rojo, verde, azul y alfa de 8 bits, fila a fila y con la fila de arriba primero. Rendering no
tiene que saber de paletas ni de bits. No cambia después de crearla y copia los píxeles que recibe, como `MeshData`.

- **De 16 a 8 bits se redondea al valor más cercano** (`(v × 255 + 32767) / 65535`), no se corta el byte bajo. De 1, 2 y 4 bits se reparten los niveles de
  negro a blanco (`v × 255 / máximo`).
- **Un píxel transparente conserva su color.** Con un color declarado transparente, el píxel queda con alfa 0 y su color original, como hace libpng, la
  biblioteca de referencia. El decodificador de Windows lo deja negro; no se nota, porque no se ve.

## D-080 · Cómo se comprueba el lector de PNG (2026-11-14)

Un lector propio solo vale si se demuestra que lee bien y que no se rompe. Se comprueba por cinco caminos que no dependen unos de otros:

1. **Archivos construidos a partir de la especificación** (`PngBuilder`, en las pruebas): las 15 combinaciones del formato, con entrelazado y sin él, 14 tamaños
   y los 5 filtros. La suma de comprobación, los filtros y el entrelazado están escritos allí de otra manera que en el lector (CRC bit a bit, la tabla de Adam7
   tal como la dibuja la especificación), para que un mismo error de comprensión no se tape a sí mismo.
2. **Archivos escritos por Windows** (`Fixtures/Png`, generados con `generar-png-de-referencia.ps1`): 31 imágenes de los codificadores WIC y GDI+ con una
   fórmula conocida.
3. **Comparación con el decodificador de Windows** (WIC), hecha a mano con herramientas temporales: los 317 archivos de una matriz propia y 9193 PNG reales de
   programas instalados (665 millones de píxeles).
4. **Robustez:** cada archivo cortado en cada byte, cada bit cambiado, y decenas de miles de archivos dañados al azar con semilla fija. El lector solo puede
   devolver una imagen o lanzar `ImageFileException`.
5. **Errores provocados** en el propio lector, para comprobar que las pruebas los detectan.

Los resultados están en [ROADMAP.md](ROADMAP.md).

## D-081 · Coordenadas de textura en el vértice, con (0, 0) arriba a la izquierda (2026-11-27)

Cada vértice lleva ahora dos números más, `TexCoord` (U y V): el punto de la imagen que le toca. `Vertex` pasa de 36 a 44 bytes y `GpuMesh` los entrega al
shader como atributo 3. Los constructores de antes siguen sirviendo y dejan (0, 0).

- **(0, 0) es la esquina de arriba a la izquierda de la imagen** y (1, 1) la de abajo a la derecha: la misma convención que glTF (Fase 10) y que `ImageData`,
  cuyas filas van de arriba abajo. OpenGL pone el origen abajo, pero da igual: la imagen se sube tal cual, la primera fila en V = 0, y las mallas usan la misma
  convención. Así no hay que voltear nada, ni al subir la imagen ni al importar modelos.

## D-082 · Las formas básicas son blancas; el resaltado pasa a naranja (2026-11-27)

El cubo tenía un color por cara y el plano y la esfera, los suyos. Con materiales (Fase 9A) eso estorbaba: un cubo con material rojo no se veía rojo, porque su
cara azul por rojo da un azul oscuro (limitación apuntada en la 9A). Con texturas sería peor. El usuario eligió **"los tres blancos"**: cubo, plano y esfera.

- **El color de un objeto es el del vértice por el del material por el de la textura** (y después la luz). Con vértices blancos, deciden el material y la
  textura; las caras del cubo se siguen distinguiendo porque la luz les llega con ángulos distintos.
- **El resaltado del objeto seleccionado pasa de blanco a naranja** (`Primitives.SelectionColor`), porque en blanco no se distinguiría sobre las formas
  blancas. Este cambio no se consultó antes; se comunicó al usuario.
- **El asa Y del manipulador** tomaba el verde de la cara de arriba del cubo. Ahora tiene su propio color, `Primitives.AxisYColor`, el mismo verde.
- La prueba de humo ya no reconoce una cara por su color: calcula el que debe tener cada punto (D-089).

## D-083 · Cómo cubre la textura cada forma (2026-11-27)

La regla: **vista desde fuera, la imagen nunca se ve como en un espejo**, y donde hay un "arriba" natural, queda de pie.

- **Cubo:** cada cara lleva la imagen entera (por eso sus caras no comparten vértices). En las cuatro laterales, de pie; en la de arriba, con la parte alta
  de la imagen hacia -Z, y en la de abajo, hacia +Z.
- **Plano:** la imagen entera, con su parte alta hacia -Z. Así, vista desde la cámara inicial, queda derecha.
- **Esfera:** como un mapamundi. El ancho de la imagen da la vuelta entera y el alto va de polo a polo; el centro de la imagen mira a +Z. Esto obliga a dos
  cosas (ver CONCEPTS, sección 58):
  - **una costura detrás, en -Z:** una columna de vértices repetida en el mismo sitio, uno con U = 0 y otro con U = 1. Sin ella, el último triángulo iría de
    U = 0,97 a U = 0,03 y la GPU pintaría en él la imagen entera, comprimida y al revés;
  - **un vértice por cada división en cada polo,** cada uno con la U del centro de su franja. Un polo es un solo punto del espacio, pero no de la imagen.

  La esfera de 32 × 16 pasa de 482 a 559 vértices; los triángulos son los mismos (960).

## D-084 · El material guarda solo la ruta, y no cualquier ruta (2026-11-27)

`Material.TexturePath` es la ruta completa del archivo de la imagen, o `null`. El material no guarda los píxeles: los lee quien dibuja (D-086). Así el Engine
no sabe leer archivos, cambiar de imagen se puede deshacer como cualquier otro cambio del material (`SceneEditor.SetTexture`) y el archivo de escena solo
guarda texto.

Una ruta puede venir de un archivo de escena que escribió otra persona, así que `TexturePaths` solo acepta **la ruta completa de un archivo en un disco de este
equipo**. Lo que rechaza, y por qué:

| Se rechaza | Por qué |
|---|---|
| Rutas que empiezan por dos barras (`\\servidor\carpeta`, `\\.\`, `\\?\`) | Con solo intentar abrir una de red, Windows se conecta a ese equipo y le envía datos del inicio de sesión del usuario. Las de dispositivo abren otra cosa que un archivo |
| Nombres reservados (`CON`, `NUL`, `COM1`, `LPT1`...), con cualquier terminación | Abrir `COM1.png` no abre un archivo: abre el puerto |
| Dos puntos después de la unidad (`imagen.png:oculto`) | Nombran flujos de datos ocultos de NTFS |
| Rutas relativas o a medias (`imagen.png`, `\imagen.png`, `C:imagen.png`) | Dependen de la carpeta o la unidad en la que esté el programa |
| Caracteres que no pueden estar en un nombre, de control o medios caracteres sueltos | No son un archivo, o no se podrían escribir en la escena (UTF-8) |
| Una carpeta, una ruta vacía o de más de 1024 caracteres | No son una imagen |

El material lanza `ArgumentException` con una ruta así, y `Restore` lo deja como estaba.

## D-085 · Formato de escena versión 3: la textura, relativa a la escena (2026-11-27)

El `MeshRenderer` admite una propiedad más, `"texture"`. Sin textura no se escribe, así que una escena sin texturas no cambia de aspecto (solo dice
`"version": 3`). Las versiones 1 y 2 se siguen leyendo.

- **Al guardar, la ruta se escribe relativa a la carpeta de la escena** si están en la misma unidad, y con barras `/`: `"texture": "texturas/ladrillo.png"`.
  Así una carpeta con su escena y sus imágenes se puede mover o copiar a otro equipo y sigue funcionando. En otra unidad se escribe la ruta completa.
  `SceneSerializer.Serialize` y `Deserialize` reciben la carpeta; `SceneFile` la saca de la ruta del archivo.
- **Al leer, la ruta se resuelve contra la carpeta de la escena** y se normaliza (fuera los `..`), y pasa las reglas de D-084 dos veces: antes de pedirle a
  Windows la ruta completa, para que no reciba cualquier cosa, y después, para que lo que resulte también valga. Una ruta "a medias" o una relativa sin
  carpeta (al leer desde texto) son un error con su motivo.
- **La imagen no se abre al leer la escena.** Si falta o está dañada, la escena se abre igual: sus objetos se ven con el tablero de aviso (D-086) y el editor
  lo dice en la ventana de avisos.
- La ruta se escribe escapada para JSON (`JsonEncodedText`), con los acentos tal cual, como los nombres.

## D-086 · `TextureCache`: cada imagen se lee y se sube una vez (2026-11-27)

Las texturas viven en Rendering, en una caché por ruta (sin distinguir mayúsculas, como Windows). La primera vez que un objeto pide una ruta se lee el
archivo y se sube a la GPU; después se reutiliza, aunque la usen cien objetos.

- **Rendering no lee archivos** (eso es de Assets, y Rendering no depende de Assets): quien crea la caché le pasa una función que lee imágenes,
  `ImageLoader`, definida en el Engine. El editor le pasa `ImageFile.TryLoad`; la prueba de humo, una que crea sus imágenes en memoria.
- **Sin textura, una blanca de 1 × 1.** Multiplicar por blanco no cambia nada, así que todos los objetos usan el mismo shader, tengan textura o no.
- **Si una imagen no se puede leer, un tablero magenta y negro** de 8 × 8 casillas, que no se confunde con una imagen de verdad. El motivo se guarda para
  mostrarlo en el Inspector y se escribe una sola vez en el registro. No se vuelve a intentar en cada fotograma.
- **Cuándo se vuelve a leer un archivo:** al elegirlo de nuevo con "Elegir..." y al abrir o empezar otra escena, que vacía la caché. Si la imagen se modifica
  fuera del editor mientras se usa, el cambio se ve al volver a elegirla o al abrir de nuevo la escena.

## D-087 · Cómo se muestrea una textura (2026-11-27)

- **Mipmaps y filtrado trilineal** (`LinearMipmapLinear`): de lejos se usan versiones reducidas de la imagen, para que no parpadee. Las calcula la GPU al
  subirla. De cerca, mezcla de los cuatro píxeles vecinos.
- **Fuera del rango 0-1, la imagen se repite** como baldosas. Las formas básicas no lo usan todavía; servirá para los modelos.
- **La textura de aviso, pixelada** (sin mezclar vecinos), para que se vea nítida.
- **El alfa de la imagen se ignora:** los objetos son opacos. Dibujar transparencias exige ordenar los objetos de lejos a cerca y queda para más adelante.
- **Sin corrección de gamma**, como el resto del motor (D-069): la imagen se sube como `Rgba8`, no como sRGB. Por eso se ve igual que en un visor y su
  color se multiplica sin conversiones por el del material.
- **Sin filtrado anisótropo:** una textura vista muy de lado se ve algo borrosa.

## D-088 · El campo Textura del Inspector (2026-11-27)

En la sección Material: el nombre del archivo (la ruta entera al pasar el ratón), **Elegir...** y **Quitar**, una vista previa y, si la imagen no se pudo
leer, el motivo en color de aviso.

- **"Elegir..." no abre el diálogo en mitad de la interfaz:** lo pide, y el editor lo abre al terminar el fotograma, como los diálogos de Archivo (D-066). Al
  volver comprueba que el objeto sigue existiendo y tiene malla.
- **Solo se pone la imagen si se puede leer.** Primero la ruta (D-084) y después la imagen; si algo falla, una ventana lo explica y el material no cambia.
- Poner y quitar la textura se deshacen como cualquier cambio del material. Si había una edición del color o del brillo sin anotar, se anota antes: cada una
  se deshace por separado.

## D-089 · La prueba de humo con texturas (2026-11-27)

La prueba de humo sigue calculando aparte el color de cada punto que lee (D-076), y ahora incluye el de la textura en ese punto:

- **Una textura de cuadrantes de 64 × 64,** cada cuarto de un color, creada en memoria con una ruta inventada (`C:\GVX-prueba-de-humo\cuadrantes.png`): la
  prueba no lee ni escribe archivos. El cargador de la prueba falla para cualquier otra ruta.
- **Qué lleva cada objeto:** el cubo inicial, ninguna (debe verse con la blanca); el cubo creado y el plano, la de cuadrantes (se comprueban dos caras del cubo,
  girado y estirado, y los cuatro cuadrantes del plano, que está reflejado); la esfera, una que no existe (debe verse el tablero de aviso).
- **Dónde cae cada punto en la imagen se calcula en la prueba**, a partir de cómo debe verse cada cara (D-083), y no con el código de `Primitives`: si los dos
  usaran el mismo cálculo, un error en él no se notaría. Para la esfera, con la latitud y la longitud del punto.
- **Ningún punto cerca de un borde entre dos colores:** ahí la GPU los mezcla. Si un punto cae a menos de 0,15 casillas de un borde, la prueba falla diciendo
  que no sirve, en lugar de dar un resultado que no significa nada.
- La escena pasa por el formato como si estuviera junto a sus texturas: deben quedar con ruta relativa y volver a su ruta completa. Y la caché debe tener las
  dos rutas, con una sola imagen leída.

## D-090 · Fase 10 en dos partes, con un lector glTF propio (2026-11-27)

La Fase 10 (importar modelos) se divide como la 9: **10A**, la geometría y la jerarquía, y **10B**, los materiales y las texturas del modelo.
Lo aprobó el usuario con "apruebo, ejecuta" sobre esa propuesta. El formato es **glTF 2.0**, el estándar abierto que exportan Blender y casi
todos los programas, en sus dos formas: `.gltf` (texto JSON, con los datos en archivos aparte o dentro del texto en base64) y `.glb` (todo
en un archivo binario).

- **Lector propio** en `GVX.Assets` (`Models/GltfReader`), sin dependencias nuevas, como el de PNG (D-077): el JSON lo lee
  `System.Text.Json`, que viene con .NET, y lo demás es leer números de los búferes con cuidado.
- **Sin descargas:** no se bajaron modelos de ejemplo de internet. El lector se prueba con archivos que construyen las propias pruebas
  (`GltfBuilder`, escrito aparte del lector y a partir de la especificación) y con los modelos glTF que ya había en el equipo.
- **Los ejes no se convierten:** glTF y GVX Motor usan los mismos (Y hacia arriba, mano derecha, el frente hacia +Z, triángulos en sentido
  antihorario y (0, 0) arriba a la izquierda de la imagen). Un modelo se ve en el motor como en el programa que lo exportó.

## D-091 · Un modelo es un dato que no es de fiar (2026-11-27)

La misma regla que con las escenas (D-061) y las imágenes (D-078): un modelo llega de fuera, y lo que decide la forma de un objeto tiene
que ser correcto. Cada índice, tamaño y número se comprueba antes de usarlo, y cualquier problema es una `ModelFileException` con el
motivo en español y el lugar del archivo ("el nodo 3", "el accesor 5"). Nada queda a medias.

- **Límites, mirados antes de reservar memoria:** 2 millones de vértices y 6 millones de índices entre todas las mallas, 256 MB de datos,
  100 000 nodos, 255 niveles de jerarquía (al importarlo cuelga de un objeto más, y una escena admite 256) y 64 niveles de JSON. Un
  accesor que dice tener mil millones de elementos se rechaza sin reservarlos.
- **Archivos aparte:** solo con ruta relativa a la del modelo, y con las mismas reglas que una textura (D-084): nunca una dirección de
  internet, una ruta completa, otro equipo de la red, un dispositivo o un nombre reservado.
- **Es un error:** una extensión "necesaria" que cambia cómo se leen las mallas (comprimidas con Draco o meshopt, o cuantizadas: el
  mensaje lo explica) o que no se conoce, índices o accesores que se salen de sus datos, posiciones, matrices o transformaciones que no
  son números finitos, una matriz con inclinación o de proyección, un nodo con dos padres o hijo de sí mismo, una jerarquía con ciclos y
  triángulos incompletos. Si el archivo es un FBX, un OBJ, un STL, un `.blend`, un ZIP, la lista de materiales de un OBJ (`.mtl`) o
  una imagen renombrada (PNG, JPEG, GIF, WebP o BMP), el mensaje lo dice. Un OBJ se reconoce aunque empiece con comentarios: se
  saltan las líneas con `#` y en blanco de sus primeros 4 KB, y su primera orden tiene que ser de OBJ (`v`, `f`, `o`, `mtllib`...).
  Un `.gltf` válido empieza con `{`, así que estas comprobaciones nunca rechazan uno bueno.
- **Se ignora, con un aviso:** animaciones, esqueletos (el modelo se ve en su postura de reposo), cámaras, luces, deformaciones, partes de
  puntos o líneas, extensiones que no son necesarias y, de momento, los materiales (llegan en la 10B). También las extensiones
  "necesarias" que solo cambian el **aspecto** (las de materiales, texturas y luces, como `KHR_materials_pbrSpecularGlossiness`): la forma
  no depende de ellas, así que se importa la forma y se avisa. Los avisos se muestran al importar.
- **Se arregla, con un aviso:** normales que no son números finitos (esa parte calcula las suyas por cara), y coordenadas de textura o
  colores que no lo son (pasan a 0 y a blanco). Estos datos solo cambian cómo se ve el modelo, no su forma ni su sitio (D-095).
- **Se tolera:** bytes detrás del final de un `.glb` y bloques de tipos desconocidos, la marca de orden de bytes de un `.gltf`, nombres que
  no son texto válido (el objeto toma un nombre de reserva) y rotaciones que no miden 1 (se normalizan).

Las dos relajaciones ("necesarias" de aspecto y valores que se arreglan) salieron de probar el lector con los modelos reales del equipo
(D-096): un modelo pedía `KHR_materials_pbrSpecularGlossiness` como necesaria y otro, de más de un millón de triángulos, tenía normales
que no eran números. Rechazarlos enteros por algo que no cambia su forma no ayudaba a nadie.

## D-092 · Importar un modelo crea objetos de la escena (2026-11-27)

**Archivo → Importar modelo...** lee el archivo y lo convierte en objetos, por `SceneEditor.ImportModel`:

- Un objeto de arriba con el **nombre del archivo** (`robot.glb` → "robot"), en el primer punto libre junto a lo que se mira. De él
  cuelgan los nodos del modelo, con sus nombres, posiciones, rotaciones y escalas. Una matriz se convierte en posición, rotación y escala.
- Un objeto dibuja una sola malla: si la malla de un nodo tiene **varias partes**, cada una va en un hijo ("Brazo 1", "Brazo 2").
- **Todo se deshace de una vez**, como crear una forma básica, y queda seleccionado el objeto de arriba. El menú Editar lo llama
  "Deshacer importar el modelo".
- **Se importa a su tamaño real**, sin escalarlo, y en el primer punto libre para su origen, no para su tamaño. Con los modelos del equipo
  (de 0,03 a 685 unidades) eso hace que uno grande tape lo que había o deje la cámara dentro: ajustar el tamaño o la cámara al importar
  queda pendiente (ver ROADMAP).
- Los objetos del mismo modelo **comparten sus mallas**, también en la GPU, aunque se importe varias veces.
- **Nombres:** los de fuera pasan por `ObjectNames.Fit`: los caracteres de control se cambian por espacios, se cortan a 127 bytes sin partir
  ningún carácter y, si no queda nada, se usa uno de reserva ("Nodo 3", "Malla 0").

## D-093 · Formato de escena versión 4: la referencia al modelo (2026-11-27)

Un objeto importado no guarda sus vértices: guarda de dónde salen. Su `MeshRenderer` lleva `"model"` (la ruta del archivo, relativa a la
carpeta de la escena, como las texturas: D-085), `"modelMesh"` (qué malla) y `"modelPrimitive"` (qué parte), en lugar de `"mesh"`. Las
versiones 1, 2 y 3 se siguen leyendo.

- **Cada parte conserva su número** aunque se descarten otras al leer (por ejemplo, una de líneas): si no, la referencia apuntaría a otra.
- **Al abrir la escena, los modelos se vuelven a leer.** Si uno no se puede leer, la escena se abre igual: sus objetos se ven como un cubo
  con el tablero de aviso (`ModelPlaceholder`), conservan su referencia (guardar no la pierde) y se avisa una sola vez por modelo. Lo mismo
  si el modelo ya no tiene la parte que se guardó (porque el archivo cambió).
- **Un `MeshRenderer` sabe de dónde sale su malla** (`Source`, una `ModelMeshReference`); las formas básicas no lo necesitan.

## D-094 · `ModelLibrary`: cada modelo se lee una vez (2026-11-27)

Los modelos leídos se recuerdan por ruta (sin distinguir mayúsculas), también los que fallaron. Así, al abrir una escena con cien objetos
del mismo modelo, el archivo se lee una vez, y todos comparten las mallas.

- **El editor tiene una**, que usa al importar y al abrir escenas. "Importar modelo..." vuelve a leer el archivo, por si cambió; abrir o
  empezar una escena la vacía. Al cambiar de escena también se liberan las mallas de la GPU, que se vuelven a subir cuando hacen falta.
- **Recibe cómo leer** (`ModelLoader`, definido en el Engine, como `ImageLoader`): el editor le da `ModelFile.TryLoad`, y la prueba de humo,
  un cargador que da su modelo desde la memoria.

## D-095 · Normales, colores y coordenadas de un modelo (2026-11-27)

- **Si una parte no trae normales, se calculan por cara**, como pide glTF: cada triángulo lleva la normal de su cara, y por eso sus
  vértices dejan de compartirse.
- **Toda dirección se normaliza dividiendo antes por su mayor componente.** Con números enormes (1e30), la longitud se desbordaría a
  infinito y la dirección quedaría en 0; lo encontró la prueba de robustez (D-096). Una normal de longitud 0 pasa a ser "hacia arriba".
- **Colores de los vértices** (`COLOR_0`): se usan, limitados a 0-1, y su alfa se ignora. **Coordenadas de textura** (`TEXCOORD_0`): se
  leen ya, aunque las texturas del modelo llegan en la 10B. Los dos admiten enteros normalizados (de 0-255 o 0-65535 a 0-1).
- **Tiras y abanicos de triángulos** se convierten en triángulos sueltos, con el sentido que indica glTF.
- **Valores que no son números** (NaN o infinito): en las normales, toda la parte pasa a normales por cara, porque una sola normal mala
  ya estropea la luz de sus triángulos; en las coordenadas de textura y los colores, se cambia el elemento entero (la pareja de
  coordenadas por (0, 0) y el color por blanco opaco), no solo el número malo. Cada caso suma un aviso con el número de partes afectadas.
  En las posiciones, las matrices y las transformaciones siguen siendo un error, porque deciden la forma y el sitio.

## D-096 · Cómo se comprueba el lector glTF (2026-11-27)

Como el de PNG (D-080), por caminos que no dependen unos de otros:

1. **Archivos construidos a partir de la especificación** (`GltfBuilder`, en las pruebas): `.gltf` con los datos dentro o aparte, `.glb`,
   cada tipo de índice, tiras, abanicos, normales que faltan, datos intercalados, accesores dispersos, enteros normalizados, matrices y
   jerarquías.
2. **Cada motivo de rechazo con su mensaje**, y los límites comprobando que no se reserva memoria antes de rechazar.
3. **Robustez:** un `.glb` cortado en cada byte, cada bit cambiado, miles de daños al azar y miles de números del JSON cambiados por
   valores extremos, con semilla fija. El lector solo puede devolver un modelo sano o lanzar `ModelFileException`.
4. **La prueba de humo importa un modelo** escrito en memoria, con jerarquía, matriz y colores de vértice, y comprueba su color, su sitio y
   que un clic lo elige. Y un objeto cuyo modelo "no existe" debe verse como el cubo con el tablero de aviso.
5. **Errores provocados** en el lector, el formato y el editor, para comprobar que las pruebas los detectan.
6. **Los modelos reales del equipo**, solo leídos (nunca modificados ni copiados al repositorio) con una herramienta temporal fuera del
   proyecto: 36 archivos `.gltf` y `.glb`, que son 19 distintos. Se leen 16, de 1 a 1 930 nodos y hasta 1,1 millones de triángulos, en
   menos de 0,3 segundos cada uno; los otros 3 superan los límites a propósito (uno ocupa 259 MB, otro pasa de 6 millones de índices y
   otro, de 2 millones de vértices) y se rechazan con su motivo. Ninguno hizo fallar al lector. Con cada uno de los 16 se guardó una
   escena de prueba, y el editor las abrió todas con `--scene`, las dibujó y se cerró con el código 0.
7. **Con el ratón y el teclado reales**, con permiso expreso del usuario: las pruebas 10A.1 a 10A.11 de `MANUAL_TESTS.md`, en Debug y en
   Release, comprobadas con el registro, el archivo de escena y capturas. Al prepararlas aparecieron dos mensajes engañosos con archivos
   reales (un OBJ con comentarios al principio y una imagen renombrada), que se corrigieron antes de hacerlas.

## D-097 · Fase 10B en dos partes, con un lector de JPEG propio (2026-11-27)

La Fase 10B (el aspecto de los modelos) se hace como la 9B: **primero un lector de JPEG propio** y después los materiales de los
modelos. Lo aprobó el usuario con "Apruebo, ejecuta" sobre esa propuesta, que daba cuatro opciones para el JPEG: lector propio, el de
Windows (WIC), un paquete NuGet o nada por ahora. Los datos que la decidieron: 5 de los 15 modelos del equipo con imágenes usan JPEG
para el color, uno de ellos progresivo.

- **Propio, como el de PNG (D-077):** sin dependencias, en C# seguro y con la misma regla de "un archivo no es de fiar" (D-078). El
  de Windows ataría el motor a Windows; un paquete pediría instalar algo y los que hay trabajan con punteros.
- **Qué lee:** JPEG secuencial (base y extendido de 8 bits) y progresivo (selección espectral y aproximaciones sucesivas), en gris,
  YCbCr o RGB (marca de Adobe o componentes llamados R, G y B), con cualquier submuestreo de 1 a 4 que sea una fracción exacta, y con
  marcas de reinicio.
- **Qué no lee, explicándolo:** CMYK (de imprenta), 12 bits, codificación aritmética, sin pérdida y jerárquico. No aplica perfiles de
  color ni la orientación EXIF.
- **Cómo lo hace:** la IDCT entera "lenta y exacta" de libjpeg (jidctint.c) y, para el color submuestreado, su ampliación "suave"
  (2 × 1, 1 × 2 y 2 × 2: 3/4 de la muestra propia y 1/4 de la vecina); con 3 o 4 veces menos muestras, se repite. Así los píxeles
  quedan a uno o dos niveles de los de casi todos los programas.
- **Un dato cortado es un error:** si hace falta un solo bit más allá de los datos, la imagen se rechaza. Otros lectores rellenan con
  gris; aquí esos bits deciden píxeles (D-078).
- **Memoria:** el tamaño máximo es el de `ImageData` (4096 × 4096), y como cada bloque necesita al menos un bit, un archivo pequeño
  que dice medir mucho se rechaza antes de reservar nada. Como mucho 128 pasadas.
- **`ImageFile` lee los dos formatos:** lo decide el contenido, no el nombre (una foto renombrada a `.png` se lee). El diálogo de
  Elegir... muestra `.png`, `.jpg` y `.jpeg`. Un GIF, un BMP o un WebP se nombran en el mensaje.

## D-098 · Cómo se comprueba el lector de JPEG (2026-11-27)

Como el de PNG (D-080), por caminos que no dependen unos de otros:

1. **Un codificador escrito para las pruebas** (`JpegBuilder`), aparte del lector y a partir de la norma: secuencial y progresivo,
   con todos los submuestreos, reinicios, tablas de la norma o con los 256 símbolos, cuantización de 8 y 16 bits.
2. **Lo mismo por caminos distintos:** con las mismas tablas de cuantización, una imagen secuencial y sus versiones progresivas
   (como libjpeg, solo por bandas y con refinamientos de 3 bits), con reinicios, por pasadas separadas o con segmentos extra tienen
   los mismos coeficientes: el lector tiene que dar exactamente los mismos píxeles.
3. **La IDCT contra la exacta:** los píxeles no se alejan más de un nivel de una IDCT en coma flotante de los mismos coeficientes.
4. **Cada motivo de rechazo con su mensaje,** y robustez: cada corte, cada bit cambiado y miles de daños al azar dan una imagen o un
   `ImageFileException`, nunca otro error.
5. **Contra el decodificador de Windows (WIC),** con una herramienta temporal fuera del repositorio: los 24 JPEG de los modelos y los
   2844 de las carpetas de programas y de Windows (no las personales). Dos decodificadores nunca coinciden del todo, así que se mide
   la diferencia mayor. Resultado: los 24 de los modelos y los 2822 del sistema que leen los dos (287 progresivos; 4:4:4, 4:2:0,
   gris, 1 × 2 y 2 × 1) nunca se alejan más de 4 niveles por canal, con una diferencia media de 0,038. Rechazados a propósito: 7 GIF
   con la terminación .jpg, 2 CMYK y 9 de más de 4096 píxeles de lado. Uno que Windows no abre (sus metadatos están mal) se lee bien.
6. **Errores provocados** en el lector, para comprobar que las pruebas los detectan: 46, de los que se detectan 44. Los otros dos no
   cambian nada visible: el redondeo de la ampliación suave 2 × 2 (un nivel en algunos píxeles) y el muestreo de una imagen gris.

## D-099 · Los materiales de glTF, traducidos al material del motor (2026-11-27)

glTF describe los materiales con PBR, "metal y rugosidad"; el motor ilumina con Blinn-Phong (D-069). La traducción es sencilla, y lo que
no se traduce se dice al importar (concepto 69):

- **Color:** `baseColorFactor` (sin su alfa) por la imagen `baseColorTexture`. **Brillo = 1 − rugosidad** (`roughnessFactor`, que por
  defecto es 1: mate). Lo metálico y los mapas de normales, de metal y rugosidad y de oclusión se ignoran, con un aviso que dice cuántos hay.
- **Especular y brillo** (`KHR_materials_pbrSpecularGlossiness`, el modelo antiguo que aún exportan algunos programas): su color difuso,
  su imagen y su brillo (1 si no lo dice) mandan sobre los otros. Ya no se avisa como extensión ignorada.
- **Emisión:** `emissiveFactor` por la fuerza de `KHR_materials_emissive_strength`, limitada a 0-1, y su imagen `emissiveTexture`.
- **Alfa:** `MASK` recorta, con `alphaCutoff` (0,5 si no lo dice); solo cuenta el alfa de la imagen, no el del color del material ni
  el de los vértices. `BLEND` se dibuja opaco, con un aviso: mezclar exige ordenar los objetos de lejos a cerca y queda para más
  adelante (concepto 70). `KHR_materials_unlit` también se avisa: esas partes se iluminan como las demás.
- **Doble cara:** `doubleSided`.
- **Muestreo:** la repetición de cada eje (`REPEAT`, `CLAMP_TO_EDGE` o `MIRRORED_REPEAT`) y, si `magFilter` es `NEAREST`, pixelada (los
  modelos de estilo *pixel art*). Siempre con mipmaps, como las texturas de archivo (D-087).
- **Solo las primeras coordenadas de textura** (`TEXCOORD_0`): una imagen que pide otras no se usa, y `KHR_texture_transform` (mover,
  girar o escalar la imagen) se ignora. Los dos casos, con un aviso.
- **Imágenes:** dentro del `.glb`, en base64 o en un archivo aparte (con las reglas de D-091). Solo se leen las que usa algún material
  para el color o la emisión, hasta 256 MB entre todas; se guardan comprimidas y se descomprimen la primera vez que se dibujan, con los
  lectores de PNG y JPEG propios. WebP, KTX2, DDS y GIF se reconocen: esas partes se ven sin imagen, con un aviso. Si una imagen falta o
  está dañada, la parte conserva su textura y se ve con el tablero de aviso, como una textura de archivo (D-086).
- **El aspecto no decide la forma (D-091):** un dato del aspecto que no vale (un modo de alfa desconocido, un color de 3 números, una
  textura o un material que no existen...) se cambia por el valor por defecto de glTF, se avisa una vez con el primer motivo y el
  modelo se importa.
- **Una parte sin material** usa el de siempre (blanco y un poco brillante).

## D-100 · El material del motor: textura de un modelo, emisión, doble cara y recorte (2026-11-27)

- `Material` gana `ModelTexture` (una `ModelTextureReference`: la ruta del modelo y el número de la textura), `Emission`,
  `EmissionTexture` (solo de modelos), `DoubleSided` y `AlphaCutoff`. Tiene **una sola textura**, la de un archivo o la de un modelo:
  elegir una de archivo sustituye a la del modelo, y **Quitar** quita la que haya. Cualquier objeto puede usar la emisión, la doble cara
  y el recorte, no solo los de los modelos.
- **Las texturas de un modelo se guardan por número**, sin copiar la imagen: al abrir la escena se vuelven a sacar del modelo, como sus
  mallas (D-093). `TextureCache` sube cada una una vez y las olvida al importar otra vez ese modelo, por si cambió.
- **El shader** recorta antes de calcular la luz, da la vuelta a la normal en la cara de atrás de un material de doble cara (que ya no
  se descarta) y suma la emisión al final, antes de limitar el color (conceptos 70 a 72). `Lighting.Shade` hace la misma cuenta en C#,
  y la prueba de humo compara las dos.
- **Elegir con un clic respeta la doble cara:** por detrás, un cartel de doble cara se elige y uno normal no, igual que se ven. La parte
  recortada de una imagen sí se elige: elegir no mira la imagen.
- **Inspector:** Emisión (un color), Recorte (si tiene), las casillas **Doble cara** y **Recortar lo transparente** (con 0,5) y, si la
  tiene, "Emisión con la imagen N del modelo" con su botón **Quitar**. El campo Textura dice "la N del modelo X", con su vista previa
  y, si falla, el motivo. Cada cambio se deshace por separado.
- **Un fallo que se encontró al escribir las pruebas:** con una textura del modelo puesta, elegir una ruta que no sirve quitaba esa
  textura sin dejar deshacerlo. Ahora el cambio se hace de una vez (`Material.Restore`): o todo o nada.

## D-101 · Texturas de hasta 2048 píxeles de lado en la GPU (2026-11-27)

Una imagen de más de 2048 píxeles de lado se reduce a la mitad (cada píxel, la media de un cuadrado de 2 × 2) las veces que haga falta
antes de subirla a la GPU, como hace Unity por omisión. Una de 4096 × 4096 ocupa 85 MB en la GPU con sus mipmaps, y reducida, 21 MB
(concepto 73); un modelo del equipo trae seis. Vale también para las texturas de archivo. La imagen leída no cambia: solo su copia en la
GPU. `ImageData.FitWithin` hace la cuenta (y se prueba sin GPU) y `TextureCache` cuenta cuántas redujo.

## D-102 · Formato de escena versión 5: el aspecto (2026-11-27)

El `MeshRenderer` puede llevar `"modelTexture"` y `"modelEmissionTexture"` (el número de una textura del modelo de la propia parte),
`"emission"`, `"doubleSided"` y `"alphaCutoff"`. **Solo se escriben si no son lo de siempre**: una escena sin nada de esto se escribe
igual que en la versión 4, salvo el número. Las versiones 1 a 4 se siguen leyendo.

- **Es un error:** una textura del modelo sin `"model"`, `"texture"` y `"modelTexture"` a la vez, un número negativo o que no es entero,
  un recorte o una emisión fuera de 0 a 1 y una doble cara que no es `true` o `false`. Al guardar, una textura de un modelo que no es el
  de la parte (desde el editor no puede pasar).
- **Si el modelo ya no tiene esa textura** (cambió el archivo), se avisa una vez y el material se queda sin ella. Si el modelo no se puede
  leer, se conserva: sus objetos ya se ven como el cubo de aviso (D-093), y guardar no la pierde.
- **El material es de la escena, no del modelo:** al abrir una escena se usa el material que guardó. Una escena de la 10A, con un modelo
  importado entonces, sigue viéndolo blanco; para tener el material del modelo hay que importarlo otra vez.

## D-103 · Cómo se comprueban los materiales (2026-11-27)

1. **Pruebas automáticas:** el lector con `GltfBuilder` (cada regla de D-099, cada aviso y cada dato que no vale), `ModelLibrary.LoadTexture`
   (PNG, JPEG y cada motivo de fallo), el material con su deshacer, la importación, elegir por detrás, la emisión en `Lighting.Shade`, la
   reducción a 2048, el formato 5 y el texto del shader.
2. **La prueba de humo** importa un modelo con un cartel (una imagen PNG de 2 × 2 en base64, pixelada, con recorte, emisión y doble cara,
   y coordenadas de textura de 0 a 1,5) y una rampa con una imagen JPEG. Mira el cartel por detrás y compara con el color calculado
   aparte (con la normal girada y la emisión): en un píxel de la imagen, junto al borde con otro (si se suavizara, se mezclarían), donde
   la imagen se repite a lo ancho y donde se queda en su borde a lo alto (lo que espera lo saca del muestreo del modelo). La parte
   transparente no se dibuja, y un clic por detrás elige el cartel. Así queda comprobado también que una imagen se repite fuera de 0 a 1,
   pendiente desde la 9B.
3. **Los modelos reales del equipo**, solo leídos con una herramienta temporal fuera del repositorio: las 133 texturas que usan los 16
   que se leen se descomprimen sin fallos (9 se reducen); el que más tarda, unos 2 s, y el que más ocupa, unos 367 MB en la GPU. El
   editor abrió una escena de cada uno con `--scene`, sin tocar el ratón ni el teclado: todos se ven con sus imágenes y colores.
4. **Errores provocados:** 56, de los que se detectan 55 (51 al principio; para los otros 4 se añadieron pruebas y puntos del cartel).
   El que queda es equivalente: `Restore` vacía la ruta de la textura justo antes de volver a ponerla. Uno de ellos hacía que la prueba
   de humo se cerrara con un error en vez de explicar qué fallaba: ahora lo explica.
5. **Con el ratón real**, con permiso del usuario ("Sí, usa mi mouse"): 10B.1 a 10B.13 de `MANUAL_TESTS.md`, 14 comprobaciones en Debug
   y 14 en Release, todas correctas, leyendo el registro y el archivo de escena en cada paso. Para mirar el cartel por detrás se escribió
   para la sesión un glTF como el de la prueba de humo, en una carpeta temporal.

## D-104 · Fase 11 en dos partes: sombras y herramientas de depuración (2026-11-29)

La Fase 11 se divide como la 9 y la 10: **11A**, las sombras (versión 0.11.0), y **11B**, las herramientas de depuración (0.11.1). Lo
aprobó el usuario con "Apruebo, ejecuta" sobre la propuesta, con las opciones recomendadas: una sola luz direccional con sombra, un mapa
que abarca toda la escena (sin cascadas), la luz por defecto también da sombra, y en la 11B las cuatro herramientas (modos de vista,
ver el mapa de sombras, más estadísticas y el panel Consola). Las sombras de las luces puntuales y las cascadas quedan para después.

## D-105 · Sombras con un mapa de sombras (2026-11-29)

- **Una sola luz da sombra:** la primera direccional, en el orden de la jerarquía, que tenga **Sombras** (`Light.CastsShadows`); si la
  escena no tiene luces, la luz por defecto, que también da sombra. Las puntuales todavía no dan sombra: harían falta seis mapas por
  luz (uno por cada cara de un cubo), y el Inspector lo dice.
- **El mapa:** antes de dibujar la escena se dibuja desde esa luz, con una cámara ortográfica (sin perspectiva: los rayos del sol
  llegan paralelos), en una imagen de 2048 × 2048 que solo guarda profundidad (16 MB). Al dibujar, cada punto mira si en el mapa hay
  algo más cerca de la luz que él (concepto 74).
- **Qué abarca:** la caja de todos los objetos con malla, con un 2 % de margen (`Shadows.Fit`). La sombra no tiembla al mover la
  cámara, pero en una escena muy grande pierde detalle: en la ciudad de 1,1 millones de triángulos, cada píxel del mapa mide más de
  un cuarto de unidad. Las sombras en cascada, que siguen a la cámara, quedan para después.
- **Bordes suaves:** nueve lecturas del mapa alrededor del punto, y cada una ya mezcla cuatro píxeles (la comparación de la propia
  GPU, con `sampler2DShadow`): concepto 76.
- **Sin acné ni sombras despegadas** (concepto 75): al dibujar el mapa, cada cara se retira más cuanto más inclinada la ve la luz; al
  leerlo, el punto se adelanta 1,5 píxeles del mapa según su normal, con un pequeño margen de profundidad.
- **Coherente con la 10B:** lo recortado no tapa la luz (el mapa recorta igual que el dibujo), un material de doble cara da sombra por
  las dos caras y la normal de una cara de atrás ya está girada al mirar el mapa. La sombra quita la luz difusa y el reflejo de su luz,
  nunca el ambiente ni la emisión.
- **El orden del fotograma:** primero el mapa de sombras, después la escena en su framebuffer, después la interfaz.
- **El editor:** una luz direccional nueva nace con Sombras, como en Unity. La casilla está en el Inspector de la luz y se deshace por
  separado; si otra direccional ya da sombra, lo dice.

## D-106 · Formato de escena versión 6: la sombra de la luz (2026-11-29)

La luz guarda `"shadows": true` si da sombra; si no, nada. Sin la propiedad (y en las versiones 1 a 5), la luz no da sombra: una escena
antigua con luces se ve como antes. Una escena sin luces sí cambia, porque la luz por defecto ahora da sombra (D-105). Un valor que no
es `true` ni `false` es un error.

## D-107 · Cómo se comprueban las sombras (2026-11-29)

1. **El cálculo en C#:** `Shadows.IsLit` lanza un rayo desde la luz hacia el punto, con las mismas reglas que el dibujo (lo que la luz ve
   de espaldas no tapa, salvo la doble cara), y `Lighting.Shade` recibe cuánto llega de cada luz. No mira las imágenes: una parte
   recortada tapa ahí como si no lo estuviera.
2. **Pruebas automáticas:** qué luz da sombra, la caja de la escena, la cámara de la luz (toda la caja cabe en el mapa, lo cercano tiene
   menos profundidad), el rayo con su distancia, la sombra en C# (un cubo sobre un suelo, una luz inclinada, un plano de una y de dos
   caras), la luz con su deshacer, el formato 6 y el texto de los shaders.
3. **La prueba de humo** calcula en C# la sombra de cada punto que comprueba, ignorando el propio objeto (todos son convexos y no se dan
   sombra a sí mismos). Junto al borde de una sombra la GPU mezcla y el color no se puede calcular con exactitud: si un punto cae a
   menos de 4 píxeles del mapa de un borde, la prueba lo dice y falla. Además, la sombra del cartel sobre el cubo: su parte opaca da
   sombra y su franja recortada deja pasar la luz, comprobando aparte que lo único que hay en medio es el cartel.
4. **Los modelos reales del equipo**, en escenas de prueba, y el costo: la misma ciudad grande con una luz con sombra y sin ella.
5. **Errores provocados:** 33. Se detectan 30 (29 al principio, y uno más con una prueba de que la profundidad del mapa se aprovecha
   entera). Uno tocaba una línea que ya no existe (ahora `Renderer.BeginPass` fija el retroceso de las caras en cada pasada, y el mapa
   no tiene que devolverlo). Los otros dos no cambian nada visible: el color del borde del mapa (el mapa abarca todos los objetos, y
   nada lee fuera) y el signo del margen de profundidad (las otras dos defensas contra el acné bastan en las escenas de prueba; se deja
   por si una superficie muy inclinada lo necesita).
6. **Con el ratón real**, con permiso del usuario ("usa mi mouse bb"): 11A.1 a 11A.10 de `MANUAL_TESTS.md`, en Debug y en Release, 10 de
   10 en cada una. Además del registro y el archivo, se miden las capturas. Lo que debe cambiar se compara píxel a píxel entre dos
   capturas: al quitar la sombra solo cambian píxeles de la sombra, y tras Ctrl+Z o al abrir otra vez la escena no cambia ninguno. Lo
   demás se cuenta: grises de sombra sobre el suelo, texto bajo la casilla y marca de la casilla. Antes de cada captura el cursor se
   aparta, para que no salgan ayudas flotantes ni anillos resaltados. Para la 11A.9 hacía falta una escena con luces guardada antes de
   la 11A, y no había ninguna: se compiló el editor de la 10B (commit `84b1d78`) en una carpeta temporal, con `git archive` y los
   paquetes de la caché local, sin descargar nada, y se guardó con él.
7. **Lo que mostró la ciudad grande:** la limitación de un solo mapa (D-105) se nota mucho en una escena de 686 unidades, con unas 0,33
   unidades por píxel del mapa. Las sombras de los objetos pequeños se vuelven manchas o desaparecen; los finos, como el cartel, las
   pierden también porque el punto se adelanta 1,5 píxeles del mapa, que ahí son media unidad. Arreglarlo pide sombras en cascada o un
   mapa que siga a la cámara: queda para cuando el usuario lo decida.

## D-108 · Modos de vista (2026-11-29)

**Ver → Modo** elige cómo se dibujan los objetos: **Sombreado** (como siempre), **Alambre**, **Sombreado con alambre**, **Sin luz** y
**Normales**. Es una herramienta para mirar: no cambia la escena, no se guarda con ella y no se deshace. La cuadrícula, el resaltado y el
mapa de sombras se dibujan igual en todos.

- **Un solo shader:** `lit_color.frag` recibe un número (`u_Shading`) que elige cómo colorear cada punto: con luz, el color base (material
  por vértice por textura), la normal como color (concepto 79) o un color fijo. El recorte va antes que todo, así que lo recortado tampoco
  tiene aristas, y las normales ya están giradas en las caras de atrás de un material de doble cara. Un shader por modo repetiría el
  recorte, la doble cara y las matrices.
- **El alambre** dibuja solo las aristas de los triángulos (`glPolygonMode`, concepto 78) de un gris claro, con la profundidad activa: lo
  de atrás se ve a través. En **Sombreado con alambre**, primero se dibuja todo con luz y después las aristas en negro; las caras rellenas
  ya se retiran un poco en profundidad (D-034) y las líneas no, así que en el mismo sitio gana la línea. Al terminar, los triángulos
  vuelven a rellenarse (y cada pasada lo fija también al empezar).
- Fuera del modo Sombreado, la escena lo dice junto a la herramienta ("Mover (W) · Modo: Alambre"): si no, alguien podría creer que la
  escena perdió sus luces.

## D-109 · Ver el mapa de sombras (2026-11-29)

**Ver → Mapa de sombras** abre un panel con lo que ve la luz que da sombra: qué luz es, cuánto abarca el mapa y cuánto mide cada uno de
sus píxeles en la escena, y el mapa en gris (oscuro, cerca de la luz; blanco, lejos o nada). Así se entiende por qué una sombra sale
borrosa en una escena grande (lo que mostró la ciudad en la 11A).

- El mapa guarda profundidades y la GPU lo lee comparando (D-105). Para mostrarlo se copia, con un triángulo que cubre toda la imagen,
  a una imagen gris de 512 × 512, leyéndolo **sin comparar**: con un "sampler" propio, que manda sobre la forma de leer la textura solo
  mientras está puesto, y se quita después. El mapa no cambia.
- Solo se copia cuando el panel se ve.

## D-110 · Más estadísticas (2026-11-29)

El panel Estadísticas añade la memoria de la GPU y una tabla con cada pasada del último fotograma: el mapa de sombras, la escena y la
interfaz.

- **Llamadas de dibujo y triángulos:** se cuentan donde se dibuja (`GpuMesh.Draw` y `UiRenderer.Draw`) y se recogen al terminar cada
  pasada. Las líneas (cuadrícula y resaltado) son llamadas, pero no triángulos. Lo de la interfaz es del fotograma anterior: se declara
  antes de dibujarla.
- **Tiempo de GPU:** con consultas de tiempo de OpenGL (`GL_TIME_ELAPSED`), una por pasada y por cada uno de los últimos 4 fotogramas.
  La GPU va por detrás de la CPU (concepto 80): cada fotograma recoge las respuestas que ya llegaron, sin esperar; una que no llegó se
  pierde (se cuenta). Se muestra la media de los últimos 60. Una pasada que no se dibuja (el panel Escena oculto) cuenta como 0.
- **Memoria de la GPU, estimada:** OpenGL no dice cuánto ocupa cada objeto, así que el motor la calcula con el tamaño de cada uno al
  crearlo y la descuenta al liberarlo: texturas (con sus mipmaps, concepto 73), mallas (44 bytes por vértice y 4 por índice) y las
  imágenes de dibujo (la escena y su profundidad, el mapa de sombras y su vista). El driver puede usar algo más, y no cuenta los búferes
  de la interfaz, que cambian en cada fotograma: el panel lo dice.
- Al cerrar, el registro anota lo mismo, para poder medir sin mirar la pantalla.

## D-111 · Panel Consola (2026-11-29)

**Ver → Consola** muestra el registro dentro del editor, que antes solo salía en el terminal.

- `Log.History` guarda las últimas **1000 líneas** (hora, gravedad y texto) en un búfer circular, protegido para varios hilos (el driver
  escribe desde el suyo). Las anteriores siguen en el terminal, y el panel lo dice si se perdió alguna.
- Casillas por gravedad (información, avisos y errores, con cuántas hay de cada una), **Copiar** (lo que se ve, con el formato del
  registro) y **Limpiar**. Los avisos se ven en naranja y los errores en rojo. Si se estaba viendo el final, sigue al final.
- Las líneas solo se copian del registro cuando cambian (`Version`).
- **Consola** y **Mapa de sombras** empiezan ocultos y se abren flotando la primera vez: la disposición inicial y el tamaño de la escena
  no cambian, y se pueden acoplar donde se quiera.

## D-112 · Cómo se comprueba la Fase 11B (2026-11-29)

1. **Pruebas automáticas:** el historial del registro (orden, sitio lleno, vaciar, versión, muchos hilos a la vez) y el filtro; la
   memoria de texturas (mipmaps hasta 1 × 1, también de lados distintos) y de mallas; el contador de dibujo y las medias por pasada;
   el color de las normales y que los colores de las aristas no se confundan con nada; y el texto de los shaders (los modos, en su
   orden, y la vista del mapa leída sin comparar).
2. **La prueba de humo**, en su último fotograma, dibuja la escena en los cinco modos y mira un punto de la cara del cubo inicial y su
   arista de arriba (colores calculados en C# con luz). Compara 250 píxeles de la vista del mapa con la profundidad calculada en C#
   con un rayo desde la luz (con la inversa de su cámara), saltando los bordes de los objetos y el cartel recortado. Comprueba las
   llamadas y los triángulos de cada pasada, que haya tiempos de GPU de las tres, y la memoria de cada clase, sumada aparte objeto a
   objeto. En los fotogramas 5 a 21 abre la consola y el mapa (su imagen debe tener blanco y gris), filtra la consola y los cierra; en el 22,
   la interfaz pide el modo Normales y el centro del panel Escena debe verse del color de la normal +Z. Al cerrar, la memoria anotada
   debe volver a cero, como los recursos de GPU (si no, código 2).
3. **Los modelos reales del equipo**, con `--scene`: la memoria y lo que dibuja cada pasada, anotados al cerrar.
4. **Errores provocados:** 38. Se detectan 33: 29 al principio y 4 después de reforzar la prueba de humo y el cierre (la memoria debe
   volver a cero, los tiempos de GPU tienen un tope, la vista del mapa debe dibujarse con el panel abierto y el modo elegido en la
   interfaz debe llegar a la imagen). De los 5 que quedan, dos se cubren el uno al otro (los triángulos vuelven a rellenarse al empezar
   cada pasada y al terminar los objetos), dos no cambian nada en este equipo (todas las medidas de tiempo en una sola consulta, porque
   la respuesta llega siempre al fotograma siguiente; y leer el mapa sin el "sampler" que no compara, porque el driver de AMD devuelve
   igual la profundidad, aunque según OpenGL no está definido) y uno es solo texto de la interfaz (la tabla de pasadas), que se mira con
   el ratón.
5. **Con el ratón real**, con permiso del usuario: 11B.1 a 11B.9 de `MANUAL_TESTS.md`, y las capturas (con la pantalla apagada salían
   en blanco).
