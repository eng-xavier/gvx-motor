# Conceptos de gráficos en GVX Motor

Explicaciones de los conceptos que el motor va usando, en el orden en que aparecen.
Cada sección indica en qué fase se introdujo y dónde está en el código.

---

## 1. El recorrido de un triángulo hasta la pantalla (Fase 3A)

La GPU no dibuja "objetos": recibe una lista de vértices y la procesa en etapas fijas, como una cadena de montaje.

```
 CPU (C#)                         GPU
┌─────────────┐   subida   ┌───────────────────┐   ┌──────────────┐   ┌─────────────────────┐   ┌──────────┐
│ MeshData    │ ─────────► │ Shader de vértices│ ─►│ Rasterización│ ─►│ Shader de fragmentos│ ─►│ Píxeles  │
│ (vértices + │  (VBO/EBO) │ 1 vez por vértice │   │ triángulo →  │   │ 1 vez por píxel     │   │ en el    │
│  índices)   │            │ decide la posición│   │ píxeles      │   │ decide el color     │   │ búfer    │
└─────────────┘            └───────────────────┘   └──────────────┘   └─────────────────────┘   └──────────┘
```

1. **Datos en la CPU.** `Primitives.CreateTriangle()` crea un `MeshData` con 3 vértices (posición y color) y 3 índices.
2. **Subida a la GPU.** `GpuMesh` copia esos bytes a la memoria de vídeo (ver la sección 3).
3. **Shader de vértices** (`vertex_color.vert`). Se ejecuta una vez por vértice y escribe `gl_Position`, la posición del vértice en pantalla.
4. **Rasterización.** Etapa fija de la GPU: averigua qué píxeles quedan dentro del triángulo.
5. **Shader de fragmentos** (`vertex_color.frag`). Se ejecuta una vez por cada píxel cubierto y decide su color.
6. **Presentación.** Todo se dibuja en una imagen oculta; `SwapBuffers` la intercambia con la visible (doble búfer, Fase 2).

## 2. Coordenadas normalizadas (Fase 3A)

OpenGL describe la pantalla con **coordenadas normalizadas de dispositivo**: de −1 a 1 en X (izquierda → derecha)
y de −1 a 1 en Y (abajo → arriba), sea cual sea el tamaño de la ventana.

```
(-1, 1) ┌───────────────┐ (1, 1)
        │       ▲ y     │
        │       │       │
        │   ────┼────►x │     (0, 0) es siempre el centro
        │       │       │
(-1,-1) └───────────────┘ (1, -1)
```

El triángulo de la Fase 3A ya está escrito en estas coordenadas, así que el shader de vértices lo deja pasar tal
cual. Consecuencia: **al estirar la ventana, el triángulo se estira con ella**. En la Fase 3B, la matriz de
proyección corregirá la proporción de la imagen.

## 3. VBO, EBO y VAO (Fase 3A)

Tres objetos de OpenGL que crea `GpuMesh`:

| Objeto | Nombre completo | Qué guarda |
|---|---|---|
| **VBO** | Vertex Buffer Object | Los bytes de los vértices, uno detrás de otro |
| **EBO** | Element Buffer Object | Los índices: qué vértices forman cada triángulo |
| **VAO** | Vertex Array Object | La "receta" para leer el VBO y qué EBO usar |

Cada `Vertex` ocupa 24 bytes. El VAO le dice a la GPU cómo trocearlos:

```
byte:  0           12          24          36          48
       ├─ posición ─┼─ color ───┼─ posición ─┼─ color ───┼ ...
       │ x  y  z    │ r  g  b   │ x  y  z    │ r  g  b   │
       └──── vértice 0 ─────────┴──── vértice 1 ─────────┘
atributo 0: 3 floats desde el byte 0,  salto de 24 bytes
atributo 1: 3 floats desde el byte 12, salto de 24 bytes
```

Si estos números no coincidieran con la disposición real de `Vertex`, la imagen saldría corrupta. Por eso
`VertexTests` comprueba que el tamaño (24) y los desplazamientos (0 y 12) son los reales.

¿Por qué índices? Un cuadrado son 2 triángulos que comparten 2 vértices. Con índices basta con 4 vértices en
lugar de 6. En un cubo o un modelo grande, el ahorro es enorme.

## 4. Interpolación: de dónde salen los degradados (Fase 3A)

El shader de vértices solo conoce 3 colores: rojo, verde y azul. Para cada píxel interior, la GPU **mezcla** los
colores de los vértices según lo cerca que esté el píxel de cada uno (coordenadas baricéntricas).

Ejemplo comprobado con la prueba de humo: el centro de la pantalla (0, 0) está al 45 % de la altura del
triángulo. Le corresponden un 27 % de rojo, un 27 % de verde y un 45 % de azul:

| Canal | Cálculo | Esperado | Leído de la pantalla |
|---|---|---|---|
| Rojo | 0,273 × 255 | 69,5 | 69 |
| Verde | 0,273 × 255 | 69,5 | 70 |
| Azul | 0,455 × 255 | 115,9 | 116 |

## 5. Sentido antihorario (Fase 3A)

El orden de los vértices importa: OpenGL considera **cara delantera** la que se ve con los vértices girando en
sentido antihorario. En la Fase 3B se activará el descarte de caras traseras, y un triángulo en el orden
equivocado desaparecería. `PrimitivesTests` lo comprueba con el área con signo, que es positiva en sentido antihorario.

## 6. Shaders embebidos y en ASCII (Fase 3A)

Los archivos `.vert` y `.frag` viajan dentro de `GVX.Rendering.dll` como recursos embebidos (`ShaderLibrary`),
así que nunca fallan por rutas. Se escriben solo con caracteres ASCII, porque algunos drivers rechazan las tildes
incluso en los comentarios. Si un shader no compila, el driver indica la línea:

```
ERROR: 0:12: 'v_Colour' : undeclared identifier
```

## 7. Vida de los objetos de GPU (Fase 3A)

Los objetos de OpenGL (programas, VAO, buffers) **no los libera el recolector de basura de .NET**: viven en la
memoria de la GPU hasta que se borran explícitamente con `Dispose()`. `GLResources` cuenta los que se crean y se
liberan. Al cerrar, ambas cifras deben coincidir; si no, el editor lo informa y termina con código 2.

---

## 8. Espacios de coordenadas y matrices MVP (Fase 3B)

Para pasar de un cubo descrito "en sí mismo" a píxeles en pantalla, cada vértice atraviesa varios espacios.
Cada salto lo hace una matriz:

```
 espacio local ──Modelo──► mundo ──Vista──► cámara ──Proyección──► recorte ──÷ w──► normalizado ──► píxeles
 (cubo de -0.5   (Transform:     (Camera.     (Camera.              (división de     (-1..1 en x, y;  (viewport)
  a 0.5)          posición,       ViewMatrix)  ProjectionMatrix)     perspectiva)     0..1 en z)
                  rotación,
                  escala)
```

- **Modelo** (`Transform.LocalMatrix`): coloca el objeto en el mundo. El orden es escalar → rotar → trasladar.
  `TransformTests` lo comprueba: (1,0,0) escalado ×2, girado 90° en Y y trasladado (5,0,0) termina en (5,0,−2).
- **Vista** (`Camera.ViewMatrix`): mueve todo el mundo para que la cámara quede en el origen mirando hacia −Z.
- **Proyección** (`Camera.ProjectionMatrix`): aplica la perspectiva (lo lejano se ve más pequeño) y la proporción de
  la ventana. Por eso el cubo ya no se estira al cambiar el tamaño de la ventana, a diferencia del triángulo de la 3A.

## 9. Filas, columnas y por qué no hace falta trasponer (Fase 3B)

`System.Numerics` trabaja con **vectores fila**: un punto se transforma como `v × M`, y una cadena se escribe en el
orden en que se aplica: `v × Modelo × Vista × Proyección`. Además, guarda la matriz en memoria **fila por fila**.

GLSL trabaja con **vectores columna**: `M × v`, así que la cadena se escribe al revés:
`u_Projection * u_View * u_Model * v`. Además, lee los 16 números **columna por columna**.

Las dos diferencias se compensan: al leer por columnas lo que se guardó por filas, GLSL recibe la **traspuesta**, que
es justo la matriz que necesita la forma `M × v`. Por eso `Shader.SetMatrix4` envía la matriz tal cual
(`transpose = false`). `MatrixConventionTests` lo demuestra sin GPU: simula la lectura por columnas y comprueba que
ambos órdenes dan el mismo resultado.

## 10. Profundidad de 0 a 1 y `glClipControl` (Fase 3B)

Tras la proyección, la profundidad de cada punto queda entre un mínimo (plano cercano) y un máximo (plano lejano).
OpenGL usa por defecto el rango −1..1, pero las matrices de `System.Numerics` producen 0..1 (estilo DirectX). En lugar
de escribir una matriz propia, el `Renderer` activa `glClipControl(LOWER_LEFT, ZERO_TO_ONE)` (OpenGL 4.5), que le dice
a OpenGL que use 0..1. Ventajas: no hay matemática propia que mantener y la precisión de profundidad es mejor.
`CameraTests` comprueba que el plano cercano queda en 0 y el lejano en 1.

## 11. Búfer de profundidad (Fase 3B)

Sin él, la GPU pinta los triángulos en el orden en que llegan y una cara trasera puede tapar a una delantera. Con
él, cada píxel recuerda la profundidad de lo que ya tiene pintado, y un fragmento nuevo solo se dibuja si está más
cerca (`GL_LESS`). Cada fotograma se limpia con profundidad 1 (lo más lejano posible).

La ventana pide 24 bits de profundidad (`DepthBits`) y el editor comprueba al arrancar que el driver los dio de
verdad. En el equipo de desarrollo: `Búfer de profundidad: 24 bits`.

## 12. Descarte de caras traseras (Fase 3B)

Con `GL_CULL_FACE`, OpenGL no dibuja los triángulos que dan la espalda a la cámara, es decir, los que en pantalla
quedan en sentido horario. En un objeto cerrado esas caras nunca se verían, así que se ahorra la mitad del trabajo.

**Experimento de la Fase 3B:** si se invierte el orden de los vértices del cubo, OpenGL descarta las caras
delanteras y se ve el cubo **por dentro**: la cara trasera −Z (morada) en lugar de la +Z (azul). La prueba de humo no
lo detecta, porque el morado también es una cara del cubo; lo detecta el test unitario
`CreateCube_EveryTriangleFacesOutward`. Las pruebas de imagen y las pruebas de datos se complementan.

## 13. Animación según el tiempo y pruebas reproducibles (Fase 3B)

El cubo gira según los segundos transcurridos entre fotogramas (`ángulo += velocidad × tiempo`), no según el número
de fotogramas. Así gira igual de rápido en un monitor de 60 Hz que en uno de 100 Hz.

En `--smoke-test` el tiempo avanza un paso fijo de 1/60 s por fotograma: el resultado es siempre el mismo y la
prueba puede exigir que el centro tenga **exactamente** el color de una cara. En el equipo de desarrollo, el
fotograma 30 muestra la cara +Z azul, `RGB(51, 153, 219)`, tanto en Debug como en Release.
