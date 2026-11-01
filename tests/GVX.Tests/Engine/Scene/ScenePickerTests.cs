using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class ScenePickerTests
{
    // Mirando hacia -Z desde lejos: el rayo atraviesa el origen.
    private static readonly Ray DownZ = new(new Vector3(0f, 0f, 10f), -Vector3.UnitZ);

    private static GameObject AddCube(GameScene scene, string name, Vector3 position)
    {
        GameObject cube = scene.CreateObject(name);
        cube.Transform.Position = position;
        cube.AddComponent(new MeshRenderer(Primitives.CreateCube()));
        return cube;
    }

    [Fact]
    public void EmptyScene_PicksNothing()
    {
        Assert.Null(ScenePicker.Pick(new GameScene(), DownZ));
    }

    [Fact]
    public void RayThroughACube_PicksIt()
    {
        var scene = new GameScene();
        GameObject cube = AddCube(scene, "Cubo", Vector3.Zero);

        Assert.Same(cube, ScenePicker.Pick(scene, DownZ));
    }

    [Fact]
    public void RayThatMisses_PicksNothing()
    {
        var scene = new GameScene();
        AddCube(scene, "Cubo", new Vector3(5f, 0f, 0f));

        Assert.Null(ScenePicker.Pick(scene, DownZ));
    }

    [Fact]
    public void RayPointingAway_PicksNothing()
    {
        var scene = new GameScene();
        AddCube(scene, "Cubo", Vector3.Zero);

        Assert.Null(ScenePicker.Pick(scene, new Ray(new Vector3(0f, 0f, 10f), Vector3.UnitZ)));
    }

    [Theory]
    [InlineData(0.49f, true)]
    [InlineData(0.51f, false)]
    public void TheEdgeOfTheCube_IsWhereTheHitEnds(float x, bool hits)
    {
        var scene = new GameScene();
        AddCube(scene, "Cubo", Vector3.Zero);

        GameObject? picked = ScenePicker.Pick(scene, new Ray(new Vector3(x, 0f, 10f), -Vector3.UnitZ));

        Assert.Equal(hits, picked is not null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNearest_WinsWhateverTheOrder(bool nearestFirst)
    {
        var scene = new GameScene();
        GameObject near;
        GameObject far;
        if (nearestFirst)
        {
            near = AddCube(scene, "Cerca", new Vector3(0f, 0f, 3f));
            far = AddCube(scene, "Lejos", Vector3.Zero);
        }
        else
        {
            far = AddCube(scene, "Lejos", Vector3.Zero);
            near = AddCube(scene, "Cerca", new Vector3(0f, 0f, 3f));
        }

        Assert.Same(near, ScenePicker.Pick(scene, DownZ));
        Assert.NotSame(far, ScenePicker.Pick(scene, DownZ));
    }

    [Fact]
    public void AnObjectWithoutMesh_CannotBePicked()
    {
        var scene = new GameScene();
        scene.CreateObject("Vacío");

        Assert.Null(ScenePicker.Pick(scene, DownZ));
    }

    [Fact]
    public void Position_RotationAndScale_AreUsed()
    {
        var scene = new GameScene();
        GameObject plane = scene.CreateObject("Plano");
        plane.AddComponent(new MeshRenderer(Primitives.CreatePlane()));
        plane.Transform.Position = new Vector3(3f, 0f, 0f);
        plane.Transform.RotationDegrees = new Vector3(90f, 0f, 0f);
        plane.Transform.Scale = new Vector3(4f, 1f, 4f);

        // Girado 90 grados en X, el plano mira hacia +Z, ocupa de X = 1 a X = 5, y se ve de frente.
        Assert.Same(plane, ScenePicker.Pick(scene, new Ray(new Vector3(1.5f, 0f, 10f), -Vector3.UnitZ)));
        Assert.Null(ScenePicker.Pick(scene, new Ray(new Vector3(0.5f, 0f, 10f), -Vector3.UnitZ)));
    }

    [Fact]
    public void TheBackOfAPlane_CannotBePicked()
    {
        // Lo mismo que al dibujar: por debajo, un plano no se ve.
        var scene = new GameScene();
        GameObject plane = scene.CreateObject("Plano");
        plane.AddComponent(new MeshRenderer(Primitives.CreatePlane()));

        Assert.Same(plane, ScenePicker.Pick(scene, new Ray(new Vector3(0f, 5f, 0f), -Vector3.UnitY)));
        Assert.Null(ScenePicker.Pick(scene, new Ray(new Vector3(0f, -5f, 0f), Vector3.UnitY)));
    }

    [Fact]
    public void AMirroredPlane_IsStillPickedFromAbove()
    {
        var scene = new GameScene();
        GameObject plane = scene.CreateObject("Plano");
        plane.AddComponent(new MeshRenderer(Primitives.CreatePlane()));
        plane.Transform.Scale = new Vector3(-1f, 1f, 1f);

        Assert.Same(plane, ScenePicker.Pick(scene, new Ray(new Vector3(0.1f, 5f, 0.1f), -Vector3.UnitY)));
        Assert.Null(ScenePicker.Pick(scene, new Ray(new Vector3(0.1f, -5f, 0.1f), Vector3.UnitY)));
    }

    [Fact]
    public void ACubeWithZeroScale_CannotBePicked()
    {
        var scene = new GameScene();
        GameObject cube = AddCube(scene, "Cubo", Vector3.Zero);
        cube.Transform.Scale = Vector3.Zero;

        Assert.Null(ScenePicker.Pick(scene, DownZ));
    }

    [Fact]
    public void AChild_IsPickedWhereItIsInTheWorld()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(5f, 0f, 0f);
        GameObject child = AddCube(scene, "Hijo", new Vector3(0f, 0f, 0f));
        child.SetParent(parent, keepWorldTransform: false);

        Assert.Null(ScenePicker.Pick(scene, DownZ));
        Assert.Same(child, ScenePicker.Pick(scene, new Ray(new Vector3(5f, 0f, 10f), -Vector3.UnitZ)));
    }

    [Fact]
    public void InsideASphere_ItsFrontFacesAreBehindTheOrigin()
    {
        // Desde dentro solo se ven caras traseras, que no se dibujan: no se elige.
        var scene = new GameScene();
        scene.CreateObject("Esfera").AddComponent(new MeshRenderer(Primitives.CreateSphere()));

        Assert.Null(ScenePicker.Pick(scene, new Ray(Vector3.Zero, Vector3.UnitX)));
    }

    [Fact]
    public void ThePointACameraShows_IsTheOnePicked()
    {
        // De la imagen al objeto: lo que se ve en un píxel es lo que elige un clic en ese píxel.
        var camera = new Camera { Position = new Vector3(3f, 4f, 6f), Target = new Vector3(1f, 0.5f, 0f) };
        camera.SetViewportSize(800, 600);
        var scene = new GameScene();
        GameObject left = AddCube(scene, "Izquierda", new Vector3(-1f, 0.5f, 0f));
        GameObject right = AddCube(scene, "Derecha", new Vector3(2f, 0.5f, 0f));

        Vector2 leftPixel = camera.WorldToPixel(left.Transform.Position, 800, 600);
        Vector2 rightPixel = camera.WorldToPixel(right.Transform.Position, 800, 600);

        Assert.Same(left, ScenePicker.Pick(scene, camera.PixelToRay(leftPixel, 800, 600)));
        Assert.Same(right, ScenePicker.Pick(scene, camera.PixelToRay(rightPixel, 800, 600)));
    }
}
