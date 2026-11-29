# Plan de desarrollo de GVX Motor

Una fase solo se da por terminada cuando:

- compila sin errores ni advertencias, en Debug y en Release;
- todas las pruebas automatizadas pasan;
- la lista de [MANUAL_TESTS.md](MANUAL_TESTS.md) está revisada;
- hay un commit que sirve de punto de recuperación.

Cada fase empieza solo después de aprobarla explícitamente.

| Fase | Contenido | Estado |
|---|---|---|
| 0 | Diagnóstico del entorno y arquitectura | ✅ Completada |
| 1 | SDK privado de .NET 10, repositorio Git, solución con 5 proyectos, configuración común, documentación y primeras pruebas | ✅ Completada |
| 2 | Ventana "GVX Motor" con OpenGL 4.5 Core: comprobación de la versión al iniciar, depuración de OpenGL activa y cierre limpio | ✅ Completada |
| 3A | Primer triángulo: `Vertex`, `MeshData`, shaders embebidos, `Shader`, `GpuMesh` (VBO/EBO/VAO), control de recursos de GPU y prueba automática `--smoke-test` | ✅ Completada |
| 3B | Primer cubo: `Transform`, `Camera`, matrices modelo-vista-proyección, `glClipControl` (profundidad 0..1), búfer de profundidad, descarte de caras traseras, cubo girando | ✅ Completada |
| 4 | Cuadrícula en el plano XZ y cámara orbital (órbita, paneo, zoom) | ✅ Completada |
| 5A | Primera interfaz con ImGui sobre la escena: dependencia `ImGui.NET`, `UiRenderer`, menús, panel de estadísticas y ratón compartido con la cámara | ✅ Completada |
| 5B | Escena dentro de un panel y paneles acoplables. **Primera demostración** ([DEMO.md](DEMO.md)) | ✅ Completada |
| 6A | Objetos en la escena: `GameScene`, `GameObject`, `MeshRenderer`; paneles Jerarquía e Inspector; crear plano, esfera y cubo; eliminar; teclado en la interfaz | ✅ Completada |
| 6B | Padres e hijos, selección con clic en la escena y resaltado del objeto seleccionado | ✅ Completada |
| 7 | Herramientas de mover, rotar y escalar, más deshacer/rehacer | ✅ Completada |
| 8 | Guardar y cargar escenas | ✅ Completada |
| 9A | Luz y materiales de color: normales, Blinn-Phong por píxel, luces direccionales y puntuales, material por objeto | ✅ Completada |
| 9B | Texturas: lector de PNG propio, coordenadas de textura, imágenes en el material | ✅ Completada |
| 10A | Modelos glTF, la forma: lector propio de `.gltf` y `.glb`, mallas y jerarquía como objetos, formato de escena versión 4 | ✅ Completada |
| 10B | Modelos glTF, el aspecto: lector de JPEG propio, materiales y texturas del modelo, formato de escena versión 5 | ✅ Completada |
| 11 | Sombras (11A) y herramientas de depuración (11B) | ⏳ En curso: 11A y 11B hechas; falta probar la 11B con el ratón |
| 12 | Modo Play, entrada, audio y física | ⏳ Pendiente |
| 13+ | Scripting en C# y exportación de proyectos | ⏳ Pendiente |

## Lo que este plan no incluye

Solo queda apuntado: no hay nada decidido ni fechas. Terminar el plan permitiría hacer juegos 3D pequeños o medianos de estilo
*low-poly*, pero estas piezas limitan lo que se puede hacer y hoy no están en ninguna fase. Cuándo añadirlas, y si se añaden, lo decide
el usuario. Está en orden de cuánto limita su ausencia:

| Pieza | Sin ella |
|---|---|
| Animación por huesos | No hay personajes animados, y los protagonistas tienen que ser objetos rígidos |
| Interfaz de juego | No hay menús, marcadores ni textos dentro del juego |
| Sprites y cámara ortográfica | No hay juegos en 2D |
| Partículas | No hay humo, fuego ni explosiones |
| Navegación e inteligencia artificial | Los enemigos no saben encontrar un camino |
| Dibujo por instancias y niveles de detalle | Las escenas con muchos objetos se vuelven lentas |
| Terreno y carga por zonas | No hay mundos grandes |
| Red | No hay juego en línea |

## Fase 1: resultado verificado (2026-10-23)

- `dotnet build` en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 3 de 3 pruebas correctas. Se comprobó que las pruebas
  fallan si el nombre se altera a "GVXZ Motor".
- `dotnet run --project src/GVX.Editor` muestra `GVX Motor 0.1.0 - esqueleto de la Fase 1` y sale con código 0.
- El SDK 8 del sistema se niega a compilar el repositorio ("Requested SDK version: 10.0.402").
- Pendiente de revisión manual: abrir VS Code con el lanzador (ver [MANUAL_TESTS.md](MANUAL_TESTS.md)).

## Fase 2: resultado verificado (2026-10-23)

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 31 de 31 pruebas correctas (versiones de OpenGL, requisito 4.5, registro).
- `--exit-after-frames 120` en Debug y en Release: la ventana abre, dibuja 120 fotogramas en unos 1,2 s
  (sincronización vertical con el monitor de 100 Hz) y se cierra con código 0, sin procesos colgados.
- Contexto obtenido en el equipo de desarrollo: `4.5.0 Core Profile Context 25.8.1.250617`,
  AMD Radeon(TM) Graphics, GLSL 4.60.
- Depuración de OpenGL comprobada con un error provocado temporalmente (`GL_INVALID_ENUM`): se registró como
  `[ERROR]` y el editor salió con código 2. El error se retiró después.
- Argumentos no válidos: mensaje claro y código 3, sin abrir la ventana.
- No verificable en este equipo: el rechazo de una GPU con menos de OpenGL 4.5. Está cubierto por pruebas
  unitarias de `GLVersion` y `GLInfo`.
- Pendiente de revisión manual: pruebas 2.1 a 2.7 de [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 3A: resultado verificado (2026-10-24)

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 55 de 55 pruebas correctas. Cubren la disposición de `Vertex` (24 bytes,
  desplazamientos 0 y 12), la validación de `MeshData`, el triángulo (sentido antihorario, cubre el centro y no la
  esquina), los shaders embebidos (existen, `#version 450 core`, solo ASCII) y la comparación con el color de fondo.
- `--smoke-test` en Debug y Release: centro `RGB(69, 70, 116)` (escena dibujada; coincide con la interpolación
  esperada de 27 % rojo, 27 % verde y 45 % azul), esquina `RGB(28, 31, 38)` (fondo). Código 0.
- Recursos de GPU: 4 creados (programa, VAO, VBO, EBO) y 4 liberados.
- Errores provocados temporalmente y retirados después:
  - variable mal escrita en el shader → `ERROR: 0:12: 'v_Colour' : undeclared identifier`, código 1, sin mostrar la ventana;
  - triángulo sin dibujar → prueba de humo fallida, código 4;
  - triángulo sin liberar → "Quedaron 3 recurso(s) de GPU sin liberar", código 2.
- Pendiente de revisión manual: pruebas 3A.1 a 3A.4 de [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 3B: resultado verificado (2026-10-24)

- Compilación en Debug y Release: 0 advertencias, 0 errores. Hubo que usar `GL.CullFace(TriangleFace)`: la
  sobrecarga con `CullFaceMode` está obsoleta en OpenTK 4.9 y la regla de advertencias como errores lo detectó.
- `dotnet test --solution GVXMotor.slnx`: 85 de 85 pruebas correctas (30 nuevas): `Transform`, `Camera`
  (vista, profundidad 0..1, campo de visión, proporción), cubo (24 vértices, 12 triángulos hacia fuera, un color por
  cara), convención de matrices C#/GLSL, uniforms del shader, colores y búfer de profundidad.
- `--smoke-test` en Debug y Release: el centro muestra exactamente la cara +Z azul `RGB(51, 153, 219)` y la esquina,
  el fondo; código 0. El resultado es idéntico en ambas configuraciones gracias al paso de tiempo fijo.
- Búfer de profundidad: 24 bits. Recursos de GPU: 4 creados y 4 liberados. 120 fotogramas en tiempo real: código 0.
- Capturas en ventana panorámica y casi cuadrada: el cubo no se deforma y las caras se ocultan correctamente.
- Errores provocados temporalmente y retirados después:
  - orden de vértices invertido → falla `CreateCube_EveryTriangleFacesOutward`. La prueba de humo **no** lo detecta
    (ve la cara −Z morada por dentro), lo que demuestra por qué hacen falta ambos tipos de prueba;
  - uniform con otro nombre en GLSL → "no tiene el uniform 'u_Projection'", código 1 sin mostrar la ventana, y falla
    también el test que compara los nombres;
  - cámara mirando hacia otro lado → prueba de humo fallida, código 4.
- Incidencia durante la verificación: un error de compilación (`FormattableString` con dos cadenas concatenadas)
  hizo que una ejecución usara binarios antiguos. Se detectó, se corrigió y desde entonces los scripts de verificación
  se detienen si la compilación falla.
- Pendiente de revisión manual: pruebas 3B.1 a 3B.5 de [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 4: resultado verificado (2026-10-31)

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 143 de 143 pruebas correctas (58 nuevas): `OrbitCamera` (órbita, límites,
  el punto bajo el cursor sigue al ratón, zoom proporcional, encuadre), `Camera.WorldToPixel`, mallas de líneas,
  cuadrícula (simétrica, ejes de su color) y colores distinguibles.
- `--smoke-test` en Debug y Release: centro `RGB(51, 153, 219)` (cara +Z azul), esquina y celda vacía `RGB(28, 31, 38)`
  (fondo), eje X en rojo y eje Z en azul en los píxeles que calcula la cámara. Código 0.
- Recursos de GPU: 7 creados y 7 liberados. 120 fotogramas en tiempo real: código 0.
- Controles comprobados de extremo a extremo enviando mensajes de ratón y teclado **solo a la ventana** (sin mover el
  cursor real) y leyendo la cámara final en el registro: órbita, límite de ±89°, botón central, rueda con sus dos
  límites, tecla F y ventana casi cuadrada. Capturas revisadas desde arriba, desde abajo y con zoom máximo y mínimo.
- **No comprobado automáticamente:** Mayús + botón derecho. GLFW consulta el estado físico de Mayús y la suelta si no
  está pulsada de verdad, y comprobarlo pulsaría la tecla real del usuario. Es la prueba manual 4.5.
- Errores provocados temporalmente y retirados después:
  - sin límite del ángulo vertical, zoom sin límites, y desplazamiento u órbita con el signo invertido → fallan tests;
  - ejes con los colores cambiados → fallan tests y la prueba de humo (código 4);
  - líneas dibujadas como triángulos y cuadrícula sin dibujar → prueba de humo fallida, código 4;
  - cuadrícula sin liberar → "Quedaron 3 recurso(s) de GPU sin liberar", código 2.
- Defectos encontrados y corregidos durante la verificación:
  - la prueba de humo falló porque el punto de "celda vacía" elegido caía fuera de la imagen; se cambió por uno visible;
  - en la vista desde abajo, los ejes se veían punteados sobre la base del cubo (*z-fighting*); se corrigió con
    `glPolygonOffset` (ver D-034);
  - `MouseState.Delta` lee la posición real del cursor y no se podía comprobar sin moverlo; el ratón pasó a
    leerse por eventos (ver D-031).
- Limitación conocida: las líneas miden un píxel y no tienen suavizado, así que de lejos se ven dentadas o con cortes.
- Pendiente de revisión manual: pruebas 4.1 a 4.11 de [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 5A: resultado verificado (2026-10-31)

- Dependencia nueva, aprobada explícitamente: `ImGui.NET` 1.91.6.1, solo en `GVX.Editor` (detalles en D-036).
- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 179 de 179 pruebas correctas (36 nuevas): `FrameStats`, disposición de
  `UiVertex`, proyección y recorte de `UiRenderer`, shaders de interfaz, mezcla de colores y reglas de arquitectura
  (el Engine solo depende de .NET; Rendering no conoce ImGui ni la ventana).
- `--smoke-test` en Debug y Release: barra de menús `RGB(36, 36, 36)`, letras en el 8 % del primer menú, panel
  `RGB(16, 16, 16)`, cara +Z azul en el centro, ejes en su sitio, eje oculto bajo el cubo y fondo donde no hay nada.
  Código 0.
- Recursos de GPU: 12 creados y 12 liberados. 120 fotogramas en tiempo real: código 0. No aparece ningún `imgui.ini`.
- Controles de la cámara de la Fase 4: repetidos sobre el código final, siguen funcionando igual.
- Menús, panel y ratón compartido comprobados con mensajes enviados solo a la ventana: Salir, ocultar el panel desde
  el menú y con su X, Acerca de, mover el panel, rueda y arrastres sobre el panel (no mueven la cámara) y arrastre desde la
  escena que cruza el panel (sí la mueve).
- **Verificado solo en parte:** esas comprobaciones sobre la interfaz se hicieron en una compilación temporal que no
  reenvía a ImGui la salida del ratón (ver D-042). El ratón real sobre la interfaz queda para las pruebas manuales
  5A.2 a 5A.9.
- Errores provocados temporalmente y retirados después; los 13 se detectan:
  - interfaz sin dibujar, letras sin textura, sin transparencia, recorte sin invertir la Y, la escena sin apagar el recorte
    o sin encender la profundidad → prueba de humo fallida, código 4 (el recorte también falla un test);
  - textura de letras sin liberar → "Quedaron 1 recurso(s) de GPU sin liberar", código 2;
  - uniform con otro nombre, shader roto, `UiVertex` con otra disposición o `cimgui.dll` ausente → mensaje claro y código 1,
    sin mostrar la ventana (el uniform y `UiVertex` también fallan tests);
  - rueda o arrastre que ignoran la interfaz → lo detecta el script de controles.
- Defectos encontrados y corregidos gracias a esos errores provocados:
  - "sin transparencia" pasaba, porque el umbral de letras era demasiado flojo (30 %): bajó al 15 %;
  - "sin profundidad" pasaba, y es un punto ciego que venía de antes: con un cubo convexo dibujado al final la imagen no
    cambia. Ahora la cuadrícula se dibuja después del cubo y la prueba exige que el eje bajo el cubo no se vea.
- Fallos ocasionales del script de controles: algunas pruebas de la interfaz necesitaron un reintento. En un diagnóstico
  de 10 repeticiones, el único clic perdido coincidió con una pérdida de foco de la ventana, lo que apunta a actividad
  real en el equipo durante la prueba. No está demostrado que todos los anteriores tengan esa misma causa.
- Limitación conocida: la interfaz aún no recibe el teclado, porque ningún elemento lo necesita (ver D-039).
- Pendiente de revisión manual: pruebas 5A.1 a 5A.12 de [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 5B: resultado verificado (2026-10-31)

- Sin dependencias nuevas. Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 200 de 200 pruebas correctas (24 nuevas y 3 retiradas, de un método que dejó
  de hacer falta): reglas del ratón (`OrbitCameraInput`), traducción de coordenadas (`SceneViewport`) y `Framebuffer`.
- `--smoke-test` en Debug y Release: escena de 958×682 leída de su framebuffer (cara +Z azul, ejes en su sitio, eje oculto
  bajo el cubo), interfaz correcta, paneles acoplados, y los píxeles de la escena se ven iguales en el panel. Código 0.
- Recursos de GPU: 15 creados y 15 liberados. No aparece ningún `imgui.ini`.
- **Pruebas con el ratón y el teclado reales**, con permiso expreso del usuario (ver D-048). Se resuelven así dos
  limitaciones anteriores:
  - **Mayús + botón derecho**, sin comprobar desde la Fase 4, funciona: da el mismo desplazamiento que el botón central;
  - **la interfaz con el ratón real**, antes probada solo en una compilación temporal (D-042), funciona en la compilación normal.
- Comprobado con entrada real: órbita y sus límites, desplazamiento, rueda y sus límites, F, Esc, la X de la ventana, los tres
  menús, ocultar y recuperar el panel, cerrar con su X, ratón compartido, arrastrar el divisor, 40 cambios de tamaño
  seguidos, sacar paneles, pestañas, volver a acoplar y escena flotante.
- Pasada final sobre el código definitivo: 39 sesiones en Debug y 24 en Release, sin ningún problema ni reintento.
- Tamaños de ventana: 640×400, 180×70 (sin fallos, y la escena se recupera), maximizada (escena de 1598×979, sin deformar) y
  minimizada (como mucho, un 0,1 % de la CPU del equipo).
- Resistencia en Release: 45 s de actividad continua y 30 s en reposo. Memoria privada 125 → 153 → 129 MB e identificadores
  estables (497 → 499). No hay indicios de fugas, aunque una prueba tan corta no las descarta del todo.
- Errores provocados temporalmente y retirados después; los 17 se detectan:
  - framebuffer incompleto → "no está completo (estado del driver: FramebufferIncompleteAttachment)", código 1;
  - framebuffer sin liberar → "Quedaron 3 recurso(s) de GPU sin liberar", código 2;
  - imagen invertida, framebuffer sin profundidad, escena dibujada en la ventana, panel sin la imagen, framebuffer o
    cámara que no siguen al panel, títulos sin UTF-8, función nativa inexistente y `SceneViewport` sin invertir → prueba de
    humo fallida, código 4 (imagen invertida y `SceneViewport` también fallan tests);
  - arrastre que no termina al soltar y Mayús ignorada → fallan tests (Mayús también, con el ratón real);
  - pulsar fuera del panel, rueda que ignora el panel y desplazar con la altura de la ventana → lo detecta la prueba con
    el ratón real;
  - acople desactivado → el proceso termina con un acceso inválido dentro de `cimgui` (código `0xC0000005`). Se detecta, pero
    de forma brusca. Solo puede ocurrir quitando esa línea del código, así que no se añadió ninguna protección.
- Defecto corregido gracias a esos errores: sin disposición inicial, el panel Escena arrancaba diminuto, porque la imagen se
  adapta al panel. Ahora tiene un tamaño inicial de 640×360.
- Errores míos en los scripts de prueba, no en el motor: un valor esperado mal copiado y tres veces mala puntería al arrastrar
  (la diana de acople y el título de un panel flotante). Las capturas lo aclararon en todos los casos.
- Limitaciones conocidas: la disposición de los paneles no se guarda; el búfer de profundidad de la ventana ya no se
  usa, pero se conserva por ahora (ver D-044).
- Pendiente de ver por una persona: la fluidez y la comodidad de la cámara, marcadas en [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 6A: resultado verificado (2026-10-31)

- Sin dependencias nuevas. Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 275 de 275 pruebas correctas (75 nuevas): grados y cuaterniones, incluido el bloqueo de
  cardán; `GameObject`, `GameScene` y `SceneEditor`; plano y esfera (orientados hacia fuera, esfera cerrada); objetos reflejados.
- `--smoke-test` en Debug y Release: escena de 727×682. Se crean un cubo estirado y girado, una esfera y un plano reflejado por el mismo
  camino que el menú, y se ven donde deben; un plano eliminado ya no se ve; cuatro paneles en su sitio; filas, inspector y
  resaltado correctos; 9 de 9 píxeles iguales en el panel. Código 0.
- Recursos de GPU: 21 creados y 21 liberados en la prueba de humo (3 mallas para 4 objetos); 15 y 15 solo con el cubo inicial.
  120 fotogramas: código 0. Argumento no válido: código 3. No aparece ningún `imgui.ini`.
- **Pruebas con el ratón y el teclado reales**, con permiso expreso del usuario para esta fase: 59 sesiones en Debug y 59 en Release, sin
  problemas ni reintentos en la pasada final. Cubren crear, seleccionar, eliminar, cambiar el nombre (con acentos, `%` y `##`), escribir y
  arrastrar valores, escala negativa y cero, cambiar de objeto en mitad de una edición, Esc, F y Supr mientras se escribe, la cámara con la
  nueva disposición, cerrar y recuperar paneles, flotantes, 41 objetos, y ventanas de 640×400, 180×70 y maximizada.
- Resistencia en Release: 45 s creando, editando y eliminando objetos y 30 s en reposo. Memoria privada 124 → 142 → 136 MB e
  identificadores estables (497 → 500). No hay indicios de fugas, aunque una prueba tan corta no las descarta del todo.
- Errores provocados temporalmente y retirados después; los 30 se detectan:
  - la escena sin transformaciones, los grados sin llegar a la rotación, X e Y cambiados, eliminar sin quitar el objeto, una malla por objeto,
    esfera del revés, reflejo calculado al revés, reflejados sin cambiar el sentido, jerarquía sin filas o sin resaltar, inspector vacío y
    disposición cambiada → prueba de humo fallida, código 4 (varios fallan también tests);
  - malla nueva en cada dibujo o mallas sin liberar → "Quedaron 360 recurso(s)" o "Quedaron 9 recurso(s) de GPU sin liberar", código 2;
  - signo mal en la conversión a grados, eliminar sin avisar al objeto, punto libre fijo, nombres sin numerar, crear sin seleccionar,
    plano boca abajo y crear encima de otro objeto → fallan tests;
  - Esc, F o Supr que actúan mientras se escribe, selección que cambia al instante, campos sin límite, y teclas o caracteres que no
    llegan → lo detecta la prueba con el ratón real;
  - nombre sin escapar el `%` → el proceso termina con `0xC0000409`; nombre vacío aceptado → termina con una excepción (`0xE0434352`).
    Se detectan, pero de forma brusca: por eso esos dos casos están protegidos.
- Defecto corregido gracias a las pruebas: entre las filas de la jerarquía quedaban 4 píxeles donde un clic no hacía nada. Ahora son contiguas.
- Errores míos, no del motor: en el script, una variable con el mismo nombre que un parámetro desvió los clics del campo Nombre; dos valores
  esperados de la cámara estaban calculados para otra altura de panel; un error provocado no compilaba; y otro estaba mal planteado,
  porque comprobaba los campos numéricos en lugar del nombre, que es donde está el riesgo (ver D-051).
- Limitaciones conocidas: los objetos nuevos avanzan solo en X y acaban fuera de la vista (D-050); en una ventana muy pequeña, la Escena
  se queda estrecha hasta que se mueve un divisor; Esc cierra el editor sin preguntar, y habrá que revisarlo cuando se pueda guardar (D-054).
- Pendiente de una persona: 6A.15 (portapapeles, que no se probó para no sobrescribir el del usuario) y 6A.16 (comodidad), en
  [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 6B: resultado verificado (2026-10-31)

- Sin dependencias nuevas. Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 337 de 337 pruebas correctas (62 nuevas): padres e hijos, ciclos, cambiar de padre sin mover el objeto,
  ramas al eliminar, rayos, selección por rayo (el más cercano, caras traseras, reflejados, hijos) y caja envolvente.
- `--smoke-test` en Debug y Release: una esfera que cuelga de un objeto vacío se ve en el sitio de su padre; la caja blanca rodea al objeto
  seleccionado y a ningún otro; cada punto de la imagen elige el objeto que se ve en él; 5 filas, 3 mallas y 10 de 10 píxeles iguales en el panel.
  Código 0.
- Recursos de GPU: 24 creados y 24 liberados en la prueba de humo; 18 y 18 solo con el cubo inicial. 120 fotogramas: código 0. Argumento no
  válido: código 3. No aparece ningún `imgui.ini`.
- **Pruebas con el ratón y el teclado reales**, con permiso expreso del usuario para esta fase: 32 sesiones nuevas en Debug y en Release, sin
  problemas ni reintentos en la pasada final. Cubren el clic en la escena (tras orbitar, desplazar y mover un divisor, y con la escena flotante),
  lo que está delante, el resaltado de cada forma, arrastrar filas, seguir al padre, soltar en la zona vacía, los destinos no válidos, nietos,
  cerrar ramas, eliminar ramas y F sobre un hijo.
- Las 59 sesiones de la 6A se repitieron sobre el código final en Debug, sin problemas. **En Release no se repitieron:** el usuario necesitó el
  equipo. Se hicieron en Release en la 6A, antes de estos cambios, y la prueba de humo y las 32 sesiones nuevas sí pasan en Release.
- Resistencia en Release: memoria privada 123 → 141 → 136 MB e identificadores estables (495 → 498). No hay indicios de fugas, aunque una
  prueba tan corta no las descarta del todo.
- Errores provocados temporalmente y retirados después; los 26 se detectan:
  - dibujo o matriz de mundo que ignoran al padre, un hijo que sigue en las raíces, clic que ignora al padre o los reflejados, rayo con la Y
    invertida, sin resaltado, resaltado que no sigue al objeto y jerarquía sin hijos → prueba de humo fallida, código 4 (varios fallan también tests);
  - caja del resaltado sin liberar → "Quedaron 3 recurso(s) de GPU sin liberar", código 2;
  - matrices en otro orden, ciclos permitidos, eliminar sin la rama, punto libre con la posición propia, clic que cuenta caras traseras o que
    elige lo más lejano, `WindowToPixel` sin invertir y resaltado sin el tamaño de la malla → fallan tests;
  - cambiar de padre moviendo el objeto, escena sin reaccionar al botón izquierdo, flecha que selecciona, zona vacía sin admitir soltar,
    arrastre sin recordar el objeto y F con la posición propia → lo detecta la prueba con el ratón real (el primero, también tests);
  - padre cambiado en mitad de la lista o soltar donde no se puede → el proceso termina con una excepción. Se detectan, pero de forma brusca: por
    eso el cambio espera al final del fotograma y `CanHaveParent` filtra el destino.
- Defecto corregido gracias a las pruebas: `Matrix4x4.Decompose` falla con la inclinación, no con la escala 0, como daba por hecho. Un objeto girado
  dentro de un padre con escala desigual habría saltado de sitio. Ahora conserva su posición (D-055).
- Errores míos, no del motor: en el script, dos clics apuntaban donde no había nada y a otra prueba le faltaba el clic; dos errores provocados estaban
  mal planteados (soltar un objeto sobre sí mismo ya lo rechaza ImGui, y otro no compilaba); y `WindowToPixel` sin invertir no se nota con un clic en
  el centro del panel, donde invertir no cambia nada. Ese caso lo detectan los tests.
- Incidencias: la prueba con ratón real se detuvo sola una vez, porque el usuario movió el cursor; la salvaguarda funcionó. La vuelta programada para
  las 18:51 no se ejecutó, porque el equipo se apagó a las 18:28 (Windows registra un apagado ordenado desde la sesión del usuario, no un fallo).
- Limitaciones conocidas: si se elige en la escena un objeto dentro de una rama cerrada, la jerarquía no abre la rama; un objeto vacío no se puede
  elegir en la escena ni se resalta; el resaltado mide un píxel de grueso; no hay deshacer, y eliminar un padre se lleva toda la rama.
- Pendiente de una persona: 6B.15 (comodidad), en [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 7: resultado verificado (2026-10-31)

- Sin dependencias nuevas. Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 401 de 401 pruebas correctas (64 nuevas): historial, deshacer cada tipo de cambio, volver al lugar exacto en la lista, y
  asas, arrastres, ejes, padres y casos con el rayo casi paralelo.
- `--smoke-test` en Debug y Release: deshacer y rehacer dejan la escena igual, un plano movido con el manipulador llega a su sitio, 3 de 3 asas con su color y que se
  pueden coger, y 10 de 10 píxeles iguales en el panel. Recursos de GPU: 24 y 24. 120 fotogramas: código 0. Argumento no válido: código 3. Sin `imgui.ini`.
- **Pruebas con el ratón y el teclado reales**, con permiso expreso del usuario para esta fase, sobre el código final:

  | Batería | Debug | Release |
  |---|---|---|
  | Fase 7 | 49 de 49 | 49 de 49 |
  | Fase 6B | 32 de 32 | 32 de 32 |
  | Fase 6A | 59 de 59 | **41 de 59: sin terminar** |

- **Sin comprobar sobre el código final:** las 18 últimas sesiones de la 6A en Release y la prueba de resistencia. Se detuvieron porque el usuario necesitó el equipo y
  pidió parar. La última resistencia completa es la de la 6B.
- Errores provocados temporalmente y retirados después: se detectan 36 de 37, con tests, con la prueba de humo o con la prueba con ratón real. **El que no se detecta:** quitar la
  guarda de los atajos durante un arrastre. La prueba sigue pasando, probablemente porque ImGui ya mantiene un elemento activo mientras el botón sigue pulsado sobre la ventana y
  la otra condición de esa línea lo cubre. No lo comprobé: la guarda se queda, porque no conviene depender de ese detalle interno.
- Defectos corregidos gracias a las pruebas:
  - al rehacer un "eliminar", quedaba seleccionado otro objeto;
  - dos puntos ciegos de la prueba de humo: comparaba el color de las asas con la misma función que las pinta, y leía el píxel con la misma conversión que las dibuja, así que
    no podía fallar. Ahora calcula ambos aparte, y los dos errores provocados se detectan.
- Incidencias:
  - la batería se cortó una vez al capturar la ventana ("el parámetro no es válido") y una repetición no dejó resultado. Después pasó entera y Windows no registró ningún fallo del
    editor. **La causa sigue sin conocerse;**
  - la salvaguarda detuvo dos veces la batería de la 6A porque el cursor se movió, y funcionó como debía;
  - un código de salida extraño en una prueba de humo fue un error mío: no fijé la ruta del SDK privado en ese comando.
- Errores míos en los scripts, no en el motor: dos arrastres mal apuntados o sin hacer, una prueba de `Ctrl+Z` sin nada que deshacer, que no demostraba nada, y un error provocado
  que no compilaba.
- Limitaciones conocidas: las asas no tienen profundidad, y la parte trasera de un anillo se ve igual que la delantera; mover y rotar solo usan los ejes del mundo; un eje visto de
  frente o un anillo de canto no se pueden arrastrar hasta que cambia la vista; seleccionar no se deshace.
- Pendiente de una persona: 7.14 (comodidad de las asas), en [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 8: resultado verificado (2026-11-07)

- Sin dependencias nuevas: `System.Text.Json` viene con .NET. Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 566 de 566 pruebas correctas (165 nuevas):
  - mallas básicas, cambios sin guardar en el historial y cambio de escena;
  - `SceneDocument` con un editor de mentira: Nuevo, Abrir, Guardar, Guardar como y Salir, con las tres respuestas, diálogos cancelados y
    guardados que fallan;
  - el formato exacto, la ida y vuelta bit a bit (con 3000 posiciones al azar, -0 y los valores extremos), la jerarquía y el orden de los
    hermanos, nombres con acentos, `%`, `##` y emojis;
  - unos 60 archivos rotos o malintencionados, como `"type": "System.IO.File"`, números infinitos, ciclos, ids repetidos o 1000 corchetes anidados;
  - archivos de verdad: guardado seguro con un fallo simulado a mitad, archivos en uso, de solo lectura, enormes o que no son UTF-8;
  - la regla de arquitectura de Assets (solo depende del Engine y de .NET).
- `--smoke-test` en Debug y Release: la escena de prueba pasa por el formato de archivo (5 de 5 objetos iguales, sin avisos) y todas las
  comprobaciones de píxeles se hacen sobre la copia leída. Recursos de GPU: 24 y 24. 120 fotogramas: código 0.
- `--scene`: con un archivo bueno abre la escena (código 0); inexistente o roto, sale con el motivo y código 1; sin ruta, repetido o junto a
  `--smoke-test`, código 3.
- **Pruebas con el ratón y el teclado reales**, con permiso expreso del usuario para esta fase. Los diálogos de Windows se manejaron con mensajes a
  sus controles, sin mover el cursor, y los archivos se guardaron en una carpeta temporal:

  | Batería | Debug | Release |
  |---|---|---|
  | Fase 8 | 24 de 24 | 24 de 24 |
  | Fase 6A, las 18 sesiones que faltaban desde la Fase 7 | — | 18 de 18 |

  Cubren el menú y los cuatro atajos, el `*` del título, guardar, guardar encima (con la confirmación de Windows), guardar como, abrir, la pregunta
  con sus tres respuestas desde la X, Alt+F4, Salir, Nuevo y Abrir, Esc y Supr con la pregunta abierta, deshacer hasta lo guardado, un archivo
  roto, uno con avisos, uno en uso, Ctrl+S mientras se escribe y que Esc ya no cierra.
- Con mensajes a la ventana: el título, que Esc no cierra y que la X cierra sin preguntar si no hay cambios.
- Errores provocados temporalmente y retirados después; los 28 se detectan:
  - en el historial, el cambio de escena y `SceneDocument`: guardar sin recordar el estado, números de estado repetidos, la base que no avanza al
    olvidar, cambiar de escena conservando historial o selección, preguntar dónde guardar cada vez, seguir adelante tras Cancelar o tras un guardado
    fallido, atender órdenes durante la pregunta, perder trabajo sin preguntar, cambiar de archivo aunque abrir falle y una malla nueva en cada uso →
    fallan tests;
  - al leer y escribir: aceptar componentes cualquiera, números infinitos, propiedades desconocidas, nombres con caracteres de control, jerarquías
    sin límite, archivos enormes o que no son UTF-8, no usar los grados guardados, escribir directamente sobre el archivo o dejar el temporal →
    fallan tests;
  - no guardar la escala y dejar a los hijos sin padre → fallan tests y la prueba de humo (código 4); perder el orden de los hermanos → solo
    tests, porque en la escena de la prueba de humo ningún padre tiene dos hijos;
  - Esc que vuelve a cerrar el editor → lo detecta la prueba con mensajes.
- **Sin errores provocados:** las guardas de la interfaz, es decir, la pregunta al cerrar la ventana, los atajos bloqueados con la pregunta abierta y
  olvidar lo pendiente al cambiar de escena. Las sesiones con ratón real comprueban que funcionan, pero no que fallarían sin ellas: no se hizo para no
  alargar el uso del equipo del usuario.
- **La prueba de resistencia** sigue sin repetirse desde la Fase 6B.
- Defecto corregido gracias a las pruebas: al guardar sobre un archivo abierto en otro programa, el mensaje decía "no hay permiso o es de solo
  lectura", porque Windows lo comunica como acceso denegado. Ahora menciona también que otro programa puede tenerlo abierto, y un test lo comprueba.
- Errores míos en los scripts, no en el motor:
  - Esc no cierra un menú de ImGui (el editor no activa la navegación con teclado), y mi clic en "Crear" cerró el menú abierto en lugar de abrir otro;
  - UI Automation no veía el cuadro del nombre ni los botones del diálogo, y se pasó a mensajes Win32;
  - **un archivo creado por error fuera de la carpeta temporal:** al poner la ruta con `WM_SETTEXT`, el diálogo la ignoró y guardó `Escena.gvxscene`
    en la carpeta Documentos del usuario (en OneDrive). Ahora el script escribe la ruta carácter a carácter y solo pulsa Guardar si el cuadro dice
    exactamente esa ruta. El usuario pidió borrarlo y se envió a la Papelera de reciclaje (2026-11-07).
- Limitaciones conocidas:
  - mientras un diálogo de Windows está abierto, el editor no se redibuja;
  - no se guardan la cámara ni los paneles, y no hay archivos recientes ni guardado automático;
  - Esc no cierra los menús abiertos, como antes;
  - una malla que no sea una forma básica no se puede guardar; hoy no existen, y llegarán con los modelos (Fase 10);
  - al abrir, los objetos se crean de nuevo en el orden de la jerarquía, con números nuevos.
- Pendiente de una persona: 8.17 (leer un archivo con el Bloc de notas) y 8.18 (comodidad), en [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 9A: resultado verificado (2026-11-07)

- Sin dependencias nuevas. Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`: 674 de 674 pruebas correctas (108 nuevas):
  - normales de cada forma (miden 1, apuntan hacia fuera y coinciden con el sentido de los triángulos) y vértice de 36 bytes;
  - matriz de normales: perpendicular a la superficie en objetos estirados (y la del modelo no lo sería), giros, traslación, reflejo y escala 0;
  - el cálculo de la luz: ambiente, coseno, reflejo, límite a 1, atenuación, hasta 4 luces y la luz por defecto;
  - qué luces se usan: orden de la jerarquía, dirección girada como su objeto y su padre, posición en el mundo y color por intensidad;
  - material, luz y luz ambiente: valores por defecto, límites y vuelta a un estado guardado; crear luces y deshacer sus cambios;
  - formato versión 2: ida y vuelta exacta, valores por defecto, archivos de la versión 1 y 21 archivos con valores no válidos;
  - el shader con luz: sus uniforms, sus atributos donde los pone `GpuMesh` y el mismo número de luces que el Engine.
- `--smoke-test` en Debug y Release: la escena de prueba tiene una luz de cada clase, un material teñido y brillante, luz ambiente propia y una esfera aplastada.
  Cada color iluminado que se lee de la imagen coincide con el que calcula `Lighting.Shade` en C#: en este equipo, byte a byte (centro del cubo inicial, dos caras del
  cubo creado, el plano y la esfera). La luz puntual añade hasta 105 en un canal del plano. Recursos de GPU: 25 y 25. 120 fotogramas: código 0.
- **Pruebas con el ratón y el teclado reales**, con permiso expreso del usuario para esta fase: 13 sesiones en Debug y 13 en Release, todas correctas. Cada una
  guarda la escena en una carpeta temporal y comprueba los valores leyendo el archivo. Cubren crear luces, el alcance escrito, el tipo con su lista, la intensidad
  arrastrada y deshecha de una vez, el color escrito y arrastrado (deshacer y rehacer), abrir el selector de color, el brillo, la luz ambiente, elegir una luz por su
  icono (también delante de un objeto), guardar y abrir con luces (el archivo vuelve idéntico) y abrir una escena de la Fase 8.
- Errores provocados temporalmente y retirados después; los 23 se detectan:
  - en el shader y el renderer (normales con la matriz del modelo, normal sin normalizar, media luz ambiente, sin color del material, puntuales como direccionales,
    sin reflejos, solo la primera luz, normal leída donde está el color) → prueba de humo, código 4;
  - en el cálculo en C# (difusa sin coseno, atenuación sin suavizar) → tests y prueba de humo; sin limitar a 1, dirección que no sigue al objeto, sin límite de luces y
    luz por defecto aunque haya luces → tests (la última, también la prueba de humo);
  - normales del cubo hacia dentro → tests y prueba de humo; no guardar el color del material o no leer la luz ambiente → tests y prueba de humo;
  - colores fuera de 0 a 1, propiedades de luz en un `MeshRenderer`, cambios de material sin anotar, deshacer la luz ambiente sin quitar la selección, luz nueva sin
    inclinar y un material compartido por todos → tests.
- **Sin comprobar:** arrastrar dentro del selector de color (se comprobó que se abre, y el arrastre de una vez en el campo G), girar una luz con el manipulador y que los
  atajos no actúen durante una edición del Inspector. Tampoco con errores provocados las guardas de la interfaz.
- Errores míos en los scripts, no en el motor: una sesión esperaba la línea "Seleccionado" al crear una luz, pero esa línea solo aparece al elegir con un clic.
- Limitaciones conocidas:
  - **el color del material multiplica el de las caras del cubo:** un cubo con material rojo no se ve rojo, porque su cara azul por rojo da un azul oscuro. Está pendiente
    de que el usuario decida si el cubo pasa a ser blanco;
  - sin corrección de gamma, los degradados se ven algo más oscuros que en motores con sRGB;
  - en caras planas, un brillo alto deja un reflejo tan pequeño que casi no se ve;
  - hasta 4 luces; el selector de color de ImGui tiene algunos textos en inglés ("Current", "Original");
  - las luces no se ven en la imagen final de un juego (solo su icono en el editor) y no hay sombras (Fase 11).
- Pendiente de una persona: 9A.1, 9A.3, 9A.7 (ver el reflejo moverse), 9A.13 (comodidad) y el arrastre dentro del selector (9A.8), en [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 9B, primera parte: lector de PNG. Resultado verificado (2026-11-16)

La fase se aprobó en dos pasos: primero el lector ("Lector propio") y después el resto, con el cubo blanco. Esta parte no cambia nada de lo que se ve en el
editor ni la versión (0.9.0): añade a `GVX.Assets` la lectura de imágenes que usarán las texturas. Sin dependencias nuevas.

- Compilación en Debug y Release: 0 advertencias, 0 errores. `--smoke-test` en Debug y Release: código 0, como antes (25 recursos de GPU creados y liberados).
- `dotnet test --solution GVXMotor.slnx`, en Debug y en Release: 982 de 982 pruebas correctas (308 nuevas):
  - las 15 combinaciones de tipo de color y bits del formato, con entrelazado y sin él, en 14 tamaños y con los 5 filtros, cada uno solo y mezclados;
  - transparencia declarada (tRNS) en gris, color y paleta; redondeo de 16 a 8 bits y reparto de niveles de 1, 2 y 4 bits;
  - 31 imágenes escritas por los codificadores de Windows (WIC y GDI+), en todas las variantes que saben escribir: los píxeles coinciden con su fórmula;
  - cada motivo de rechazo con su mensaje: firma, otros formatos de imagen, bloques dañados, cortados, repetidos o fuera de sitio, cabeceras imposibles (las
    65 536 parejas de tipo de color y bits: solo se aceptan las 15 del formato), paletas, filtros que no existen, datos de menos y de más;
  - una bomba de descompresión (100 MB de ceros) y un archivo diminuto que anuncia 4096 × 4096: se rechazan sin reservar ni 1 MB;
  - robustez: 30 archivos cortados en cada byte y con cada bit cambiado (todos se rechazan) y 61 000 archivos dañados al azar con semilla fija, con las sumas de
    comprobación recalculadas para que el daño llegue dentro. El lector solo devuelve una imagen o lanza `ImageFileException`;
  - el escritor (ida y vuelta exacta, también de 4096 × 4096), CRC-32 y Adler-32 con sus valores de referencia, `ImageFile` con archivos de verdad e `ImageData`.
- **Un fallo real, encontrado por una prueba y corregido:** unos datos comprimidos cortados justo antes de su suma de comprobación final se leían como buenos,
  porque .NET no avisa de ese corte. Ahora el lector calcula la suma (Adler-32) y la compara.
- **Comparación con el decodificador de PNG de Windows (WIC),** hecha a mano con herramientas temporales que no están en el repositorio:

  | Archivos | Idénticos byte a byte | Equivalentes | Distintos | Solo los lee Windows |
  |---|---|---|---|---|
  | 317 de una matriz propia (todas las variantes, con tRNS) | 279 | 38 | 0 | 0 |
  | 9193 PNG de programas instalados (665 millones de píxeles) | 9157 | 26 | 0 | 10 |

  - "Equivalentes": cambia el color oculto bajo píxeles del todo transparentes (Windows lo deja negro; el lector conserva el original, como libpng), o es gris de
    16 bits, donde la conversión de formato de Windows no es exacta y sus valores sin convertir sí coinciden.
  - Los 10 que solo lee Windows: 8 son JPEG con la terminación `.png` (el lector lo dice en su mensaje) y 2 superan los 4096 píxeles de lado (tiras de iconos
    de 11 260 × 30 y 4800 × 48).
  - Lo que escribe `PngWriter` lo leen igual WIC y GDI+: 0 píxeles distintos en 5 imágenes.
- Velocidad, medida en este equipo: una imagen de 3840 × 2160 se lee en 70 a 140 ms.
- Errores provocados temporalmente y retirados después (cada uno cambia una línea; los archivos vuelven a quedar idénticos, comprobado con su huella): 73.
  - 71 hacen fallar alguna prueba: comprobaciones del lector quitadas una a una, los cinco filtros, el orden de bits y de bytes, los dos redondeos, la
    transparencia, cada pieza del entrelazado, las dos sumas de comprobación, el escritor, el límite de archivo e `ImageData`;
  - 1 no compila (quitar la exigencia de la paleta antes de tRNS): lo detiene el compilador, no una prueba;
  - 1 no se detecta porque no cambia nada: en el filtro Paeth, que el empate entre izquierda y arriba lo gane uno u otro. Si empatan, o son el mismo valor o la
    esquina está más cerca que los dos, así que el resultado es el mismo.
- Errores míos en los guiones, no en el motor: en PowerShell la coma se evalúa antes que el resto de una división, y una variable `$from` pisaba al parámetro
  `$From` (no distingue mayúsculas): el primer lote de errores provocados solo ejecutó uno y hubo que repetirlo.
- **Sin comprobar:**
  - la colección oficial de pruebas del formato (PngSuite): habría que descargarla, y no se pidió permiso para ello;
  - archivos de más de 4096 píxeles de lado no se leen, por decisión (D-078): 2 de los 9193 reales lo superan;
  - el daño al azar no es exhaustivo: prueba 61 000 casos, no todos los posibles.
- Limitaciones conocidas: no se aplica la gamma ni el perfil de color del archivo; de un PNG animado solo se lee la imagen principal; solo PNG (los JPEG se
  reconocen y se rechazan con un mensaje).

## Fase 9B, segunda parte: texturas. Resultado verificado (2026-11-27)

Aprobada con "Sí, toda la 9B" y "Los tres blancos" (cubo, plano y esfera). Versión 0.9.1. Sin dependencias nuevas.

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`, en Debug y en Release: 1126 de 1126 pruebas correctas (144 nuevas):
  - rutas de textura (D-084): completas y locales sí; de red, de dispositivo, reservadas, relativas, a medias, con dos puntos de más, con caracteres no
    válidos o medios caracteres, carpetas y de más de 1024 caracteres, no;
  - el material y `SceneEditor.SetTexture`: poner, cambiar y quitar se deshacen por separado; una ruta no válida no cambia nada;
  - las coordenadas de textura de cada forma: cada cara del cubo muestra la imagen entera, derecha y sin reflejar; el plano, con su parte alta hacia -Z; la
    esfera, como un mapamundi, con el centro hacia +Z, la costura detrás sin triángulos que crucen la imagen y un vértice por franja en cada polo;
  - formato versión 3: rutas relativas a la carpeta de la escena (también con `..` y con otra unidad), ida y vuelta, la carpeta movida, la normalización al
    leer, 18 textos no válidos con su motivo, las versiones 1 y 2, y archivos de verdad (guardar, copiar la carpeta, una imagen que falta);
  - `ImageFile.TryLoad`, el vértice de 44 bytes, el shader (atributo 3 y `u_Texture`) y el tablero de aviso.
- `--smoke-test` en Debug y Release, con texturas creadas en memoria: el cubo inicial sin textura (con la blanca), dos caras del cubo creado (girado y estirado)
  y los cuatro cuadrantes del plano (reflejado) con una textura de cuadrantes, y la esfera con una imagen que no existe (tablero de aviso). El punto de la
  imagen de cada píxel se calcula en la prueba, aparte de `Primitives`, y el color coincide con el calculado: en este equipo, byte a byte. Recursos de GPU: 28 y 28
  (21 con solo el cubo: 2 más que antes, las texturas blanca y de aviso). Código 0.
- **Con el ratón y el teclado reales**, con permiso expreso del usuario para esta fase: 10 comprobaciones en Debug y 10 en Release, todas correctas. Cada una
  guarda la escena en una carpeta temporal y la comprueba leyendo el archivo y el registro: elegir la textura del cubo, guardarla relativa, quitar con deshacer y
  rehacer, cancelar el diálogo, rechazar un JPEG renombrado, esfera y plano con textura, abrir la escena sin la imagen (avisa y se ve el tablero), abrir una copia
  de la carpeta (usa su imagen) y abrir una escena de la versión 2. Las capturas muestran la imagen derecha y sin reflejar en el cubo, el plano y la esfera.
- Tras ver las capturas se mejoraron dos textos: el aviso al abrir nombra todos los objetos que usan la imagen que falta (antes, solo el primero), y el
  Inspector ya no repite "No se pudo leer" ni la ruta entera. Se repitieron después las pruebas, la prueba de humo y las 20 comprobaciones con el ratón.
- Errores provocados temporalmente y retirados después (cada archivo vuelve a quedar idéntico, comprobado con su huella): 44.
  - 43 se detectan: los 28 del formato, las rutas, el material, deshacer y las coordenadas de cada forma, con las pruebas (7 también con la prueba de humo); los 15
    de la GPU (atributo sin activar o leído de la normal, shader que voltea la imagen o cambia U por V, sin mipmaps, aviso suavizado, textura sin activar, todo
    con la blanca, la que falta en blanco o sin textura con la de aviso, texturas sin liberar, el color del asa Y), con la prueba de humo (código 4, o 2 si quedan recursos
    sin liberar); el shader que voltea la imagen y el tablero empezando por magenta, también con una prueba.
  - 1 no se detecta: que la imagen no se repita fuera de 0 a 1. Hoy no cambia nada visible, porque las formas básicas solo usan coordenadas de 0 a 1; se
    comprobará cuando los modelos (Fase 10) las usen.
- Errores míos en los guiones, no en el motor: el editor arrancado por el guion no encontraba .NET (faltaba el SDK privado en su entorno); el cuadro del nombre
  del diálogo Guardar no es hijo directo del diálogo; PowerShell no sabe el código de salida si no se pide antes el `Handle`; y una vez se tomó la consola
  del editor por su ventana (ahora se busca la de GLFW).
- **Sin comprobar:** girar la cámara para ver la costura y los polos de la esfera desde detrás, el parpadeo de lejos, el tooltip con la ruta y teñir una textura
  con el color (9B.3, 9B.5, 9B.12); que la imagen se repita fuera de 0 a 1.
- Limitaciones conocidas: sin corrección de gamma ni filtrado anisótropo; el alfa de la imagen se ignora (objetos opacos); una imagen modificada fuera del
  editor no se vuelve a leer hasta elegirla de nuevo o abrir otra vez la escena; un objeto tiene una sola textura (sin mapas de normales ni de brillo).
- Pendiente de una persona: 9B.3, 9B.5, 9B.12 y 9B.14 (comodidad), en [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 10A: modelos glTF, la forma. Resultado verificado (2026-11-27)

Aprobada con "apruebo, ejecuta" sobre la propuesta de dividir la Fase 10 en 10A y 10B (D-090). Versión 0.10.0. Sin dependencias nuevas
y sin descargas: el JSON lo lee `System.Text.Json`, que viene con .NET.

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`, en Debug y en Release: 1335 de 1335 pruebas correctas (209 nuevas):
  - el lector (39): `.gltf` con los datos dentro (base64) o en un archivo aparte, `.glb`, índices de 8, 16 y 32 bits, tiras y abanicos con su sentido,
    normales que faltan (por cara), datos intercalados, accesores dispersos, enteros normalizados, matrices, jerarquías con el orden de los hijos,
    varias escenas, avisos de lo que se ignora y valores que no son números (normales por cara; coordenadas a 0 y colores a blanco);
  - los rechazos (104): cada motivo con su mensaje y su lugar ("el accesor 5"), los límites sin reservar memoria antes, extensiones necesarias
    (las de aspecto avisan; Draco, meshopt y la cuantización se rechazan con una pista; una desconocida, sin pista equivocada), matrices con
    inclinación (también pequeña) o de proyección, ciclos y nodos con dos padres, y otros formatos (FBX, OBJ también con comentarios al principio, STL, `.blend`, ZIP, el `.mtl` de un OBJ e imágenes renombradas), sin llamar OBJ a un texto que no lo es;
  - robustez (6): un `.glb` cortado en cada byte, cada bit cambiado, miles de daños al azar y de números extremos, con semilla fija; normales y
    rotaciones enormes o diminutas siguen midiendo 1; y menos colores que vértices se rechazan enseguida (con tiempo límite, por si vuelve el
    bucle sin fin de abajo);
  - importar en la escena (25): nombres, sitio libre, una parte en el nodo o varias en hijos, la referencia de cada parte, la rotación con sus
    grados, deshacer y rehacer de una vez (con el nombre "importar el modelo"), y mallas compartidas;
  - el formato versión 4 (20): ida y vuelta, ruta relativa, un modelo que falta (cubo de aviso, conserva la referencia, un solo aviso por modelo),
    una parte que ya no existe y 11 textos no válidos con su motivo; y `ModelFile` y `ModelLibrary` (15).
- `--smoke-test` en Debug y Release: importa un modelo escrito en memoria (jerarquía, matriz y colores de vértice), comprueba su jerarquía, su
  sitio, el color calculado de una rampa y que un clic lo elige; guarda y abre la escena (12 de 12 objetos iguales, modelo con ruta relativa, 1
  aviso) y un objeto con un modelo que "no existe" se ve como el cubo con el tablero de aviso. Recursos de GPU: 34 y 34. Código 0.
- **Modelos reales del equipo** (D-096), solo leídos con una herramienta temporal fuera del repositorio: 36 archivos, 19 distintos. Se leen 16
  (de 1 a 1 930 nodos, hasta 1,1 millones de triángulos, en menos de 0,3 s cada uno) y 3 se rechazan por los límites (259 MB, más de 6 millones
  de índices, más de 2 millones de vértices). Ninguno hizo fallar al lector. El editor abrió con `--scene` las 16 escenas de prueba, sin tocar el
  ratón ni el teclado, y todas se dibujaron con su forma y se cerraron con el código 0.
- Lo que cambió por los modelos reales: una extensión "necesaria" que solo cambia el aspecto (`KHR_materials_pbrSpecularGlossiness`) ya no
  impide importar la forma, y las normales que no son números ya no rechazan el modelo (se calculan por cara). Lo mismo con las coordenadas de
  textura y los colores (D-091, D-095).
- Fallos encontrados y corregidos durante la fase: al normalizar números enormes (1e30) la longitud se desbordaba y la dirección quedaba en 0
  (lo encontró la prueba de robustez); al arreglar un color no válido solo se cambiaba el número malo y no quedaba blanco; y un error mío al
  escribir ese arreglo: el número de componentes del color salía de una división que podía dar 0, y el bucle no terminaba nunca. Ahora sale
  del accesor, después de comprobar la cuenta, y una guarda y una prueba con tiempo límite lo vigilan.
- **Con el ratón y el teclado reales**, con permiso expreso del usuario ("Sí, usa mi mouse"): 12 comprobaciones en Debug y 12 en Release, todas
  correctas, con copias de los modelos en una carpeta temporal. Importar la pista de baile (116 objetos) desde el menú, con su ventana de avisos;
  guardarla relativa; deshacer y rehacer de una vez (archivo idéntico); mover con el asa y rotar y escalar con el Inspector sin cambiar los hijos;
  elegir una parte con un clic; encuadrar y girar la cámara; un `.gltf` con su `.bin`; un FBX, un OBJ, un `.mtl` y una imagen renombrada, cada
  uno explicado y sin cambiar la escena; dos ciudades grandes (0,15 s y 100 FPS con 343 402 triángulos; 0,34 s y 78 FPS con 1 118 514, en
  Release); abrir la escena sin el modelo (cubos de aviso, referencias conservadas); y cerrar con el código 0 y 6 666 de 6 666 recursos de GPU
  liberados. Detalle en [MANUAL_TESTS.md](MANUAL_TESTS.md).
- Lo que cambió al preparar esa sesión: un OBJ real que empieza con comentarios y una imagen renombrada a `.glb` se explicaban como "JSON mal
  formado" (ahora se nombran, también el `.mtl` y otros formatos de imagen), y deshacer una importación se llamaba "crear" (ahora
  "importar el modelo"). Un error del guion, no del motor: en PowerShell 5.1, contar una lista de un solo objeto JSON da vacío.
- Errores provocados temporalmente y retirados después (cada archivo vuelve a quedar como estaba, comprobado con su huella y, al final, buscando
  que no quede ninguno en el código): 74.
  - 73 se detectan: 64 solo con las pruebas (9 de ellos, del reconocimiento de otros formatos y del nombre de deshacer, añadidos tras la sesión con el ratón), 7 con las pruebas y la prueba de humo (colores de 4 componentes leídos como de 3, la matriz
    traspuesta, el nombre del objeto con la terminación del archivo, los grados de la rotación importada, la ruta completa del modelo, un modelo
    que falta impide abrir la escena, la biblioteca que no recuerda) y 2 solo con la prueba de humo (un modelo perdido dibujado con su textura,
    código 4; olvidar las mallas sin liberarlas de la GPU, código 2).
  - 2 no se detectaban al principio (una matriz con una inclinación pequeña y los hijos de un nodo creados al revés): se añadieron pruebas y
    ya se detectan.
  - 1 lo detiene el compilador (quitar la comprobación de que hay cargador de modelos: el aviso de nulos es un error).
- Errores míos en los guiones, no en el motor: la sesión se cortó con un error provocado puesto, y se restauró desde una copia limpia
  comprobando la huella (desde entonces el guion guarda una copia antes de cada cambio); y PowerShell ignora `-Include` con `-LiteralPath`
  al buscar modelos en el disco.
- **Sin comprobar:** la comodidad (10A.12), que solo puede juzgar una persona. Que la imagen se repita
  fuera de 0 a 1 (pendiente de la 9B) sigue sin comprobarse: los modelos ya traen esas coordenadas, pero sus texturas llegan en la 10B.
- Limitaciones conocidas: los materiales y texturas del modelo se ignoran (10B); no hay animaciones, esqueletos, deformaciones ni mallas
  comprimidas o cuantizadas (`KHR_mesh_quantization`); un modelo modificado fuera del editor no se vuelve a leer hasta importarlo otra vez o
  abrir de nuevo la escena; los límites (256 MB, 2 millones de vértices, 6 millones de índices) dejan fuera 3 de los 19 modelos del equipo.
  Un modelo se importa a su tamaño real y en un sitio libre para su origen, no para su tamaño: uno grande tapa lo que había o deja la cámara
  dentro (pendiente: ajustar el tamaño o encuadrarlo al importar). Cada objeto es una llamada de dibujo: con 2 050 objetos y 1,1 millones de
  triángulos el editor baja a 78 FPS.
- Pendiente de una persona: 10A.12 (comodidad), en [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 10B, primera parte: lector de JPEG. Resultado verificado (2026-11-27)

Aprobada con "Apruebo, ejecuta" sobre la propuesta de la 10B (D-097): lector de JPEG propio primero, materiales de los modelos después.
La versión sigue siendo la 0.10.0 hasta terminar la fase. Sin dependencias nuevas y sin descargas.

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`, en Debug y en Release: 1472 de 1472 pruebas correctas (137 nuevas):
  - el lector (49): bloques planos exactos en gris y en RGB, degradados, cada submuestreo (1 × 1, 2 × 1, 1 × 2, 2 × 2, 4 × 1, 4 × 2 y 1 × 4) y
    tamaños impares; 11 variantes (progresiva como libjpeg, solo por bandas, con refinamientos de 3 bits, con reinicios, por pasadas
    separadas, con tablas de todos los símbolos, cuantización de 16 bits, marca de Adobe, EXIF, comentarios y relleno) que dan exactamente
    los mismos píxeles que la secuencial; la IDCT contra la exacta (nunca más de un nivel, sin desviarse); la ampliación suave del color;
    reinicios que cortan una serie de finales de banda; cuantización que no cambia tras su primera pasada; y `ImageFile` con los dos formatos;
  - los rechazos (82): cada motivo con su mensaje, de la firma a los datos comprimidos; y en `ImageFile`, un JPEG cortado (1);
  - robustez (5): cada corte, cada bit cambiado, 3000 daños al azar y valores extremos en las cabeceras dan una imagen o un error explicado;
    un archivo diminuto que dice medir 4096 × 4096 se rechaza sin reservar memoria.
- `--smoke-test` en Debug y Release: código 0 (esta parte no cambia lo que dibuja).
- **Contra el decodificador de Windows (WIC)**, con herramientas temporales fuera del repositorio (D-098): los 24 JPEG de los modelos del
  equipo (5 progresivos) y los 2822 de las carpetas de programas y de Windows que leen los dos (287 progresivos) nunca difieren en más de
  4 niveles por canal; diferencia media 0,038. Se rechazan a propósito 7 GIF con la terminación .jpg, 2 CMYK y 9 de más de 4096 píxeles; uno
  que Windows no abre por sus metadatos se lee bien. El más grande, de 4096 × 4096, tarda de 0,4 a 1 s.
- Fallos encontrados y corregidos durante la fase: el color submuestreado solo en vertical (1 × 2) se repetía en lugar de suavizarse y 13
  imágenes del sistema salían con hasta 71 niveles de diferencia (ahora 4); una tabla Huffman con demasiados códigos se salía de su tabla
  rápida antes de comprobarlo (habría dado otro error que el del lector); y un archivo de pocos bytes que dice medir 4096 × 4096 habría
  hecho reservar unos 100 MB.
- Errores provocados temporalmente y retirados después: 46. Se detectan 44 (37 al principio; para los otros 7 se añadieron pruebas). Los
  2 que no se detectan no cambian nada visible: el redondeo de la ampliación suave 2 × 2 (un nivel en algunos píxeles) y el muestreo de
  una imagen gris, que con un solo componente no cuenta.
- **Sin comprobar entonces:** 10B.1-10B.4 con el ratón. Se hicieron al final de la fase, con permiso (ver la segunda parte).
- Limitaciones conocidas: no lee CMYK, 12 bits, aritmético, sin pérdida ni jerárquico; no aplica perfiles de color ni la orientación EXIF.

## Fase 10B, segunda parte: materiales y texturas de los modelos. Resultado verificado (2026-11-27)

Segunda parte de la 10B, aprobada con la misma propuesta (D-097). Versión 0.10.1. Sin dependencias nuevas y sin descargas.

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`, en Debug y en Release: 1556 de 1556 pruebas correctas (84 nuevas; 221 en toda la 10B):
  - el lector de materiales (31): la traducción de PBR (color, brillo = 1 − rugosidad, valores por defecto y fuera de rango), especular y
    brillo (también con las dos formas a la vez), la fuerza de la emisión, recorte, doble cara, muestreos, imágenes dentro del `.glb`, en
    base64 y aparte (solo las que se usan; nunca fuera de la carpeta del modelo), una imagen que falta (con aviso y conservando la
    textura), WebP, KTX2 y DDS, otras coordenadas, `KHR_texture_transform`, los avisos de lo que no se usa, 8 datos del aspecto que no
    valen (el modelo se importa igual) y un material que no existe; y `ModelLibrary.LoadTexture` (2): PNG, JPEG y cada motivo de fallo;
  - el formato versión 5 (19): ida y vuelta exacta, nada nuevo en una escena corriente, formas básicas con emisión, doble cara y recorte,
    una textura que el modelo ya no tiene (también la del total), un modelo que no se puede leer, 10 textos no válidos, una textura de
    otro modelo y las versiones 1 y 4;
  - el material, la importación y elegir con un clic (23): texturas exclusivas, valores fuera de rango, `Restore` todo o nada, la
    referencia sin distinguir mayúsculas, la emisión en `Lighting.Shade`, `HalfSize`, el material de cada parte al importar, sustituir y
    quitar la textura del modelo con deshacer, una ruta que no sirve sin perder nada, `SetMaterial` y su deshacer, índices que no
    existen (también el del total) y elegir por detrás un objeto de doble cara (también reflejado);
  - el tamaño de las texturas (8): 2048 y cómo se reduce cada caso; y el texto del shader (1).
- `--smoke-test` en Debug y Release: el modelo de prueba trae un cartel (imagen PNG de 2 × 2, pixelada, con recorte, emisión, doble cara y
  coordenadas de 0 a 1,5) y la rampa con una imagen JPEG. El cartel, visto por detrás, tiene el color calculado aparte en un píxel de la
  imagen, junto al borde con otro, donde la imagen se repite a lo ancho y donde se queda en su borde a lo alto; su parte transparente
  no se dibuja; y un clic por detrás lo elige. La rampa, con su imagen JPEG, también. 13 de 13 objetos iguales al guardar y abrir.
  Recursos de GPU: 39 y 39. Código 0. Con esto queda comprobado que una imagen se repite fuera de 0 a 1, pendiente desde la 9B.
- **Modelos reales del equipo** (D-103), solo leídos con una herramienta temporal fuera del repositorio: las 133 texturas que usan los 16
  que se leen se descomprimen sin fallos y 9 se reducen a 2048. Lo que más tarda: un grupo de personajes con seis imágenes de 4096, unos
  2 s la primera vez que se dibuja. Lo que más ocupa: una cocina con 69 imágenes de 1024, unos 367 MB en la GPU. El editor abrió una
  escena de cada uno con `--scene`, sin tocar el ratón ni el teclado: todos se ven con sus imágenes y colores, sin avisos ni errores, y
  se cerró con el código 0. Una pista de baile se ve oscura, y es lo esperado: su vidrio semitransparente se dibuja opaco y tapa las
  luces de debajo.
- Fallos encontrados y corregidos durante la fase: con una textura del modelo puesta, elegir una ruta que no sirve quitaba esa textura
  sin dejar deshacerlo (ahora se cambia todo o nada); y la prueba de humo, si el cartel no tenía la textura del modelo, se cerraba con
  un error en vez de decir qué fallaba. La reducción a 2048 estaba dentro de la caché de texturas, que necesita la GPU, y ninguna prueba
  la cubría: ahora es `ImageData.FitWithin`, con sus pruebas.
- Errores provocados temporalmente y retirados después (cada archivo vuelve a quedar como estaba, comprobado byte a byte y con el
  estado del repositorio): 56. Se detectan 55: 51 al principio y 4 después de añadir dos pruebas (el brillo por defecto de especular y
  brillo, y una imagen que no existe por uno) y dos puntos del cartel (sin pixelar, y el borde tomado como repetición), que solo se ven
  en la GPU. El que queda es equivalente: `Restore` vacía la ruta de la textura justo antes de volver a ponerla.
- Errores míos en los guiones, no en el motor: una herramienta temporal se lanzó sin el SDK privado y no arrancó; y una prueba nueva
  pedía una imagen de 5000 píxeles, más que el máximo.
- **Con el ratón y el teclado reales** (2026-11-29), con permiso expreso del usuario ("Sí, usa mi mouse"): 14 comprobaciones en Debug y 14
  en Release, todas correctas, con copias de las imágenes y los modelos en una carpeta temporal y un cartel glTF escrito para la sesión.
  Elegir como textura una foto JPEG, una progresiva y una renombrada a `.png`; una en CMYK se explica y no cambia nada; el cartel de
  doble cara se ve y se elige por detrás, deja de verse y de elegirse sin Doble cara y Ctrl+Z la devuelve; la emisión lo aclara y un
  Ctrl+Z deja el archivo como estaba; la llanta se ve con su imagen, el Inspector dice "la 1 del modelo" (con la ruta al pasar el ratón)
  y elegir, quitar y deshacer su textura funciona paso a paso; Teto se ve nítido y recortado; el semáforo, con su imagen de 4096, deja
  la ventana sin responder 0,61 s en Release (3,96 s en Debug); y la escena guardada (versión 5) se abre sin avisos y se guarda igual.
  Código 0 y todos los recursos de GPU liberados. Detalle en [MANUAL_TESTS.md](MANUAL_TESTS.md).
- Errores míos en el guion de esa sesión, no en el editor: buscaba los objetos por nombre sin distinguir mayúsculas, y mandaba dos
  teclas mientras el editor descomprimía una imagen grande. Se corrigió y se repitió todo.
- Otro error mío, en el informe de Word: el del commit `e64dd1d` se empaquetó con rutas con barra invertida (`word\document.xml`).
  Word lo abría, pero no es lo que pide el formato ZIP. La versión con la sesión del ratón ya lleva las rutas correctas.
- **Sin comprobar:** la comodidad (10B.14), que solo puede juzgar una persona.
- Limitaciones conocidas: los materiales semitransparentes (`BLEND`) se dibujan opacos; no se usan los mapas de normales, de metal y
  rugosidad ni de oclusión, lo metálico, las segundas coordenadas de textura, `KHR_texture_transform`, `KHR_materials_unlit` ni las
  imágenes WebP, KTX2, DDS o GIF; para el recorte solo cuenta el alfa de la imagen; un clic en la parte recortada también elige el
  objeto. La primera vez que se dibuja un modelo con imágenes grandes, el editor se para mientras las descomprime (hasta unos 2 s), y
  las texturas no se comprimen en la GPU. Una escena guardada en la 10A sigue viendo blanco su modelo: hay que importarlo otra vez.
- Pendiente de una persona: 10B.14 (comodidad), en [MANUAL_TESTS.md](MANUAL_TESTS.md).

## Fase 11A: sombras. Resultado verificado (2026-11-29)

Aprobada con "Apruebo, ejecuta" sobre la propuesta de dividir la Fase 11 en 11A y 11B, con las opciones recomendadas (D-104). Versión
0.11.0. Sin dependencias nuevas y sin descargas.

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`, en Debug y en Release: 1591 de 1591 pruebas correctas (35 nuevas): qué luz da sombra (la
  primera direccional con sombra, nunca una puntual ni una más allá de las cuatro que se usan, y la luz por defecto), la caja de la
  escena con objetos movidos y girados, la cámara de la luz (toda la caja dentro del mapa, la profundidad aprovechada entera, lo
  cercano con menos profundidad, el tamaño de un píxel, una caja plana y direcciones que no valen), el rayo con su distancia, la
  sombra en C# (un cubo sobre un suelo con luz vertical e inclinada, el propio punto, un plano de una y de dos caras), la sombra en
  `Lighting.Shade` (nunca quita el ambiente ni la emisión), la luz con su deshacer, el formato 6 (escribir solo lo que hace falta, ida
  y vuelta, escenas 2 y 5 sin sombra, valores que no valen) y el texto de los shaders.
- `--smoke-test` en Debug y Release: el color de cada punto comprobado incluye su sombra, calculada en C# (1 punto a la sombra, 17 al
  sol, ninguno junto a un borde); el cartel del modelo de prueba, movido para que su sombra caiga sobre el cubo inicial: su parte
  opaca da sombra y su franja recortada deja pasar la luz. Recursos de GPU: 42 y 42. Código 0.
- **Modelos reales del equipo** (D-107): las 16 escenas de prueba se abren con la luz por defecto, que ahora da sombra, y se cierran
  con el código 0, sin avisos. Esa luz viene del lado de la cámara y sus sombras caen detrás de los objetos; con un suelo y una luz de
  lado se ven sobre el suelo (figura 50 del informe). La misma ciudad grande (1 931 objetos, 1,1 millones de triángulos) va a 79 FPS
  (12,7 ms) con una luz sin sombra y a 53 FPS (18,8 ms) con ella, en Release: el mapa cuesta unos 6 ms, porque dibuja otra vez todos
  los objetos.
- Fallos encontrados y corregidos durante la fase: la primera versión del cálculo en C# movía el punto de lado para buscar bordes y lo
  metía en su propio objeto (casi todos los puntos salían "junto a un borde"): ahora el propio objeto no cuenta; y la sombra del cartel
  caía detrás del cubo, donde no hay nada: se movió el cartel.
- Errores provocados temporalmente y retirados después: 33. Se detectan 30 (29 al principio; para otro se añadió una prueba de que el
  mapa aprovecha toda la profundidad). Uno tocaba una línea que ya no existe (ahora `BeginPass` fija el retroceso de las caras). Los
  otros dos no cambian nada visible: el color del borde del mapa y el signo del margen de profundidad.
- Errores míos en los guiones, no en el motor: dos veces se lanzó el editor sin el SDK privado, y en un guion la coma de PowerShell,
  que se aplica antes que la división, partió una lista.
- **Con el ratón y el teclado reales** (2026-11-29), con permiso expreso del usuario ("usa mi mouse bb"): 10 comprobaciones en Debug y
  10 en Release, todas correctas, midiendo las capturas además del registro y el archivo. El plano bajo el cubo recibe la sombra de la
  luz por defecto, sin rayas (al quitar la sombra no cambia ningún píxel iluminado); la direccional nueva trae Sombras y su sombra se
  mueve al girarla; desmarcar la casilla quita la sombra y un Ctrl+Z la devuelve idéntica; el Inspector explica la segunda direccional
  y la puntual; el cartel recortado da sombra solo con su mitad opaca, y Teto con su silueta; la sombra sigue al cubo a mitad del
  arrastre; la escena guardada (versión 6) se abre igual, píxel a píxel; una escena guardada por el editor de la 10B, compilado aparte
  en una carpeta temporal, se ve idéntica a como la dibujaba ese editor y solo da sombra al marcar la casilla. La ciudad grande se
  importa y el editor sigue respondiendo (44 a 53 FPS en Release), pero sus sombras salen borrosas: el mapa abarca 686 unidades, unas
  0,33 por píxel, y las sombras pequeñas (el cubo, el cartel, Teto) se convierten en manchas o desaparecen. Detalle en
  [MANUAL_TESTS.md](MANUAL_TESTS.md).
- **Sin comprobar:** 11A.11, que solo puede juzgar una persona.
- Limitaciones conocidas: solo da sombra una luz, y solo direccional (las puntuales y las cascadas quedan para después); en escenas muy
  grandes la sombra pierde detalle, hasta perder las sombras de los objetos pequeños (comprobado con la ciudad); el mapa dibuja otra
  vez todos los objetos; la sombra en C# de la prueba de humo no mira las imágenes y supone objetos convexos.

## Fase 11B: herramientas de depuración. Resultado verificado (2026-11-29)

Segunda parte de la Fase 11, aprobada con la misma propuesta (D-104) y continuada con "Sigue con la 11B". Versión 0.11.1. Sin
dependencias nuevas y sin descargas.

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- `dotnet test --solution GVXMotor.slnx`, en Debug y en Release: 1642 de 1642 pruebas correctas (51 nuevas): el historial
  del registro (orden, sitio lleno, vaciar, versión, 20 000 líneas desde muchos hilos) y el filtro de la consola; la memoria de texturas
  (mipmaps hasta 1 × 1, también de lados distintos y sin desbordar) y de mallas; el contador de dibujo y las medias por pasada; el color de
  las normales, que los colores de las aristas no se confundan con nada y los cinco modos; y el texto de los shaders.
- `--smoke-test` en Debug y Release: la escena en los cinco modos de vista (un punto de la cara del cubo inicial, con su color calculado,
  y su arista); 250 píxeles de la vista del mapa de sombras iguales a la profundidad calculada en C# con un rayo desde la luz; las
  llamadas y los triángulos de cada pasada (7 y 1002 en el mapa, 9 y 1002 en la escena), tiempos de GPU de las tres, y la memoria de
  cada clase igual byte a byte a la sumada objeto a objeto; la consola con todas las líneas del registro, y filtrada; el mapa en su
  panel. Recursos de GPU: 59 y 59. Código 0.
- **Modelos reales del equipo:** las 16 escenas se abren y se cierran con el código 0, y el registro anota la memoria y cada pasada. La
  cocina ocupa 390,7 MB (368,3 de texturas, lo mismo que se calculó en la 10B); la ciudad grande, 134,5 MB (90,8 de mallas), con 1931
  llamadas de dibujo en la escena y 1930 en el mapa. Su mapa de sombras tarda unos 6,6 a 7,2 ms de GPU y la escena unos 6 ms: encaja con
  los 6 ms que se calcularon en la 11A por la diferencia de FPS. Una medida aislada dio 13,1 ms; al repetirla, 6,6.
- Errores provocados temporalmente y retirados después: 38. Se detectan 33: 29 al principio y 4 después de reforzar la prueba de humo y el
  cierre (la memoria anotada debe volver a cero al cerrar, los tiempos de GPU tienen un tope, la vista del mapa debe dibujarse con su
  panel abierto y el modo elegido en la interfaz debe llegar a la imagen). De los 5 que quedan, dos se cubren el uno al otro, dos no
  cambian nada en este equipo (una sola consulta de tiempo; leer el mapa sin el "sampler" que no compara, que según OpenGL no está
  definido) y uno es solo texto de la interfaz, que se mira con el ratón.
- Fallos encontrados y corregidos durante la fase: ninguno del motor. En la prueba de humo, un umbral demasiado alto para la vista del
  mapa (la rejilla se hizo más fina, sin bajarlo) y una comprobación de la consola que no decía nada (filtrar errores con 0 errores).
- Errores míos al escribir: una función obsoleta de OpenTK y dos archivos con BOM; corregidos antes de probar.
- La pantalla estuvo apagada durante esta parte y las capturas salían en blanco (también con el editor de la 11A): las figuras saldrán
  de la sesión con el ratón.
- **Sin comprobar:** 11B.1-11B.9 con el ratón (pendiente de permiso) y 11B.10, que solo puede juzgar una persona.
- Limitaciones conocidas: la memoria es una estimación (el driver puede usar más, y no cuenta la interfaz); el alambre no muestra las
  caras de atrás y sus líneas miden un píxel; el tiempo de GPU es una media de 60 fotogramas.
