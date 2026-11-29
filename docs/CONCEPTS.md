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

Desde la Fase 4 el cubo está quieto y este paso fijo ya no existe, pero la idea sigue siendo válida para cualquier
animación futura.

## 14. Coordenadas esféricas: la cámara que orbita (Fase 4)

Para girar alrededor de un punto, en lugar de guardar la posición de la cámara se guardan tres números: la **distancia**
al objetivo, el **azimut** (ángulo horizontal) y la **elevación** (ángulo vertical). La posición se calcula con ellos:

```
x = objetivo.x + distancia × cos(elevación) × sen(azimut)
y = objetivo.y + distancia × sen(elevación)
z = objetivo.z + distancia × cos(elevación) × cos(azimut)
```

Con azimut y elevación 0, la cámara queda en el lado +Z del objetivo. Es la misma idea que latitud y longitud en un
globo terráqueo: te mueves por la superficie de una esfera cuyo radio es la distancia, así que orbitar nunca te acerca
ni te aleja, por muchas vueltas que des.

## 15. Por qué 89° y no 90° (Fase 4)

Para construir la matriz de vista hace falta saber qué dirección es "arriba" (+Y). Si la cámara mirase justo hacia
abajo, su dirección de vista coincidiría con esa referencia, su producto vectorial daría cero y la "derecha" de la
cámara quedaría sin definir. Más allá de 90°, además, la imagen se daría la vuelta. Limitar la elevación a ±89° evita
ambos problemas a cambio de un grado que no se nota.

## 16. Desplazamiento: que la escena siga al cursor (Fase 4)

Al arrastrar, lo ideal es que el punto "agarrado" siga exactamente al cursor. Para eso hay que saber cuánto mundo cabe
en un píxel a la distancia del objetivo:

```
altura visible   = 2 × distancia × tan(campo de visión / 2)
mundo por píxel  = altura visible / altura de la ventana en píxeles
```

La cámara y su objetivo se mueven por sus ejes derecha y arriba, en sentido contrario al arrastre: para que la escena
vaya a la derecha, la cámara va a la izquierda. Como depende de la distancia, de lejos un arrastre recorre mucho mundo
y de cerca, poco, pero en pantalla siempre se ve igual. El test
`PanByPixels_APointAtTheTargetDistanceFollowsTheCursor` lo comprueba midiendo en píxeles.

## 17. Zoom proporcional (Fase 4)

Cada paso de la rueda multiplica la distancia por 0,9 en lugar de restarle una cantidad fija. Si restara, de lejos
apenas se notaría y de cerca se atravesaría el objeto de golpe. Multiplicando, cada paso se percibe igual a cualquier
distancia.

## 18. Líneas en OpenGL (Fase 4)

Una malla de líneas usa los mismos VBO, EBO, VAO y shaders que una de triángulos: solo cambia cómo se agrupan los
índices, `GL_LINES` en vez de `GL_TRIANGLES`, de 2 en 2 en lugar de 3 en 3. Las líneas no tienen cara delantera ni
trasera, así que el descarte de caras no las afecta. Miden un píxel de grosor sea cual sea la distancia y, sin
suavizado, de lejos se ven dentadas.

## 19. Z-fighting y `glPolygonOffset` (Fase 4)

Cuando dos cosas ocupan el mismo plano, sus profundidades son casi iguales y el redondeo decide en cada píxel cuál
queda delante. El resultado es un dibujo punteado o que parpadea: se llama *z-fighting*, "pelea por la profundidad".

En GVX Motor apareció al mirar el cubo desde abajo: la base del cubo y los ejes de la cuadrícula están en Y = 0.
`glPolygonOffset` suma un pequeño desplazamiento a la profundidad de las caras rellenas, y las líneas siempre quedan
por delante. No mueve nada en el mundo: solo cambia el número que se compara en el búfer de profundidad.

## 20. Del mundo al píxel (Fase 4)

`Camera.WorldToPixel` hace en C# el mismo camino que la GPU: vista, proyección, división de perspectiva y paso de
coordenadas normalizadas (−1 a 1) a píxeles. La prueba de humo lo usa para saber dónde debe aparecer cada eje. Es una
comprobación cruzada: si las matrices en C# y lo que dibuja la GPU no coincidieran, la línea roja no estaría donde se
calculó. Más adelante, la misma cuenta al revés servirá para seleccionar objetos con el ratón.

## 21. Interfaz en modo inmediato (Fase 5A)

En una interfaz clásica se crean objetos ("este botón existe") y se les conectan eventos. En **modo inmediato**, como
Dear ImGui, la interfaz se vuelve a declarar en cada fotograma, con código normal:

```csharp
if (ImGui.MenuItem("Salir"))   // dibuja la opción y, además, dice si se acaba de pulsar
{
    ExitRequested = true;
}
```

No hay nada que mantener sincronizado: el panel de estadísticas muestra el valor actual porque cada fotograma lo vuelve
a leer. Encaja muy bien en un programa que ya dibuja sin parar, como un motor.

## 22. Cómo dibuja ImGui (Fase 5A)

ImGui no toca la GPU. Convierte la interfaz en listas de triángulos con textura, y algo debe dibujarlas:

1. Al arrancar, genera una imagen con todas las letras (el **atlas de fuentes**) y se sube una vez a la GPU.
2. En cada fotograma, genera vértices e índices, agrupados en órdenes: "dibuja estos índices con esta textura y este
   recorte".
3. `ImGuiController` recorre esas órdenes y se las pasa a `UiRenderer`.

Los rectángulos rellenos usan la misma textura: apuntan a un texel blanco del atlas, y el color del vértice decide cuál
se ve. Así todo se dibuja con un solo shader, que multiplica el color del vértice por el de la textura.

## 23. Proyección ortográfica (Fase 5A)

La interfaz es plana: un botón mide lo mismo esté donde esté. Por eso no usa perspectiva, sino una matriz **ortográfica**,
que solo cambia de escala y traslada: lleva los píxeles de ventana a coordenadas normalizadas. El origen de ImGui está
arriba a la izquierda y su Y crece hacia abajo, al revés que en OpenGL, y la matriz también lo corrige: (0, 0) pasa
a ser (−1, 1), y (ancho, alto), (1, −1).

## 24. Transparencia (Fase 5A)

Con la mezcla activada (`GL_BLEND`), la GPU combina cada fragmento con lo que ya hay en la imagen:

```
resultado = color nuevo × alfa + color anterior × (1 − alfa)
```

Dos ejemplos:

- **Letras:** en el atlas, todos los píxeles son blancos y solo cambia el alfa. Donde hay letra, alfa 1 y se ve blanco;
  donde no, alfa 0 y se ve lo de detrás. Sin transparencia se verían rectángulos blancos enteros.
- **Fondo del panel:** tiene alfa 0,94, así que deja intuir ligeramente la escena.

## 25. Recorte con `glScissor` (Fase 5A)

Con `GL_SCISSOR_TEST`, la GPU descarta lo que caiga fuera de un rectángulo. ImGui lo usa para que el contenido no se
salga de su ventana. Hay que convertir su rectángulo, porque ImGui mide desde arriba y OpenGL, desde abajo:

```
y de OpenGL = alto de la imagen − borde inferior del recorte
```

`glClear` también respeta el recorte. Si la escena no lo apagara antes de limpiar, solo se borraría una parte de la imagen.

## 26. El estado de OpenGL es global (Fase 5A)

OpenGL recuerda sus ajustes (profundidad, descarte, mezcla, recorte…) hasta que alguien los cambia. Si dos partes del
programa necesitan ajustes distintos, una puede estropear a la otra sin que ningún error lo avise. En GVX Motor, cada pasada
de dibujo fija lo que necesita al empezar, en lugar de confiar en cómo la dejó la anterior.

## 27. FPS y milisegundos (Fase 5A)

Son dos formas de decir lo mismo: `FPS = 1000 / milisegundos`. Para medir rendimiento se prefieren los milisegundos, porque
suman: si la escena cuesta 5 ms y la interfaz 2 ms, el fotograma cuesta 7 ms. Los FPS no se pueden sumar. Pasar de 100 a 90
FPS cuesta 1,1 ms, y de 40 a 30 FPS, 8,3 ms, aunque en ambos casos "se pierdan 10 FPS".

El panel muestra la media de los últimos 60 fotogramas, porque el valor de cada uno varía demasiado para poder leerlo.
Con la sincronización vertical activada, los FPS coinciden con la frecuencia del monitor: indican que el equipo
llega a tiempo, no cuánto margen le sobra.

## 28. Framebuffers: dibujar en una textura (Fase 5B)

Hasta ahora todo se dibujaba en la ventana. Un **framebuffer** es otro destino de dibujo: con sus propias imágenes, y lo que se
dibuja en él no aparece en pantalla por sí solo. Tiene varias "conexiones", y aquí se usan dos:

| Conexión | Objeto | Para qué |
|---|---|---|
| Color | Una textura | Aquí queda la imagen, y se puede usar después como cualquier otra textura |
| Profundidad | Un *renderbuffer* | Hace falta para dibujar, pero nunca se lee: por eso no necesita ser una textura |

No todas las combinaciones son válidas, y el driver decide. Por eso se le pregunta con `glCheckFramebufferStatus`. Es la misma idea
que usarán después las sombras (Fase 11): dibujar primero en una textura y usarla al dibujar otra cosa.

## 29. Una imagen, dos sistemas de coordenadas (Fase 5B)

OpenGL pone el origen de las texturas abajo a la izquierda; ImGui, arriba a la izquierda. Si se muestra la textura tal cual, la
escena sale cabeza abajo. La solución es pedir la textura con la V invertida: (0, 1) en la esquina superior izquierda del panel y
(1, 0) en la inferior derecha.

La misma diferencia aparece al convertir un píxel de la imagen a su lugar en la ventana:

```
x en la ventana = x del panel + x del píxel
y en la ventana = y del panel + (alto de la imagen − 1 − y del píxel)
```

## 30. Quién es el dueño de un arrastre (Fase 5B)

Si la cámara decidiera en cada movimiento si el cursor está sobre la escena, un arrastre se cortaría al salir del panel, y otro
empezado fuera la movería al entrar. Lo correcto es decidirlo una vez, **al pulsar**: si la pulsación empieza sobre la escena,
el arrastre es de la cámara hasta soltar, pase por donde pase. Es lo mismo que hace cualquier programa al arrastrar la barra de
desplazamiento: sigue funcionando aunque el cursor se salga de ella.

## 31. Paneles acoplables (Fase 5B)

ImGui organiza los paneles acoplados en un árbol: cada nodo se divide en dos, o contiene pestañas. Al arrastrar una pestaña aparecen
las **dianas**: una central para formar pestañas y otras en los bordes para dividir. La disposición inicial se construye con esas
mismas operaciones por código: dividir el nodo raíz a la derecha, y colocar una ventana en cada mitad.

Como una pestaña oculta no se ve, ImGui avisa con `Begin` devolviendo falso. El editor aprovecha ese aviso para no dibujar la escena
mientras nadie la está mirando.

## 32. Objetos y componentes (Fase 6A)

Un objeto de la escena no sabe hacer casi nada por sí mismo: tiene un nombre y una posición. Lo que puede hacer lo aportan sus
**componentes**. Un objeto con `MeshRenderer` se ve; más adelante, uno con una luz iluminará y otro con un cuerpo físico caerá. Es
más flexible que una jerarquía de clases como `CuboQueCae`, porque las capacidades se combinan sin escribir una clase para cada mezcla.

Varios objetos pueden compartir una misma malla. La malla dice qué forma tiene, y cada `Transform` dice dónde está y a qué tamaño.
Por eso cien cubos ocupan en la GPU lo mismo que uno.

## 33. Ángulos de Euler y cuaterniones (Fase 6A)

Una persona entiende "gira 30 grados en Y", pero combinar giros así da problemas: si el giro en X llega a 90 grados, los ejes Y y Z pasan
a actuar sobre el mismo eje y se pierde una dirección de giro. Es el **bloqueo de cardán**. El **cuaternión** son cuatro números que
describen un giro sin ese problema, pero nadie los lee con facilidad.

Por eso el motor calcula con cuaterniones y muestra grados. Un mismo giro admite varias escrituras (200 y −160 grados giran igual), así que
convertir ida y vuelta puede cambiar los números aunque el giro sea idéntico.

## 34. Tecla o carácter (Fase 6A)

Pulsar una tecla produce dos cosas distintas. La **tecla** dice qué se pulsó físicamente, y sirve para los atajos. El **carácter** dice qué
letra resulta, y depende de la distribución del teclado, de Mayús y de los acentos: para escribir "é" hacen falta dos teclas y sale un
carácter. Por eso los atajos escuchan teclas, y los campos de texto, caracteres.

## 35. Interfaz inmediata: cuándo llega un valor (Fase 6A)

Con ImGui, la interfaz se vuelve a declarar en cada fotograma, en el orden del código. Eso tiene una consecuencia poco evidente: si un clic
cambia algo que otro panel usa más abajo, ese panel ya lo ve cambiado en este mismo fotograma. El clic que elige otro objeto es
también el que termina de escribir el nombre del anterior, y el nombre se aplica justo entonces. Si la selección ya ha cambiado, el nombre
acaba en el objeto equivocado. La solución es dejar los cambios de selección para el final del fotograma.

## 36. Espacio local y espacio del mundo (Fase 6B)

Cuando un objeto tiene padre, sus valores no dicen dónde está en el mundo, sino dónde está respecto a su padre. Una rueda dice "estoy un metro a
la derecha del coche", y sigue siendo cierto aunque el coche avance. Para saber dónde dibujarla se encadenan las matrices:

```
mundo de la rueda = local de la rueda × mundo del coche
```

El orden importa: se lee de izquierda a derecha, igual que el orden de las operaciones. Primero se coloca la rueda respecto al coche, y después el
conjunto se lleva al sitio del coche.

Una matriz combinada no siempre se puede volver a separar en posición, rotación y escala. Si se gira un objeto y después se estira en un solo
eje, queda inclinado, y eso no cabe en esos tres valores.

## 37. Del píxel al mundo: lanzar un rayo (Fase 6B)

La cámara lleva cada punto del mundo a un píxel. El camino contrario no da un punto, sino una recta: todo lo que está sobre ella se ve en ese mismo
píxel. Para obtenerla se aplica la matriz inversa de vista y proyección a dos puntos del píxel, uno en el plano cercano (profundidad 0) y otro en el
lejano (profundidad 1).

Después se busca qué triángulo corta esa recta, con el algoritmo de **Möller-Trumbore**. Su determinante dice además desde qué lado llega el rayo, así
que sirve para descartar las caras traseras igual que hace la GPU al dibujar.

## 38. Caja envolvente (Fase 6B)

La **caja envolvente** de una malla es la más pequeña, alineada con los ejes, que contiene todos sus vértices. Se calcula con el mínimo y el máximo
de cada coordenada. Es una aproximación barata de la forma del objeto: aquí sirve para resaltar lo seleccionado, y más adelante servirá para no
dibujar lo que queda fuera de la vista y para acelerar los rayos.

## 39. Deshacer: el patrón Comando (Fase 7)

Para deshacer, cada cambio se guarda como un objeto que sabe dos cosas: cómo volver a hacerse y cómo revertirse. Es el **patrón Comando**. Se usan dos pilas:

```
hacer algo  ->  va a la pila de deshacer, y la de rehacer se vacía
deshacer    ->  pasa de la pila de deshacer a la de rehacer
rehacer     ->  pasa de la pila de rehacer a la de deshacer
```

La pila de rehacer se vacía con cada cambio nuevo porque lo deshecho ya no encaja con lo que hay: partía de una situación que dejó de existir.

## 40. Del ratón a un eje: el punto más cercano entre dos rectas (Fase 7)

Al arrastrar un asa, el ratón define un rayo en 3D y el asa, una recta: casi nunca se cortan. Lo que se busca es el punto de la recta del asa que queda más cerca del rayo. Se
calcula con una fórmula cuyo denominador es `1 - (a · d)²`, donde `a` y `d` son las dos direcciones. Si las rectas son casi paralelas, ese denominador se acerca a 0
y el resultado se dispara: un píxel de ratón movería el objeto una distancia enorme. Por eso ahí no se hace nada.

Para rotar, en cambio, se corta el rayo con el plano del anillo y se mide el ángulo de ese punto respecto al centro. El giro es la diferencia entre el ángulo actual y el
de cuando empezó el arrastre.

## 41. Qué objeto recibe los errores: calcular desde el inicio (Fase 7)

Hay dos formas de seguir un arrastre: sumar en cada fotograma lo que se movió el ratón, o calcular cada vez el resultado desde cómo estaba todo al empezar. La primera
acumula los errores de redondeo de cada paso, y al volver al punto de partida el objeto ya no queda donde estaba. La segunda no acumula nada: siempre hay un solo cálculo
entre el estado inicial y el actual.

## 42. Serializar: de objetos en memoria a texto (Fase 8)

En memoria, una escena es una red de objetos que se apuntan unos a otros: un hijo tiene una referencia a su padre, que es una dirección de memoria. Esa dirección
no sirve en un archivo, porque al abrirlo los objetos estarán en otro sitio. **Serializar** es convertir esa red en una secuencia de datos que se pueda guardar, y
**deserializar** es reconstruirla. Las referencias se sustituyen por números: cada objeto lleva un `id`, y su hijo dice `"parent": 2` en lugar de apuntar a él.

Se usa **JSON**, un formato de texto con objetos entre llaves, listas entre corchetes, textos entre comillas y números:

```json
{ "id": 3, "name": "Esfera", "parent": 2, "position": [0, 1, 0], "components": [{ "type": "MeshRenderer", "mesh": "sphere" }] }
```

Un formato binario ocuparía menos y se leería más deprisa, pero JSON se puede abrir con cualquier editor de texto y Git puede mostrar qué cambió de una versión a otra.

## 43. Un archivo es un dato, no una orden (Fase 8)

Algunos serializadores guardan junto a cada objeto el nombre de su clase y, al leer, crean un objeto de esa clase. Es cómodo, pero peligroso: quien escriba el
archivo decide qué clases se crean, y hay clases de .NET que al crearse leen archivos o ejecutan programas. Por eso GVX Motor lee cada propiedad a mano y solo
admite componentes de una **lista cerrada**: si el archivo dice `"type": "System.IO.File"`, la respuesta es "tipo de componente desconocido".

El mismo principio lleva a poner **límites**. Un archivo de escena no debería ocupar 2 GB ni tener una cadena de un millón de hijos: si se admitiera, abrir un archivo
estropeado podría agotar la memoria o cerrar el programa. Es la misma idea que se aplica a todo lo que llega de fuera (formularios web, paquetes de red...):
comprobarlo todo antes de usarlo.

## 44. Guardar sin riesgo: escribir aparte y cambiar el nombre (Fase 8)

Escribir directamente sobre un archivo tiene un problema: lo primero que se hace es vaciarlo. Si el programa falla a mitad, el archivo queda a medias y lo que había
antes se pierde. La técnica habitual es:

```
1. escribir el contenido completo en un archivo temporal, junto al original
2. asegurarse de que ha llegado al disco
3. cambiar el nombre del temporal por el del original
```

Cambiar el nombre dentro de una misma carpeta es una operación **atómica**: el sistema de archivos la hace de una vez, así que en cualquier momento hay o el archivo
anterior entero o el nuevo entero, nunca uno a medias. Por eso el temporal va en la misma carpeta: entre discos distintos habría que copiar, y copiar no es atómico.

## 45. El texto más corto que da el mismo número (Fase 8)

Un `float` guarda unos 7 dígitos significativos en binario, y casi ningún decimal se puede representar exactamente: `0.1` es en realidad `0.100000001490116...`.
Al escribirlo como texto hay que elegir cuántos dígitos poner. Con pocos, al leerlo se obtiene otro número; con muchos, el archivo se llena de cifras inútiles.

.NET puede escribir **el texto más corto que, al volver a leerlo, da exactamente el mismo `float`** (formato `"R"`). Para `0.1f` escribe `0.1`, y al leer `0.1` se obtiene
de nuevo el mismo `float`. Así guardar y abrir no cambia ningún valor, ni en un solo bit, y el archivo sigue siendo legible.

## 46. Cambios sin guardar (Fase 8)

Para poner el `*` en el título, el editor necesita saber si la escena es igual que la última vez que se guardó. Comparar la escena entera cada vez sería caro. En su
lugar, cada cambio del historial recibe un número que nunca se repite, y ese número nombra el estado en que deja la escena:

```
estado inicial 7 -> crear (8) -> mover (9)    guardar: se recuerda el 9
deshacer -> estado 8: hay cambios              rehacer -> estado 9: no hay cambios
deshacer y escalar -> estado 10: hay cambios, aunque se hayan dado los mismos pasos
```

No basta con contar los pasos: tras deshacer uno y hacer otro distinto hay los mismos pasos, pero la escena es otra.

## 47. Normales: hacia dónde mira una superficie (Fase 9A)

La **normal** de un punto es la dirección perpendicular a la superficie, hacia fuera, de longitud 1. La luz depende de ella: una cara que mira de frente a la luz
recibe toda su fuerza, y una que le da la espalda, ninguna. Cada vértice lleva su normal:

- en el **cubo**, los cuatro vértices de una cara comparten la de esa cara. Por eso el cubo tiene 24 vértices y no 8: una esquina pertenece a tres caras con tres
  normales distintas;
- en la **esfera**, la normal es la dirección desde el centro;
- entre vértices, la GPU **interpola** las normales, y el shader las vuelve a dejar en longitud 1, porque la media de dos vectores de longitud 1 mide menos.

## 48. Blinn-Phong: ambiente, difusa y reflejo (Fase 9A)

El color de un punto se calcula sumando tres partes:

```
color = ambiente × base
      + por cada luz: color de la luz × (base × difusa + reflejo)

difusa  = max(normal · hacia_la_luz, 0)
reflejo = brillo × max(normal · intermedia, 0) ^ exponente
intermedia = normalizar(hacia_la_luz + hacia_el_ojo)
```

- La **ambiente** imita la luz que rebota por todas partes: sin ella, lo que no da a ninguna luz sería negro.
- La **difusa** es la ley del coseno de Lambert: el producto escalar de dos vectores de longitud 1 es el coseno del ángulo entre ellos.
- El **reflejo** depende también de desde dónde se mira. Phong compara el rayo reflejado con el ojo; Blinn simplificó el cálculo con la **dirección intermedia**
  entre la luz y el ojo. Cuanto mayor el exponente, más pequeño y concentrado el brillo.

## 49. Luces direccionales y puntuales (Fase 9A)

Una **direccional** imita al sol: está tan lejos que sus rayos llegan paralelos, con la misma dirección y fuerza a toda la escena. Solo importa hacia dónde apunta.
Una **puntual** imita una bombilla: sale de un punto en todas direcciones, y cada superficie la recibe desde un ángulo distinto. Además se debilita con la
distancia (**atenuación**). La física dice que con el cuadrado de la distancia, pero así nunca llegaría a cero; aquí se usa una curva que vale 1 en la luz y 0
justo en su **alcance**, para que cada luz solo afecte a lo que tiene cerca.

## 50. La matriz de normales (Fase 9A)

Las posiciones se llevan al mundo con la matriz del modelo, pero las normales no pueden usar esa misma matriz. Si un objeto se estira el doble en X, una
superficie inclinada se tumba, y su normal debería levantarse; la matriz del modelo la tumbaría también, y dejaría de ser perpendicular. La matriz correcta es
la **traspuesta de la inversa** de la del modelo (sin la traslación, que no afecta a una dirección). Si el objeto solo gira o escala por igual en los tres ejes,
ambas dan la misma dirección, y por eso el error solo se nota en objetos estirados.

## 51. Cómo es un PNG por dentro (Fase 9B)

Un PNG empieza con una **firma** de 8 bytes y sigue con **bloques**. Todos los bloques tienen la misma forma:

```
4 bytes   longitud del contenido
4 bytes   nombre: cuatro letras (IHDR, PLTE, IDAT, IEND...)
n bytes   contenido
4 bytes   suma de comprobación (CRC-32) del nombre y el contenido
```

- **IHDR**, la cabecera, va siempre primero: ancho, alto, bits por muestra (1, 2, 4, 8 o 16), tipo de color y si la imagen está entrelazada.
- **PLTE** es la paleta: una lista de hasta 256 colores. En las imágenes con paleta, cada píxel guarda la posición de su color en la lista y no el color.
- **tRNS** añade transparencia a las imágenes que no la traen: la opacidad de cada color de la paleta o el color exacto que se considera transparente.
- **IDAT** contiene los píxeles, comprimidos. Puede haber varios seguidos: se leen como un solo tramo.
- **IEND** marca el final y está vacío.

La mayúscula o minúscula de la primera letra dice si un bloque es **imprescindible**. Un lector puede saltarse los que no conoce si empiezan por minúscula
(texto, fecha, gamma...), pero no puede seguir si desconoce uno que empieza por mayúscula. Así el formato se ha podido ampliar sin romper los programas viejos.

La firma tampoco es casual: su primer byte (`0x89`) no es texto, luego viene `PNG`, y después un salto de línea de Windows y otro de Unix. Si alguien copia el
archivo "en modo texto", esos saltos cambian y el daño se detecta en los primeros 8 bytes.

Los cinco **tipos de color** dicen cuántos números (muestras) guarda cada píxel: gris (1), gris con alfa (2), rojo-verde-azul (3), rojo-verde-azul con alfa (4) y
paleta (1, la posición). Solo existen 15 combinaciones de tipo y bits por muestra. Los números de más de un byte se guardan con el byte más significativo
primero (*big-endian*), al revés de como los guarda en memoria un procesador de PC.

## 52. Los filtros de un PNG (Fase 9B)

zlib comprime bien lo que se repite, y en una foto casi nada se repite: cada píxel es un poco distinto del de al lado. El truco del PNG es guardar, en lugar de
cada byte, **su diferencia con un vecino** que ya se conoce. En un degradado suave las diferencias son casi todas 0, 1 o 2, y eso sí se repite.

Cada fila empieza con un byte que dice qué filtro usa:

| Filtro | A cada byte se le resta... |
|---|---|
| 0, ninguno | nada |
| 1, *Sub* | el mismo byte del píxel de la izquierda |
| 2, *Up* | el byte de arriba |
| 3, *Average* | la media del de la izquierda y el de arriba |
| 4, *Paeth* | el vecino (izquierda, arriba o esquina) más parecido a `izquierda + arriba − esquina` |

Al leer se hace lo contrario: se suma. Como al reconstruir un byte ya están reconstruidos el de la izquierda y los de arriba, la cuenta siempre se puede
deshacer. Las restas y las sumas "dan la vuelta" (255 + 1 = 0), así que no se pierde nada. El programa que guarda elige el filtro de cada fila probando cuál
comprime mejor; el que lee solo obedece.

## 53. Entrelazado Adam7 (Fase 9B)

Un PNG entrelazado no guarda las filas de arriba abajo, sino en **siete pasadas**. La primera contiene 1 de cada 64 píxeles (uno por cada cuadrado de 8 × 8);
las siguientes van rellenando los huecos hasta la séptima, que trae la mitad de la imagen. Se inventó para internet con módem: con una parte pequeña del archivo
ya se veía la imagen entera, borrosa, y se iba afinando.

```
1 6 4 6 2 6 4 6      Qué pasada trae cada píxel de un cuadrado de 8 × 8.
7 7 7 7 7 7 7 7      El dibujo se repite por toda la imagen.
5 6 5 6 5 6 5 6
7 7 7 7 7 7 7 7
3 6 4 6 3 6 4 6
7 7 7 7 7 7 7 7
5 6 5 6 5 6 5 6
7 7 7 7 7 7 7 7
```

Cada pasada es una imagen pequeña independiente, con sus filas y sus filtros. En una imagen muy pequeña hay pasadas a las que no les toca ningún píxel. Para una
textura el entrelazado no sirve de nada y hace el archivo algo mayor, pero hay programas que lo usan, y el lector tiene que entenderlo.

## 54. Sumas de comprobación: CRC-32 y Adler-32 (Fase 9B)

Una **suma de comprobación** es un número corto calculado a partir de muchos bytes. Quien escribe el archivo la calcula y la guarda; quien lo lee la vuelve a
calcular y compara. Si un bit cambió por el camino (un disco que falla, una descarga a medias), los números no coinciden.

- **CRC-32** acompaña a cada bloque del PNG. Trata los bytes como un número enorme y se queda con el resto de dividirlo por un número fijo, con una aritmética sin
  acarreos. Detecta siempre un bit cambiado, dos, o una ráfaga de hasta 32 seguidos.
- **Adler-32** es la que zlib pone al final de los datos comprimidos, calculada sobre los datos ya descomprimidos. Son dos sumas: la de los bytes y la de los
  resultados parciales de la primera, para que también importe el orden. Es más rápida y algo menos fiable.

Ninguna protege contra cambios hechos **a propósito**: quien cambia los bytes puede recalcular la suma. Para eso existen las firmas digitales, que son otra cosa.
Por eso el lector comprueba las sumas y, además, no se fía de lo que dicen los datos (sección 55).

## 55. Bombas de descompresión y otros archivos con mala intención (Fase 9B)

Un archivo que viene de fuera puede estar hecho para romper el programa que lo abre. Con las imágenes hay tres trucos clásicos:

- **Decir un tamaño enorme.** La cabecera ocupa 13 bytes y puede anunciar 4000 millones de píxeles de lado. Si el programa reserva esa memoria antes de mirar
  nada más, se queda sin ella. Defensa: un tamaño máximo, comprobado antes de reservar.
- **La bomba de descompresión.** Cien megas de ceros caben comprimidos en cien kilobytes. Si el programa descomprime "todo lo que haya", un archivo pequeño le
  llena la memoria. Defensa: la cabecera dice cuántos bytes hacen falta; se pide exactamente esa cantidad y, si sobra algo, el archivo se rechaza sin
  descomprimir el resto.
- **Números que apuntan fuera.** Un píxel que pide el color 200 de una paleta de 16, o un bloque que dice medir más que el archivo. En lenguajes sin
  comprobaciones, eso lee o escribe en memoria ajena, y es la base de muchos ataques. C# comprueba cada acceso a un arreglo, pero un error de ese tipo seguiría
  siendo un fallo del programa; por eso el lector lo comprueba antes y lo convierte en un mensaje.

La forma de probar estas defensas es el **fuzzing**: generar miles de archivos estropeados al azar y exigir que el lector solo haga dos cosas, devolver una
imagen o rechazar el archivo con su error. Con una semilla fija, los casos son siempre los mismos y un fallo se puede repetir.

## 56. Coordenadas de textura (Fase 9B)

Una **textura** es una imagen pegada sobre una superficie. Para pegarla, cada vértice dice qué punto de la imagen le toca: sus **coordenadas de textura**,
dos números llamados U (a lo ancho) y V (a lo alto). No se miden en píxeles sino en fracciones: (0, 0) es una esquina de la imagen y (1, 1) la contraria, sea
la imagen de 64 o de 4096 píxeles. En GVX Motor, (0, 0) es la esquina de arriba a la izquierda.

```
(0,0) ───── U ─────► (1,0)        Un cuadrado con U y V de 0 a 1 en sus esquinas muestra la imagen entera.
  │                    │          Con U de 0 a 2, la muestra dos veces (si se repite).
  V      imagen        │          Con U de 1 a 0, la muestra como en un espejo.
  ▼                    │
(0,1) ─────────────► (1,1)
```

Entre vértices, la GPU **interpola** las coordenadas igual que interpola el color o la normal: cada píxel de un triángulo recibe la mezcla de las de sus tres
esquinas, según lo cerca que esté de cada una. Con ellas, el shader de fragmentos **muestrea** la textura: pide el color de la imagen en ese punto. El
resultado se multiplica por el color del vértice y por el del material, y después se ilumina.

## 57. Muestrear una imagen: filtros, mipmaps y repetición (Fase 9B)

Un píxel de la pantalla casi nunca cae justo sobre un píxel de la imagen (un **texel**). Qué color dar depende del **filtro**:

- **Vecino más cercano:** el del texel más próximo. Se ven los píxeles como cuadrados, nítidos. Es lo que se quiere en la textura de aviso o en un juego
  pixelado.
- **Bilineal:** la mezcla de los cuatro texels de alrededor, según la distancia a cada uno. De cerca la imagen se ve suave.

De lejos aparece otro problema: un solo píxel de la pantalla cubre muchos texels, y tomar uno cualquiera hace que la imagen **parpadee** al moverse. La
solución son los **mipmaps**: versiones de la imagen a la mitad, a la cuarta parte... hasta 1 × 1, calculadas una vez al subirla (ocupan un tercio más). La GPU
elige la que tiene más o menos un texel por píxel. El filtrado **trilineal** mezcla, además, las dos versiones más cercanas, para que no se note el salto de
una a otra.

Las coordenadas fuera de 0 a 1 también tienen un comportamiento elegido: **repetir** (como baldosas: 1,25 es lo mismo que 0,25) o **recortar al borde**. Con
repetir, el filtro bilineal mezcla el borde izquierdo con el derecho: por eso un punto muy cerca del borde puede tomar algo del color del otro lado.

En OpenGL, el shader no recibe la textura sino el número de una **unidad de texturas** (`sampler2D`): antes de dibujar, el programa coloca la textura en esa
unidad. La interfaz usa la misma unidad para sus imágenes, y por eso cada objeto coloca la suya justo antes de dibujarse.

## 58. Envolver una esfera: la costura y los polos (Fase 9B)

Una esfera se cubre como un **mapamundi** (proyección equirrectangular): el ancho de la imagen da la vuelta entera (la longitud) y el alto va de polo a polo
(la latitud). Es la forma más sencilla, aunque estira la imagen cerca de los polos, como Groenlandia en los mapas.

Dos problemas aparecen al hacerlo con triángulos:

- **La costura.** Dando la vuelta, el último punto vuelve al primero: el mismo lugar tendría que tener U = 1 (final de la imagen) y U = 0 (principio). Si un
  triángulo une un vértice con U = 0,97 y otro con U = 0, la GPU interpola de 0,97 a 0 y pinta en ese triángulo casi la imagen entera, comprimida y al revés: se
  ve una franja rara. La solución es **repetir la columna de vértices de la costura**: misma posición y misma normal, pero uno con U = 0 y otro con U = 1.
- **Los polos.** El polo es un solo punto del espacio, pero toca a todos los meridianos. Con un solo vértice, todos los triángulos de alrededor tendrían el
  mismo punto de la imagen y la textura se retorcería. Por eso hay **un vértice de polo por cada franja**, con la U del centro de su franja.

Por eso una malla con textura suele tener más vértices que la misma sin ella: un vértice no es un punto del espacio, sino una combinación de posición, normal,
color y coordenadas de textura.

## 59. Rutas relativas y absolutas (Fase 9B)

Una **ruta absoluta** (o completa) dice dónde está un archivo sin depender de nada: `C:\proyecto\texturas\ladrillo.png`. Una **relativa** dice cómo llegar
desde otro lugar: `texturas/ladrillo.png` desde `C:\proyecto`, o `../texturas/ladrillo.png` desde `C:\proyecto\escenas` (`..` es la carpeta de arriba).

Una escena guarda sus texturas con rutas relativas a su propia carpeta. Así se puede copiar la carpeta entera a otro sitio, otro disco u otro equipo, y la
escena sigue encontrando sus imágenes. Con rutas absolutas, la copia seguiría apuntando a la carpeta original.

En Windows hay además rutas que no son lo que parecen:

- `C:imagen.png` (sin barra) es relativa a la carpeta en la que esté el programa **en la unidad C**, y `\imagen.png` es relativa a la unidad actual. Son
  rutas "a medias": su significado cambia según desde dónde se use el programa.
- `\\servidor\carpeta\imagen.png` está en **otro equipo de la red**. Al abrirla, Windows se presenta ante ese equipo con las credenciales del usuario; un archivo
  preparado con mala intención podría usar eso para robarlas.
- `CON`, `NUL`, `COM1`... son **dispositivos** heredados de MS-DOS: un archivo llamado `COM1.png` no se puede crear, y abrir esa ruta abre el puerto serie.
- `imagen.png:oculto` es un **flujo alternativo** de NTFS: datos escondidos dentro de otro archivo.

## 60. Qué es glTF (Fase 10A)

**glTF** ("GL Transmission Format") es el formato estándar para llevar modelos 3D de un programa a otro, como JPEG para las fotos. Lo
define el grupo Khronos, el mismo de OpenGL. Un archivo glTF tiene dos partes:

- Un **texto JSON** que describe el modelo: qué nodos hay, cómo se colocan, qué mallas dibujan y cómo leer sus números.
- Unos **datos binarios** con los números de verdad (posiciones, normales, índices...), porque escribir millones de números como texto
  ocuparía mucho y sería lento de leer.

En un `.gltf`, los datos van en un archivo aparte (`modelo.bin`) o dentro del texto, en base64. Un `.glb` lo junta todo en un solo
archivo binario: una cabecera, un bloque con el JSON y otro con los datos.

El JSON se organiza en listas que se nombran por su posición:

```
escena  -> nodos de primer nivel
nodo    -> nombre, posición/rotación/escala (o una matriz), hijos y, si dibuja algo, su malla
malla   -> partes (primitivas): cada una con sus atributos (POSITION, NORMAL...) y sus índices
accesor -> cómo leer una lista de números: de qué tipo, cuántos y desde qué vista
vista   -> un tramo de un búfer
búfer   -> los bytes
```

Así, "la posición de los vértices de la parte 0 de la malla 2" es un accesor, que dice "800 vectores de 3 números de coma flotante, en la
vista 5"; y la vista 5 dice "desde el byte 1024 del búfer 0, 9600 bytes".

## 61. Accesores: tipos, normalizados, intercalados y dispersos (Fase 10A)

Un **accesor** dice cómo convertir bytes en números:

- **Tipo de componente:** cada número puede ser un `float` de 4 bytes, o un entero de 1, 2 o 4 bytes, con signo o sin él. Los índices
  suelen ser enteros pequeños (con menos de 65 536 vértices basta con 2 bytes) y las posiciones, `float`.
- **Tipo de elemento:** cuántos números forman cada elemento: `SCALAR` (1), `VEC2`, `VEC3`, `VEC4` o matrices.
- **Normalizado:** un entero que representa una fracción. Un color guardado como byte normalizado va de 0 a 255 y significa de 0 a 1: se
  divide entre 255. Ocupa la cuarta parte que un `float`.
- **Intercalado:** los datos de un vértice pueden ir juntos (posición, normal, posición, normal...). La vista dice entonces su **paso**
  (`byteStride`): cuántos bytes avanzar de un vértice al siguiente. Cada accesor empieza en su desplazamiento dentro de ese paso.
- **Disperso** (`sparse`): un accesor que cambia solo algunos elementos de otro, o de una lista de ceros. Guarda qué elementos cambian y sus
  valores nuevos. Sirve, por ejemplo, para variantes de una malla que solo mueven unos pocos vértices.

## 62. Nodos: posición, rotación y escala, o una matriz (Fase 10A)

Cada nodo se coloca respecto a su padre de una de dos maneras: con **posición, rotación (un cuaternión) y escala**, o con una **matriz** de
4 × 4. Las dos describen lo mismo cuando la matriz se puede **descomponer**: separar su traslación, su giro y su escala.

Hay matrices que no se pueden descomponer así:

- Una con **inclinación** (*shear*): convierte un cuadrado en un rombo. No hay posición, rotación y escala que hagan eso, y glTF la prohíbe.
- Una de **proyección**: su última fila no es (0, 0, 0, 1). Sirve para cámaras, no para colocar objetos.

GVX Motor guarda posición, rotación y escala (`Transform`), así que una matriz se descompone al leerla. Para saber si se pudo, se vuelve a
construir la matriz con lo obtenido y se compara con la original: la función de .NET que descompone no siempre detecta una inclinación.

glTF guarda la matriz **por columnas** y pensada para multiplicar vectores columna (M × v); System.Numerics la guarda **por filas** y
multiplica vectores fila (v × M). Las dos diferencias se anulan: los 16 números se leen en el mismo orden.

## 63. Tiras y abanicos de triángulos (Fase 10A)

Una lista de triángulos usa 3 índices por triángulo, aunque compartan vértices. Hay dos formas más cortas:

- **Tira:** cada vértice nuevo forma un triángulo con los dos anteriores. Con 5 vértices, 3 triángulos: (0, 1, 2), (1, 2, 3), (2, 3, 4).
  Pero así los triángulos alternarían el sentido de giro, y la mitad miraría hacia atrás: por eso en los impares se cambia el orden de los
  dos primeros (2, 1, 3).
- **Abanico:** todos los triángulos comparten el primer vértice, como las varillas de un abanico: (1, 2, 0), (2, 3, 0), (3, 4, 0).

La GPU sabe dibujar ambas, pero el motor las convierte en triángulos sueltos: así todo lo demás (la elección con un clic, el recuento de
triángulos) trabaja con una sola forma de malla.

## 64. Normales por cara y por vértice (Fase 10A)

Una **normal por vértice** permite que la luz cambie suavemente sobre una superficie curva: los vértices de una esfera apuntan hacia fuera
desde el centro, y entre ellos la GPU interpola. Una **normal por cara** hace que cada triángulo se vea plano, con aristas marcadas: es lo
que se quiere en un cubo o en un modelo *low-poly*.

Si un modelo no trae normales, glTF pide calcularlas por cara: el producto vectorial de dos aristas del triángulo. Como un vértice
compartido por dos caras necesitaría dos normales, los triángulos dejan de compartir vértices.

Normalizar (llevar a longitud 1) parece fácil, dividir por la longitud, pero tiene una trampa numérica: con componentes enormes, el cuadrado
de la longitud se **desborda** a infinito, y dividir por infinito deja la dirección en 0. Se evita dividiendo antes por el componente más
grande, que deja todos los números entre -1 y 1.

## 65. Cómo guarda una foto un JPEG: la DCT y la cuantización (Fase 10B)

Un JPEG no guarda los píxeles, sino **cómo cambian**. La imagen se corta en bloques de 8 × 8 y cada bloque se describe con 64
números, los **coeficientes de la DCT** (transformada discreta del coseno): el primero, el **DC**, es el tono medio del bloque; los
otros 63, los **AC**, dicen cuánto hay de cada "ondulación", de las suaves (un degradado) a las finas (un borde nítido).

La pérdida de calidad está en la **cuantización**: cada coeficiente se divide por un número de una tabla y se redondea. Los de
detalle fino se dividen por números grandes y muchos quedan en 0, que ocupa casi nada. Al leer, se multiplica por la misma tabla y la
**IDCT** (la transformada inversa) devuelve las 64 muestras. Una tabla de todo unos casi no pierde nada; la "calidad 75" de los
programas usa números de 8 a 100.

## 66. Huffman y el zigzag (Fase 10B)

Los coeficientes de cada bloque se leen en **zigzag**: de la esquina de arriba a la izquierda (lo grueso) a la de abajo a la derecha
(lo fino), para que los ceros del final queden juntos y se digan con un solo "fin de bloque" (EOB). Cada valor se guarda como un
par: cuántos ceros hay antes y cuántos bits ocupa, seguido de esos bits.

Esos pares se codifican con **Huffman**: los más frecuentes con códigos cortos, de 1 o 2 bits, y los raros con códigos de hasta 16.
El archivo no guarda el árbol, sino cuántos códigos hay de cada longitud: con eso y los símbolos en orden, los códigos se deducen
solos. El DC de cada bloque se guarda como diferencia con el anterior, porque los bloques vecinos se parecen.

## 67. JPEG progresivo (Fase 10B)

Un JPEG **progresivo** manda la imagen en varias **pasadas**: primero los DC de todos los bloques (una imagen borrosa), después
bandas de coeficientes AC (cada vez más detalle) y, con **aproximaciones sucesivas**, primero los bits altos de cada valor y luego
los bajos. En una conexión lenta, la imagen se ve entera desde el principio y va mejorando.

Para el lector, el resultado es el mismo que el de un JPEG secuencial: los mismos coeficientes, que llegan por partes. Por eso las
pruebas comparan las dos versiones de una misma imagen píxel a píxel. Una pasada AC puede decir "fin de banda" para muchos bloques
seguidos (**EOBRUN**), y en las de refinamiento cada coeficiente que ya valía algo recibe un bit de corrección.

## 68. Submuestreo del color (Fase 10B)

El ojo distingue mucho mejor el brillo que el color. Por eso casi todos los JPEG guardan la imagen en **YCbCr** (brillo Y y dos
diferencias de color, Cb y Cr) y el color con **menos muestras**: la mitad a lo ancho y a lo alto (4:2:0) es lo más común. Al leer,
el color se vuelve a ampliar. Repetir cada muestra deja bordes de color en escalera; la ampliación "suave" mezcla 3/4 de la muestra
propia y 1/4 de la vecina, y es la que usan casi todos los programas.

## 69. De PBR a Blinn-Phong (Fase 10B)

Los programas de hoy describen un material con **PBR** (*render* basado en la física): un **color base**, cuánto tiene de **metal** y
su **rugosidad**, de 0 (un espejo) a 1 (tiza). El motor usa Blinn-Phong (concepto 48): un color y un **brillo** que decide la fuerza y
el tamaño del reflejo. Se traducen así: el color, igual; el brillo, lo contrario de la rugosidad (1 − rugosidad).

Lo que se pierde: un metal de verdad refleja lo que tiene alrededor, y aquí no hay alrededor que reflejar, así que se ve como un
plástico de su color. Los **mapas de normales** (el relieve fino de una superficie lisa) y de **oclusión** (la sombra de las rendijas)
tampoco se usan: el modelo se ve más plano que en el programa que lo hizo.

## 70. Recortar por la opacidad (Fase 10B)

Una hoja, una reja o el pelo de un personaje suelen ser un rectángulo con una imagen cuyo **alfa** es 0 donde no hay nada. **Recortar**
es que el shader descarte (`discard`) cada píxel con menos alfa que el **recorte**: no escribe ni color ni profundidad, así que se ve lo
que hay detrás, dibujado antes o después. Es todo o nada (el borde queda en escalera), pero no depende del orden.

La **transparencia** de verdad (un vidrio, que deja ver lo de detrás teñido) mezcla colores (concepto 24): los objetos semitransparentes
tienen que dibujarse después de los opacos y de lejos a cerca. El motor todavía no lo hace, y los dibuja opacos: un vidrio tapa lo que
hay detrás.

## 71. Doble cara (Fase 10B)

El motor no dibuja los triángulos vistos por detrás (concepto 12): en un objeto cerrado nunca se ven, y así se dibuja la mitad. Pero
una hoja o un cartel son un solo plano, y por detrás desaparecen. Un material de **doble cara** desactiva ese descarte para sus
triángulos. Además, en la cara de atrás la normal apunta hacia el otro lado: el shader le da la vuelta (sabe qué cara ve con
`gl_FrontFacing`) para que la ilumine la luz de ese lado.

## 72. Emisión (Fase 10B)

La **emisión** es luz propia: se suma al color después de calcular la luz, así que se ve igual a oscuras (un neón, una pantalla, los
ojos de un robot). No ilumina a los demás objetos; para eso hace falta una luz. Con una imagen de emisión, solo brillan las zonas claras
de la imagen, como las letras de un letrero.

## 73. Cuánta memoria ocupa una textura (Fase 10B)

En la GPU, una imagen sin comprimir ocupa ancho × alto × 4 bytes, y sus mipmaps (concepto 57), un tercio más. Una de 4096 × 4096 son 64
MB más 21: **85 MB**. Una de 2048 × 2048, la cuarta parte: 21 MB. Por eso los motores limitan el lado de las texturas (Unity, a 2048 por
omisión) o las guardan **comprimidas en formatos de GPU** (BC, ASTC, KTX2), que ocupan de 4 a 8 veces menos. El motor reduce las
grandes a 2048 y todavía no comprime.

## 74. Mapa de sombras (Fase 11A)

Un punto está a la sombra si algo se interpone entre él y la luz. Comprobarlo con rayos para cada píxel sería demasiado lento, así que
se hace en dos pasadas. Primero se dibuja la escena **desde la luz**, sin color: solo se guarda, en cada píxel, la distancia a la luz de
lo más cercano. Esa imagen es el **mapa de sombras**. Después, al dibujar la escena normal, cada punto calcula dónde caería en el mapa y
a qué distancia está de la luz: si el mapa guarda una distancia menor, algo lo tapa.

Para el sol, la "cámara" de la luz es **ortográfica**: sin perspectiva, porque sus rayos llegan paralelos. Su caja tiene que abarcar todo
lo que puede dar o recibir sombra; cuanto más grande, más mundo cubre cada píxel del mapa y más borrosa la sombra.

## 75. Acné de sombra y sombras despegadas (Fase 11A)

El mapa tiene una resolución limitada: un píxel guarda una sola distancia para un trozo de superficie. Una superficie inclinada respecto
a la luz queda, en parte, "detrás" de su propio valor en el mapa, y se tapa a sí misma a rayas: es el **acné de sombra**. Se corrige
alejando un poco lo que se compara: se retiran las caras al dibujar el mapa (más cuanto más inclinadas) y se adelanta el punto según su
normal al leerlo. Con demasiado margen, la sombra se separa del objeto que la da y parece flotar (en inglés, *peter panning*): hay que
quedarse en lo justo.

## 76. Bordes suaves: PCF (Fase 11A)

Con una sola comparación por punto, el borde de una sombra sale en escalera, con los píxeles del mapa a la vista. **PCF** (filtrado por
porcentaje de cercanía) compara varios puntos vecinos del mapa y hace la media: el borde pasa de la luz a la sombra en unos pocos
píxeles. La GPU ayuda: con `sampler2DShadow` y filtro lineal, cada lectura ya compara cuatro píxeles y los mezcla. El motor hace 3 × 3
lecturas.

## 77. Lo que la sombra no quita (Fase 11A)

La sombra solo quita la luz que viene **directamente** de la luz tapada: su parte difusa y su reflejo. La luz ambiente (que llega a todo,
de todas partes) y la emisión (luz propia) se quedan. Por eso una sombra no es negra, sino del color del objeto con la luz ambiente: en
el mundo real, la luz que rebota en todo ilumina también lo que está a la sombra.

## 78. Modo de polígonos: el alambre (Fase 11B)

La GPU puede dibujar cada triángulo de tres maneras: relleno, solo sus aristas o solo sus vértices (`glPolygonMode`). La malla es la
misma; cambia lo que se pinta. Con las aristas se ve **de qué está hecho** un objeto: cuántos triángulos tiene, dónde se acumulan y si
hay caras largas y delgadas. Cada cuadrado de un cubo son dos triángulos: por eso en el alambre se ve también su diagonal. En OpenGL
Core las líneas miden siempre un píxel de ancho.

## 79. Normales como colores (Fase 11B)

La normal de un punto es una dirección con tres componentes de −1 a 1; un color, tres canales de 0 a 1. Sumando 1 y dividiendo por 2,
cada normal es un color: la que mira hacia +X se ve rojiza (1; 0,5; 0,5), hacia +Y verdosa y hacia +Z azulada, y la contraria de cada
una, más oscura en ese canal. Sirve para ver si una malla tiene las normales bien: una cara con un color que no toca, o un cambio brusco
donde la superficie es suave, delata un error. Es la misma idea de los mapas de normales, que guardan normales como imágenes.

## 80. La GPU va por detrás: medir su tiempo (Fase 11B)

Las órdenes de dibujo no se ejecutan cuando la CPU las da: van a una cola, y la GPU las procesa más tarde, a veces uno o dos fotogramas
después. Medir con un reloj de la CPU solo mide lo que tarda en **encargar** el trabajo. Para medir la GPU, se le pide que anote la
hora al empezar y al terminar una pasada (una **consulta de tiempo**), y la respuesta llega cuando ese trabajo termina de verdad. Si
la CPU la pidiera enseguida, tendría que esperar a la GPU y el programa iría más lento; por eso se reparten las consultas entre varios
fotogramas y se recoge cada una cuando ya está lista.

## 81. Llamadas de dibujo (Fase 11B)

Cada vez que el motor pide dibujar una malla es una **llamada de dibujo**: antes, la CPU y el driver preparan el shader, las matrices,
las texturas y el estado. Ese trabajo cuesta casi lo mismo para 12 triángulos que para 12 000. Por eso mil objetos pequeños pueden ir
más lentos que uno grande con los mismos triángulos, y por eso los motores **juntan** objetos que comparten material (agrupado
estático) o dibujan muchos iguales de una vez (instancias). El panel Estadísticas cuenta las llamadas de cada pasada: la ciudad grande
hace 1931 en la escena y otras 1930 en el mapa de sombras.
