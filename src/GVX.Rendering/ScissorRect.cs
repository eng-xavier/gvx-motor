namespace GVX.Rendering;

/// <summary>Rectángulo de recorte en píxeles, como lo espera OpenGL: (X, Y) es su esquina inferior izquierda.</summary>
public readonly record struct ScissorRect(int X, int Y, int Width, int Height);
