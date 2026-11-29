namespace GVX.Rendering;

/// <summary>
/// Cómo se dibujan los objetos de la escena (Ver → Modo). Es una herramienta para mirar: no cambia la escena, no se guarda
/// con ella y no se deshace. La cuadrícula, el resaltado y el mapa de sombras se dibujan igual en todos los modos.
/// </summary>
public enum SceneViewMode
{
    /// <summary>Con luz, sombras, texturas y emisión: como se verá el juego.</summary>
    Shaded,

    /// <summary>Solo las aristas de los triángulos, de un color claro: se ve de qué está hecha cada malla.</summary>
    Wireframe,

    /// <summary>Sombreado y, encima, las aristas en negro.</summary>
    ShadedWireframe,

    /// <summary>Sin luz: el color del material por el del vértice y el de la textura; sin sombras, reflejos ni emisión.</summary>
    Unlit,

    /// <summary>La normal de cada punto como color: X en rojo, Y en verde y Z en azul, de −1 (0) a 1 (255).</summary>
    Normals,
}
