using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

/// <summary>
/// La matriz de normales debe dejar cada normal perpendicular a su superficie, también cuando el objeto se estira en un
/// solo eje: ahí es donde usar la matriz del modelo daría una luz equivocada.
/// </summary>
public class NormalMatrixTests
{
    private const float Tolerance = 1e-5f;

    private static Vector3 TransformNormal(Vector3 normal, Matrix4x4 model) =>
        Vector3.Normalize(Vector3.TransformNormal(normal, Transform.NormalMatrix(model)));

    [Fact]
    public void WithAStretchedObject_NormalsStayPerpendicularToTheSurface()
    {
        // Una cara inclinada: su normal y una línea sobre ella son perpendiculares antes de estirar el objeto.
        Vector3 normal = Vector3.Normalize(new Vector3(1f, 1f, 0f));
        Vector3 alongTheSurface = new(1f, -1f, 0f);
        Matrix4x4 model = Matrix4x4.CreateScale(4f, 1f, 1f);

        Vector3 transformedNormal = TransformNormal(normal, model);
        Vector3 transformedLine = Vector3.TransformNormal(alongTheSurface, model);

        Assert.Equal(0f, Vector3.Dot(transformedNormal, transformedLine), Tolerance);
    }

    [Fact]
    public void WithAStretchedObject_TheModelMatrixWouldBeWrong()
    {
        // La razón de que exista: con la matriz del modelo, la normal deja de ser perpendicular.
        Vector3 normal = Vector3.Normalize(new Vector3(1f, 1f, 0f));
        Matrix4x4 model = Matrix4x4.CreateScale(4f, 1f, 1f);

        Vector3 wrong = Vector3.Normalize(Vector3.TransformNormal(normal, model));

        Assert.NotEqual(0f, Vector3.Dot(wrong, Vector3.TransformNormal(new Vector3(1f, -1f, 0f), model)), Tolerance);
    }

    [Fact]
    public void Rotation_TurnsNormalsLikeTheObject()
    {
        Matrix4x4 model = Matrix4x4.CreateRotationZ(MathF.PI / 2f);

        Vector3 normal = TransformNormal(Vector3.UnitX, model);

        Assert.Equal(0f, normal.X, Tolerance);
        Assert.Equal(1f, normal.Y, Tolerance);
    }

    [Fact]
    public void Translation_DoesNotChangeNormals()
    {
        Matrix4x4 model = Matrix4x4.CreateTranslation(10f, -3f, 7f);

        Assert.Equal(Vector3.UnitY, TransformNormal(Vector3.UnitY, model));
    }

    [Fact]
    public void AMirroredObject_KeepsItsNormalsPointingOutwards()
    {
        // Reflejado en X, la cara que miraba a +X mira ahora a -X, y su normal también.
        Matrix4x4 model = Matrix4x4.CreateScale(-1f, 1f, 1f);

        Assert.Equal(-Vector3.UnitX, TransformNormal(Vector3.UnitX, model));
    }

    [Fact]
    public void AFlattenedObject_GetsTheIdentity()
    {
        Assert.Equal(Matrix4x4.Identity, Transform.NormalMatrix(Matrix4x4.CreateScale(1f, 0f, 1f)));
    }
}
