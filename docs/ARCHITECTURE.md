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

`ArchitectureTests` comprueba las reglas 1, 3 y 4 sobre las bibliotecas compiladas.

## Decisiones de diseño

- **Matemáticas con `System.Numerics`**: incluido en .NET, con aceleración SIMD. Engine no depende de OpenTK
  e ImGui.NET usa los mismos tipos (`Vector2`, `Vector4`).
- **Modelo GameObject + Component**, al estilo de Unity: sencillo y orientado a objetos. Un ECS orientado a datos
  no se justifica hasta que haya un problema de rendimiento medido.
- **Shaders del motor embebidos en la DLL de Rendering**, para que nunca falle la carga por la carpeta de trabajo.
- **Todas las llamadas OpenGL en el hilo principal.** El contexto OpenGL pertenece al hilo que lo creó; la carga
  en segundo plano preparará datos y la subida a la GPU ocurrirá en el hilo principal.
- **Sin abstracciones anticipadas**: cada interfaz o capa nueva se añade cuando un caso real la necesita.

## Contenido actual (hasta la Fase 11B: herramientas de depuración)

| Módulo | Tipo | Responsabilidad |
|---|---|---|
| `GVX.Engine` | `EngineInfo` | Nombre y versión oficiales. |
| `GVX.Engine` | `Core/Log` | Registro de mensajes con hora y nivel (INFO, AVISO, ERROR); guarda las últimas líneas en `History`. |
| `GVX.Engine` | `Core/LogHistory`, `Core/LogEntry`, `Core/ConsoleFilter` | Las últimas 1000 líneas del registro en memoria (búfer circular, para varios hilos), para el panel Consola, y qué gravedades muestra. |
| `GVX.Engine` | `Core/FrameStats` | Media de la duración de los últimos fotogramas: FPS y milisegundos. |
| `GVX.Engine` | `Geometry/Vertex` | Vértice de 36 bytes (posición, color y normal) con disposición fija para la GPU. Las líneas no llevan normal. |
| `GVX.Engine` | `Geometry/MeshTopology` | Tipo de malla: triángulos o líneas. |
| `GVX.Engine` | `Geometry/MeshData` | Vértices e índices en memoria, validados (figuras completas, índices dentro de rango). |
| `GVX.Engine` | `Geometry/BuiltinMeshes` | Las mallas de las formas básicas, una de cada y compartida, con su clave (`cube`, `plane`, `sphere`): lo que escribe un archivo de escena en lugar de los vértices. |
| `GVX.Engine` | `Geometry/Primitives` | Generadores de mallas: triángulo de prueba; cubo, plano y esfera blancos, con sus normales y sus coordenadas de textura (la esfera, con su costura); cuadrícula con los ejes destacados y cubo de líneas para el resaltado. Colores de los ejes y del resaltado. |
| `GVX.Engine` | `Scene/GameScene` | Los objetos de un mundo y los que no tienen padre: crear, quitar una rama entera, nombres sin repetir, primer punto libre, recuento de triángulos y luz ambiente. |
| `GVX.Engine` | `Scene/GameObject` | Un objeto: número único, nombre, `Transform`, componentes, padre e hijos, y su matriz en el mundo. |
| `GVX.Engine` | `Scene/Component`, `Scene/MeshRenderer`, `Scene/Material` | Capacidades de un objeto: qué malla se dibuja (y, si sale de un modelo, de qué archivo y qué parte), con qué material (color, brillo, una textura de archivo o de un modelo, emisión, doble cara y recorte) y dónde queda su caja. |
| `GVX.Engine` | `Scene/ObjectNames` | Qué nombres puede tener un objeto: arregla los que llegan de fuera (sin caracteres de control, de hasta 127 bytes, con uno de reserva si no queda nada). |
| `GVX.Engine` | `Scene/Light` | Componente de luz, direccional o puntual: color, intensidad, alcance, si da sombra, y su dirección y posición en el mundo. |
| `GVX.Engine` | `Scene/Lighting` | Qué luces se usan (hasta 4, o la luz por defecto) y el cálculo de Blinn-Phong en C# (más la emisión, y cuánto llega de cada luz si hay sombra), con el que se comprueba lo que dibuja la GPU. |
| `GVX.Engine` | `Scene/Ray`, `Scene/ScenePicker` | Un rayo, y qué objeto toca y a qué distancia: el más cercano, con las mismas reglas que el dibujo (por detrás, solo los de doble cara). |
| `GVX.Engine` | `Scene/Shadows`, `Scene/ShadowView` | Las sombras sin GPU: qué luz da sombra, la caja de la escena, la cámara ortográfica de la luz que la abarca y si la luz llega a un punto (el cálculo en C# con el que se comprueba el mapa de sombras). |
| `GVX.Engine` | `Scene/SceneEditor` | Lo que el editor hace con una escena: crear formas (con una malla compartida por forma), importar modelos con sus materiales, seleccionar, eliminar y cambiar nombres, valores, materiales y padres, de modo que todo se pueda deshacer, y pasar a editar otra escena. No conoce la interfaz. |
| `GVX.Engine` | `Scene/SceneDocument` | La escena como documento: su archivo, si tiene cambios sin guardar y qué hacer con Nuevo, Abrir, Guardar, Guardar como y Salir para no perder trabajo. Lo que necesita del editor (elegir, leer y escribir archivos y preguntar) lo pide por `ISceneDocumentHost`. |
| `GVX.Engine` | `Scene/EditHistory`, `Scene/TransformState` | Deshacer y rehacer: dos pilas de cambios, con un límite de 200, y los valores de un `Transform` para poder volver a ellos. Sabe si hay cambios desde el último guardado. |
| `GVX.Engine` | `Scene/TransformGizmo` | El manipulador de la escena: la forma de sus asas, cuál hay bajo un píxel y cómo un arrastre mueve, rota o escala. Recibe rayos y píxeles; no conoce la interfaz. |
| `GVX.Engine` | `Scene/Transform` | Posición, rotación (cuaternión, y también en grados para editarla) y escala; matriz de modelo en orden escalar → rotar → trasladar, y matriz de normales. |
| `GVX.Engine` | `Scene/EulerAngles` | Conversión entre cuaterniones y grados, incluido el bloqueo de cardán. |
| `GVX.Engine` | `Scene/Camera` | Matrices de vista y proyección en perspectiva (profundidad 0..1), proporción de la ventana, conversión de un punto del mundo a su píxel y de un píxel a su rayo. |
| `GVX.Engine` | `Scene/OrbitCamera` | Maneja una `Camera` con un objetivo, una distancia y dos ángulos: órbita, desplazamiento, zoom y encuadre, con sus límites. Recibe números, no eventos de ratón. |
| `GVX.Engine` | `Scene/SceneViewport` | El lugar de la ventana donde se ve la escena: su tamaño en píxeles y la traducción entre ambos sistemas de coordenadas. |
| `GVX.Engine` | `Scene/OrbitCameraInput` | Reglas del ratón: un arrastre mueve la cámara según dónde empezó la pulsación. |
| `GVX.Engine` | `Imaging/ImageData`, `Imaging/Rgba32` | Una imagen en memoria: siempre 4 bytes por píxel (rojo, verde, azul y alfa), la fila de arriba primero, de hasta 4096 × 4096. No cambia después de crearla; se puede reducir a la mitad, o hasta que quepa en un lado máximo. |
| `GVX.Engine` | `Imaging/TextureSampling` | Cómo se lee una textura de un modelo: la repetición de cada eje (repetir, en el borde o en espejo) y si se ve pixelada. |
| `GVX.Engine` | `Core/LocalFilePaths`, `Core/FileSubject` | Qué rutas sirven para abrir un archivo que nombra otro archivo (una escena o un modelo): solo la ruta completa de un archivo en un disco de este equipo, nada de red, dispositivos ni nombres reservados. Lo usan las texturas y los modelos. |
| `GVX.Engine` | `Imaging/TexturePaths` | Las reglas de `LocalFilePaths` para las texturas, con sus mensajes. |
| `GVX.Engine` | `Imaging/ImageLoader`, `Imaging/ImageLoadResult` | La forma de una función que lee una imagen y devuelve la imagen o el motivo por el que no pudo: así Rendering recibe imágenes sin saber leer archivos. |
| `GVX.Engine` | `Models/ModelData`, `Models/ModelMesh`, `Models/ModelNode`, `Models/ModelMaterial`, `Models/ModelTexture`, `Models/ModelImage` | Un modelo en memoria: sus mallas (cada una con sus partes y el material de cada parte), su jerarquía de nodos, sus materiales ya traducidos al motor, sus texturas y sus imágenes, todavía comprimidas. Todo comprobado. |
| `GVX.Engine` | `Models/ModelPaths`, `Models/ModelMeshReference`, `Models/ModelTextureReference`, `Models/ModelLoader`, `Models/ModelTextureLoader`, `Models/ModelPlaceholder` | De qué archivo y qué parte sale la malla de un objeto, y de qué modelo y qué número una textura; cómo se piden un modelo y la imagen de una textura sin saber leer archivos, y el cubo con el que se ve un objeto cuyo modelo falta. |
| `GVX.Assets` | `Scenes/SceneSerializer` | Escena a texto JSON y al revés (formato versión 6; lee también de la 1 a la 5). Las texturas y los modelos, relativos a la carpeta de la escena, y las texturas de un modelo por su número; un modelo que falta no impide abrirla. Al leer, trata el archivo como un dato que no es de fiar: lista cerrada de componentes, límites y comprobaciones, y nada a medias. |
| `GVX.Assets` | `Scenes/SceneFile`, `Scenes/SceneFileException` | Guardar y abrir archivos `.gvxscene`, con mensajes en español que dicen qué falla. |
| `GVX.Assets` | `SafeFile` | Escribir un archivo sin arriesgar el anterior: un temporal en la misma carpeta que lo sustituye cuando está completo. |
| `GVX.Assets` | `FileProblems` | Los fallos del sistema de archivos explicados en español; lo comparten las escenas y las imágenes. |
| `GVX.Assets` | `Images/PngReader` | Lee un PNG: recorre y comprueba sus bloques (firma, cabecera, paleta, transparencia, datos y final). Trata el archivo como un dato que no es de fiar: lo que decide un píxel tiene que ser correcto y lo que no se usa se ignora. |
| `GVX.Assets` | `Images/PngPixelDecoder`, `Images/PngFormat` | Los píxeles de un PNG, fila a fila: descomprimir, quitar el filtro, pasar las muestras a 4 bytes y colocarlas (también con entrelazado). Nunca descomprime más de lo que anuncia la cabecera. |
| `GVX.Assets` | `Images/PngWriter` | Escribe un PNG sencillo y exacto: color con alfa de 8 bits, sin filtros. |
| `GVX.Assets` | `Images/JpegReader`, `Images/JpegFormat` | Lee un JPEG: recorre sus segmentos (tablas de cuantización y Huffman, cabecera, intervalo de reinicio, pasadas) y comprueba cada uno, con la misma regla que el PNG. Rechaza explicándolo lo que no lee (CMYK, 12 bits, aritmético, sin pérdida, jerárquico). |
| `GVX.Assets` | `Images/JpegScanDecoder` | Los datos comprimidos de cada pasada, bit a bit: secuencial y progresiva (DC, bandas AC con EOBRUN y refinamientos), con marcas de reinicio. Un dato cortado es un error. |
| `GVX.Assets` | `Images/JpegPixels` | De los coeficientes a los píxeles: la IDCT entera de libjpeg, la ampliación suave del color submuestreado y el paso de YCbCr a RGB. |
| `GVX.Assets` | `Images/Crc32`, `Images/Adler32` | Las dos sumas de comprobación del PNG: la de cada bloque y la de los datos comprimidos. |
| `GVX.Assets` | `Models/GltfReader`, `Models/GltfParser` | Lee modelos glTF 2.0 (`.gltf` y `.glb`): búferes, vistas, accesores (también intercalados y dispersos), mallas y nodos. Trata el archivo como un dato que no es de fiar, con límites que se miran antes de reservar memoria. |
| `GVX.Assets` | `Models/GltfParser.Materials` | El aspecto de un glTF: materiales (también especular y brillo), texturas, muestreos e imágenes (solo las que se usan), traducidos al material del motor. Un dato del aspecto que no vale se ignora con un aviso, sin impedir importar la forma. |
| `GVX.Assets` | `Models/ModelFile`, `Models/ModelFileException`, `Models/ModelLibrary` | Leer un modelo de un archivo (con sus archivos de datos aparte, con las reglas de `LocalFilePaths`), recordar los leídos para no leerlos dos veces y dar la imagen de una textura de un modelo, ya descomprimida y con su muestreo. |
| `GVX.Assets` | `Images/ImageFile`, `Images/ImageFileException` | Leer archivos de imagen, PNG o JPEG según su contenido (no su nombre), y guardar PNG, con límite de tamaño y mensajes en español que dicen qué falla. `TryLoad` es el `ImageLoader` del editor. |
| `GVX.Rendering` | `OpenGL/Framebuffer` | Destino de dibujo con textura de color y profundidad propia: ahí se dibuja la escena. Comprueba que el driver lo acepta. |
| `GVX.Rendering` | `Renderer` | Estado de dibujo de la escena (profundidad, `glClipControl`, descarte de caras, `glPolygonOffset`), fijado en cada pasada; la pasada del mapa de sombras; limpieza, dibujo sin luz y con luz (luces, sombra, material con su emisión, recorte y doble cara, y matriz de normales), sentido de las caras en objetos reflejados y lectura de píxeles; cómo colorea el shader en cada modo de vista (`Shading`) y el alambre (`glPolygonMode`). |
| `GVX.Rendering` | `SceneRenderer` | Dibuja el mapa de sombras de la luz que da sombra y, después, cada objeto con `MeshRenderer`, iluminado y con su material, su textura (de archivo o del modelo) y la imagen de su emisión (con la de aviso si su modelo falta), y guarda una `GpuMesh` por malla distinta, que libera al cambiar de escena. Dibuja en cada modo de vista y copia el mapa a su vista en gris. |
| `GVX.Rendering` | `TextureCache` | Las texturas de los materiales en la GPU, una por ruta o por textura de un modelo: la lee la primera vez que hace falta, con el `ImageLoader` o el `ModelTextureLoader` que recibe, y reduce las de más de 2048 píxeles de lado. Blanca sin textura; tablero magenta y negro, con el motivo guardado, si no se pudo leer. |
| `GVX.Rendering` | `UiRenderer`, `UiVertex`, `ScissorRect` | Dibujo de la interfaz en 2D: transparencia, recorte y textura. Recibe direcciones de memoria y números; no conoce ImGui. |
| `GVX.Rendering` | `OpenGL/ShadowMap` | El mapa de sombras: una imagen de 2048 × 2048 que solo guarda profundidad, con su framebuffer, que la GPU lee comparando y mezclando cuatro píxeles. |
| `GVX.Rendering` | `OpenGL/Texture2D` | Imagen RGBA en la GPU: las letras de la interfaz y las texturas de los objetos (con mipmaps y repetición, o pixelada; o con la repetición y el filtro que pide un modelo). |
| `GVX.Rendering` | `Shaders/ShaderLibrary` | Lectura de los shaders embebidos en la DLL. |
| `GVX.Rendering` | `OpenGL/Shader` | Compilación y enlace, errores del driver legibles, uniforms validados y envío de matrices, vectores, números y listas. |
| `GVX.Rendering` | `Shaders/lit_color`, `Shaders/shadow_depth`, `Shaders/shadow_view`, `Shaders/vertex_color` | Shaders de los objetos (textura, recorte, doble cara, Blinn-Phong por píxel, hasta 4 luces, la sombra de una y emisión, y los modos de vista), del mapa de sombras (solo profundidad, con el recorte), de su vista en gris y de lo que no se ilumina (cuadrícula y resaltado). |
| `GVX.Rendering` | `OpenGL/GpuMesh` | Malla en la GPU (VBO, EBO y VAO) y su dibujo como triángulos o líneas. |
| `GVX.Rendering` | `OpenGL/GLResources` | Recuento de objetos de GPU creados y liberados (también "samplers" y consultas de tiempo). |
| `GVX.Rendering` | `OpenGL/GLInfo` | Fabricante, GPU, versión del contexto OpenGL y bits de profundidad de la ventana. |
| `GVX.Rendering` | `OpenGL/GLVersion` | Lectura y comparación de versiones de OpenGL; define el mínimo (4.5). |
| `GVX.Rendering` | `OpenGL/GLDebug` | Mensajes de depuración del driver (KHR_debug) y recuento de errores. |
| `GVX.Rendering` | `SceneViewMode` | Los modos de vista de la escena: sombreado, alambre, sombreado con alambre, sin luz y normales. |
| `GVX.Rendering` | `RenderStatistics`, `DrawCounter`, `RenderPass`, `PassCounts` | Lo que dibuja cada pasada (llamadas y triángulos, contados en `GpuMesh` y `UiRenderer`) y la media de su tiempo de GPU. |
| `GVX.Rendering` | `OpenGL/GpuTimer` | Tiempo de GPU de cada pasada con consultas de OpenGL, repartidas entre los últimos 4 fotogramas para no esperar. |
| `GVX.Rendering` | `OpenGL/GpuMemory` | Memoria de la GPU estimada por el tamaño de lo que se crea: texturas (con mipmaps), mallas e imágenes de dibujo. |
| `GVX.Rendering` | `OpenGL/ShadowMapView` | El mapa de sombras copiado a una imagen gris de 512 × 512 (leído sin comparar, con un "sampler" propio), para el panel. |
| `GVX.Editor` | `EditorWindow` | Ventana OpenTK: ciclo de vida, ratón y teclado (siempre para la interfaz y, si `OrbitCameraInput` lo permite, para la cámara) y bucle de fotogramas. Como `ISceneDocumentHost`, abre los diálogos y lee y escribe las escenas; el título dice qué escena está abierta. |
| `GVX.Editor` | `FileDialogs` | Los diálogos de Windows para elegir un archivo (`comdlg32`). |
| `GVX.Editor` | `EditorSmokeTest` | La prueba de humo: crea objetos de prueba (deshaciendo y rehaciendo, y moviendo uno con el manipulador), añade luces, materiales, texturas y un modelo (creados en memoria; con un cartel de doble cara, recorte, emisión e imagen que se repite, visto por detrás, cuya sombra recortada cae sobre un cubo) y un objeto cuyo modelo falta, pasa la escena por el formato de archivo y sigue con la copia leída, comprueba la escena en su framebuffer (cada color iluminado, con su sombra, y el de la textura en ese punto, calculados aparte) y después la ventana ya compuesta. Desde la 11B, también los modos de vista, la vista del mapa contra rayos en C#, las estadísticas y la memoria calculadas aparte, y la consola y el mapa en sus paneles. |
| `GVX.Editor` | `ImGuiBackend/ImGuiController` | Une ImGui con el editor: le entrega el ratón y el teclado y traduce sus listas de dibujo a `UiRenderer`. |
| `GVX.Editor` | `ImGuiBackend/DockBuilder` | Disposición inicial de los paneles, con funciones de `cimgui` que ImGui.NET no ofrece. |
| `GVX.Editor` | `Panels/EditorUi` | Menú principal (con Archivo → Importar modelo...), atajos de teclado, paneles acoplables (jerarquía, escena, inspector y estadísticas), secciones Material (con emisión, doble cara, recorte y el campo Textura), Luz (con la casilla Sombras) y Escena del Inspector, asas del manipulador e iconos de las luces sobre la escena, Ver → Modo, paneles Consola y Mapa de sombras, la tabla de pasadas y la memoria de GPU en Estadísticas, y ventanas "Acerca de", "¿Guardar los cambios?" y de mensajes. |
| `GVX.Editor` | `EditorOptions`, `ExitCodes` | Argumentos de línea de comandos y códigos de salida. |

Los conceptos gráficos que usan estas piezas (VBO, VAO, shaders, interpolación…) se explican en
[CONCEPTS.md](CONCEPTS.md).

`GVX.Editor` no hace llamadas OpenGL directamente: la ventana solo presenta la imagen (`SwapBuffers`)
y todo el dibujo pasa por `Renderer`, `Framebuffer` y `UiRenderer`.

### Secuencia de arranque

1. Leer los argumentos. Si no son válidos, salir con código 3.
2. Crear la ventana **oculta** con un contexto OpenGL 4.5 Core (con marca de depuración en Debug).
   Si GLFW no puede crearlo, salir con código 1 y un mensaje claro.
3. Activar la depuración de OpenGL (solo en Debug) y consultar `GLInfo`.
4. Si la versión es menor que 4.5 o el búfer de profundidad tiene menos de 24 bits, salir con código 1 sin llegar
   a mostrar la ventana.
5. Crear el `Renderer` (`glClipControl`), compilar los shaders (también el del mapa de sombras), crear el framebuffer de la escena, iniciar ImGui y crear la vista del mapa (con su shader) y las consultas de tiempo de GPU. Si un
   shader no compila, le falta un uniform, el driver no acepta el framebuffer, falta la biblioteca `cimgui` o los vértices
   de ImGui no tienen la disposición esperada, salir con código 1 mostrando el motivo.
6. Crear la caché de texturas (sube la blanca y la de aviso), el `SceneRenderer` con su mapa de sombras (si el driver no lo acepta, salir con código 1) y subir la cuadrícula a la GPU. Si se indicó `--scene`, abrir esa escena; si no se puede, salir con código 1 explicando por qué.
7. Activar la sincronización vertical, mostrar la ventana y entrar en el bucle. Los
   eventos del ratón van a la interfaz y, si empezaron sobre la escena, a la cámara; los del teclado van a la interfaz y,
   si no se está escribiendo ni hay una ventana esperando respuesta, a los atajos (se ignoran en `--smoke-test`). En cada fotograma:
   1. Se declara la interfaz, y así se sabe el tamaño del panel Escena. Al terminar, se aplican la selección y el cambio de
      padre pendientes.
   2. Si el panel se ve, el framebuffer y la cámara se adaptan a su tamaño; se dibuja el mapa de sombras (y su vista en gris, si su panel se ve) y, en el framebuffer, en el modo de vista elegido, los objetos, la cuadrícula y el
      resaltado de lo seleccionado. Cada malla sube a la GPU la primera vez que hace falta.
   3. En la ventana se dibuja la interfaz, y uno de sus paneles muestra la textura de la escena. Cada pasada (sombras, escena e interfaz) anota lo que dibujó y mide su tiempo de GPU, que llega unos fotogramas después.
   4. Después de presentar la imagen se atiende lo pedido en el menú Archivo, la respuesta a "¿Guardar los cambios?", la X de la
      ventana (por `SceneDocument`) o "Elegir..." en el campo Textura e "Importar modelo...". Los diálogos de Windows se abren aquí, fuera del fotograma de la interfaz, y se actualiza el título.
8. Cerrar la ventana (la X, Alt+F4 o Archivo → Salir) con cambios sin guardar no cierra todavía: primero se pregunta. Las pruebas
   automáticas (`--exit-after-frames`, `--smoke-test`) cierran sin preguntar.
9. Al cerrar, liberar los objetos de GPU en `OnUnload` (el contexto aún está activo) y comprobar el resultado:
   código 2 si OpenGL informó errores, quedaron recursos sin liberar o la memoria anotada no volvió a cero; código 4 si falló la prueba de humo;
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
GVX.Engine/     Scene/  Geometry/  Imaging/  Models/  Core/
GVX.Rendering/  OpenGL/  Shaders/
GVX.Assets/     Scenes/  Images/  Models/
GVX.Editor/     ImGuiBackend/  Camera/  Panels/
GVX.Tests/      Engine/  Rendering/  Assets/  (Assets/Fixtures: archivos de referencia)
```
