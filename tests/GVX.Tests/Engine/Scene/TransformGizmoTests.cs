using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class TransformGizmoTests
{
    private const int Width = 800;
    private const int Height = 600;

    // Una vista en diagonal desde lejos: desde aquí se ven bien los tres ejes.
    private static Camera CreateCamera()
    {
        var camera = new Camera { Position = new Vector3(4f, 3f, 5f), Target = Vector3.Zero };
        camera.SetViewportSize(Width, Height);
        return camera;
    }

    private static GameObject NewObject() => new GameScene().CreateObject("Objeto");

    // El rayo que sale del píxel donde se ve un punto del mundo: como poner ahí el ratón.
    private static Ray RayThrough(Camera camera, Vector3 point) =>
        camera.PixelToRay(camera.WorldToPixel(point, Width, Height), Width, Height);

    private static Vector2 Tip(TransformGizmo gizmo, GameObject gameObject, Camera camera, GizmoAxis axis)
    {
        IReadOnlyList<Vector3> handle = gizmo.GetHandle(gameObject, camera, axis);
        return camera.WorldToPixel(handle[^1], Width, Height);
    }

    [Theory]
    [InlineData(GizmoAxis.X)]
    [InlineData(GizmoAxis.Y)]
    [InlineData(GizmoAxis.Z)]
    public void HitTest_AtTheTipOfAHandle_FindsIt(GizmoAxis axis)
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();

        Assert.Equal(axis, gizmo.HitTest(gameObject, camera, Tip(gizmo, gameObject, camera, axis), Width, Height));
    }

    [Fact]
    public void HitTest_FarFromTheHandles_FindsNothing()
    {
        var gizmo = new TransformGizmo();

        Assert.Equal(GizmoAxis.None, gizmo.HitTest(NewObject(), CreateCamera(), new Vector2(5f, 5f), Width, Height));
    }

    [Fact]
    public void HitTest_RespectsTheDistanceInPixels()
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        Vector2 tip = Tip(gizmo, gameObject, camera, GizmoAxis.Y);

        // El asa Y se ve vertical: a su lado, a la distancia justa, se coge; un poco más allá, no.
        Vector2 middle = tip + ((camera.WorldToPixel(Vector3.Zero, Width, Height) - tip) * 0.25f);
        Assert.Equal(GizmoAxis.Y, gizmo.HitTest(gameObject, camera, middle + new Vector2(TransformGizmo.HitDistancePixels - 2f, 0f), Width, Height));
        Assert.Equal(GizmoAxis.None, gizmo.HitTest(gameObject, camera, middle + new Vector2(TransformGizmo.HitDistancePixels + 3f, 0f), Width, Height));
    }

    [Fact]
    public void HitTest_InRotateMode_FindsTheRings()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Rotate };
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();

        IReadOnlyList<Vector3> ring = gizmo.GetHandle(gameObject, camera, GizmoAxis.Y);
        Vector2 onRing = camera.WorldToPixel(ring[ring.Count / 4], Width, Height);

        Assert.Equal(GizmoAxis.Y, gizmo.HitTest(gameObject, camera, onRing, Width, Height));
    }

    [Fact]
    public void HitTest_BehindTheCamera_FindsNothing()
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        gameObject.Transform.Position = new Vector3(8f, 6f, 10f);

        Assert.Equal(GizmoAxis.None, gizmo.HitTest(gameObject, CreateCamera(), new Vector2(Width / 2f, Height / 2f), Width, Height));
    }

    [Fact]
    public void Handles_KeepTheirSizeOnScreen()
    {
        var gizmo = new TransformGizmo();
        Camera camera = CreateCamera();
        GameObject near = NewObject();
        GameObject far = NewObject();
        far.Transform.Position = new Vector3(-8f, -6f, -10f);

        float nearSize = Vector2.Distance(camera.WorldToPixel(near.WorldPosition, Width, Height), Tip(gizmo, near, camera, GizmoAxis.Y));
        float farSize = Vector2.Distance(camera.WorldToPixel(far.WorldPosition, Width, Height), Tip(gizmo, far, camera, GizmoAxis.Y));

        Assert.Equal(nearSize, farSize, nearSize * 0.25f);
        Assert.Equal(Height * TransformGizmo.ScreenSizeFraction, nearSize, nearSize * 0.25f);
    }

    [Fact]
    public void Move_FollowsTheMouseAlongTheAxis()
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();

        Assert.True(gizmo.BeginDrag(gameObject, camera, GizmoAxis.X, RayThrough(camera, new Vector3(0.5f, 0f, 0f))));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(2f, 0f, 0f)));

        TestMath.AssertClose(new Vector3(1.5f, 0f, 0f), gameObject.Transform.Position, tolerance: 0.01f);
    }

    [Theory]
    [InlineData(GizmoAxis.X)]
    [InlineData(GizmoAxis.Y)]
    [InlineData(GizmoAxis.Z)]
    public void Move_OnlyChangesThatAxis_EvenIfTheMouseLeavesIt(GizmoAxis axis)
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        gizmo.BeginDrag(gameObject, camera, axis, RayThrough(camera, gizmo.GetDirection(gameObject, axis) * 0.5f));

        gizmo.UpdateDrag(RayThrough(camera, new Vector3(1.3f, 0.7f, -0.4f)));

        Vector3 p = gameObject.Transform.Position;
        Assert.Equal(axis == GizmoAxis.X, p.X != 0f);
        Assert.Equal(axis == GizmoAxis.Y, p.Y != 0f);
        Assert.Equal(axis == GizmoAxis.Z, p.Z != 0f);
    }

    [Fact]
    public void Move_AChild_ChangesItsPositionRespectToItsParent()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(1f, 0f, 0f);
        parent.Transform.RotationDegrees = new Vector3(0f, 90f, 0f);
        parent.Transform.Scale = new Vector3(2f);
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent, keepWorldTransform: false);
        Camera camera = CreateCamera();
        Vector3 start = child.WorldPosition;
        var gizmo = new TransformGizmo();

        gizmo.BeginDrag(child, camera, GizmoAxis.Y, RayThrough(camera, start + new Vector3(0f, 0.5f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, start + new Vector3(0f, 1.5f, 0f)));

        // Un metro en el mundo son medio en su espacio, porque el padre tiene escala 2.
        TestMath.AssertClose(start + Vector3.UnitY, child.WorldPosition, tolerance: 0.01f);
        Assert.Equal(0.5f, child.Transform.Position.Y, 0.01f);
    }

    [Fact]
    public void Rotate_FollowsTheAngleOfTheMouse()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Rotate };
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();

        // Sobre el suelo, de X hacia -Z es un giro positivo alrededor de Y.
        gizmo.BeginDrag(gameObject, camera, GizmoAxis.Y, RayThrough(camera, new Vector3(1f, 0f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(0f, 0f, -1f)));

        TestMath.AssertClose(new Vector3(0f, 90f, 0f), gameObject.Transform.RotationDegrees, tolerance: 0.5f);
    }

    [Fact]
    public void Rotate_AddsToTheRotationItAlreadyHad()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Rotate };
        GameObject gameObject = NewObject();
        gameObject.Transform.RotationDegrees = new Vector3(0f, 30f, 0f);
        Camera camera = CreateCamera();

        gizmo.BeginDrag(gameObject, camera, GizmoAxis.Y, RayThrough(camera, new Vector3(1f, 0f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(0f, 0f, -1f)));

        TestMath.AssertClose(new Vector3(0f, 120f, 0f), gameObject.Transform.RotationDegrees, tolerance: 0.5f);
    }

    [Fact]
    public void Rotate_UsesTheWorldAxis_EvenWithARotatedObject()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Rotate };
        GameObject gameObject = NewObject();
        gameObject.Transform.RotationDegrees = new Vector3(0f, 0f, 90f);
        Camera camera = CreateCamera();
        Vector3 before = Vector3.Transform(Vector3.UnitY, gameObject.WorldMatrix);

        gizmo.BeginDrag(gameObject, camera, GizmoAxis.Y, RayThrough(camera, new Vector3(1f, 0f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(0f, 0f, -1f)));

        // Lo que apuntaba a -X gira 90 grados alrededor de la Y del mundo y pasa a apuntar a +Z.
        TestMath.AssertClose(new Vector3(before.Z, before.Y, -before.X), Vector3.Transform(Vector3.UnitY, gameObject.WorldMatrix), tolerance: 0.02f);
    }

    [Fact]
    public void Rotate_ARotatedChild_TurnsAroundTheWorldAxis()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.RotationDegrees = new Vector3(90f, 0f, 0f);
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent, keepWorldTransform: false);
        Camera camera = CreateCamera();
        var gizmo = new TransformGizmo { Mode = GizmoMode.Rotate };

        Vector3 before = Vector3.TransformNormal(Vector3.UnitX, child.WorldMatrix);
        gizmo.BeginDrag(child, camera, GizmoAxis.Y, RayThrough(camera, new Vector3(1f, 0f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(0f, 0f, -1f)));

        // Una X del mundo girada 90 grados alrededor de la Y del mundo apunta a -Z.
        TestMath.AssertClose(new Vector3(0f, 0f, -before.X), Vector3.TransformNormal(Vector3.UnitX, child.WorldMatrix), tolerance: 0.02f);
    }

    [Fact]
    public void Scale_GrowsWithTheDistanceAlongTheHandle()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Scale };
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        IReadOnlyList<Vector3> handle = gizmo.GetHandle(gameObject, camera, GizmoAxis.X);
        float length = handle[^1].Length();

        // Arrastrar una longitud de asa entera duplica la escala.
        gizmo.BeginDrag(gameObject, camera, GizmoAxis.X, RayThrough(camera, new Vector3(length, 0f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(2f * length, 0f, 0f)));

        TestMath.AssertClose(new Vector3(2f, 1f, 1f), gameObject.Transform.Scale, tolerance: 0.02f);
    }

    [Fact]
    public void Scale_NeverCrossesZero()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Scale };
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        gizmo.BeginDrag(gameObject, camera, GizmoAxis.X, RayThrough(camera, new Vector3(0.5f, 0f, 0f)));

        gizmo.UpdateDrag(RayThrough(camera, new Vector3(-20f, 0f, 0f)));

        Assert.Equal(TransformGizmo.MinScaleFactor, gameObject.Transform.Scale.X, 0.0001f);
    }

    [Fact]
    public void Scale_UsesTheAxesOfTheObject()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Scale };
        GameObject gameObject = NewObject();
        gameObject.Transform.RotationDegrees = new Vector3(0f, 90f, 0f);

        TestMath.AssertClose(-Vector3.UnitZ, gizmo.GetDirection(gameObject, GizmoAxis.X));
    }

    [Theory]
    [InlineData(GizmoMode.Move)]
    [InlineData(GizmoMode.Rotate)]
    public void MoveAndRotate_UseTheAxesOfTheWorld(GizmoMode mode)
    {
        var gizmo = new TransformGizmo { Mode = mode };
        GameObject gameObject = NewObject();
        gameObject.Transform.RotationDegrees = new Vector3(0f, 90f, 0f);

        Assert.Equal(Vector3.UnitX, gizmo.GetDirection(gameObject, GizmoAxis.X));
    }

    [Fact]
    public void GetDirection_WithZeroScale_FallsBackToTheWorld()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Scale };
        GameObject gameObject = NewObject();
        gameObject.Transform.Scale = Vector3.Zero;

        Assert.Equal(Vector3.UnitY, gizmo.GetDirection(gameObject, GizmoAxis.Y));
    }

    [Fact]
    public void GetDirection_RejectsNone()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TransformGizmo().GetDirection(NewObject(), GizmoAxis.None));
    }

    [Fact]
    public void BeginDrag_WithAParentOfZeroScale_IsRefused()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Scale = Vector3.Zero;
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent, keepWorldTransform: false);
        Camera camera = CreateCamera();
        var gizmo = new TransformGizmo();

        Assert.False(gizmo.BeginDrag(child, camera, GizmoAxis.X, RayThrough(camera, new Vector3(1f, 0f, 0f))));
        Assert.False(gizmo.IsDragging);
    }

    [Fact]
    public void BeginDrag_WithARayAlongTheAxis_IsRefused()
    {
        var gizmo = new TransformGizmo();

        Assert.False(gizmo.BeginDrag(NewObject(), CreateCamera(), GizmoAxis.X, new Ray(new Vector3(5f, 0f, 0f), -Vector3.UnitX)));
    }

    [Fact]
    public void UpdateDrag_WithARayAlongTheAxis_DoesNotJump()
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        gizmo.BeginDrag(gameObject, camera, GizmoAxis.X, RayThrough(camera, new Vector3(0.5f, 0f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(1f, 0f, 0f)));
        Vector3 position = gameObject.Transform.Position;

        gizmo.UpdateDrag(new Ray(new Vector3(5f, 0f, 0f), -Vector3.UnitX));

        Assert.Equal(position, gameObject.Transform.Position);
    }

    [Fact]
    public void UpdateDrag_WithARingSeenEdgeOn_DoesNotJump()
    {
        var gizmo = new TransformGizmo { Mode = GizmoMode.Rotate };
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        gizmo.BeginDrag(gameObject, camera, GizmoAxis.Y, RayThrough(camera, new Vector3(1f, 0f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(0f, 0f, -1f)));
        Quaternion rotation = gameObject.Transform.Rotation;

        gizmo.UpdateDrag(new Ray(new Vector3(0f, 0f, 5f), -Vector3.UnitZ));

        Assert.Equal(rotation, gameObject.Transform.Rotation);
    }

    [Fact]
    public void AWholeDrag_DoesNotAccumulateErrors()
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        gizmo.BeginDrag(gameObject, camera, GizmoAxis.X, RayThrough(camera, new Vector3(0.5f, 0f, 0f)));

        for (int i = 0; i < 500; i++)
        {
            gizmo.UpdateDrag(RayThrough(camera, new Vector3(0.5f + (i * 0.01f), 0f, 0f)));
        }

        gizmo.UpdateDrag(RayThrough(camera, new Vector3(0.5f, 0f, 0f)));

        // Volver al punto de partida deja el objeto casi donde estaba: cada paso calcula desde el inicio, no desde el anterior.
        TestMath.AssertClose(Vector3.Zero, gameObject.Transform.Position, tolerance: 0.005f);
    }

    [Fact]
    public void EndDrag_ReturnsHowItWasAndStops()
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        TransformState before = gameObject.Transform.Capture();
        gizmo.BeginDrag(gameObject, camera, GizmoAxis.X, RayThrough(camera, new Vector3(0.5f, 0f, 0f)));
        Assert.Same(gameObject, gizmo.Target);
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(1f, 0f, 0f)));

        Assert.Equal(before, gizmo.EndDrag());

        Assert.False(gizmo.IsDragging);
        Assert.Null(gizmo.Target);
        Vector3 position = gameObject.Transform.Position;
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(3f, 0f, 0f)));
        Assert.Equal(position, gameObject.Transform.Position);
    }

    [Fact]
    public void CancelDrag_LeavesItAsItWas()
    {
        var gizmo = new TransformGizmo();
        GameObject gameObject = NewObject();
        Camera camera = CreateCamera();
        TransformState before = gameObject.Transform.Capture();
        gizmo.BeginDrag(gameObject, camera, GizmoAxis.X, RayThrough(camera, new Vector3(0.5f, 0f, 0f)));
        gizmo.UpdateDrag(RayThrough(camera, new Vector3(2f, 0f, 0f)));

        gizmo.CancelDrag();

        Assert.False(gizmo.IsDragging);
        Assert.Equal(before, gameObject.Transform.Capture());
    }

    [Fact]
    public void CancelDrag_WithoutADrag_DoesNothing()
    {
        var gizmo = new TransformGizmo();

        gizmo.CancelDrag();

        Assert.False(gizmo.IsDragging);
    }
}
