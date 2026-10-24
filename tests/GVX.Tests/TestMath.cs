using System.Numerics;

namespace GVX.Tests;

/// <summary>Comparaciones con tolerancia: los cálculos con float nunca son exactos.</summary>
internal static class TestMath
{
    public const float Tolerance = 1e-5f;

    public static void AssertClose(Vector3 expected, Vector3 actual, float tolerance = Tolerance)
    {
        Assert.True(
            Vector3.Distance(expected, actual) <= tolerance,
            $"Se esperaba {expected} y se obtuvo {actual} (tolerancia {tolerance}).");
    }

    public static void AssertClose(Vector4 expected, Vector4 actual, float tolerance = Tolerance)
    {
        Assert.True(
            Vector4.Distance(expected, actual) <= tolerance,
            $"Se esperaba {expected} y se obtuvo {actual} (tolerancia {tolerance}).");
    }

    /// <summary>
    /// Aplica una matriz de proyección (o una cadena modelo-vista-proyección) y hace la división
    /// de perspectiva, igual que la GPU: devuelve coordenadas normalizadas (x, y de -1 a 1; z de 0 a 1).
    /// </summary>
    public static Vector3 ToNormalized(Vector3 point, Matrix4x4 matrix)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1f), matrix);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }
}
