using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GVX.Rendering;
using GVX.Rendering.OpenGL;
using ImGuiNET;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace GVX.Editor.ImGuiBackend;

/// <summary>
/// Une ImGui con el resto del editor: le entrega el ratón, el teclado y el tamaño de la ventana, y traduce lo que quiere
/// dibujar a llamadas a <see cref="UiRenderer"/>. Es el único punto donde ImGui y Rendering se encuentran.
/// </summary>
internal sealed class ImGuiController : IDisposable
{
    // ImGui marca así una posición de ratón que no existe (el cursor está fuera de la ventana).
    private const float NoMousePosition = -float.MaxValue;

    // ImGui falla si el tiempo del fotograma no es mayor que 0, y el primero puede medir justo 0.
    private const double MinimumFrameSeconds = 1.0 / 10000.0;

    private readonly IntPtr _context;
    private readonly UiRenderer _renderer;
    private readonly Texture2D _fontTexture;
    private bool _disposed;

    /// <exception cref="InvalidOperationException">Si ImGui entrega los vértices con otra disposición de bytes.</exception>
    /// <exception cref="ShaderCompilationException">Si el shader de interfaz no compila.</exception>
    /// <exception cref="MissingUniformException">Si al shader de interfaz le falta algún uniform.</exception>
    public ImGuiController()
    {
        EnsureVertexLayoutMatches();

        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);

        ImGuiIOPtr io = ImGui.GetIO();
        DisableIniFile(io);

        // Se dibuja con un desplazamiento de vértices, así que una ventana puede superar los 65 536 vértices.
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;

        io.ConfigFlags |= ImGuiConfigFlags.DockingEnable;

        // Un panel flotante solo se mueve por su título: arrastrar sobre la escena nunca debe mover su ventana.
        io.ConfigWindowsMoveFromTitleBarOnly = true;
        ImGui.StyleColorsDark();

        _renderer = new UiRenderer();

        io.Fonts.GetTexDataAsRGBA32(out IntPtr pixels, out int width, out int height, out int _);
        _fontTexture = new Texture2D(pixels, width, height);
        io.Fonts.SetTexID(_fontTexture.Handle);

        // La imagen de las letras ya está en la GPU: la copia en memoria no se necesita más.
        io.Fonts.ClearTexData();
    }

    /// <summary>Versión de Dear ImGui que trae la biblioteca nativa.</summary>
    public static string Version => ImGui.GetVersion();

    /// <summary>Indica si hay un campo de texto activo: el teclado es de quien escribe, no de los atajos del editor.</summary>
    public bool WantsTextInput => ImGui.GetIO().WantTextInput;

    /// <summary>Lo que ocupa en la GPU la imagen de las letras (ver <see cref="GpuMemory"/>).</summary>
    public long FontTextureBytes => GpuMemory.TextureBytes(_fontTexture.Width, _fontTexture.Height, mipmaps: false);

    public void KeyChanged(Keys key, bool isDown, bool control, bool shift, bool alt)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        io.AddKeyEvent(ImGuiKey.ModCtrl, control);
        io.AddKeyEvent(ImGuiKey.ModShift, shift);
        io.AddKeyEvent(ImGuiKey.ModAlt, alt);

        ImGuiKey imGuiKey = ToImGuiKey(key);
        if (imGuiKey != ImGuiKey.None)
        {
            io.AddKeyEvent(imGuiKey, isDown);
        }
    }

    public void TextEntered(int unicode) => ImGui.GetIO().AddInputCharacter((uint)unicode);

    public void MouseMoved(float x, float y) => ImGui.GetIO().AddMousePosEvent(x, y);

    public void MouseLeft() => ImGui.GetIO().AddMousePosEvent(NoMousePosition, NoMousePosition);

    public void MouseButtonChanged(MouseButton button, bool isDown)
    {
        ImGuiMouseButton? imGuiButton = button switch
        {
            MouseButton.Left => ImGuiMouseButton.Left,
            MouseButton.Right => ImGuiMouseButton.Right,
            MouseButton.Middle => ImGuiMouseButton.Middle,
            _ => null,
        };

        if (imGuiButton is not null)
        {
            ImGui.GetIO().AddMouseButtonEvent((int)imGuiButton.Value, isDown);
        }
    }

    public void MouseWheelMoved(float x, float y) => ImGui.GetIO().AddMouseWheelEvent(x, y);

    public void FocusChanged(bool isFocused) => ImGui.GetIO().AddFocusEvent(isFocused);

    /// <summary>Empieza un fotograma de la interfaz. A partir de aquí se pueden usar los elementos de ImGui.</summary>
    /// <param name="deltaSeconds">Tiempo desde el fotograma anterior.</param>
    /// <param name="displaySize">Tamaño de la ventana, en las mismas unidades que la posición del ratón.</param>
    /// <param name="framebufferSize">Tamaño de la imagen en píxeles.</param>
    public void BeginFrame(double deltaSeconds, Vector2 displaySize, Vector2 framebufferSize)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        io.DeltaTime = (float)Math.Max(deltaSeconds, MinimumFrameSeconds);
        io.DisplaySize = displaySize;
        io.DisplayFramebufferScale = displaySize.X > 0f && displaySize.Y > 0f
            ? framebufferSize / displaySize
            : Vector2.One;

        ImGui.NewFrame();
    }

    /// <summary>Termina el fotograma de la interfaz y la dibuja sobre lo que ya haya en la imagen.</summary>
    public void Render()
    {
        ImGui.Render();
        ImDrawDataPtr drawData = ImGui.GetDrawData();

        // Los recortes llegan en unidades de ventana y OpenGL los quiere en píxeles de imagen.
        Vector2 scale = drawData.FramebufferScale;
        drawData.ScaleClipRects(scale);

        _renderer.Begin(drawData.DisplaySize, (int)(drawData.DisplaySize.Y * scale.Y));

        for (int list = 0; list < drawData.CmdListsCount; list++)
        {
            ImDrawListPtr drawList = drawData.CmdLists[list];
            ImVector<ushort> indices = drawList.IdxBuffer;
            _renderer.Upload(drawList.VtxBuffer.Data, drawList.VtxBuffer.Size, indices.Data, indices.Size);

            for (int command = 0; command < drawList.CmdBuffer.Size; command++)
            {
                ImDrawCmdPtr draw = drawList.CmdBuffer[command];
                _renderer.Draw(
                    (int)draw.TextureId,
                    draw.ClipRect,
                    (int)draw.ElemCount,
                    (int)draw.IdxOffset,
                    (int)draw.VtxOffset);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _fontTexture.Dispose();
        _renderer.Dispose();
        ImGui.DestroyContext(_context);
        _disposed = true;
    }

    // Solo las teclas que usa un campo de texto y los atajos del editor: las letras y los números que se escriben
    // llegan aparte, como caracteres. A-Z hacen falta para Ctrl+A, Ctrl+C, Ctrl+V, Ctrl+X, Ctrl+Z y Ctrl+Y.
    private static ImGuiKey ToImGuiKey(Keys key) => key switch
    {
        Keys.Tab => ImGuiKey.Tab,
        Keys.Left => ImGuiKey.LeftArrow,
        Keys.Right => ImGuiKey.RightArrow,
        Keys.Up => ImGuiKey.UpArrow,
        Keys.Down => ImGuiKey.DownArrow,
        Keys.PageUp => ImGuiKey.PageUp,
        Keys.PageDown => ImGuiKey.PageDown,
        Keys.Home => ImGuiKey.Home,
        Keys.End => ImGuiKey.End,
        Keys.Insert => ImGuiKey.Insert,
        Keys.Delete => ImGuiKey.Delete,
        Keys.Backspace => ImGuiKey.Backspace,
        Keys.Space => ImGuiKey.Space,
        Keys.Enter => ImGuiKey.Enter,
        Keys.KeyPadEnter => ImGuiKey.KeypadEnter,
        Keys.Escape => ImGuiKey.Escape,
        >= Keys.A and <= Keys.Z => ImGuiKey.A + (key - Keys.A),
        _ => ImGuiKey.None,
    };

    private static void EnsureVertexLayoutMatches()
    {
        bool matches =
            Unsafe.SizeOf<ImDrawVert>() == UiVertex.SizeInBytes &&
            (int)Marshal.OffsetOf<ImDrawVert>(nameof(ImDrawVert.pos)) == UiVertex.PositionOffset &&
            (int)Marshal.OffsetOf<ImDrawVert>(nameof(ImDrawVert.uv)) == UiVertex.TexCoordOffset &&
            (int)Marshal.OffsetOf<ImDrawVert>(nameof(ImDrawVert.col)) == UiVertex.ColorOffset;

        if (!matches)
        {
            throw new InvalidOperationException(
                $"ImGui entrega vértices de {Unsafe.SizeOf<ImDrawVert>()} bytes con una disposición distinta de UiVertex.");
        }
    }

    // Por defecto, ImGui guarda la disposición de las ventanas en un imgui.ini en la carpeta de trabajo.
    // Solo se puede desactivar escribiendo un puntero nulo en su estructura nativa.
    private static unsafe void DisableIniFile(ImGuiIOPtr io) => io.NativePtr->IniFilename = null;
}
