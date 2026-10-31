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
| 6 | Jerarquía, inspector, selección y creación de primitivas | ⏳ Pendiente |
| 7 | Herramientas de mover, rotar y escalar, más deshacer/rehacer | ⏳ Pendiente |
| 8 | Guardar y cargar escenas | ⏳ Pendiente |
| 9 | Materiales, texturas e iluminación básica | ⏳ Pendiente |
| 10 | Importación de modelos (glTF) | ⏳ Pendiente |
| 11 | Sombras y herramientas de depuración | ⏳ Pendiente |
| 12 | Modo Play, entrada, audio y física | ⏳ Pendiente |
| 13+ | Scripting en C# y exportación de proyectos | ⏳ Pendiente |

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
