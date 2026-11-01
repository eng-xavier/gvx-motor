# GVX Motor

Motor gráfico 3D con editor visual propio, escrito en C# sobre .NET 10 y OpenGL 4.5 Core.
Es un proyecto personal y educativo que crece por fases pequeñas y verificadas.

> El nombre oficial es **GVX Motor**: se escribe GVX, sin Z.

## Estado

**Versión 0.7.0, Fase 7 completada.** Un editor con barra de menús y paneles acoplables (Dear ImGui). Se crean cubos, planos
y esferas, se eligen con un clic en la **Escena** o en la **Jerarquía** y se agrupan con padres e hijos. Se mueven, rotan y escalan
arrastrando asas en la propia escena o con el **Inspector**, y todo se puede deshacer. Lo seleccionado se rodea con una caja blanca,
sobre una cuadrícula y con una cámara orbital. La guía para enseñarlo está en
[docs/DEMO.md](docs/DEMO.md). Todavía no se guarda nada: llega en la Fase 8. Consulta el plan completo en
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

En el editor, **Esc** (si no se está escribiendo en un campo) o el botón de cerrar terminan la aplicación. La consola
muestra el registro: versión de OpenGL, GPU, cómo queda la escena al cerrar y cualquier error que informe el driver.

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

### Paneles

Arrastra una pestaña para sacar un panel, y suéltalo en una diana para acoplarlo. El divisor entre paneles cambia su
tamaño. La disposición no se guarda todavía: cada arranque empieza igual.

### Menús

| Menú | Opción |
|---|---|
| Archivo | Salir |
| Editar | Deshacer, Rehacer, Eliminar |
| Crear | Cubo, Plano, Esfera, Objeto vacío |
| Ver | Jerarquía, Inspector y Estadísticas (muestran u ocultan cada panel) |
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
cambio y mueve un objeto con el manipulador: si algo fallara, los píxeles no coincidirían. `--exit-after-frames N` dibuja N fotogramas y se cierra sola. El
código de salida indica el resultado:

| Código | Significado |
|---|---|
| 0 | Todo correcto |
| 1 | No se pudo crear la ventana, la GPU no ofrece OpenGL 4.5, un shader no compiló o no se pudo iniciar la interfaz |
| 2 | Problemas de OpenGL: errores del driver (solo se detectan en Debug), recursos de GPU sin liberar o un framebuffer que dejó de ser válido |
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
