using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;

namespace GVX.Editor.ImGuiBackend;

/// <summary>
/// Crea por código una disposición de paneles acoplados. ImGui.NET no ofrece estas funciones, aunque sí están en
/// la biblioteca nativa cimgui, así que se declaran aquí.
/// </summary>
internal static class DockBuilder
{
    private const string NativeLibrary = "cimgui";

    // ImGuiDockNodeFlags_DockSpace: es un valor interno de ImGui y por eso no está en el enumerado público.
    private const int DockSpaceNodeFlag = 1 << 10;

    /// <summary>Divide un espacio de acople en dos y coloca una ventana a cada lado.</summary>
    /// <param name="dockSpaceId">Identificador del espacio de acople.</param>
    /// <param name="size">Tamaño del espacio de acople.</param>
    /// <param name="leftWindow">Título de la ventana de la izquierda.</param>
    /// <param name="rightWindow">Título de la ventana de la derecha.</param>
    /// <param name="rightShare">Parte del ancho, de 0 a 1, que ocupa la ventana de la derecha.</param>
    /// <exception cref="EntryPointNotFoundException">Si la biblioteca nativa no tiene estas funciones.</exception>
    public static void SplitLeftRight(uint dockSpaceId, Vector2 size, string leftWindow, string rightWindow, float rightShare)
    {
        igDockBuilderRemoveNode(dockSpaceId);
        igDockBuilderAddNode(dockSpaceId, DockSpaceNodeFlag);
        igDockBuilderSetNodeSize(dockSpaceId, size);
        igDockBuilderSplitNode(dockSpaceId, ImGuiDir.Right, rightShare, out uint rightNode, out uint leftNode);
        igDockBuilderDockWindow(leftWindow, leftNode);
        igDockBuilderDockWindow(rightWindow, rightNode);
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
