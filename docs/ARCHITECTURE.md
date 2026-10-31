# Arquitectura de GVX Motor

## Módulos

| Proyecto | Tipo | Responsabilidad |
|---|---|---|
| `GVX.Engine` | Biblioteca | Escenas, objetos y componentes, transformaciones, ciclo de actualización, estado de la escena, matemáticas de cámara y datos de malla en memoria. |
| `GVX.Rendering` | Biblioteca | Contexto y llamadas OpenGL, shaders, buffers, mallas en GPU, materiales e iluminación. |
| `GVX.Assets` | Biblioteca | Archivos: serialización de escenas, importación de modelos y texturas, identificación de recursos. |
| `GVX.Editor` | Ejecutable | Ventana, interfaz del editor (paneles, jerarquía, inspector), herramientas de transformación y unión de los demás módulos. |
| `GVX.Tests` | Pruebas | Pruebas automatizadas de Engine, Assets y de la parte de Rendering que no necesita GPU. |

## Dependencias

```
GVX.Editor ──► GVX.Rendering ──► GVX.Engine
    │                                ▲
    ├────────► GVX.Assets ───────────┤
    └────────────────────────────────┘

GVX.Tests ──► GVX.Engine, GVX.Assets, GVX.Rendering
```

### Reglas

1. **GVX.Engine no depende de nada**: ni de otros proyectos ni de bibliotecas externas (OpenGL, ImGui, archivos).
   Así se puede probar a fondo sin abrir ventanas.
2. **Solo GVX.Rendering habla con la GPU.** Lee la escena del Engine; el Engine nunca conoce a Rendering.
3. **GVX.Assets no depende de Rendering.** Produce datos en memoria y Rendering los sube a la GPU.
4. **Solo GVX.Editor usa ImGui y la ventana.** Un futuro reproductor de juegos exportados no cargará la interfaz del editor.
5. **Sin ciclos.** El compilador lo garantiza: un proyecto no puede referenciar a otro que ya lo referencia.

`ArchitectureTests` comprueba las reglas 1 y 4 sobre las bibliotecas compiladas.

## Decisiones de diseño

- **Matemáticas con `System.Numerics`**: incluido en .NET, con aceleración SIMD. Engine no depende de OpenTK
  e ImGui.NET usa los mismos tipos (`Vector2`, `Vector4`).
- **Modelo GameObject + Component**, al estilo de Unity: sencillo y orientado a objetos. Un ECS orientado a datos
  no se justifica hasta que haya un problema de rendimiento medido.
- **Shaders del motor embebidos en la DLL de Rendering**, para que nunca falle la carga por la carpeta de trabajo.
- **Todas las llamadas OpenGL en el hilo principal.** El contexto OpenGL pertenece al hilo que lo creó; la carga
  en segundo plano preparará datos y la subida a la GPU ocurrirá en el hilo principal.
- **Sin abstracciones anticipadas**: cada interfaz o capa nueva se añade cuando un caso real la necesita.

## Contenido actual (Fase 5A)

| Módulo | Tipo | Responsabilidad |
|---|---|---|
| `GVX.Engine` | `EngineInfo` | Nombre y versión oficiales. |
| `GVX.Engine` | `Core/Log` | Registro de mensajes con hora y nivel (INFO, AVISO, ERROR). |
| `GVX.Engine` | `Core/FrameStats` | Media de la duración de los últimos fotogramas: FPS y milisegundos. |
| `GVX.Engine` | `Geometry/Vertex` | Vértice de 24 bytes (posición y color) con disposición fija para la GPU. |
| `GVX.Engine` | `Geometry/MeshTopology` | Tipo de malla: triángulos o líneas. |
| `GVX.Engine` | `Geometry/MeshData` | Vértices e índices en memoria, validados (figuras completas, índices dentro de rango). |
| `GVX.Engine` | `Geometry/Primitives` | Generadores de mallas: triángulo de prueba, cubo con un color por cara y cuadrícula con los ejes destacados. |
| `GVX.Engine` | `Scene/Transform` | Posición, rotación (cuaternión) y escala; matriz de modelo en orden escalar → rotar → trasladar. |
| `GVX.Engine` | `Scene/Camera` | Matrices de vista y proyección en perspectiva (profundidad 0..1), proporción de la ventana y conversión de un punto del mundo a su píxel. |
| `GVX.Engine` | `Scene/OrbitCamera` | Maneja una `Camera` con un objetivo, una distancia y dos ángulos: órbita, desplazamiento, zoom y encuadre, con sus límites. Recibe números, no eventos de ratón. |
| `GVX.Rendering` | `Renderer` | Estado de dibujo de la escena (profundidad, `glClipControl`, descarte de caras, `glPolygonOffset`), fijado en cada fotograma; limpieza, dibujo con matrices y lectura de píxeles. |
| `GVX.Rendering` | `UiRenderer`, `UiVertex`, `ScissorRect` | Dibujo de la interfaz en 2D: transparencia, recorte y textura. Recibe direcciones de memoria y números; no conoce ImGui. |
| `GVX.Rendering` | `OpenGL/Texture2D` | Imagen RGBA en la GPU (de momento, las letras de la interfaz). |
| `GVX.Rendering` | `Shaders/ShaderLibrary` | Lectura de los shaders embebidos en la DLL. |
| `GVX.Rendering` | `OpenGL/Shader` | Compilación y enlace, errores del driver legibles, uniforms validados y envío de matrices. |
| `GVX.Rendering` | `OpenGL/GpuMesh` | Malla en la GPU (VBO, EBO y VAO) y su dibujo como triángulos o líneas. |
| `GVX.Rendering` | `OpenGL/GLResources` | Recuento de objetos de GPU creados y liberados. |
| `GVX.Rendering` | `OpenGL/GLInfo` | Fabricante, GPU, versión del contexto OpenGL y bits de profundidad de la ventana. |
| `GVX.Rendering` | `OpenGL/GLVersion` | Lectura y comparación de versiones de OpenGL; define el mínimo (4.5). |
| `GVX.Rendering` | `OpenGL/GLDebug` | Mensajes de depuración del driver (KHR_debug) y recuento de errores. |
| `GVX.Editor` | `EditorWindow` | Ventana OpenTK: ciclo de vida, ratón y teclado (primero para la interfaz, después para `OrbitCamera`), redimensionado, bucle de fotogramas y prueba de humo. |
| `GVX.Editor` | `ImGuiBackend/ImGuiController` | Une ImGui con el editor: le entrega el ratón y traduce sus listas de dibujo a `UiRenderer`. |
| `GVX.Editor` | `Panels/EditorUi` | Menú principal, panel de estadísticas y ventana "Acerca de". |
| `GVX.Editor` | `EditorOptions`, `ExitCodes` | Argumentos de línea de comandos y códigos de salida. |

Los conceptos gráficos que usan estas piezas (VBO, VAO, shaders, interpolación…) se explican en
[CONCEPTS.md](CONCEPTS.md).

`GVX.Editor` no hace llamadas OpenGL directamente: la ventana solo presenta la imagen (`SwapBuffers`)
y todo el dibujo pasa por `Renderer`.

### Secuencia de arranque

1. Leer los argumentos. Si no son válidos, salir con código 3.
2. Crear la ventana **oculta** con un contexto OpenGL 4.5 Core (con marca de depuración en Debug).
   Si GLFW no puede crearlo, salir con código 1 y un mensaje claro.
3. Activar la depuración de OpenGL (solo en Debug) y consultar `GLInfo`.
4. Si la versión es menor que 4.5 o el búfer de profundidad tiene menos de 24 bits, salir con código 1 sin llegar
   a mostrar la ventana.
5. Crear el `Renderer` (`glClipControl`), compilar los shaders e iniciar ImGui. Si un shader no compila, le falta un
   uniform, falta la biblioteca `cimgui` o los vértices de ImGui no tienen la disposición esperada, salir con código 1
   mostrando el motivo.
6. Subir el cubo y la cuadrícula a la GPU, activar la sincronización vertical, mostrar la ventana y entrar en el
   bucle: los eventos del ratón van primero a la interfaz y, si no los usa, a la cámara (se ignoran en `--smoke-test`).
   En cada fotograma se declara la interfaz y se dibuja el cubo, la cuadrícula y, por encima, la interfaz.
7. Al cerrar, liberar los objetos de GPU en `OnUnload` (el contexto aún está activo) y comprobar el resultado:
   código 2 si OpenGL informó errores o quedaron recursos sin liberar; código 4 si falló la prueba de humo;
   0 si todo fue correcto.

## Configuración común

| Archivo | Función |
|---|---|
| `global.json` | Exige el SDK 10.0.402 y activa Microsoft Testing Platform para `dotnet test`. |
| `Directory.Build.props` | `net10.0`, nullable, usings implícitos y advertencias tratadas como errores en todos los proyectos. |
| `Directory.Packages.props` | Versiones de NuGet centralizadas: los `.csproj` no declaran versiones. |
| `.editorconfig` | Estilo de código y codificación UTF-8. |
| `.gitattributes` | Finales de línea normalizados y archivos binarios marcados. |

## Estructura prevista dentro de cada módulo

Las carpetas se crean cuando reciben su primer archivo:

```
GVX.Engine/     Scene/  Geometry/  Core/
GVX.Rendering/  OpenGL/  Shaders/
GVX.Editor/     ImGuiBackend/  Camera/  Panels/
GVX.Tests/      Engine/  Rendering/  Assets/
```
