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
