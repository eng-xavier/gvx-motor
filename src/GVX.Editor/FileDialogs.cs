using System.Runtime.InteropServices;
using GVX.Engine.Core;

namespace GVX.Editor;

/// <summary>
/// Los cuadros de diálogo de Windows para elegir un archivo, los mismos que usa el Bloc de notas. Mientras están abiertos,
/// el editor espera: la ventana no se redibuja hasta que se elige un archivo o se cancela.
/// </summary>
/// <remarks>
/// Se usan las funciones clásicas <c>GetOpenFileNameW</c> y <c>GetSaveFileNameW</c> de <c>comdlg32</c>, que no necesitan
/// código <c>unsafe</c>. Funcionan mejor si el hilo es STA, y por eso <c>Main</c> lleva <c>[STAThread]</c>.
/// </remarks>
internal static class FileDialogs
{
    // Banderas de OPENFILENAMEW (commdlg.h).
    private const int OverwritePrompt = 0x00000002;
    private const int HideReadOnly = 0x00000004;

    // Sin ella, el diálogo cambia la carpeta de trabajo del programa.
    private const int NoChangeDirectory = 0x00000008;
    private const int PathMustExist = 0x00000800;
    private const int FileMustExist = 0x00001000;
    private const int Explorer = 0x00080000;
    private const int DontAddToRecent = 0x02000000;

    // Caracteres de la ruta elegida, de sobra para rutas largas.
    private const int PathBufferChars = 4096;

    /// <summary>Pregunta dónde guardar. Si el archivo existe, el propio diálogo pregunta si se reemplaza.</summary>
    /// <param name="title">Título del diálogo.</param>
    /// <param name="filter">Tipos de archivo: pares de descripción y patrón separados por <c>\0</c>.</param>
    /// <param name="defaultExtension">Terminación que se añade si no se escribe ninguna, sin el punto.</param>
    /// <param name="initialPath">Archivo que se propone, o <c>null</c>.</param>
    /// <returns>La ruta elegida, o <c>null</c> si se canceló.</returns>
    public static string? ChooseSavePath(string title, string filter, string defaultExtension, string? initialPath) =>
        Show(save: true, title, filter, defaultExtension, initialPath, OverwritePrompt | PathMustExist);

    /// <summary>Pregunta qué archivo abrir. Solo se puede elegir uno que exista.</summary>
    /// <returns>La ruta elegida, o <c>null</c> si se canceló.</returns>
    public static string? ChooseOpenPath(string title, string filter) =>
        Show(save: false, title, filter, defaultExtension: null, initialPath: null, FileMustExist | PathMustExist);

    private static string? Show(bool save, string title, string filter, string? defaultExtension, string? initialPath, int flags)
    {
        // El diálogo escribe la ruta elegida en esta memoria; antes se llena con el nombre que se propone.
        var initialName = new char[PathBufferChars];
        string? initialDirectory = null;
        if (initialPath is not null)
        {
            string name = Path.GetFileName(initialPath);
            name.CopyTo(0, initialName, 0, Math.Min(name.Length, PathBufferChars - 1));

            // Solo un nombre, sin carpeta, deja que Windows elija dónde empezar (la última carpeta usada, Documentos...).
            // Si no, se tomaría la carpeta de trabajo del programa, que puede ser cualquiera.
            initialDirectory = Path.IsPathFullyQualified(initialPath) ? Path.GetDirectoryName(initialPath) : null;
        }

        IntPtr buffer = Marshal.AllocHGlobal(PathBufferChars * sizeof(char));
        try
        {
            Marshal.Copy(initialName, 0, buffer, PathBufferChars);

            var dialog = new OpenFileName
            {
                StructSize = Marshal.SizeOf<OpenFileName>(),

                // La ventana activa es la del editor: así el diálogo queda delante de ella y la bloquea mientras está abierto.
                Owner = GetActiveWindow(),
                Filter = filter,
                FilterIndex = 1,
                File = buffer,
                MaxFile = PathBufferChars,
                InitialDirectory = initialDirectory,
                Title = title,
                Flags = flags | Explorer | HideReadOnly | NoChangeDirectory | DontAddToRecent,
                DefaultExtension = defaultExtension,
            };

            bool accepted = save ? GetSaveFileNameW(ref dialog) : GetOpenFileNameW(ref dialog);
            if (!accepted)
            {
                // Cancelar devuelve 0; cualquier otro número es un fallo del diálogo.
                uint error = CommDlgExtendedError();
                if (error != 0)
                {
                    Log.Warning($"El cuadro de diálogo de Windows no pudo abrirse o falló (código 0x{error:X4}).");
                }

                return null;
            }

            return Marshal.PtrToStringUni(buffer);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileNameW(ref OpenFileName dialog);

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSaveFileNameW(ref OpenFileName dialog);

    [DllImport("comdlg32.dll")]
    private static extern uint CommDlgExtendedError();

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    // OPENFILENAMEW, campo por campo y en el mismo orden (commdlg.h).
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
        public int StructSize;
        public IntPtr Owner;
        public IntPtr Instance;
        public string? Filter;
        public IntPtr CustomFilter;
        public int MaxCustomFilter;
        public int FilterIndex;
        public IntPtr File;
        public int MaxFile;
        public IntPtr FileTitle;
        public int MaxFileTitle;
        public string? InitialDirectory;
        public string? Title;
        public int Flags;
        public short FileOffset;
        public short FileExtension;
        public string? DefaultExtension;
        public IntPtr CustomData;
        public IntPtr Hook;
        public IntPtr TemplateName;
        public IntPtr Reserved;
        public int ReservedNumber;
        public int FlagsEx;
    }
}
