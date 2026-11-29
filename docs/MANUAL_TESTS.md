# Pruebas manuales

Comprobaciones que no se pueden automatizar del todo: ventanas, imagen, interacción con el ratón.
Cada fase añade su lista. Una prueba solo se marca como superada cuando alguien la ha visto funcionar.

| Estado | Significado |
|---|---|
| ✅ Superada | La ha visto funcionar una persona |
| 🖱️ Con ratón real | La hizo un script con el ratón y el teclado reales, revisando el registro y capturas de la ventana (ver D-048). Sobre el código actual, salvo lo que se indique. No sustituye a mirarla: la fluidez y la comodidad no se pueden medir así |
| ⬜ Pendiente | Nadie la ha hecho todavía |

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
| 2.1 | Arrancar el editor | Se abre una ventana de 1280×720 titulada **GVX Motor**, con fondo gris azulado oscuro | 🖱️ Con ratón real |
| 2.2 | Mirar la consola al arrancar | Líneas `[INFO]` con la versión de OpenGL (4.5), la GPU y GLSL, sin ningún `[ERROR]` ni `[AVISO]` | 🖱️ Con ratón real |
| 2.3 | Redimensionar la ventana arrastrando un borde y maximizarla | El fondo llena siempre toda la ventana, sin franjas negras ni parpadeos | 🖱️ Con ratón real |
| 2.4 | Minimizar unos segundos y restaurar | La ventana vuelve igual; en el Administrador de tareas, GVX.Editor no consume una CPU alta mientras está minimizada | 🖱️ Con ratón real |
| 2.5 | Pulsar **Esc** | La ventana se cierra y la consola muestra "se cerró correctamente" | 🖱️ Con ratón real |
| 2.6 | Arrancar de nuevo y cerrar con el botón **X** | Igual que con Esc | 🖱️ Con ratón real |
| 2.7 | Tras cerrar, buscar GVX.Editor en el Administrador de tareas | No queda ningún proceso | 🖱️ Con ratón real |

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
> cámara. En 3B.4, el recuento de recursos en la versión actual es de 15.

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 3B.1 | Arrancar el editor y observar unos segundos | Un cubo en el centro gira despacio y de forma fluida; cada cara tiene un color propio (rojo, naranja, verde, amarillo, azul, morado) | ⬜ Pendiente |
| 3B.2 | Estrechar y ensanchar la ventana, y maximizarla | El cubo **no** se deforma: sigue pareciendo un cubo en cualquier proporción (a diferencia del triángulo de la 3A) | 🖱️ Con ratón real |
| 3B.3 | Mirar el cubo mientras gira | Nunca se ve una cara "a través" de otra: las caras delanteras siempre tapan a las traseras | ⬜ Pendiente |
| 3B.4 | Mirar la consola al arrancar y al cerrar con Esc | `Búfer de profundidad: 24 bits`, `Recursos de GPU: 4 creados, 4 liberados.` y ningún `[ERROR]` ni `[AVISO]` | 🖱️ Con ratón real |
| 3B.5 | Ejecutar `dotnet run --project src/GVX.Editor -- --smoke-test` | "cara +Z azul del cubo", "Prueba de humo superada" y código de salida 0 | 🖱️ Con ratón real |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: centro `RGB(51, 153, 219)` (cara +Z azul), esquina de fondo, código 0.
- Orden de vértices invertido: lo detecta el test de orientación; la prueba de humo no (ve el cubo por dentro).
- Uniform con otro nombre en GLSL: mensaje claro y código 1, sin mostrar la ventana.
- Cámara mirando hacia otro lado: prueba de humo fallida, código 4.

## Fase 4: cuadrícula y cámara orbital

> Desde la Fase 5B, el recuento de recursos de la prueba 4.10 es de 15, y el mensaje de 4.11 está dividido en "escena",
> "interfaz", "paneles" y "panel Escena".

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 4.1 | Arrancar el editor | Un cubo quieto, con un color por cara, apoyado sobre una cuadrícula gris; una línea roja (eje X) y una azul (eje Z) se cruzan debajo de él | 🖱️ Con ratón real |
| 4.2 | Arrastrar con el **botón derecho** | La vista gira alrededor del cubo, que sigue en el centro, y la escena acompaña a la mano. Al soltar, se detiene | 🖱️ Con ratón real |
| 4.3 | Sin soltar, arrastrar mucho hacia abajo y después mucho hacia arriba | La cámara llega encima y debajo del cubo y se detiene ahí: nunca se da la vuelta | 🖱️ Con ratón real |
| 4.4 | Arrastrar con el **botón central** (pulsando la rueda) | La escena se desplaza siguiendo al cursor, sin girar | 🖱️ Con ratón real |
| 4.5 | Mantener **Mayús** y arrastrar con el botón derecho | Igual que 4.4: desplaza, no gira. **Es la única prueba de los controles que no se pudo automatizar** | 🖱️ Con ratón real |
| 4.6 | Girar la **rueda** en ambos sentidos hasta el final | Se acerca y se aleja de forma suave y se detiene en los dos extremos; de cerca no se entra en el cubo | 🖱️ Con ratón real |
| 4.7 | Moverse, orbitar y pulsar **F** | El cubo vuelve al centro y a la distancia inicial, y el ángulo de la vista no cambia | 🖱️ Con ratón real |
| 4.8 | Estrechar, ensanchar y maximizar la ventana, y desplazar la escena | El cubo no se deforma y el desplazamiento sigue al cursor en cualquier tamaño | 🖱️ Con ratón real |
| 4.9 | Orbitar hasta mirar el cubo desde abajo | Base amarilla, con los ejes rojo y azul como líneas continuas, no punteadas | 🖱️ Con ratón real |
| 4.10 | Cerrar con **Esc** y mirar la consola | `Recursos de GPU: 7 creados, 7 liberados.` y "se cerró correctamente", sin `[ERROR]` ni `[AVISO]` | 🖱️ Con ratón real |
| 4.11 | Ejecutar `dotnet run --project src/GVX.Editor -- --smoke-test` | "eje X en rojo; eje Z en azul", "Prueba de humo superada" y código de salida 0 | 🖱️ Con ratón real |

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
| 5A.1 | Arrancar el editor | Arriba, una barra con **Archivo**, **Ver** y **Ayuda**; a la izquierda, el panel **Estadísticas** con los acentos bien escritos; detrás, la escena de siempre | 🖱️ Con ratón real |
| 5A.2 | Pasar el ratón por los menús y hacer clic en cada uno | Se resaltan al pasar y se abren al hacer clic | 🖱️ Con ratón real |
| 5A.3 | **Ver → Estadísticas** dos veces | El panel se oculta y vuelve a aparecer | 🖱️ Con ratón real |
| 5A.4 | Cerrar el panel con su **X** y recuperarlo desde **Ver** | Se cierra, y la marca de **Ver → Estadísticas** desaparece | 🖱️ Con ratón real |
| 5A.5 | **Ayuda → Acerca de** | Una ventana centrada con la versión 0.5.0, OpenGL, la GPU y Dear ImGui; se cierra con su X | 🖱️ Con ratón real |
| 5A.6 | Arrastrar el panel por su título con el botón izquierdo | El panel se mueve y la cámara no | 🖱️ Con ratón real |
| 5A.7 | Con el cursor sobre el panel, girar la rueda | La distancia del panel no cambia: no hay zoom | 🖱️ Con ratón real |
| 5A.8 | Empezar a arrastrar con el botón derecho o el central **sobre el panel** | La cámara no se mueve, ni siquiera al salir del panel sin soltar | 🖱️ Con ratón real |
| 5A.9 | Empezar a arrastrar con el botón derecho **en la escena** y cruzar el panel sin soltar | La cámara sigue girando todo el tiempo | 🖱️ Con ratón real |
| 5A.10 | Orbitar, desplazar y hacer zoom mirando el panel | Azimut, elevación, distancia y objetivo cambian en directo; los FPS rondan la frecuencia del monitor | 🖱️ Con ratón real |
| 5A.11 | Maximizar y restaurar la ventana, y usar los menús | La barra ocupa todo el ancho, nada se recorta y los clics aciertan | 🖱️ Con ratón real |
| 5A.12 | Salir con **Archivo → Salir** y mirar la consola y la carpeta del repositorio | "Menú Archivo > Salir", `Recursos de GPU: 12 creados, 12 liberados.`, código 0, sin `[ERROR]` ni `[AVISO]` y sin ningún `imgui.ini` nuevo | 🖱️ Con ratón real |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: barra de menús, letras, panel y escena correctos; código 0.
- Mensajes enviados solo a la ventana, en una compilación temporal sin la línea que avisa de la salida del ratón (ver
  D-042): Salir, ocultar el panel, cerrarlo con su X, Acerca de, moverlo, rueda y arrastres sobre el panel, y arrastre que
  lo cruza.
- 13 errores provocados a propósito, todos detectados (la lista está en [ROADMAP.md](ROADMAP.md)).

> Desde la Fase 5B, los paneles están acoplados: en 5A.6, arrastrar la pestaña saca el panel a una ventana flotante, y en 5A.12
> el recuento es de 15. En 5A.7 a 5A.9, las estadísticas están a la derecha de la escena.

## Fase 5B: la escena en un panel

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`. La guía [DEMO.md](DEMO.md) recorre casi todas.

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 5B.1 | Arrancar el editor | Pestaña **Escena** a la izquierda y **Estadísticas** a la derecha, ocupando toda la ventana bajo el menú | 🖱️ Con ratón real |
| 5B.2 | Arrastrar el divisor entre los paneles | La escena cambia de tamaño sin deformar el cubo; "Imagen" cambia en el panel | 🖱️ Con ratón real |
| 5B.3 | Arrastrar el divisor rápido, de un lado a otro | Sin parpadeos raros, y sin `[ERROR]` en la consola. **Hace falta mirarlo:** el script solo comprueba el registro | 🖱️ Con ratón real |
| 5B.4 | Sacar **Estadísticas** arrastrando su pestaña | Queda flotando y la escena ocupa todo el ancho | 🖱️ Con ratón real |
| 5B.5 | Con el panel flotando sobre la escena, girar la rueda y arrastrar con el derecho sobre él | La cámara no se mueve | 🖱️ Con ratón real |
| 5B.6 | Soltar el panel en la diana central | Se convierte en pestaña; con ella delante, "Imagen: 0 x 0" y la rueda no hace nada | 🖱️ Con ratón real |
| 5B.7 | Soltar el panel en la diana derecha | Vuelve a su sitio y la escena recupera su tamaño | 🖱️ Con ratón real |
| 5B.8 | Sacar la pestaña **Escena** y usar la cámara en ella | Orbita y hace zoom; arrastrar con el izquierdo sobre la imagen no mueve la ventana | 🖱️ Con ratón real |
| 5B.9 | Maximizar, restaurar y hacer la ventana muy pequeña | Sin fallos y el cubo no se deforma; la escena se recupera al agrandar | 🖱️ Con ratón real |
| 5B.10 | Hacer la demostración completa de [DEMO.md](DEMO.md) | Todo responde con fluidez y la velocidad de la cámara resulta cómoda | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: escena de 958×682, interfaz, paneles acoplados y panel igual que la escena; código 0.
- Recursos de GPU: 15 creados y 15 liberados.
- 45 s de actividad y 30 s en reposo en Release: memoria 125 → 153 → 129 MB, identificadores estables.
- 17 errores provocados a propósito, todos detectados (la lista está en [ROADMAP.md](ROADMAP.md)).

> Desde la Fase 6A hay cuatro paneles: Jerarquía a la izquierda, Escena en el centro, e Inspector y Estadísticas a la derecha.

## Fase 6A: objetos en la escena

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 6A.1 | Arrancar el editor | Cuatro paneles; **Jerarquía** con una fila, "Cubo"; **Inspector** con "No hay nada seleccionado." | 🖱️ Con ratón real |
| 6A.2 | **Crear → Cubo**, **Plano** y **Esfera** | Cada objeto aparece junto a los anteriores, sin quedar dentro de otro, con su fila seleccionada y nombres "Cubo 2", "Plano", "Esfera" | 🖱️ Con ratón real |
| 6A.3 | Hacer clic en una fila y después en la zona vacía de la lista | La fila se resalta y el Inspector muestra sus datos; con la zona vacía, se deselecciona | 🖱️ Con ratón real |
| 6A.4 | Cambiar el nombre y pulsar Intro | La fila cambia. Con acentos y **ñ**, se ven bien | 🖱️ Con ratón real |
| 6A.5 | Escribir en el nombre y pulsar Esc | Vuelve al nombre anterior y el editor **no** se cierra. Otro Esc, ya sin escribir, sí lo cierra | 🖱️ Con ratón real |
| 6A.6 | Escribir una F en el nombre | Es una letra más: la cámara no se mueve | 🖱️ Con ratón real |
| 6A.7 | Borrar todo el nombre y pulsar Intro | El objeto conserva el nombre que tenía | 🖱️ Con ratón real |
| 6A.8 | Arrastrar **Posición** y hacer doble clic para escribir un número | El objeto se mueve y la cámara no | 🖱️ Con ratón real |
| 6A.9 | Rotación Y = 200 | El cubo gira y el campo sigue diciendo 200 | 🖱️ Con ratón real |
| 6A.10 | Escala X = −1 | El cubo se ve reflejado (cara naranja a la derecha), no del revés | 🖱️ Con ratón real |
| 6A.11 | Editar un campo de un objeto y, sin pulsar Intro, hacer clic en otra fila | El valor queda en el primer objeto y el segundo no cambia | 🖱️ Con ratón real |
| 6A.12 | Con un objeto seleccionado, pulsar **Supr** y usar **Editar → Eliminar** | El objeto desaparece. Sin selección, la opción está en gris y Supr no hace nada | 🖱️ Con ratón real |
| 6A.13 | Pulsar **F** con un objeto seleccionado y sin selección | Encuadra el objeto; sin selección, el centro de la vista inicial | 🖱️ Con ratón real |
| 6A.14 | Crear 40 objetos, girar la rueda sobre la lista y hacer clic en una fila | La lista se desplaza, la cámara no, y la fila correcta se selecciona | 🖱️ Con ratón real |
| 6A.15 | En el nombre: seleccionar texto, **Ctrl+C**, **Ctrl+V** | Copia y pega. **No probado:** habría sobrescrito tu portapapeles | ⬜ Pendiente |
| 6A.16 | Crear y editar objetos un rato | Se entiende sin explicaciones, y las velocidades de arrastre resultan cómodas | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: objetos creados en su sitio con su transformación, plano reflejado, objeto eliminado que ya no se
  ve, cuatro paneles en su lugar, filas, inspector y resaltado. Código 0.
- Recursos de GPU: 21 creados y 21 liberados en la prueba de humo; 3 mallas para 4 objetos.
- La lista de errores provocados y de sesiones con ratón y teclado reales está en [ROADMAP.md](ROADMAP.md).

> Desde la Fase 6B, en 6A.3 el objeto seleccionado además se rodea con una caja blanca, y la prueba de humo da 24 recursos de GPU.

## Fase 6B: padres e hijos, clic en la escena y resaltado

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 6B.1 | Hacer clic en el cubo, en la escena | Se selecciona: fila resaltada, datos en el Inspector y caja blanca a su alrededor | 🖱️ Con ratón real |
| 6B.2 | Hacer clic en el suelo o en el cielo | No queda nada seleccionado y la caja desaparece | 🖱️ Con ratón real |
| 6B.3 | Con dos objetos, uno delante del otro, hacer clic donde se solapan | Se elige el que se ve | 🖱️ Con ratón real |
| 6B.4 | Orbitar, desplazar, mover un divisor y volver a hacer clic | Sigue eligiendo lo que hay bajo el cursor | 🖱️ Con ratón real |
| 6B.5 | Crear un plano y una esfera y seleccionarlos | La caja del plano es un rectángulo y la de la esfera la envuelve | 🖱️ Con ratón real |
| 6B.6 | Arrastrar una fila de la jerarquía sobre otra | Pasa a colgar de ella, y no se mueve en la escena | 🖱️ Con ratón real |
| 6B.7 | Mover y girar el padre | El hijo lo sigue | 🖱️ Con ratón real |
| 6B.8 | Soltar el hijo en la zona vacía de la lista | Deja de tener padre, y no se mueve en la escena | 🖱️ Con ratón real |
| 6B.9 | Arrastrar un padre sobre sí mismo o sobre su hijo | No pasa nada: ahí no se puede soltar | 🖱️ Con ratón real |
| 6B.10 | Hacer clic en la flecha de un padre | La rama se cierra y se abre, sin cambiar la selección | 🖱️ Con ratón real |
| 6B.11 | Seleccionar un hijo y mirar el Inspector | Dice quién es su padre y dónde queda en el mundo; **F** lo encuadra | 🖱️ Con ratón real |
| 6B.12 | Eliminar un padre | Desaparece con todo lo que cuelga de él | 🖱️ Con ratón real |
| 6B.13 | **Crear → Objeto vacío** y usarlo de padre | No se ve ni se resalta, pero lo que cuelga de él lo sigue | 🖱️ Con ratón real |
| 6B.14 | Sacar la escena a una ventana flotante y hacer clic en el cubo | Lo selecciona | 🖱️ Con ratón real |
| 6B.15 | Usarlo un rato | El resaltado se ve bien y arrastrar filas resulta cómodo | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: hijo en el sitio de su padre, resaltado solo en lo seleccionado, clic que elige lo que se ve, 5 filas y 3 mallas. Código 0.
- Recursos de GPU: 24 creados y 24 liberados en la prueba de humo; 18 y 18 solo con el cubo inicial.
- La lista de errores provocados y de sesiones con ratón y teclado reales está en [ROADMAP.md](ROADMAP.md).

> Desde la Fase 7, en 6A.1 y 5A.1 hay también un menú **Herramientas**, y **Editar → Eliminar** queda debajo de Deshacer y Rehacer.
> Con un objeto seleccionado, un clic sobre un asa la coge en lugar de seleccionar lo que hay detrás.

## Fase 7: deshacer y manipuladores

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 7.1 | Seleccionar un objeto | Aparecen tres asas: roja, verde y azul. Arriba a la izquierda de la escena dice "Mover (W)" | 🖱️ Con ratón real |
| 7.2 | Pasar el cursor por encima de un asa y arrastrarla | Se pone amarilla, el objeto se mueve solo en ese eje y el Inspector sigue el valor en directo | 🖱️ Con ratón real |
| 7.3 | Pulsar **E** y arrastrar un anillo | El objeto gira alrededor de ese eje | 🖱️ Con ratón real |
| 7.4 | Pulsar **R** y arrastrar un asa | El objeto se estira en ese eje, y las asas giran con él | 🖱️ Con ratón real |
| 7.5 | Arrastrar un asa y pulsar **Esc** sin soltar | El objeto vuelve a donde estaba y el editor no se cierra | 🖱️ Con ratón real |
| 7.6 | Arrastrar un asa hasta fuera de la escena | El arrastre sigue hasta soltar | 🖱️ Con ratón real |
| 7.7 | Mover un padre con su hijo; mover el hijo | El hijo lo sigue; el hijo se mueve solo | 🖱️ Con ratón real |
| 7.8 | Mover la cámara con un objeto seleccionado | Las asas siguen sobre el objeto y se ven del mismo tamaño | 🖱️ Con ratón real |
| 7.9 | Crear un objeto, moverlo, renombrarlo, eliminarlo y pulsar **Ctrl+Z** varias veces | Se deshace paso a paso, y un arrastre entero es un solo paso | 🖱️ Con ratón real |
| 7.10 | **Ctrl+Y** y **Ctrl+Mayús+Z** | Rehacen lo deshecho | 🖱️ Con ratón real |
| 7.11 | **Editar → Deshacer** y **Rehacer** | Dicen qué van a hacer ("Deshacer: crear") y están en gris si no hay nada | 🖱️ Con ratón real |
| 7.12 | Eliminar un padre y deshacer | Vuelve con su hijo, en su lugar de la lista | 🖱️ Con ratón real |
| 7.13 | Pulsar **Ctrl+Z** al arrancar | No pasa nada: el cubo inicial no se puede deshacer | 🖱️ Con ratón real |
| 7.14 | Usar las asas un rato | Resultan cómodas y fáciles de coger; los anillos se distinguen bien | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: deshacer y rehacer dejan la escena igual, un plano movido con el manipulador llega a su sitio, y las tres asas se ven con su color y se pueden coger. Código 0.
- La lista de errores provocados y de sesiones con ratón y teclado reales está en [ROADMAP.md](ROADMAP.md).

> Desde la Fase 8, **Esc ya no cierra el editor** (D-065): en 5B y 6A, donde se cerraba con Esc, ahora se cierra con la X o con
> **Archivo → Salir**. El menú **Archivo** tiene también Nuevo, Abrir, Guardar y Guardar como.

## Fase 8: guardar y abrir escenas

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 8.1 | Abrir el menú **Archivo** | Nuevo (Ctrl+N), Abrir... (Ctrl+O), Guardar (Ctrl+S), Guardar como... (Ctrl+Mayús+S) y Salir | 🖱️ Con ratón real |
| 8.2 | Crear un objeto y mirar el título | "GVX Motor - Sin título*" | 🖱️ Con ratón real |
| 8.3 | **Ctrl+S**, elegir un nombre y guardar | Diálogo de Windows "Guardar escena"; después, el título dice el nombre del archivo, sin `*` | 🖱️ Con ratón real |
| 8.4 | Cambiar algo y **Archivo → Guardar** | Guarda en el mismo archivo sin volver a preguntar | 🖱️ Con ratón real |
| 8.5 | **Ctrl+Mayús+S** | Propone el nombre actual; con otro nombre, el título cambia a ese archivo | 🖱️ Con ratón real |
| 8.6 | Guardar encima de un archivo que existe | Windows pide confirmar. Con **No**, el archivo no cambia | 🖱️ Con ratón real |
| 8.7 | **Ctrl+O** y elegir una escena con padres e hijos | Vuelve tal como era; la jerarquía la muestra y sus filas se pueden elegir; la cámara vuelve a la vista inicial | 🖱️ Con ratón real |
| 8.8 | Con cambios, pulsar la X de la ventana o **Alt+F4** | Pregunta "¿Guardar los cambios?" en lugar de cerrar | 🖱️ Con ratón real |
| 8.9 | En esa pregunta: **Cancelar** o **Esc** | No pasa nada: la escena sigue igual y con `*` | 🖱️ Con ratón real |
| 8.10 | En esa pregunta: **No guardar** | Sigue adelante (cierra, abre otra o empieza una nueva) sin guardar | 🖱️ Con ratón real |
| 8.11 | En esa pregunta: **Guardar**, y cancelar el diálogo | No sigue adelante: la escena y sus cambios siguen ahí | 🖱️ Con ratón real |
| 8.12 | Con la pregunta abierta, pulsar **Supr** o **Ctrl+Z** | No borran ni deshacen nada detrás de la pregunta | 🖱️ Con ratón real |
| 8.13 | Guardar, cambiar algo y **Ctrl+Z** | El `*` desaparece al volver a lo guardado; con **Ctrl+Y** vuelve | 🖱️ Con ratón real |
| 8.14 | Abrir un archivo roto | Ventana que dice qué objeto y qué dato fallan; la escena no cambia | 🖱️ Con ratón real |
| 8.15 | Guardar sobre un archivo abierto en otro programa | Ventana que lo explica; el archivo no cambia y la escena sigue con `*` | 🖱️ Con ratón real |
| 8.16 | Pulsar **Esc** sin nada que cancelar | El editor no se cierra | 🖱️ Con ratón real |
| 8.17 | Abrir un `.gvxscene` con el Bloc de notas | Se lee: cada objeto con su nombre, padre, números y forma, y los acentos tal cual | ⬜ Pendiente |
| 8.18 | Guardar y abrir escenas un rato, en carpetas propias | Resulta cómodo; el diálogo recuerda la última carpeta | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: la escena de prueba pasa por el formato de archivo y todo se comprueba sobre la copia leída. Código 0.
- `--scene` con un archivo bueno, roto, inexistente, repetido o junto con `--smoke-test`: abre la escena, o sale con el mensaje y el código que corresponden.
- Con mensajes a la ventana, sin mover el cursor: el título, Esc que no cierra y la X que cierra sin preguntar si no hay cambios.

## Fase 9A: luz y materiales de color

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 9A.1 | Mirar el cubo inicial | Cada cara visible tiene un tono distinto: la de arriba, la más clara. Estadísticas: "Luces: ninguna (se usa la luz por defecto)" | ⬜ Pendiente |
| 9A.2 | **Crear → Luz direccional** | Aparece encima de lo que se mira, con un icono de círculo y flecha; la luz de la escena cambia | 🖱️ Con ratón real |
| 9A.3 | Pulsar **E** y girar esa luz | Las caras iluminadas cambian con la flecha | ⬜ Pendiente |
| 9A.4 | **Crear → Luz puntual**, acercarla a un objeto y bajar su **Alcance** | Ilumina solo lo cercano y se apaga con la distancia | ⬜ Pendiente |
| 9A.5 | Clic en el icono de una luz | Se selecciona la luz, aunque haya un objeto detrás | 🖱️ Con ratón real |
| 9A.6 | Cambiar el **Color** de un objeto con el selector | El objeto se tiñe; sus caras siguen distinguiéndose | 🖱️ Con ratón real |
| 9A.7 | Subir el **Brillo** y girar la cámara | Aparece un reflejo que se mueve con la vista | ⬜ Pendiente |
| 9A.8 | Arrastrar un rato por el selector de color y pulsar **Ctrl+Z** | Se deshace todo el arrastre de una vez | ⬜ Pendiente |
| 9A.9 | Cambiar el **Tipo** de una luz, su **Color** y su **Intensidad**, y deshacer | Cada cambio se deshace por separado | 🖱️ Con ratón real |
| 9A.10 | Sin nada seleccionado, cambiar la **Luz ambiente** | Cambia lo que no recibe ninguna luz; Ctrl+Z la devuelve | 🖱️ Con ratón real |
| 9A.11 | Guardar una escena con luces y materiales, y abrirla | Vuelve igual | 🖱️ Con ratón real |
| 9A.12 | Abrir una escena guardada con la Fase 8 | Se abre, con el material blanco y la luz ambiente por defecto | 🖱️ Con ratón real |
| 9A.13 | Usar las luces y los materiales un rato | Resulta cómodo y la luz se ve natural | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: cada color iluminado que se lee de la imagen (caras de cubos, el plano con la luz puntual y la esfera aplastada) coincide
  con el que calcula `Lighting.Shade` en C#; en este equipo, byte a byte. Código 0.

## Fase 9B: texturas

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`. Hace falta una carpeta con alguna imagen PNG.

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 9B.1 | Mirar el cubo inicial y seleccionarlo | Es blanco, con un tono distinto en cada cara; seleccionado, lo rodea una caja naranja | 🖱️ Con ratón real |
| 9B.2 | Con el cubo seleccionado, **Elegir...** en **Textura** y elegir un PNG | La imagen cubre cada cara, de pie en las laterales. El Inspector muestra el nombre del archivo y una vista previa | 🖱️ Con ratón real |
| 9B.3 | Pasar el ratón por el nombre de la textura | Muestra la ruta entera | ⬜ Pendiente |
| 9B.4 | Poner la misma imagen a un plano y a una esfera | El plano la muestra entera y derecha desde la vista inicial, y la esfera queda envuelta | 🖱️ Con ratón real |
| 9B.5 | Cambiar el **Color** de un objeto con textura | La imagen se tiñe de ese color | ⬜ Pendiente |
| 9B.6 | **Quitar**, **Ctrl+Z** y **Ctrl+Y** | Quitar deja el objeto liso; Ctrl+Z devuelve la imagen y Ctrl+Y la vuelve a quitar | 🖱️ Con ratón real |
| 9B.7 | **Elegir...** y cancelar el diálogo | No cambia nada | 🖱️ Con ratón real |
| 9B.8 | **Elegir...** un archivo que no es un PNG (por ejemplo, un JPEG renombrado a `.png`) | Una ventana dice que es un JPEG; el material no cambia | 🖱️ Con ratón real (en la 9B; desde la 10B un JPEG se lee: ver 10B.1 y 10B.3) |
| 9B.9 | Guardar la escena en la carpeta de la imagen y abrirla con el Bloc de notas | La textura aparece con su nombre, relativa: `"texture": "imagen.png"` | 🖱️ Con ratón real (leído por el script, no con el Bloc de notas) |
| 9B.10 | Copiar la carpeta (escena e imagen) a otro sitio y abrir la copia | Usa la imagen de la copia | 🖱️ Con ratón real |
| 9B.11 | Cambiar el nombre de la imagen y volver a abrir la escena | Se abre, con una ventana de avisos que nombra la textura; el objeto se ve con un tablero magenta y negro y el Inspector dice por qué | 🖱️ Con ratón real |
| 9B.12 | Girar la cámara alrededor de una esfera con textura, y acercarse y alejarse | Detrás (en la costura) y en los polos no hay franjas raras; de cerca se ve suave y de lejos no parpadea | ⬜ Pendiente |
| 9B.13 | Abrir una escena guardada con la Fase 9A | Se abre igual, sin texturas y con su material | 🖱️ Con ratón real |
| 9B.14 | Usar las texturas un rato | Resulta cómodo y la imagen se ve bien | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release, con texturas creadas en memoria: el cubo inicial sin textura, dos caras del cubo creado y los cuatro cuadrantes del
  plano con la de cuadrantes, y la esfera con el tablero de aviso. Cada color leído coincide con el calculado aparte, con el punto de la imagen calculado
  también aparte. La escena pasa por el formato con las texturas relativas. Código 0.
- Con el ratón y el teclado reales, 10 comprobaciones en Debug y 10 en Release: cada una guarda la escena en una carpeta temporal y la comprueba leyendo
  el archivo y el registro.

## Fase 10A: importar modelos glTF

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`. Hace falta algún modelo `.glb` o `.gltf` (por ejemplo, exportado
desde Blender con **Archivo → Exportar → glTF 2.0**).

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 10A.1 | **Archivo → Importar modelo...** y elegir un `.glb` | Aparece junto a lo que se mira, con un objeto que lleva el nombre del archivo y, debajo, sus partes en la Jerarquía; queda seleccionado | 🖱️ Con ratón real |
| 10A.2 | Mirar el modelo y girar la cámara | Se ve con la forma y la orientación que tenía en el programa que lo exportó (de pie, sin reflejar) | 🖱️ Con ratón real |
| 10A.3 | **Ctrl+Z** y **Ctrl+Y** tras importar | El modelo entero desaparece y vuelve de una vez | 🖱️ Con ratón real |
| 10A.4 | Mover, rotar y escalar el objeto del modelo | Todo el modelo se mueve con él | 🖱️ Con ratón real |
| 10A.5 | Hacer clic en una parte del modelo | Se elige esa parte | 🖱️ Con ratón real |
| 10A.6 | Importar un `.gltf` con su `.bin` al lado | Se importa igual | 🖱️ Con ratón real |
| 10A.7 | Importar un modelo con animaciones o materiales | Se importa y una ventana dice qué se ignoró | 🖱️ Con ratón real |
| 10A.8 | Importar un archivo que no es glTF (un FBX, un OBJ, una imagen renombrada) | Una ventana explica qué es y que solo se leen glTF; la escena no cambia | 🖱️ Con ratón real |
| 10A.9 | Guardar la escena junto al modelo y abrirla con el Bloc de notas | El modelo aparece con su nombre, relativo: `"model": "robot.glb"` | 🖱️ Con ratón real (leído por el script, no con el Bloc de notas) |
| 10A.10 | Cambiar el nombre del modelo y volver a abrir la escena | Se abre, avisa del modelo que falta y sus objetos se ven como cubos con el tablero magenta | 🖱️ Con ratón real |
| 10A.11 | Importar un modelo grande (decenas de miles de triángulos) | Tarda poco y el editor sigue fluido | 🖱️ Con ratón real (ver abajo: tiempos y FPS) |
| 10A.12 | Usar modelos importados un rato | Resulta cómodo | ⬜ Pendiente |

### Comprobaciones automáticas ya verificadas

- `--smoke-test` en Debug y Release: importa un modelo escrito en memoria (con jerarquía, matriz y colores de vértice) por el mismo camino que
  el menú, lo deshace y lo rehace, lo pasa por el formato de escena y comprueba su jerarquía, su sitio, su color y que un clic lo elige. Un
  objeto cuyo modelo "no existe" se ve como el cubo con el tablero de aviso. Código 0.
- Los 19 modelos glTF distintos del equipo, solo leídos: 16 se leen y 3 se rechazan por los límites, con su motivo. Con cada uno de los 16
  se guardó una escena de prueba en una carpeta temporal, y el editor las abrió con `--scene` sin tocar el ratón ni el teclado: todas se
  dibujaron de pie y con su forma (vista inicial, sin girar la cámara) y el editor se cerró con el código 0.

### Con el ratón y el teclado reales (2026-11-27)

Con permiso expreso del usuario ("Sí, usa mi mouse"). Un guion movió el ratón real y pulsó las teclas, en Debug y en Release, con copias
de los modelos en una carpeta temporal (las dos ciudades se leyeron de su sitio, sin modificarlas). Cada comprobación lee el registro del
editor y el archivo de escena guardado; las capturas muestran lo demás. 12 de 12 en Debug y 12 de 12 en Release:

- **10A.1 y 10A.7:** la pista de baile (`.glb`, 116 objetos, 27 730 triángulos) se importa en 0,17 s como "dancefloor", queda seleccionada
  (F la encuadra en su sitio) y una ventana dice lo que se ignora: una extensión, la animación y los 14 materiales.
- **10A.9:** el archivo guarda `"model": "dancefloor.glb"` en sus 103 partes, relativo, con 117 objetos.
- **10A.3:** Ctrl+Z deja la escena con 1 objeto; Ctrl+Y devuelve los 117, y el archivo queda idéntico al primero. El menú dice
  "Deshacer importar el modelo".
- **10A.4:** mover con el asa roja y rotar y escalar con el Inspector cambian solo el objeto de arriba; las 116 transformaciones de debajo
  quedan iguales, y en la captura se mueve todo el modelo.
- **10A.5:** un clic en el suelo de la pista elige una de sus partes ("Plane.296 3").
- **10A.2:** con F y el botón derecho la cámara gira alrededor del modelo: se ve de pie y sin reflejar.
- **10A.6:** un `.gltf` con su `.bin` al lado (una llanta) se importa en 0,1 s.
- **10A.8:** un FBX y un OBJ reales, el `.mtl` del OBJ y una imagen PNG renombrada a `.glb`: cada uno abre una ventana que dice qué es, y la
  escena guardada antes y después es idéntica.
- **10A.10:** con el modelo renombrado, Ctrl+O abre la escena, avisa una vez y sus objetos se ven como cubos con el tablero magenta; al
  guardar se conservan las 103 referencias.
- **10A.11:** una ciudad de 343 402 triángulos se importa en 0,15 s (Release) y el editor sigue a 100 FPS (el límite del monitor); otra de
  1 118 514 triángulos y 1 931 objetos, en 0,34 s (Release; 0,93 s en Debug), y el editor queda a 78 FPS (13 ms por fotograma).
- **Al cerrar:** código 0 y todos los recursos de GPU liberados (6 666 de 6 666).

Fallos encontrados al prepararla, y corregidos antes de repetirla: un OBJ real que empieza con comentarios ("# File generated by…") y una
imagen renombrada se explicaban como "JSON mal formado"; y deshacer una importación se llamaba "crear". Sigue pendiente 10A.12, que solo
puede juzgar una persona.

## Fase 10B: lector de JPEG y materiales de los modelos

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`. Hace falta alguna foto `.jpg` (por ejemplo, una de las de
fondo de pantalla de `C:\Windows\Web`, que solo se lee) y modelos glTF con imágenes (los del equipo sirven; mejor una copia en una
carpeta temporal).

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 10B.1 | Con el cubo seleccionado, **Elegir...** una foto `.jpg` como textura | El diálogo muestra los `.jpg`; la foto se ve en el cubo, derecha y con los colores del visor de Windows | 🖱️ Con ratón real |
| 10B.2 | Elegir un JPEG progresivo (por ejemplo, uno guardado "para web") | Se ve igual que uno normal | 🖱️ Con ratón real |
| 10B.3 | Elegir un JPEG renombrado a `.png` | Se lee: lo que cuenta es el contenido, no el nombre | 🖱️ Con ratón real |
| 10B.4 | Elegir un GIF o un JPEG en CMYK | Una ventana dice qué es y que no se lee; el material no cambia | 🖱️ Con ratón real |
| 10B.5 | **Archivo → Importar modelo...** y elegir un modelo con imágenes (por ejemplo, la llanta, un `.gltf` con su imagen al lado) | Se ve con su imagen, no en blanco; la ventana de avisos dice qué mapas se ignoran | 🖱️ Con ratón real |
| 10B.6 | Seleccionar una parte de ese modelo y mirar el Inspector | "Textura: la N del modelo ...", con la vista previa; al pasar el ratón, la ruta del modelo | 🖱️ Con ratón real |
| 10B.7 | Importar un modelo de estilo *pixel art* con recorte (por ejemplo, Teto o Steve, del equipo) | Los píxeles se ven nítidos, sin suavizar, y lo transparente de su imagen no se dibuja | 🖱️ Con ratón real |
| 10B.8 | Mirar por detrás una parte de doble cara (una hoja, un cartel, la ropa de un personaje) y hacer clic en ella | Se ve iluminada y se elige | 🖱️ Con ratón real |
| 10B.9 | Quitar **Doble cara** en el Inspector; después, Ctrl+Z | Por detrás deja de verse y de poder elegirse; Ctrl+Z la devuelve | 🖱️ Con ratón real |
| 10B.10 | Poner un color claro en **Emisión**, con la escena sin luces; después, Ctrl+Z | El objeto se ve claro por todos lados, también donde no le llega luz; Ctrl+Z lo deja como estaba, de una vez | 🖱️ Con ratón real |
| 10B.11 | **Elegir...** una imagen de archivo en una parte con la textura del modelo; después **Quitar**, y Ctrl+Z dos veces | La de archivo sustituye a la del modelo; Quitar deja la parte sin imagen; deshacer vuelve a la de archivo y después a la del modelo | 🖱️ Con ratón real |
| 10B.12 | Guardar la escena y abrirla otra vez | Se ve igual; el archivo dice `"version": 5` y lleva `"modelTexture"` | 🖱️ Con ratón real |
| 10B.13 | Importar un modelo con imágenes de 4096 × 4096 (por ejemplo, el semáforo) | Se ve con sus imágenes; la primera vez tarda un momento en verse (hasta 1 o 2 s) | 🖱️ Con ratón real |
| 10B.14 | Usar un rato los modelos con sus materiales | Resulta cómodo y se entiende qué hace cada control | ⬜ Pendiente de una persona |

### Comprobaciones automáticas ya verificadas

- Pruebas del lector con un codificador escrito para las pruebas: las versiones progresivas, con reinicios o por pasadas separadas de una
  imagen dan exactamente los mismos píxeles que la secuencial; la IDCT no se aleja más de un nivel de la exacta; cada motivo de rechazo
  con su mensaje; cortes, bits cambiados y daños al azar.
- Comparado con el decodificador de Windows en los 24 JPEG de los modelos del equipo y 2822 de las carpetas de programas y de Windows:
  nunca más de 4 niveles por canal de diferencia (media 0,038).
- Materiales: la prueba de humo importa un modelo con un cartel (imagen PNG pixelada, recorte, emisión y doble cara) y una rampa con
  una imagen JPEG; mira el cartel por detrás y compara su color con el calculado en un píxel de la imagen, junto al borde con otro,
  donde la imagen se repite a lo ancho y donde se queda en su borde a lo alto; comprueba que su parte transparente no se dibuja y que
  un clic por detrás lo elige. Código 0.
- Los 16 modelos glTF del equipo que se leen: sus 133 texturas usadas se descomprimen sin fallos (9 se reducen a 2048), y el editor
  abrió una escena de cada uno con `--scene`, sin tocar el ratón ni el teclado: todos se ven con sus imágenes y colores, y se cerró con
  el código 0.

### Con el ratón y el teclado reales (2026-11-29)

Con permiso expreso del usuario ("Sí, usa mi mouse"). Un guion movió el ratón real y pulsó las teclas, en Debug y en Release, con
copias de las imágenes y los modelos en una carpeta temporal: un fondo de pantalla de Windows, un JPEG progresivo y uno en CMYK de las
carpetas de programas, la llanta, Teto y el semáforo del equipo, y un cartel glTF escrito para la sesión (un cuadrado de doble cara,
con recorte y una imagen pixelada de 2 × 2, como el de la prueba de humo). Cada comprobación lee el registro del editor y el archivo de
escena guardado; las capturas muestran lo demás. 14 de 14 en Debug y 14 de 14 en Release:

- **10B.1 a 10B.3:** la foto `.jpg` (1920 × 1200), el JPEG progresivo (1599 × 1071) y el JPEG renombrado a `.png` se ven en el cubo.
- **10B.4:** el JPEG en CMYK abre una ventana que lo explica, y la escena guardada antes y después es idéntica.
- **10B.8:** el cartel, visto por detrás desde la cámara inicial, se ve (rojo y azul, nítidos, con su mitad transparente recortada) y un
  clic lo elige.
- **10B.9:** sin **Doble cara**, por detrás deja de verse y un clic ya no lo elige; Ctrl+Z la devuelve y vuelve a elegirse.
- **10B.10:** subir la **Emisión** (R: 200) aclara el cartel; el archivo guarda `"emission": [0.784, 0, 0]`, y un Ctrl+Z deja el archivo
  idéntico al de antes.
- **10B.5 y 10B.6:** la llanta (un `.gltf` con su imagen aparte) se ve con su imagen y una ventana dice qué mapas se ignoran; el Inspector
  de su parte dice "Textura: la 1 del modelo old_tyre_4k.gltf", con la ruta entera al pasar el ratón, y el archivo guarda
  `"modelTexture": 1`.
- **10B.11:** elegir una imagen de archivo sustituye a la del modelo, Quitar deja la parte sin imagen, y dos Ctrl+Z vuelven a la de
  archivo y después a la del modelo (comprobado en el archivo en cada paso).
- **10B.7:** Teto se ve nítido, con lo transparente de su imagen recortado (44 partes con recorte en el archivo).
- **10B.13:** el semáforo (imagen de 4096 × 4096) se ve con sus luces; la ventana deja de responder mientras la descomprime: 0,61 s en
  Release y 3,96 s en Debug (con Teto, sin imágenes grandes, nada).
- **10B.12:** la escena guardada (versión 5, 111 objetos, 45 `"modelTexture"`) se abre sin avisos, se ve igual, y guardarla otra vez da
  el mismo archivo.
- **Al cerrar:** código 0 y todos los recursos de GPU liberados (185 de 185, y 182 de 182 al abrir la escena guardada).

Dos fallos de la primera vuelta en Debug fueron del guion, no del editor: buscaba los objetos por nombre sin distinguir mayúsculas
(encontraba "cartel", el objeto de arriba, en vez de "Cartel", la parte), y mandaba Intro y F mientras el editor descomprimía la imagen
del semáforo, así que las dos teclas llegaban juntas con la ventana de avisos todavía abierta. Las capturas mostraban que el editor había
hecho lo correcto. Se corrigió el guion y se repitió todo. Sigue pendiente 10B.14, que solo puede juzgar una persona.

## Fase 11A: sombras

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`.

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 11A.1 | En una escena nueva (sin luces), crear un plano, escalarlo a 8 × 1 × 8 y crear un cubo encima | El cubo da sombra sobre el plano, con el borde un poco suave, sin rayas en las caras iluminadas | 🖱️ Con ratón real |
| 11A.2 | **Crear → Luz direccional** y girarla con E | La casilla **Sombras** viene marcada; al girar la luz, la sombra se mueve con ella | 🖱️ Con ratón real |
| 11A.3 | Desmarcar **Sombras**; después, Ctrl+Z | La sombra desaparece; Ctrl+Z la devuelve, de una vez | 🖱️ Con ratón real |
| 11A.4 | Crear una segunda luz direccional y mirar su Inspector | Dice que ya da sombra otra luz direccional | 🖱️ Con ratón real |
| 11A.5 | Crear una luz puntual y mirar su Inspector | Dice que las luces puntuales todavía no dan sombra | 🖱️ Con ratón real |
| 11A.6 | Importar un modelo con recorte (por ejemplo, Teto) sobre el plano | Su sombra también sale recortada | 🖱️ Con ratón real |
| 11A.7 | Mover el cubo con el asa | La sombra lo sigue sin retraso | 🖱️ Con ratón real |
| 11A.8 | Guardar la escena y abrirla otra vez | La luz conserva Sombras; el archivo dice `"version": 6` y lleva `"shadows": true` | 🖱️ Con ratón real |
| 11A.9 | Abrir una escena guardada en la 10B que tenga luces | Se ve como antes: sus luces no dan sombra hasta marcar la casilla | 🖱️ Con ratón real |
| 11A.10 | Importar la ciudad grande (1,1 millones de triángulos) | Se ve con sombras y el editor sigue respondiendo (FPS en Estadísticas) | 🖱️ Con ratón real |
| 11A.11 | Usar un rato las sombras | Se ven bien y resulta cómodo | ⬜ Pendiente de una persona |

### Comprobaciones automáticas ya verificadas

- La prueba de humo calcula en C# la sombra de cada punto que comprueba (ninguno cae junto a un borde) y la sombra del cartel sobre el
  cubo: su parte opaca da sombra y su franja recortada deja pasar la luz. Código 0.
- Los 16 modelos del equipo se abren con sombras (la luz por defecto) con el código 0. La ciudad grande con una luz con sombra va a
  53 FPS (18,8 ms) y sin sombra a 79 FPS (12,7 ms), en Release.

### Con el ratón y el teclado reales (2026-11-29)

Con permiso expreso del usuario ("usa mi mouse bb"). Primero se exploró paso a paso, con capturas, dónde quedaba cada control nuevo;
después un guion movió el ratón real y pulsó las teclas, en Debug y en Release. Usó copias en una carpeta temporal de Teto y de la
ciudad grande del equipo, y el cartel glTF de la 10B. Cada comprobación lee el registro del editor y el archivo de escena guardado, y
mide las capturas: compara píxeles entre dos capturas, cuenta los grises de sombra sobre el suelo, el texto bajo una casilla y la marca
de una casilla. Antes de cada captura el cursor se aparta a un hueco del Inspector, para que no haya ayudas flotantes ni anillos
resaltados. 10 de 10 en Debug y 10 de 10 en Release, con los mismos números:

- **11A.1:** el plano queda en (0, 0, 0) con escala (8, 1, 8), bajo el cubo de la escena de partida. Con la luz por defecto, la sombra
  se ve al girar la cámara 100°, porque esa luz viene casi desde la vista inicial. Un punto de la sombra tiene 112 de brillo y uno al
  sol, 255. Sin rayas: al quitar la sombra (11A.3) no cambia ningún píxel lejos de ella ni en la cara iluminada del cubo.
- **11A.2:** la luz direccional nueva trae la casilla **Sombras** marcada y el archivo guarda `"shadows": true`. Al girarla con el anillo
  rojo (E), la sombra se acorta: de 21 417 a 16 142 píxeles de gris sobre el suelo.
- **11A.3:** desmarcar Sombras cambia 1691 píxeles, todos en la sombra, entre (596, 396) y (707, 458). Un solo Ctrl+Z la devuelve: la
  captura queda idéntica a la de antes, sin deshacer el giro.
- **11A.4 y 11A.5:** la segunda direccional dice "Ya da sombra otra luz direccional: esta, no." y la puntual dice "Las luces puntuales
  todavía no dan sombra.", en lugar de la casilla.
- **11A.6:** con el recorte, el cartel solo da sombra con su mitad opaca: 34 789 píxeles de gris sobre el suelo, frente a 53 387 sin el
  recorte. Ctrl+Z vuelve a dejar la captura idéntica. Teto (43 partes con recorte) da sombra con su silueta, coletas incluidas.
- **11A.7:** a mitad del arrastre del asa, sin soltar, la sombra ya está pegada al cubo. El cubo termina en x = −1,38.
- **11A.8:** la escena guardada es la versión 6, y la luz lleva `"shadows": true`. Abierta otra vez con Archivo → Abrir, la casilla sigue
  marcada, y guardarla de nuevo da el mismo archivo. En un editor nuevo con `--scene`, la escena se ve igual, píxel a píxel, y sin
  avisos.
- **11A.9:** el editor de la 10B (commit `84b1d78`, compilado en una carpeta temporal sin descargar nada) guardó una escena con una luz
  direccional y otra puntual: versión 5, sin `"shadows"`. El editor actual la abre sin avisos y la dibuja idéntica, píxel a píxel, a la
  captura del editor 10B. Su luz no da sombra hasta marcar la casilla, que cambia 6111 píxeles del suelo. Guardada otra vez, pasa a la
  versión 6, con `"shadows": true` solo en la direccional.
- **11A.10:** la ciudad grande se importa en 1,1 s en Debug y 0,66 s en Release; la ventana deja de responder 1,35 s y 0,41 s, y
  después atiende la tecla F al momento. Va a 44 a 53 FPS en Release y a unos 50 en Debug, porque el límite lo pone la GPU. Hay un
  aviso de la ciudad, que ya salía en la 10B: una parte trae normales que no son números válidos. **Se ve con sombras, pero
  borrosas:** el mapa abarca toda la escena, 566 × 41 × 686 unidades, y cada píxel del mapa mide unas 0,33 unidades. La misma vista
  antes y después de importar la ciudad lo muestra: las sombras nítidas del cubo, el cartel y Teto pasan a ser manchas o desaparecen.
  Es la limitación de un solo mapa sin cascadas, ya prevista en D-105.
- **Al cerrar:** siempre código 0 y todos los recursos de GPU liberados (301 de 301, 5953 de 5953 y 27 de 27; el editor de la 10B,
  24 de 24).

Una observación que no es de la 11A: con tres luces, el cubo blanco y el plano blanco se saturan y casi se confunden, porque el
motor no controla la exposición. Sigue pendiente 11A.11, que solo puede juzgar una persona.

## Fase 11B: herramientas de depuración

Ejecutar desde el terminal integrado: `dotnet run --project src/GVX.Editor`. Para 11B.7 sirve un modelo con muchas imágenes (por ejemplo,
la cocina del equipo; mejor una copia en una carpeta temporal).

| # | Prueba | Resultado esperado | Estado |
|---|---|---|---|
| 11B.1 | **Ver → Modo → Alambre** | Los objetos se ven solo con sus aristas, en gris claro; la escena dice "Modo: Alambre" junto a la herramienta | ⬜ Pendiente |
| 11B.2 | **Ver → Modo → Sombreado con alambre**, y después **Sombreado** | Los objetos iluminados, con las aristas en negro encima; con Sombreado, como siempre | ⬜ Pendiente |
| 11B.3 | **Ver → Modo → Sin luz** y **Normales** | Sin luz: solo el color y la textura, sin sombras ni brillos; Normales: las caras de colores (arriba verde, hacia +X rojo, hacia +Z azul) | ⬜ Pendiente |
| 11B.4 | Con un modo distinto de Sombreado, seleccionar y mover un objeto, guardar y abrir la escena | Todo funciona igual; el modo no se guarda en el archivo | ⬜ Pendiente |
| 11B.5 | **Ver → Mapa de sombras** con el plano y el cubo de la 11A; girar la luz con E | El mapa en gris, con la forma del cubo y el plano vistos desde la luz; cambia al girarla; dice la luz y el tamaño de un píxel | ⬜ Pendiente |
| 11B.6 | Desmarcar Sombras con el panel abierto | El panel dice que ninguna luz da sombra | ⬜ Pendiente |
| 11B.7 | Mirar **Estadísticas** con la escena inicial y después con un modelo grande | Memoria de GPU estimada (texturas, mallas, escena y sombras) y la tabla de pasadas, con llamadas, triángulos y tiempo de GPU que suben con el modelo | ⬜ Pendiente |
| 11B.8 | **Ver → Consola**; hacer cosas (crear, deshacer, importar un modelo con avisos); probar las casillas, **Copiar** y **Limpiar** | Aparecen las líneas del registro (avisos en naranja); las casillas filtran; Copiar las deja en el portapapeles; Limpiar las borra | ⬜ Pendiente |
| 11B.9 | Acoplar la Consola y el Mapa de sombras arrastrando su título | Se acoplan como los demás paneles | ⬜ Pendiente |
| 11B.10 | Usar un rato las herramientas | Se entienden y resultan cómodas | ⬜ Pendiente de una persona |

### Comprobaciones automáticas ya verificadas

- La prueba de humo dibuja la escena en los cinco modos y comprueba un punto de la cara del cubo inicial y su arista; compara 250 píxeles
  de la vista del mapa de sombras con la profundidad calculada en C#; comprueba las llamadas y los triángulos de cada pasada, los tiempos
  de GPU y la memoria, sumada aparte objeto a objeto; y abre, filtra y cierra la consola y el mapa. Código 0.
- Las 16 escenas de los modelos del equipo se abren y se cierran con el código 0; la memoria y lo dibujado quedan en el registro.
