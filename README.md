# GVX Motor

Motor gráfico 3D con editor visual propio, escrito en C# sobre .NET 10 y OpenGL 4.5 Core.
Es un proyecto personal y educativo que crece por fases pequeñas y verificadas.

> El nombre oficial es **GVX Motor**: se escribe GVX, sin Z.

## Estado

**Versión 0.3.1, Fase 3B completada:** la ventana muestra un cubo 3D con un color por cara que gira
despacio, con cámara en perspectiva, búfer de profundidad y descarte de caras traseras. La cuadrícula y la
cámara orbital llegan en la Fase 4. Consulta el plan completo en [docs/ROADMAP.md](docs/ROADMAP.md).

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

### Pruebas automáticas de la ventana

```powershell
dotnet run --project src/GVX.Editor -- --smoke-test
dotnet run --project src/GVX.Editor -- --exit-after-frames 120
```

`--smoke-test` dibuja 30 fotogramas y comprueba la imagen: el píxel central debe mostrar la escena y la
esquina, el color de fondo. `--exit-after-frames N` dibuja N fotogramas y se cierra sola. El código de
salida indica el resultado:

| Código | Significado |
|---|---|
| 0 | Todo correcto |
| 1 | No se pudo crear la ventana, la GPU no ofrece OpenGL 4.5 o un shader no compiló |
| 2 | Problemas de OpenGL: errores del driver (solo se detectan en Debug) o recursos de GPU sin liberar |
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
- [docs/CONCEPTS.md](docs/CONCEPTS.md): conceptos de gráficos explicados (shaders, VBO/VAO, interpolación…).
- [docs/informes/GVX-Motor-Fase-3A.docx](docs/informes/GVX-Motor-Fase-3A.docx): informe de desarrollo en Word
  (un único documento; cada fase se añade como una parte nueva, desde la 3A).
- [docs/ROADMAP.md](docs/ROADMAP.md): fases del proyecto y criterios para darlas por terminadas.
- [docs/DECISIONS.md](docs/DECISIONS.md): registro de decisiones técnicas y sus motivos.
- [docs/MANUAL_TESTS.md](docs/MANUAL_TESTS.md): pruebas que se verifican a mano.
