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
