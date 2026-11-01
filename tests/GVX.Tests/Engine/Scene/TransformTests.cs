using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class TransformTests
{
    [Fact]
    public void Default_IsIdentity()
    {
        Assert.Equal(Matrix4x4.Identity, new Transform().LocalMatrix);
    }

    [Fact]
    public void Position_MovesPoints()
    {
        var transform = new Transform { Position = new Vector3(1f, 2f, 3f) };

        TestMath.AssertClose(new Vector3(1f, 2f, 3f), Vector3.Transform(Vector3.Zero, transform.LocalMatrix));
    }

    [Fact]
    public void Scale_StretchesEachAxis()
    {
        var transform = new Transform { Scale = new Vector3(2f, 3f, 4f) };

        TestMath.AssertClose(new Vector3(2f, 3f, 4f), Vector3.Transform(Vector3.One, transform.LocalMatrix));
    }

    [Fact]
    public void Rotation90DegreesAroundY_TurnsXIntoMinusZ()
    {
        var transform = new Transform { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f) };

        TestMath.AssertClose(-Vector3.UnitZ, Vector3.Transform(Vector3.UnitX, transform.LocalMatrix));
    }

    [Fact]
    public void RotationDegrees_ChangesTheRotation()
    {
        var transform = new Transform { RotationDegrees = new Vector3(0f, 90f, 0f) };

        TestMath.AssertClose(-Vector3.UnitZ, Vector3.Transform(Vector3.UnitX, transform.LocalMatrix));
    }

    [Fact]
    public void RotationDegrees_KeepsWhatWasWritten()
    {
        // 200 grados equivalen a -160, pero el campo del Inspector no debe cambiar el número a quien lo edita.
        var transform = new Transform { RotationDegrees = new Vector3(0f, 200f, 0f) };

        Assert.Equal(new Vector3(0f, 200f, 0f), transform.RotationDegrees);
    }

    [Fact]
    public void SettingRotation_UpdatesTheDegrees()
    {
        var transform = new Transform { RotationDegrees = new Vector3(0f, 200f, 0f) };

        transform.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 4f);

        TestMath.AssertClose(new Vector3(45f, 0f, 0f), transform.RotationDegrees, tolerance: 0.01f);
    }

    [Theory]
    [InlineData(1f, 1f, 1f, false)]
    [InlineData(2f, 3f, 4f, false)]
    [InlineData(-1f, 1f, 1f, true)]
    [InlineData(1f, -1f, 1f, true)]
    [InlineData(1f, 1f, -1f, true)]
    [InlineData(-1f, -1f, 1f, false)]
    [InlineData(-1f, -1f, -1f, true)]
    [InlineData(0f, 1f, 1f, false)]
    public void IsMirrored_DependsOnHowManyScalesAreNegative(float x, float y, float z, bool expected)
    {
        Assert.Equal(expected, Transform.IsMirrored(Matrix4x4.CreateScale(x, y, z)));
    }

    [Fact]
    public void IsMirrored_DoesNotChangeWithRotationOrPosition()
    {
        Matrix4x4 model = Matrix4x4.CreateScale(-1f, 1f, 1f) *
            Matrix4x4.CreateRotationY(1f) *
            Matrix4x4.CreateTranslation(3f, 4f, 5f);

        Assert.True(Transform.IsMirrored(model));
    }

    [Fact]
    public void TrySetFromMatrix_RecoversTheSameTransformation()
    {
        var original = new Transform
        {
            Position = new Vector3(1f, 2f, 3f),
            RotationDegrees = new Vector3(10f, 20f, 30f),
            Scale = new Vector3(2f, 3f, 4f),
        };
        var copy = new Transform();

        Assert.True(copy.TrySetFromMatrix(original.LocalMatrix));

        TestMath.AssertClose(original.Position, copy.Position);
        TestMath.AssertClose(original.Scale, copy.Scale, tolerance: 0.001f);
        TestMath.AssertClose(original.RotationDegrees, copy.RotationDegrees, tolerance: 0.05f);
    }

    [Fact]
    public void TrySetFromMatrix_WithAShear_ChangesNothing()
    {
        var transform = new Transform { Position = new Vector3(1f, 2f, 3f) };

        // Girar y después estirar en un solo eje inclina la figura: ya no es una rotación más una escala.
        Matrix4x4 sheared = Matrix4x4.CreateRotationY(MathF.PI / 4f) * Matrix4x4.CreateScale(2f, 1f, 1f);

        Assert.False(transform.TrySetFromMatrix(sheared));

        Assert.Equal(new Vector3(1f, 2f, 3f), transform.Position);
        Assert.Equal(Vector3.One, transform.Scale);
    }

    [Fact]
    public void TrySetFromMatrix_WithAZeroScale_KeepsTheScaleAndPosition()
    {
        var transform = new Transform();
        Matrix4x4 flat = Matrix4x4.CreateScale(0f, 1f, 1f) * Matrix4x4.CreateTranslation(1f, 2f, 3f);

        Assert.True(transform.TrySetFromMatrix(flat));

        TestMath.AssertClose(new Vector3(1f, 2f, 3f), transform.Position);
        TestMath.AssertClose(new Vector3(0f, 1f, 1f), transform.Scale);
    }

    [Fact]
    public void LocalMatrix_ScalesThenRotatesThenTranslates()
    {
        var transform = new Transform
        {
            Scale = new Vector3(2f),
            Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f),
            Position = new Vector3(5f, 0f, 0f),
        };

        // (1,0,0) -> escala -> (2,0,0) -> rota -> (0,0,-2) -> traslada -> (5,0,-2).
        // Con otro orden el resultado sería distinto: trasladar primero, después escalar y por último rotar
        // llevaría el punto a (0,0,-12).
        TestMath.AssertClose(new Vector3(5f, 0f, -2f), Vector3.Transform(Vector3.UnitX, transform.LocalMatrix));
    }
}
