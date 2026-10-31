# Pruebas manuales

Comprobaciones que no se pueden automatizar del todo: ventanas, imagen, interacción con el ratón.
Cada fase añade su lista. Una prueba solo se marca como superada cuando alguien la ha visto funcionar.

## Fase 1: entorno de desarrollo

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 1.1 | Con VS Code cerrado, ejecutar `tools\abrir-vscode.cmd` | VS Code se abre en la carpeta `GVXMotor` | ⬜ Pendiente |
| 1.2 | Ejecutar el lanzador con VS Code ya abierto | Muestra el aviso "[GVX] VS Code ya esta abierto..." y no abre nada | ⬜ Pendiente |
| 1.3 | En el terminal integrado, `dotnet --version` | `10.0.402` | ⬜ Pendiente |
| 1.4 | Abrir `src/GVX.Engine/EngineInfo.cs` y esperar a que cargue la extensión C# | Sin errores rojos; al pasar el ratón sobre `EngineInfo` aparece su descripción | ⬜ Pendiente |
| 1.5 | En `tests/GVX.Tests/Engine/EngineInfoTests.cs`, escribir `Assert.` | Aparece el autocompletado de xUnit | ⬜ Pendiente |
| 1.6 | En el terminal integrado, `dotnet test --solution GVXMotor.slnx` | `total: 3, error: 0, correcto: 3` | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- Compilación en Debug y Release: 0 advertencias, 0 errores.
- Las 3 pruebas pasan, y fallan si el nombre se altera a "GVXZ Motor".
- El editor muestra `GVX Motor 0.1.0 - esqueleto de la Fase 1` y sale con código 0.
- El SDK 8 del sistema se niega a compilar el repositorio.

## Fase 2: ventana y OpenGL

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 2.1 | Arrancar el editor | Se abre una ventana de 1280×720 titulada **GVX Motor**, con fondo gris azulado oscuro | ⬜ Pendiente |
| 2.2 | Mirar la consola al arrancar | Líneas `[INFO]` con la versión de OpenGL (4.5), la GPU y GLSL, sin ningún `[ERROR]` ni `[AVISO]` | ⬜ Pendiente |
| 2.3 | Redimensionar la ventana arrastrando un borde y maximizarla | El fondo llena siempre toda la ventana, sin franjas negras ni parpadeos | ⬜ Pendiente |
| 2.4 | Minimizar unos segundos y restaurar | La ventana vuelve igual; en el Administrador de tareas, GVX.Editor no consume una CPU alta mientras está minimizada | ⬜ Pendiente |
| 2.5 | Pulsar **Esc** | La ventana se cierra y la consola muestra "se cerró correctamente" | ⬜ Pendiente |
| 2.6 | Arrancar de nuevo y cerrar con el botón **X** | Igual que con Esc | ⬜ Pendiente |
| 2.7 | Tras cerrar, buscar GVX.Editor en el Administrador de tareas | No queda ningún proceso | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--exit-after-frames 120` en Debug y en Release: código 0, unos 1,2 s, sin procesos colgados.
- Error de OpenGL provocado a propósito: registrado como `[ERROR]` y código de salida 2.
- Argumentos no válidos: mensaje de uso y código 3.

## Fase 3A: primer triángulo

> Desde la Fase 3B el editor muestra el cubo en lugar del triángulo, así que 3A.1 y 3A.2 solo se pueden hacer con
> la versión de la Fase 3A (`git checkout d4a1bd9`, y después `git checkout main` para volver). Las pruebas 3B
> cubren lo mismo con el cubo.

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 3A.1 | Arrancar el editor | En el centro aparece un triángulo con la esquina inferior izquierda roja, la inferior derecha verde y la superior azul, con degradados suaves entre ellas | ⬜ Pendiente |
| 3A.2 | Estirar la ventana a lo ancho y a lo alto | El triángulo se estira con la ventana. **Es lo esperado en la 3A**: no hay matriz de proyección todavía (se corrige en la 3B) | ⬜ Pendiente |
| 3A.3 | Cerrar con Esc y mirar la consola | `Recursos de GPU: 4 creados, 4 liberados.` y "se cerró correctamente", sin `[ERROR]` ni `[AVISO]` | ⬜ Pendiente |
| 3A.4 | Ejecutar `dotnet run --project src/GVX.Editor -- --smoke-test` | La ventana aparece un instante, la consola muestra "Prueba de humo superada" y el código de salida es 0 | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: centro `RGB(69, 70, 116)`, esquina `RGB(28, 31, 38)`, código 0.
- Shader roto a propósito: error del driver con número de línea y código 1, sin mostrar la ventana.
- Triángulo sin dibujar: prueba de humo fallida, código 4.
- Triángulo sin liberar: 3 recursos sin liberar, código 2.

## Fase 3B: el cubo 3D

> Desde la Fase 4 el cubo está quieto, así que 3B.1 y 3B.3 solo se pueden hacer tal cual con la versión de la Fase 3B
> (`git checkout 2705b46`, y después `git checkout main` para volver). Las pruebas de la Fase 4 cubren lo mismo con la
> cámara. En 3B.4, el recuento de recursos en la versión actual es de 7.

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 3B.1 | Arrancar el editor y observar unos segundos | Un cubo en el centro gira despacio y de forma fluida; cada cara tiene un color propio (rojo, naranja, verde, amarillo, azul, morado) | ⬜ Pendiente |
| 3B.2 | Estrechar y ensanchar la ventana, y maximizarla | El cubo **no** se deforma: sigue pareciendo un cubo en cualquier proporción (a diferencia del triángulo de la 3A) | ⬜ Pendiente |
| 3B.3 | Mirar el cubo mientras gira | Nunca se ve una cara "a través" de otra: las caras delanteras siempre tapan a las traseras | ⬜ Pendiente |
| 3B.4 | Mirar la consola al arrancar y al cerrar con Esc | `Búfer de profundidad: 24 bits`, `Recursos de GPU: 4 creados, 4 liberados.` y ningún `[ERROR]` ni `[AVISO]` | ⬜ Pendiente |
| 3B.5 | Ejecutar `dotnet run --project src/GVX.Editor -- --smoke-test` | "cara +Z azul del cubo", "Prueba de humo superada" y código de salida 0 | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: centro `RGB(51, 153, 219)` (cara +Z azul), esquina de fondo, código 0.
- Orden de vértices invertido: lo detecta el test de orientación; la prueba de humo no (ve el cubo por dentro).
- Uniform con otro nombre en GLSL: mensaje claro y código 1, sin mostrar la ventana.
- Cámara mirando hacia otro lado: prueba de humo fallida, código 4.

## Fase 4: cuadrícula y cámara orbital

> Desde la Fase 5A, el recuento de recursos de la prueba 4.10 es de 12, y el mensaje de 4.11 incluye además "eje bajo el
> cubo oculto".

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 4.1 | Arrancar el editor | Un cubo quieto, con un color por cara, apoyado sobre una cuadrícula gris; una línea roja (eje X) y una azul (eje Z) se cruzan debajo de él | ⬜ Pendiente |
| 4.2 | Arrastrar con el **botón derecho** | La vista gira alrededor del cubo, que sigue en el centro, y la escena acompaña a la mano. Al soltar, se detiene | ⬜ Pendiente |
| 4.3 | Sin soltar, arrastrar mucho hacia abajo y después mucho hacia arriba | La cámara llega encima y debajo del cubo y se detiene ahí: nunca se da la vuelta | ⬜ Pendiente |
| 4.4 | Arrastrar con el **botón central** (pulsando la rueda) | La escena se desplaza siguiendo al cursor, sin girar | ⬜ Pendiente |
| 4.5 | Mantener **Mayús** y arrastrar con el botón derecho | Igual que 4.4: desplaza, no gira. **Es la única prueba de los controles que no se pudo automatizar** | ⬜ Pendiente |
| 4.6 | Girar la **rueda** en ambos sentidos hasta el final | Se acerca y se aleja de forma suave y se detiene en los dos extremos; de cerca no se entra en el cubo | ⬜ Pendiente |
| 4.7 | Moverse, orbitar y pulsar **F** | El cubo vuelve al centro y a la distancia inicial, y el ángulo de la vista no cambia | ⬜ Pendiente |
| 4.8 | Estrechar, ensanchar y maximizar la ventana, y desplazar la escena | El cubo no se deforma y el desplazamiento sigue al cursor en cualquier tamaño | ⬜ Pendiente |
| 4.9 | Orbitar hasta mirar el cubo desde abajo | Base amarilla, con los ejes rojo y azul como líneas continuas, no punteadas | ⬜ Pendiente |
| 4.10 | Cerrar con **Esc** y mirar la consola | `Recursos de GPU: 7 creados, 7 liberados.` y "se cerró correctamente", sin `[ERROR]` ni `[AVISO]` | ⬜ Pendiente |
| 4.11 | Ejecutar `dotnet run --project src/GVX.Editor -- --smoke-test` | "eje X en rojo; eje Z en azul", "Prueba de humo superada" y código de salida 0 | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: centro `RGB(51, 153, 219)`, ejes en su sitio y fondo donde no hay nada; código 0.
- Mensajes enviados solo a la ventana, sin mover el cursor real: órbita (azimut 355°, elevación 45°), límites de ±89°,
  botón central, rueda (distancias 4,37; 1 y 60), tecla F y ventana casi cuadrada.
- Errores provocados a propósito: límites quitados y signos invertidos (fallan tests), ejes cambiados (fallan tests y
  prueba de humo), líneas como triángulos y cuadrícula sin dibujar (código 4), cuadrícula sin liberar (código 2).

## Fase 5A: primera interfaz

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 5A.1 | Arrancar el editor | Arriba, una barra con **Archivo**, **Ver** y **Ayuda**; a la izquierda, el panel **Estadísticas** con los acentos bien escritos; detrás, la escena de siempre | ⬜ Pendiente |
| 5A.2 | Pasar el ratón por los menús y hacer clic en cada uno | Se resaltan al pasar y se abren al hacer clic | ⬜ Pendiente |
| 5A.3 | **Ver → Estadísticas** dos veces | El panel se oculta y vuelve a aparecer | ⬜ Pendiente |
| 5A.4 | Cerrar el panel con su **X** y recuperarlo desde **Ver** | Se cierra, y la marca de **Ver → Estadísticas** desaparece | ⬜ Pendiente |
| 5A.5 | **Ayuda → Acerca de** | Una ventana centrada con la versión 0.5.0, OpenGL, la GPU y Dear ImGui; se cierra con su X | ⬜ Pendiente |
| 5A.6 | Arrastrar el panel por su título con el botón izquierdo | El panel se mueve y la cámara no | ⬜ Pendiente |
| 5A.7 | Con el cursor sobre el panel, girar la rueda | La distancia del panel no cambia: no hay zoom | ⬜ Pendiente |
| 5A.8 | Empezar a arrastrar con el botón derecho o el central **sobre el panel** | La cámara no se mueve, ni siquiera al salir del panel sin soltar | ⬜ Pendiente |
| 5A.9 | Empezar a arrastrar con el botón derecho **en la escena** y cruzar el panel sin soltar | La cámara sigue girando todo el tiempo | ⬜ Pendiente |
| 5A.10 | Orbitar, desplazar y hacer zoom mirando el panel | Azimut, elevación, distancia y objetivo cambian en directo; los FPS rondan la frecuencia del monitor | ⬜ Pendiente |
| 5A.11 | Maximizar y restaurar la ventana, y usar los menús | La barra ocupa todo el ancho, nada se recorta y los clics aciertan | ⬜ Pendiente |
| 5A.12 | Salir con **Archivo → Salir** y mirar la consola y la carpeta del repositorio | "Menú Archivo > Salir", `Recursos de GPU: 12 creados, 12 liberados.`, código 0, sin `[ERROR]` ni `[AVISO]` y sin ningún `imgui.ini` nuevo | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: barra de menús, letras, panel y escena correctos; código 0.
- Mensajes enviados solo a la ventana, en una compilación temporal sin la línea que avisa de la salida del ratón (ver
  D-042): Salir, ocultar el panel, cerrarlo con su X, Acerca de, moverlo, rueda y arrastres sobre el panel, y arrastre que
  lo cruza.
- 13 errores provocados a propósito, todos detectados (la lista está en [ROADMAP.md](ROADMAP.md)).
