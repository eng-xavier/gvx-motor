namespace GVX.Engine.Geometry;

/// <summary>Cómo se agrupan los índices de una malla para formar figuras.</summary>
public enum MeshTopology
{
    /// <summary>De tres en tres: cada grupo es un triángulo relleno.</summary>
    Triangles,

    /// <summary>De dos en dos: cada grupo es una línea de un píxel de grosor.</summary>
    Lines,
}
