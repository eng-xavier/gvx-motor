using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class GameObjectTests
{
    private static GameObject NewObject(string name = "Objeto") => new GameScene().CreateObject(name);

    private sealed class TestComponent : Component;

    [Fact]
    public void New_KeepsTheNameAndStartsAtTheOrigin()
    {
        GameObject gameObject = NewObject("Silla");

        Assert.Equal("Silla", gameObject.Name);
        Assert.Equal(System.Numerics.Matrix4x4.Identity, gameObject.Transform.LocalMatrix);
        Assert.Empty(gameObject.Components);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Name_RejectsBlank(string name)
    {
        GameObject gameObject = NewObject("Silla");

        Assert.Throws<ArgumentException>(() => gameObject.Name = name);
        Assert.Equal("Silla", gameObject.Name);
    }

    [Fact]
    public void AddComponent_LinksBothSides()
    {
        GameObject gameObject = NewObject();
        var component = new TestComponent();

        TestComponent returned = gameObject.AddComponent(component);

        Assert.Same(component, returned);
        Assert.Same(gameObject, component.Owner);
        Assert.Same(component, Assert.Single(gameObject.Components));
    }

    [Fact]
    public void AddComponent_RejectsAComponentThatAlreadyHasAnOwner()
    {
        GameObject first = NewObject("Primero");
        var component = first.AddComponent(new TestComponent());

        Assert.Throws<InvalidOperationException>(() => NewObject("Segundo").AddComponent(component));
        Assert.Same(first, component.Owner);
    }

    [Fact]
    public void GetComponent_FindsByTypeOrReturnsNull()
    {
        GameObject gameObject = NewObject();
        var meshRenderer = gameObject.AddComponent(new MeshRenderer(Primitives.CreateCube()));

        Assert.Same(meshRenderer, gameObject.GetComponent<MeshRenderer>());
        Assert.Null(gameObject.GetComponent<TestComponent>());
    }

    [Fact]
    public void BoundsMatrix_TurnsAUnitCubeIntoTheBoxOfTheMesh()
    {
        GameObject gameObject = NewObject();
        var meshRenderer = gameObject.AddComponent(new MeshRenderer(Primitives.CreateSphere(radius: 2f)));
        gameObject.Transform.Position = new System.Numerics.Vector3(10f, 0f, 0f);

        // La esquina (+0,5; +0,5; +0,5) del cubo unidad pasa a la de la caja de la esfera, de radio 2, en su sitio.
        TestMath.AssertClose(
            new System.Numerics.Vector3(12f, 2f, 2f),
            System.Numerics.Vector3.Transform(new System.Numerics.Vector3(0.5f), meshRenderer.BoundsMatrix),
            tolerance: 0.01f);
    }

    [Fact]
    public void BoundsMatrix_OfAFlatMesh_IsFlat()
    {
        var meshRenderer = NewObject().AddComponent(new MeshRenderer(Primitives.CreatePlane()));

        TestMath.AssertClose(
            new System.Numerics.Vector3(0.5f, 0f, 0.5f),
            System.Numerics.Vector3.Transform(new System.Numerics.Vector3(0.5f), meshRenderer.BoundsMatrix));
    }

    [Fact]
    public void BoundsMatrix_FollowsTheParent()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new System.Numerics.Vector3(5f, 0f, 0f);
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent);
        var meshRenderer = child.AddComponent(new MeshRenderer(Primitives.CreateCube()));

        parent.Transform.Position = new System.Numerics.Vector3(7f, 0f, 0f);

        TestMath.AssertClose(
            new System.Numerics.Vector3(2.5f, 0.5f, 0.5f),
            System.Numerics.Vector3.Transform(new System.Numerics.Vector3(0.5f), meshRenderer.BoundsMatrix));
    }

    [Fact]
    public void MeshRenderer_RequiresAMesh()
    {
        Assert.Throws<ArgumentNullException>(() => new MeshRenderer(null!));
    }
}
