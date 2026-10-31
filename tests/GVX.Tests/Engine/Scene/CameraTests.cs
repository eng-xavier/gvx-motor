using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class CameraTests
{
    private static Camera CreateCamera() => new()
    {
        Position = new Vector3(2.4f, 1.8f, 3.2f),
        Target = Vector3.Zero,
        FieldOfViewDegrees = 60f,
        NearPlane = 0.1f,
        FarPlane = 100f,
    };

    [Fact]
    public void ViewMatrix_PutsTheCameraAtTheOrigin()
    {
        Camera camera = CreateCamera();

        TestMath.AssertClose(Vector3.Zero, Vector3.Transform(camera.Position, camera.ViewMatrix));
    }

    [Fact]
    public void ViewMatrix_PutsTheTargetStraightAheadOnMinusZ()
    {
        Camera camera = CreateCamera();
        float distance = Vector3.Distance(camera.Position, camera.Target);

        TestMath.AssertClose(new Vector3(0f, 0f, -distance), Vector3.Transform(camera.Target, camera.ViewMatrix), 1e-4f);
    }

    [Fact]
    public void ProjectionMatrix_PutsTheNearPlaneAtDepthZero()
    {
        Camera camera = CreateCamera();

        Vector3 ndc = TestMath.ToNormalized(new Vector3(0f, 0f, -camera.NearPlane), camera.ProjectionMatrix);

        Assert.Equal(0f, ndc.Z, 1e-5f);
    }

    [Fact]
    public void ProjectionMatrix_PutsTheFarPlaneAtDepthOne()
    {
        Camera camera = CreateCamera();

        Vector3 ndc = TestMath.ToNormalized(new Vector3(0f, 0f, -camera.FarPlane), camera.ProjectionMatrix);

        Assert.Equal(1f, ndc.Z, 1e-4f);
    }

    [Fact]
    public void ProjectionMatrix_PutsTheTopOfTheFieldOfViewAtYOne()
    {
        Camera camera = CreateCamera();
        const float distance = 5f;
        float top = distance * MathF.Tan(float.DegreesToRadians(camera.FieldOfViewDegrees) / 2f);

        Vector3 ndc = TestMath.ToNormalized(new Vector3(0f, top, -distance), camera.ProjectionMatrix);

        Assert.Equal(1f, ndc.Y, 1e-5f);
    }

    [Fact]
    public void ProjectionMatrix_UsesTheAspectRatioOfTheViewport()
    {
        Camera camera = CreateCamera();
        camera.SetViewportSize(1600, 900);
        const float distance = 5f;
        float right = distance * MathF.Tan(float.DegreesToRadians(camera.FieldOfViewDegrees) / 2f) * (1600f / 900f);

        Vector3 ndc = TestMath.ToNormalized(new Vector3(right, 0f, -distance), camera.ProjectionMatrix);

        Assert.Equal(1600f / 900f, camera.AspectRatio, 1e-6f);
        Assert.Equal(1f, ndc.X, 1e-5f);
    }

    [Fact]
    public void SetViewportSize_IgnoresAMinimizedWindow()
    {
        Camera camera = CreateCamera();
        camera.SetViewportSize(1280, 720);

        camera.SetViewportSize(0, 0);

        Assert.Equal(1280f / 720f, camera.AspectRatio, 1e-6f);
    }

    [Fact]
    public void FullPipeline_PutsTheTargetAtTheCenterOfTheScreen()
    {
        Camera camera = CreateCamera();

        Vector3 ndc = TestMath.ToNormalized(camera.Target, camera.ViewMatrix * camera.ProjectionMatrix);

        Assert.Equal(0f, ndc.X, 1e-5f);
        Assert.Equal(0f, ndc.Y, 1e-5f);
        Assert.InRange(ndc.Z, 0f, 1f);
    }

    [Fact]
    public void WorldToPixel_PutsTheTargetAtTheCenterOfTheImage()
    {
        Camera camera = CreateCamera();
        camera.SetViewportSize(1280, 720);

        Vector2 pixel = camera.WorldToPixel(camera.Target, 1280, 720);

        Assert.Equal(640f, pixel.X, 1e-2f);
        Assert.Equal(360f, pixel.Y, 1e-2f);
    }

    [Fact]
    public void WorldToPixel_HasItsOriginAtTheBottomLeftCorner()
    {
        var camera = new Camera { Position = new Vector3(0f, 0f, 5f), Target = Vector3.Zero };
        camera.SetViewportSize(1280, 720);
        float top = 5f * MathF.Tan(float.DegreesToRadians(camera.FieldOfViewDegrees) / 2f);
        float right = top * (1280f / 720f);

        Vector2 topRight = camera.WorldToPixel(new Vector3(right, top, 0f), 1280, 720);
        Vector2 bottomLeft = camera.WorldToPixel(new Vector3(-right, -top, 0f), 1280, 720);

        Assert.Equal(1280f, topRight.X, 1e-2f);
        Assert.Equal(720f, topRight.Y, 1e-2f);
        Assert.Equal(0f, bottomLeft.X, 1e-2f);
        Assert.Equal(0f, bottomLeft.Y, 1e-2f);
    }
}
