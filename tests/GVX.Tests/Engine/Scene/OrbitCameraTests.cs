using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class OrbitCameraTests
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly Vector3 Target = new(1f, 2f, 3f);

    private static OrbitCamera CreateOrbit(float distance = 6f, float azimuth = 35f, float elevation = 25f)
    {
        var orbit = new OrbitCamera(Target, distance, azimuth, elevation);
        orbit.Camera.SetViewportSize(Width, Height);
        return orbit;
    }

    [Theory]
    [InlineData(0f, 0f, 0f, 0f, 1f)]
    [InlineData(90f, 0f, 1f, 0f, 0f)]
    [InlineData(180f, 0f, 0f, 0f, -1f)]
    [InlineData(270f, 0f, -1f, 0f, 0f)]
    public void Constructor_PlacesTheCameraAccordingToTheAzimuth(float azimuth, float elevation, float x, float y, float z)
    {
        OrbitCamera orbit = CreateOrbit(distance: 5f, azimuth, elevation);

        TestMath.AssertClose(Target + (new Vector3(x, y, z) * 5f), orbit.Camera.Position, 1e-4f);
    }

    [Fact]
    public void Constructor_PositiveElevationIsAboveTheTarget()
    {
        OrbitCamera orbit = CreateOrbit(distance: 5f, azimuth: 0f, elevation: 30f);

        Assert.Equal(Target.Y + (5f * 0.5f), orbit.Camera.Position.Y, 1e-4f);
    }

    [Fact]
    public void Constructor_LimitsTheDistanceAndTheElevation()
    {
        var orbit = new OrbitCamera(Target, distance: 0f, azimuthDegrees: 0f, elevationDegrees: 120f);

        Assert.Equal(OrbitCamera.MinDistance, orbit.Distance);
        Assert.Equal(OrbitCamera.MaxElevationDegrees, orbit.ElevationDegrees);
    }

    [Fact]
    public void Camera_LooksAtTheTarget()
    {
        OrbitCamera orbit = CreateOrbit();

        Assert.Equal(Target, orbit.Camera.Target);
        Vector2 pixel = orbit.Camera.WorldToPixel(Target, Width, Height);
        Assert.Equal(Width / 2f, pixel.X, 1e-2f);
        Assert.Equal(Height / 2f, pixel.Y, 1e-2f);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(90f, 0f)]
    [InlineData(-200f, 40f)]
    [InlineData(725f, -60f)]
    public void Orbit_KeepsTheDistanceAndTheTarget(float azimuth, float elevation)
    {
        OrbitCamera orbit = CreateOrbit();

        orbit.Orbit(azimuth, elevation);

        Assert.Equal(6f, Vector3.Distance(orbit.Camera.Position, orbit.Target), 1e-4f);
        Assert.Equal(Target, orbit.Target);
    }

    [Theory]
    [InlineData(1000f, OrbitCamera.MaxElevationDegrees)]
    [InlineData(-1000f, -OrbitCamera.MaxElevationDegrees)]
    public void Orbit_LimitsTheElevation(float change, float expected)
    {
        OrbitCamera orbit = CreateOrbit();

        orbit.Orbit(0f, change);

        Assert.Equal(expected, orbit.ElevationDegrees);
    }

    [Theory]
    [InlineData(1000f)]
    [InlineData(-1000f)]
    public void Orbit_NeverTurnsTheViewUpsideDown(float change)
    {
        OrbitCamera orbit = CreateOrbit();

        orbit.Orbit(0f, change);

        // Un punto por encima del objetivo debe seguir viéndose por encima del centro de la pantalla.
        Vector3 inView = Vector3.Transform(Target + Vector3.UnitY, orbit.Camera.ViewMatrix);
        Assert.True(float.IsFinite(inView.Y));
        Assert.True(inView.Y > 0f, $"La vista se dio la vuelta: Y = {inView.Y}.");
    }

    [Theory]
    [InlineData(340f, 40f, 20f)]
    [InlineData(10f, -30f, 340f)]
    [InlineData(0f, 720f, 0f)]
    public void Orbit_KeepsTheAzimuthBetween0And360(float start, float change, float expected)
    {
        OrbitCamera orbit = CreateOrbit(azimuth: start);

        orbit.Orbit(change, 0f);

        Assert.Equal(expected, orbit.AzimuthDegrees, 1e-3f);
    }

    [Fact]
    public void OrbitByPixels_DraggingRightMovesWhatIsInFrontToTheRight()
    {
        OrbitCamera orbit = CreateOrbit();
        // Un punto entre la cámara y el objetivo: está "delante" del centro de giro.
        Vector3 nearPoint = Target + (Vector3.Normalize(orbit.Camera.Position - Target) * 2f);
        float before = orbit.Camera.WorldToPixel(nearPoint, Width, Height).X;

        orbit.OrbitByPixels(50f, 0f);

        Assert.True(orbit.Camera.WorldToPixel(nearPoint, Width, Height).X > before);
    }

    [Fact]
    public void OrbitByPixels_DraggingDownRaisesTheCamera()
    {
        OrbitCamera orbit = CreateOrbit(elevation: 10f);

        orbit.OrbitByPixels(0f, 50f);

        Assert.Equal(10f + (50f * OrbitCamera.DegreesPerPixel), orbit.ElevationDegrees, 1e-4f);
    }

    [Theory]
    [InlineData(100f, 0f)]
    [InlineData(0f, 100f)]
    [InlineData(-37f, 58f)]
    public void PanByPixels_APointAtTheTargetDistanceFollowsTheCursor(float deltaX, float deltaY)
    {
        OrbitCamera orbit = CreateOrbit();
        Vector2 before = orbit.Camera.WorldToPixel(Target, Width, Height);

        orbit.PanByPixels(deltaX, deltaY, Height);

        // La Y del ratón crece hacia abajo y la de OpenGL, hacia arriba.
        Vector2 after = orbit.Camera.WorldToPixel(Target, Width, Height);
        Assert.Equal(before.X + deltaX, after.X, 0.05f);
        Assert.Equal(before.Y - deltaY, after.Y, 0.05f);
    }

    [Fact]
    public void PanByPixels_KeepsTheDistanceAndTheAngles()
    {
        OrbitCamera orbit = CreateOrbit();
        Vector3 viewOffset = orbit.Camera.Position - orbit.Target;

        orbit.PanByPixels(120f, -80f, Height);

        TestMath.AssertClose(viewOffset, orbit.Camera.Position - orbit.Target, 1e-3f);
        Assert.Equal(6f, orbit.Distance);
        Assert.Equal(35f, orbit.AzimuthDegrees);
        Assert.Equal(25f, orbit.ElevationDegrees);
    }

    [Fact]
    public void PanByPixels_MovesSidewaysOnly()
    {
        OrbitCamera orbit = CreateOrbit();
        Vector3 forward = Vector3.Normalize(orbit.Target - orbit.Camera.Position);

        orbit.PanByPixels(120f, -80f, Height);

        Vector3 movement = orbit.Target - Target;
        Assert.True(movement.Length() > 0f);
        Assert.Equal(0f, Vector3.Dot(movement, forward), 1e-4f);
    }

    [Fact]
    public void PanByPixels_MovesMoreWhenFartherAway()
    {
        OrbitCamera near = CreateOrbit(distance: 2f);
        OrbitCamera far = CreateOrbit(distance: 20f);

        near.PanByPixels(100f, 0f, Height);
        far.PanByPixels(100f, 0f, Height);

        Assert.Equal(10f * Vector3.Distance(near.Target, Target), Vector3.Distance(far.Target, Target), 1e-3f);
    }

    [Fact]
    public void PanByPixels_IgnoresAMinimizedWindow()
    {
        OrbitCamera orbit = CreateOrbit();

        orbit.PanByPixels(100f, 100f, viewportHeight: 0);

        Assert.Equal(Target, orbit.Target);
    }

    [Fact]
    public void Zoom_PositiveStepsMoveCloserAndNegativeStepsMoveAway()
    {
        OrbitCamera orbit = CreateOrbit(distance: 10f);

        orbit.Zoom(1f);
        Assert.Equal(10f * OrbitCamera.ZoomFactorPerStep, orbit.Distance, 1e-4f);

        orbit.Zoom(-2f);
        Assert.Equal(10f / OrbitCamera.ZoomFactorPerStep, orbit.Distance, 1e-4f);
    }

    [Fact]
    public void Zoom_RespectsTheLimits()
    {
        OrbitCamera orbit = CreateOrbit();

        orbit.Zoom(1000f);
        Assert.Equal(OrbitCamera.MinDistance, orbit.Distance);

        orbit.Zoom(-1000f);
        Assert.Equal(OrbitCamera.MaxDistance, orbit.Distance);
    }

    [Fact]
    public void Zoom_KeepsTheTargetAndTheDirection()
    {
        OrbitCamera orbit = CreateOrbit();
        Vector3 direction = Vector3.Normalize(orbit.Camera.Position - Target);

        orbit.Zoom(3f);

        Assert.Equal(Target, orbit.Target);
        TestMath.AssertClose(direction, Vector3.Normalize(orbit.Camera.Position - Target), 1e-4f);
        Assert.Equal(orbit.Distance, Vector3.Distance(orbit.Camera.Position, Target), 1e-4f);
    }

    [Fact]
    public void Frame_ChangesTheTargetAndTheDistanceButKeepsTheAngles()
    {
        OrbitCamera orbit = CreateOrbit();
        orbit.PanByPixels(300f, 200f, Height);
        orbit.Zoom(5f);

        orbit.Frame(Vector3.Zero, 8f);

        Assert.Equal(Vector3.Zero, orbit.Target);
        Assert.Equal(8f, orbit.Distance);
        Assert.Equal(35f, orbit.AzimuthDegrees);
        Assert.Equal(25f, orbit.ElevationDegrees);
        Assert.Equal(Vector3.Zero, orbit.Camera.Target);
    }

    [Theory]
    [InlineData(0f, OrbitCamera.MinDistance)]
    [InlineData(1000f, OrbitCamera.MaxDistance)]
    public void Frame_RespectsTheDistanceLimits(float distance, float expected)
    {
        OrbitCamera orbit = CreateOrbit();

        orbit.Frame(Vector3.Zero, distance);

        Assert.Equal(expected, orbit.Distance);
    }

    [Fact]
    public void DistanceLimits_KeepTheSceneBetweenTheClippingPlanes()
    {
        var camera = new Camera();
        float gridCornerDistance = 0f;
        foreach (Vertex vertex in Primitives.CreateGrid().Vertices)
        {
            gridCornerDistance = float.Max(gridCornerDistance, vertex.Position.Length());
        }

        float cubeHalfDiagonal = MathF.Sqrt(3f) / 2f;

        Assert.True(OrbitCamera.MinDistance - cubeHalfDiagonal > camera.NearPlane, "De cerca, el plano cercano cortaría el cubo.");
        Assert.True(OrbitCamera.MaxDistance + gridCornerDistance < camera.FarPlane, "De lejos, el plano lejano cortaría la cuadrícula.");
    }
}
