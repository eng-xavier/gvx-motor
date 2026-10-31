using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;

namespace GVX.Editor.ImGuiBackend;

/// <summary>Los paneles de la disposición inicial y la parte que ocupa cada uno, de 0 a 1.</summary>
/// <param name="Left">Título del panel de la izquierda.</param>
/// <param name="Center">Título del panel del centro.</param>
/// <param name="TopRight">Título del panel de arriba a la derecha.</param>
/// <param name="BottomRight">Título del panel de abajo a la derecha.</param>
/// <param name="LeftWidthShare">Parte del ancho total que ocupa el panel de la izquierda.</param>
/// <param name="RightWidthShare">Parte del ancho total que ocupa la columna de la derecha.</param>
/// <param name="BottomRightHeightShare">Parte de la altura de esa columna que ocupa su panel de abajo.</param>
internal readonly record struct DockLayout(
    string Left,
    string Center,
    string TopRight,
    string BottomRight,
    float LeftWidthShare,
    float RightWidthShare,
    float BottomRightHeightShare);

/// <summary>
/// Crea por código una disposición de paneles acoplados. ImGui.NET no ofrece estas funciones, aunque sí están en
/// la biblioteca nativa cimgui, así que se declaran aquí.
/// </summary>
internal static class DockBuilder
{
    private const string NativeLibrary = "cimgui";

    // ImGuiDockNodeFlags_DockSpace: es un valor interno de ImGui y por eso no está en el enumerado público.
    private const int DockSpaceNodeFlag = 1 << 10;

    /// <summary>Divide un espacio de acople en tres columnas, con la de la derecha partida en dos.</summary>
    /// <param name="dockSpaceId">Identificador del espacio de acople.</param>
    /// <param name="size">Tamaño del espacio de acople.</param>
    /// <param name="layout">Paneles y proporciones.</param>
    /// <exception cref="EntryPointNotFoundException">Si la biblioteca nativa no tiene estas funciones.</exception>
    public static void Apply(uint dockSpaceId, Vector2 size, DockLayout layout)
    {
        igDockBuilderRemoveNode(dockSpaceId);
        igDockBuilderAddNode(dockSpaceId, DockSpaceNodeFlag);
        igDockBuilderSetNodeSize(dockSpaceId, size);

        igDockBuilderSplitNode(dockSpaceId, ImGuiDir.Left, layout.LeftWidthShare, out uint left, out uint rest);

        // Cada división reparte lo que queda: la parte de la derecha se calcula sobre lo que dejó la izquierda.
        float rightShareOfRest = layout.RightWidthShare / (1f - layout.LeftWidthShare);
        igDockBuilderSplitNode(rest, ImGuiDir.Right, rightShareOfRest, out uint right, out uint center);

        igDockBuilderSplitNode(right, ImGuiDir.Down, layout.BottomRightHeightShare, out uint bottomRight, out uint topRight);

        igDockBuilderDockWindow(layout.Left, left);
        igDockBuilderDockWindow(layout.Center, center);
        igDockBuilderDockWindow(layout.TopRight, topRight);
        igDockBuilderDockWindow(layout.BottomRight, bottomRight);
        igDockBuilderFinish(dockSpaceId);
    }

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern void igDockBuilderRemoveNode(uint nodeId);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern uint igDockBuilderAddNode(uint nodeId, int flags);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern void igDockBuilderSetNodeSize(uint nodeId, Vector2 size);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern uint igDockBuilderSplitNode(
        uint nodeId,
        ImGuiDir direction,
        float sizeRatioForNodeAtDirection,
        out uint nodeAtDirection,
        out uint nodeAtOppositeDirection);

    // ImGui identifica las ventanas por los bytes UTF-8 de su título: con otra codificación, "Estadísticas" no coincidiría.
    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern void igDockBuilderDockWindow([MarshalAs(UnmanagedType.LPUTF8Str)] string windowName, uint nodeId);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern void igDockBuilderFinish(uint nodeId);
}
