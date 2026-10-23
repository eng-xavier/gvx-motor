# Arquitectura de GVX Motor

## Módulos

| Proyecto | Tipo | Responsabilidad |
|---|---|---|
| `GVX.Engine` | Biblioteca | Escenas, objetos y componentes, transformaciones, ciclo de actualización, estado de la escena, matemáticas de cámara y datos de malla en memoria. |
| `GVX.Rendering` | Biblioteca | Contexto y llamadas OpenGL, shaders, buffers, mallas en GPU, materiales e iluminación. |
| `GVX.Assets` | Biblioteca | Archivos: serialización de escenas, importación de modelos y texturas, identificación de recursos. |
| `GVX.Editor` | Ejecutable | Ventana, interfaz del editor (paneles, jerarquía, inspector), herramientas de transformación y unión de los demás módulos. |
| `GVX.Tests` | Pruebas | Pruebas automatizadas de Engine, Assets y de la parte de Rendering que no necesita GPU. |

## Dependencias

```
GVX.Editor ──► GVX.Rendering ──► GVX.Engine
    │                                ▲
    ├────────► GVX.Assets ───────────┤
    └────────────────────────────────┘

GVX.Tests ──► GVX.Engine, GVX.Assets, GVX.Rendering
```

### Reglas

1. **GVX.Engine no depende de nada**: ni de otros proyectos ni de bibliotecas externas (OpenGL, ImGui, archivos).
   Así se puede probar a fondo sin abrir ventanas.
2. **Solo GVX.Rendering habla con la GPU.** Lee la escena del Engine; el Engine nunca conoce a Rendering.
3. **GVX.Assets no depende de Rendering.** Produce datos en memoria y Rendering los sube a la GPU.
4. **Solo GVX.Editor usa ImGui y la ventana.** Un futuro reproductor de juegos exportados no cargará la interfaz del editor.
5. **Sin ciclos.** El compilador lo garantiza: un proyecto no puede referenciar a otro que ya lo referencia.

## Decisiones de diseño

- **Matemáticas con `System.Numerics`**: incluido en .NET, con aceleración SIMD. Engine no depende de OpenTK
  e ImGui.NET usa los mismos tipos (`Vector2`, `Vector4`).
- **Modelo GameObject + Component**, al estilo de Unity: sencillo y orientado a objetos. Un ECS orientado a datos
  no se justifica hasta que haya un problema de rendimiento medido.
- **Shaders del motor embebidos en la DLL de Rendering**, para que nunca falle la carga por la carpeta de trabajo.
- **Todas las llamadas OpenGL en el hilo principal.** El contexto OpenGL pertenece al hilo que lo creó; la carga
  en segundo plano preparará datos y la subida a la GPU ocurrirá en el hilo principal.
- **Sin abstracciones anticipadas**: cada interfaz o capa nueva se añade cuando un caso real la necesita.

## Configuración común

| Archivo | Función |
|---|---|
| `global.json` | Exige el SDK 10.0.402 y activa Microsoft Testing Platform para `dotnet test`. |
| `Directory.Build.props` | `net10.0`, nullable, usings implícitos y advertencias tratadas como errores en todos los proyectos. |
| `Directory.Packages.props` | Versiones de NuGet centralizadas: los `.csproj` no declaran versiones. |
| `.editorconfig` | Estilo de código y codificación UTF-8. |
| `.gitattributes` | Finales de línea normalizados y archivos binarios marcados. |

## Estructura prevista dentro de cada módulo

Las carpetas se crean cuando reciben su primer archivo:

```
GVX.Engine/     Scene/  Geometry/  Core/
GVX.Rendering/  OpenGL/  Shaders/
GVX.Editor/     ImGuiBackend/  Camera/  Panels/
GVX.Tests/      Engine/  Rendering/  Assets/
```
