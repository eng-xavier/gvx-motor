using GVX.Editor;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Rendering.OpenGL;
using OpenTK.Windowing.GraphicsLibraryFramework;

// Punto de entrada del editor de GVX Motor.
// Orden de arranque: leer argumentos -> crear la ventana (oculta) -> comprobar OpenGL ->
// mostrar la ventana -> bucle principal -> informar del resultado con un código de salida.

if (!EditorOptions.TryParse(args, out EditorOptions? options, out string? error))
{
    Log.Error(error);
    Console.Error.WriteLine(EditorOptions.Usage);
    return ExitCodes.InvalidArguments;
}

Log.Info($"Iniciando {EngineInfo.Name} {EngineInfo.Version}");

EditorWindow window;
try
{
    window = new EditorWindow(options);
}
catch (GLFWException ex)
{
    // GLFW no pudo crear un contexto OpenGL 4.5 Core: la GPU o su driver no lo ofrecen.
    Log.Error($"No se pudo crear la ventana con OpenGL {GLVersion.Required} Core: {ex.Message}");
    Log.Error("Comprueba que la GPU sea compatible y que su driver esté actualizado.");
    return ExitCodes.StartupFailed;
}

bool? smokeTestPassed;
bool openGLProblems;
using (window)
{
    if (!window.TryInitializeGraphics())
    {
        return ExitCodes.StartupFailed;
    }

    window.IsVisible = true;
    window.Run();
    smokeTestPassed = window.SmokeTestPassed;
    openGLProblems = window.RenderingFailed;
}

Log.Info($"Recursos de GPU: {GLResources.Created} creados, {GLResources.Released} liberados.");
if (GLResources.Alive != 0)
{
    Log.Error($"Quedaron {GLResources.Alive} recurso(s) de GPU sin liberar.");
    openGLProblems = true;
}

if (GLDebug.ErrorCount > 0)
{
    Log.Error($"OpenGL informó {GLDebug.ErrorCount} error(es) durante la ejecución; revisa los mensajes anteriores.");
    openGLProblems = true;
}

if (openGLProblems)
{
    return ExitCodes.OpenGLErrors;
}

if (options.SmokeTest)
{
    if (smokeTestPassed != true)
    {
        Log.Error(smokeTestPassed is null
            ? "Prueba de humo fallida: la ventana se cerró antes de llegar al último fotograma."
            : "Prueba de humo fallida: la imagen dibujada no es la esperada.");
        return ExitCodes.SmokeTestFailed;
    }

    Log.Info("Prueba de humo superada.");
}

Log.Info($"{EngineInfo.Name} se cerró correctamente.");
return ExitCodes.Success;
