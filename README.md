# GVX Motor

Motor gráfico 3D con editor visual propio, escrito en C# sobre .NET 10 y OpenGL 4.5 Core.
Es un proyecto personal y educativo que crece por fases pequeñas y verificadas.

> El nombre oficial es **GVX Motor**: se escribe GVX, sin Z.

## Estado

**Versión 0.11.1, Fase 11B completada.** Un editor con barra de menús y paneles acoplables (Dear ImGui). Se crean cubos, planos,
esferas y luces, se importan modelos glTF (`.gltf` y `.glb`, con un lector propio) con sus materiales e imágenes, se eligen con un clic en la **Escena** o en la **Jerarquía** y se agrupan con padres e hijos. Se mueven, rotan y escalan
arrastrando asas en la propia escena o con el **Inspector**, y todo se puede deshacer. Lo seleccionado se rodea con una caja naranja,
sobre una cuadrícula y con una cámara orbital. Los objetos se iluminan (Blinn-Phong, con luces direccionales y puntuales) y dan sombra, y cada uno
tiene su material, con color, brillo, luz propia (emisión), doble cara, recorte por opacidad y una textura: una imagen PNG o JPEG,
leída por lectores propios, o la de un modelo. Las escenas se guardan y se abren como archivos `.gvxscene`, y el editor pregunta antes
de perder cambios. Para entender lo que dibuja hay modos de vista (alambre, sin luz, normales), el mapa de sombras en un panel, la memoria y el tiempo de GPU de cada pasada, y una consola con el registro. La guía para enseñarlo está en [docs/DEMO.md](docs/DEMO.md). Consulta el plan completo en
[docs/ROADMAP.md](docs/ROADMAP.md).

## Requisitos

| Requisito | Detalle |
|---|---|
| Sistema | Windows 10/11 de 64 bits |
| SDK | .NET SDK 10.0.402 **privado** en `C:\Users\PC\sdks\dotnet10` (ver [D-001](docs/DECISIONS.md)) |
| Editor de código | VS Code con la extensión C# |
| GPU | Compatible con OpenGL 4.5; el editor lo comprobará al iniciar (desde la Fase 2) |

El SDK privado no está en el `PATH` del sistema a propósito. Fuera de este repositorio, el
equipo sigue usando su SDK habitual. Dentro del repositorio, `global.json` exige el SDK 10.0.402,
así que el SDK del sistema se niega a compilarlo con un mensaje claro.

## Abrir el proyecto

1. Cierra todas las ventanas de VS Code.
2. Ejecuta `tools\abrir-vscode.cmd` (doble clic o desde una consola).

El lanzador abre VS Code con el SDK privado. El terminal integrado también lo usa gracias a
`.vscode/settings.json`.

## Compilar, probar y ejecutar

Desde el terminal integrado de VS Code, en la raíz del repositorio:

```powershell
dotnet build
dotnet test --solution GVXMotor.slnx
dotnet run --project src/GVX.Editor
```

El editor se cierra con la X de la ventana, **Alt+F4** o **Archivo → Salir**; si hay cambios sin guardar, primero pregunta. **Esc** ya
no lo cierra: cancela lo que se esté haciendo. La consola muestra el registro: versión de OpenGL, GPU, cómo queda la escena al cerrar y
cualquier error que informe el driver.

Para arrancar con una escena guardada:

```powershell
dotnet run --project src/GVX.Editor -- --scene ruta\a\nivel.gvxscene
```

### Guardar y abrir

| Acción | Control |
|---|---|
| Escena nueva | **Ctrl+N** o **Archivo → Nuevo**: la misma que al arrancar, con un cubo |
| Abrir | **Ctrl+O** o **Archivo → Abrir...** |
| Guardar | **Ctrl+S** o **Archivo → Guardar**. La primera vez pregunta dónde |
| Guardar con otro nombre | **Ctrl+Mayús+S** o **Archivo → Guardar como...** |

El título de la ventana dice qué escena está abierta y lleva un `*` si tiene cambios sin guardar. Antes de abrir otra, empezar una
nueva o salir con cambios, el editor pregunta: **Guardar**, **No guardar** o **Cancelar** (Esc). Guardar nunca deja el archivo a medias:
se escribe uno temporal que sustituye al anterior solo cuando está completo. Un archivo roto o de otra versión no se abre a medias:
el editor explica qué falla y la escena actual no cambia. El formato está en [D-060](docs/DECISIONS.md).

La escena guarda la ruta de cada textura, no la imagen, y relativa a su propia carpeta: guarda las imágenes junto a la escena (o en
una subcarpeta) y podrás mover o copiar la carpeta entera. Si al abrir falta alguna imagen, la escena se abre igual y una ventana dice
cuál ([D-085](docs/DECISIONS.md)). Con los modelos importados pasa lo mismo: la escena guarda su ruta, relativa, y si falta, sus objetos se
ven como cubos con un tablero magenta ([D-093](docs/DECISIONS.md)). Sus imágenes no se copian: la escena guarda qué textura del
modelo usa cada parte, y al abrirla la vuelve a sacar del modelo ([D-102](docs/DECISIONS.md)).

### Controles de la cámara

| Acción | Control |
|---|---|
| Orbitar | Arrastrar con el **botón derecho** |
| Desplazar | Arrastrar con el **botón central**, o **Mayús + botón derecho** |
| Acercar o alejar | **Rueda** |
| Encuadrar lo seleccionado | Tecla **F** (conserva el ángulo de la vista; sin selección, vuelve al centro inicial) |

La cámara solo reacciona a lo que empieza sobre el panel **Escena**. Un arrastre que empieza ahí sigue moviendo la cámara
aunque el cursor salga del panel, y uno que empieza fuera nunca la mueve.

### Objetos

| Acción | Control |
|---|---|
| Crear | Menú **Crear**: cubo, plano o esfera, que aparece junto a lo que se está mirando, sin quedar dentro de otro objeto. También un objeto vacío, que no se ve y sirve para agrupar |
| Seleccionar | Clic en el objeto, en la **Escena**, o en su fila de la **Jerarquía**. Clic donde no hay nada para no seleccionar nada |
| Hacer que cuelgue de otro | Arrastrar su fila sobre la del padre. Sigue a su padre y no se mueve al cambiarlo. Soltarlo en la zona vacía de la lista le quita el padre |
| Abrir o cerrar una rama | La flecha de la fila |
| Cambiar el nombre | Campo **Nombre** del Inspector; se aplica con Intro o al hacer clic en otro sitio, y Esc lo cancela |
| Cambiar posición, rotación o escala | Arrastrar un asa en la **Escena** (ver abajo), arrastrar el número en el Inspector, o doble clic para escribirlo |
| Eliminar | Tecla **Supr**, o **Editar → Eliminar**. Se lleva todo lo que cuelga del objeto |
| Material | En el Inspector, **Color** (con su selector), **Brillo**, de mate a pulido, y **Emisión** (luz propia, que se ve igual a oscuras). Las casillas **Doble cara** (se ven las dos caras, como una hoja) y **Recortar lo transparente** (lo transparente de la imagen no se dibuja; con **Recorte**, desde qué opacidad) |
| Importar un modelo | **Archivo → Importar modelo...** y elegir un `.gltf` o un `.glb`. Aparece junto a lo que se mira, con sus partes como hijos de un objeto que lleva el nombre del archivo, y cada parte con su material y sus imágenes. Se deshace de una vez. Animaciones, esqueletos, mapas de relieve y transparencias (que se ven opacas) se ignoran, y una ventana lo dice |
| Textura | En el Inspector, **Elegir...** abre una imagen PNG o JPEG y **Quitar** la quita (también la de un modelo, que se ve como "la N del modelo"). Se ve una vista previa; si la imagen falta o está dañada, el objeto se ve con un tablero magenta y negro y el Inspector dice por qué |

Con padre, la posición, la rotación y la escala son relativas a él: el Inspector dice de quién es hijo y dónde queda en el mundo.

### Manipuladores y deshacer

| Acción | Control |
|---|---|
| Mover | Tecla **W**: arrastrar una de las tres asas, en los ejes del mundo |
| Rotar | Tecla **E**: arrastrar uno de los tres anillos, alrededor de los ejes del mundo |
| Escalar | Tecla **R**: arrastrar una de las tres asas, en los ejes del objeto |
| Cancelar un arrastre | **Esc** sin soltar el botón |
| Deshacer | **Ctrl+Z**, o **Editar → Deshacer** |
| Rehacer | **Ctrl+Y** o **Ctrl+Mayús+Z**, o **Editar → Rehacer** |

Se deshacen crear, eliminar, cambiar nombres, valores y padres, hasta 200 pasos. Un arrastre entero es un solo paso. Seleccionar no se deshace.

### Luces

| Acción | Control |
|---|---|
| Crear | **Crear → Luz direccional** (como el sol) o **Crear → Luz puntual** (como una bombilla). Aparecen encima de lo que se mira |
| Elegir | Clic en su icono de la **Escena** (un círculo de su color; las direccionales, con una flecha) o en su fila de la **Jerarquía** |
| Orientar o mover | Con los manipuladores: una direccional ilumina hacia donde apunta su flecha (gírala con **E**); una puntual, desde donde esté |
| Ajustar | En el Inspector: **Tipo**, **Color**, **Intensidad** y, en las puntuales, **Alcance** |
| Sombras | Casilla **Sombras** de una luz direccional (las nuevas la traen marcada). Da sombra la primera que la tenga; las puntuales todavía no dan sombra |
| Luz ambiente | En el Inspector, sin nada seleccionado |

Se usan hasta 4 luces, las primeras de la jerarquía. Una escena sin luces usa una luz por defecto, para que nada se vea negro, que también da sombra. Los cambios de
material, de luz y de luz ambiente se deshacen con **Ctrl+Z**, una edición entera de una vez.

### Herramientas de depuración

| Acción | Control |
|---|---|
| Cambiar cómo se ve la escena | **Ver → Modo**: Sombreado (como siempre), Alambre (solo las aristas), Sombreado con alambre, Sin luz (solo el color y la textura) y Normales (cada dirección de un color). No cambia la escena ni se guarda |
| Ver lo que ve la luz que da sombra | **Ver → Mapa de sombras**: el mapa en gris (oscuro, cerca de la luz), qué luz es y cuánto mide cada píxel del mapa en la escena |
| Ver el registro | **Ver → Consola**: las últimas 1000 líneas, con casillas por gravedad, **Copiar** y **Limpiar** |
| Medir | **Estadísticas**: además de los FPS, la memoria de la GPU (estimada) y, por pasada (sombras, escena e interfaz), las llamadas de dibujo, los triángulos y el tiempo de GPU |

Consola y Mapa de sombras empiezan ocultos y se abren flotando; se acoplan como los demás.

### Paneles

Arrastra una pestaña para sacar un panel, y suéltalo en una diana para acoplarlo. El divisor entre paneles cambia su
tamaño. La disposición no se guarda todavía: cada arranque empieza igual.

### Menús

| Menú | Opción |
|---|---|
| Archivo | Nuevo, Abrir, Importar modelo, Guardar, Guardar como, Salir |
| Editar | Deshacer, Rehacer, Eliminar |
| Crear | Cubo, Plano, Esfera, Objeto vacío, Luz direccional, Luz puntual |
| Ver | Jerarquía, Inspector, Estadísticas, Consola y Mapa de sombras (muestran u ocultan cada panel); Modo (cómo se dibuja la escena) |
| Herramientas | Mover, Rotar, Escalar |
| Ayuda | Acerca de |

### Pruebas automáticas de la ventana

```powershell
dotnet run --project src/GVX.Editor -- --smoke-test
dotnet run --project src/GVX.Editor -- --exit-after-frames 120
```

`--smoke-test` crea unos objetos de prueba, dibuja 30 fotogramas y comprueba la imagen en dos pasos. En la escena: el píxel
central debe ser una cara del cubo, los objetos creados deben verse con su transformación y la de su padre, el resaltado debe rodear
solo a lo seleccionado, un clic debe elegir lo que se ve en cada punto, los ejes deben verse donde la cámara dice, el tramo de eje
que queda debajo del cubo no debe verse, y una esquina y una celda vacía deben tener el color de fondo. En
la ventana: la barra de menús con sus letras, los paneles acoplados, la selección en la jerarquía y el inspector, las asas del
manipulador con su color y el panel Escena mostrando esa misma imagen, sin moverla ni invertirla. Por el camino deshace y rehace cada
cambio, mueve un objeto con el manipulador, añade luces, materiales, texturas y un modelo glTF (creados en memoria) y pasa la escena entera por el formato de archivo, en memoria: todo lo
demás se comprueba sobre la copia leída. Cada color iluminado se compara con el que calcula aparte, en C#, el mismo modelo de luz, con el color que la textura tiene en ese punto. También dibuja la escena en cada modo de vista, compara la vista del mapa de sombras con rayos calculados en C#, y comprueba las estadísticas, la memoria de GPU y los paneles Consola y Mapa de sombras. Si algo fallara, los píxeles o las cifras no coincidirían. `--exit-after-frames N` dibuja N fotogramas y se cierra sola. Las
pruebas automáticas se cierran sin preguntar por los cambios. El código de salida indica el resultado:

| Código | Significado |
|---|---|
| 0 | Todo correcto |
| 1 | No se pudo crear la ventana, la GPU no ofrece OpenGL 4.5, un shader no compiló, no se pudo iniciar la interfaz o no se pudo abrir la escena de `--scene` |
| 2 | Problemas de OpenGL: errores del driver (solo se detectan en Debug), recursos de GPU sin liberar, memoria de GPU anotada que no vuelve a cero o un framebuffer que dejó de ser válido |
| 3 | Argumentos de la línea de comandos no válidos |
| 4 | La prueba de humo no encontró la imagen esperada |

## Estructura

```
GVXMotor/
├── src/
│   ├── GVX.Engine/      núcleo: escena, objetos, componentes, transformaciones
│   ├── GVX.Rendering/   OpenGL: shaders, buffers, cámara, dibujado
│   ├── GVX.Assets/      archivos: escenas, texturas, modelos
│   └── GVX.Editor/      ejecutable: ventana e interfaz del editor
├── tests/GVX.Tests/     pruebas automatizadas (xUnit v3)
├── tools/               utilidades de desarrollo (lanzador de VS Code)
└── docs/                arquitectura, plan, decisiones y pruebas manuales
```

## Documentación

- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md): módulos, dependencias y reglas de diseño.
- [docs/DEMO.md](docs/DEMO.md): guía de la primera demostración, paso a paso.
- [docs/CONCEPTS.md](docs/CONCEPTS.md): conceptos de gráficos explicados (shaders, VBO/VAO, interpolación…).
- [docs/informes/GVX-Motor-Fase-3A.docx](docs/informes/GVX-Motor-Fase-3A.docx): informe de desarrollo en Word
  (un único documento; cada fase se añade como una parte nueva, desde la 3A).
- [docs/ROADMAP.md](docs/ROADMAP.md): fases del proyecto y criterios para darlas por terminadas.
- [docs/DECISIONS.md](docs/DECISIONS.md): registro de decisiones técnicas y sus motivos.
- [docs/MANUAL_TESTS.md](docs/MANUAL_TESTS.md): pruebas que se verifican a mano.
