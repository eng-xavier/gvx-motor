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
