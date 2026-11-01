using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>Una semirrecta: empieza en un punto y sigue en una dirección (de longitud 1) sin fin.</summary>
public readonly record struct Ray(Vector3 Origin, Vector3 Direction);
