# GVX Motor

Motor gráfico 3D con editor visual propio, escrito en C# sobre .NET 10 y OpenGL 4.5 Core.
Es un proyecto personal y educativo que crece por fases pequeñas y verificadas.

> El nombre oficial es **GVX Motor**: se escribe GVX, sin Z.

## Estado

**Versión 0.5.1, Fase 5B completada. Primera demostración:** un editor con barra de menús y paneles acoplables (Dear
ImGui). El panel **Escena** muestra un cubo 3D sobre una cuadrícula, con una cámara orbital, y el panel **Estadísticas**
informa en directo. La guía para enseñarlo está en [docs/DEMO.md](docs/DEMO.md). Todavía no hay objetos editables: llegan en
la Fase 6. Consulta el plan completo en [docs/ROADMAP.md](docs/ROADMAP.md).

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

En el editor, **Esc** o el botón de cerrar terminan la aplicación. La consola muestra el registro:
versión de OpenGL, GPU y cualquier error que informe el driver.

### Controles de la cámara

| Acción | Control |
|---|---|
| Orbitar | Arrastrar con el **botón derecho** |
| Desplazar | Arrastrar con el **botón central**, o **Mayús + botón derecho** |
| Acercar o alejar | **Rueda** |
| Encuadrar de nuevo el cubo | Tecla **F** (conserva el ángulo de la vista) |

La cámara solo reacciona a lo que empieza sobre el panel **Escena**. Un arrastre que empieza ahí sigue moviendo la cámara
aunque el cursor salga del panel, y uno que empieza fuera nunca la mueve.

### Paneles

Arrastra una pestaña para sacar un panel, y suéltalo en una diana para acoplarlo. El divisor entre paneles cambia su
tamaño. La disposición no se guarda todavía: cada arranque empieza igual.

### Menús

| Menú | Opción |
|---|---|
| Archivo | Salir |
| Ver | Estadísticas (muestra u oculta el panel) |
| Ayuda | Acerca de |

### Pruebas automáticas de la ventana

```powershell
dotnet run --project src/GVX.Editor -- --smoke-test
dotnet run --project src/GVX.Editor -- --exit-after-frames 120
```

`--smoke-test` dibuja 30 fotogramas y comprueba la imagen en dos pasos. En la escena: el píxel central debe ser una cara
del cubo, los ejes deben verse donde la cámara dice, el tramo de eje que queda debajo del cubo no debe verse, y una esquina y
una celda vacía deben tener el color de fondo. En la ventana: la barra de menús con sus letras, los paneles acoplados
y el panel Escena mostrando esa misma imagen, sin moverla ni invertirla. `--exit-after-frames N` dibuja N fotogramas y
se cierra sola. El código de salida indica el resultado:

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
