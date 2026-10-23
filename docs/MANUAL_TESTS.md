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
