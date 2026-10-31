using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class EulerAnglesTests
{
    [Fact]
    public void Zero_IsNoRotation()
    {
        Assert.Equal(Quaternion.Identity, EulerAngles.ToQuaternion(Vector3.Zero));
        TestMath.AssertClose(Vector3.Zero, EulerAngles.FromQuaternion(Quaternion.Identity));
    }

    [Fact]
    public void EachAngle_TurnsAroundItsOwnAxis()
    {
        // Un punto sobre el eje de giro no se mueve; uno fuera de él, sí.
        TestMath.AssertClose(Vector3.UnitX, Vector3.Transform(Vector3.UnitX, EulerAngles.ToQuaternion(new Vector3(90f, 0f, 0f))));
        TestMath.AssertClose(Vector3.UnitY, Vector3.Transform(Vector3.UnitY, EulerAngles.ToQuaternion(new Vector3(0f, 90f, 0f))));
        TestMath.AssertClose(Vector3.UnitZ, Vector3.Transform(Vector3.UnitZ, EulerAngles.ToQuaternion(new Vector3(0f, 0f, 90f))));
        TestMath.AssertClose(-Vector3.UnitZ, Vector3.Transform(Vector3.UnitX, EulerAngles.ToQuaternion(new Vector3(0f, 90f, 0f))));
    }

    [Fact]
    public void Rotations_ApplyZThenXThenY()
    {
        Quaternion combined = EulerAngles.ToQuaternion(new Vector3(90f, 90f, 90f));

        Vector3 oneByOne = Vector3.UnitX;
        oneByOne = Vector3.Transform(oneByOne, EulerAngles.ToQuaternion(new Vector3(0f, 0f, 90f)));
        oneByOne = Vector3.Transform(oneByOne, EulerAngles.ToQuaternion(new Vector3(90f, 0f, 0f)));
        oneByOne = Vector3.Transform(oneByOne, EulerAngles.ToQuaternion(new Vector3(0f, 90f, 0f)));

        TestMath.AssertClose(oneByOne, Vector3.Transform(Vector3.UnitX, combined));
    }

    [Theory]
    [InlineData(10f, 20f, 30f)]
    [InlineData(-45f, 170f, -120f)]
    [InlineData(89f, -179f, 179f)]
    [InlineData(-89f, 1f, 1f)]
    [InlineData(0f, 90f, 0f)]
    [InlineData(45f, 0f, 0f)]
    [InlineData(0f, 0f, -90f)]
    public void FromQuaternion_RecoversTheAngles(float x, float y, float z)
    {
        var degrees = new Vector3(x, y, z);

        TestMath.AssertClose(degrees, EulerAngles.FromQuaternion(EulerAngles.ToQuaternion(degrees)), tolerance: 0.02f);
    }

    [Theory]
    [InlineData(90f, 30f, 0f)]
    [InlineData(-90f, 30f, 0f)]
    [InlineData(90f, 30f, 40f)]
    [InlineData(-90f, -120f, 25f)]
    public void FromQuaternion_InGimbalLock_KeepsTheSameRotation(float x, float y, float z)
    {
        Quaternion original = EulerAngles.ToQuaternion(new Vector3(x, y, z));

        Vector3 degrees = EulerAngles.FromQuaternion(original);

        // Los números pueden repartirse de otra forma, pero el giro debe ser el mismo.
        Assert.Equal(x, degrees.X, 0.01f);
        Assert.Equal(0f, degrees.Z);
        Quaternion recovered = EulerAngles.ToQuaternion(degrees);
        foreach (Vector3 axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            TestMath.AssertClose(Vector3.Transform(axis, original), Vector3.Transform(axis, recovered), tolerance: 0.01f);
        }
    }

    [Theory]
    [InlineData(200f, 400f, -300f)]
    [InlineData(120f, 10f, 10f)]
    public void FromQuaternion_OutOfRangeAngles_KeepTheSameRotation(float x, float y, float z)
    {
        Quaternion original = EulerAngles.ToQuaternion(new Vector3(x, y, z));

        Quaternion recovered = EulerAngles.ToQuaternion(EulerAngles.FromQuaternion(original));

        foreach (Vector3 axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            TestMath.AssertClose(Vector3.Transform(axis, original), Vector3.Transform(axis, recovered), tolerance: 0.001f);
        }
    }
}
