using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Rendering;

// Comprueba sin GPU la convención que usa Shader.SetMatrix4: las matrices de System.Numerics se envían
// tal cual (transpose = false) y GLSL multiplica en el orden contrario (P * V * M * v).
public class MatrixConventionTests
{
    // Simula cómo lee GLSL los 16 floats: los toma columna por columna, y la memoria de
    // System.Numerics los guarda fila por fila (M11, M12, M13, M14, M21...).
    private static Vector4 GlslMultiply(Matrix4x4 m, Vector4 v)
    {
        var column0 = new Vector4(m.M11, m.M12, m.M13, m.M14);
        var column1 = new Vector4(m.M21, m.M22, m.M23, m.M24);
        var column2 = new Vector4(m.M31, m.M32, m.M33, m.M34);
        var column3 = new Vector4(m.M41, m.M42, m.M43, m.M44);
        return (column0 * v.X) + (column1 * v.Y) + (column2 * v.Z) + (column3 * v.W);
    }

    [Fact]
    public void GlslOrder_GivesTheSameResultAsSystemNumerics()
    {
        var transform = new Transform
        {
            Position = new Vector3(0.5f, -1f, 2f),
            Rotation = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.3f, 1f, 0.1f)), 0.8f),
            Scale = new Vector3(1.5f),
        };
        var camera = new Camera { Position = new Vector3(2.4f, 1.8f, 3.2f), Target = Vector3.Zero };
        var vertex = new Vector4(0.5f, -0.5f, 0.5f, 1f);

        // En C#: v * Modelo * Vista * Proyección.
        Vector4 expected = Vector4.Transform(vertex, transform.LocalMatrix * camera.ViewMatrix * camera.ProjectionMatrix);

        // En GLSL: u_Projection * u_View * u_Model * v, con cada matriz leída columna por columna.
        Vector4 actual = GlslMultiply(
            camera.ProjectionMatrix,
            GlslMultiply(camera.ViewMatrix, GlslMultiply(transform.LocalMatrix, vertex)));

        TestMath.AssertClose(expected, actual, 1e-4f);
    }

    [Fact]
    public void Translation_ReachesGlslAsTheLastColumn()
    {
        Matrix4x4 translation = Matrix4x4.CreateTranslation(1f, 2f, 3f);

        TestMath.AssertClose(new Vector4(1f, 2f, 3f, 1f), GlslMultiply(translation, new Vector4(0f, 0f, 0f, 1f)));
    }
}
