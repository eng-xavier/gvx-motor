using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class GameSceneTests
{
    [Fact]
    public void CreateObject_AddsItInOrderWithItsOwnId()
    {
        var scene = new GameScene();

        GameObject first = scene.CreateObject("A");
        GameObject second = scene.CreateObject("A");

        Assert.Equal(new[] { first, second }, scene.Objects);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Same(scene, first.Scene);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void CreateObject_RejectsBlankNames(string name)
    {
        var scene = new GameScene();

        Assert.Throws<ArgumentException>(() => scene.CreateObject(name));
        Assert.Empty(scene.Objects);
    }

    [Fact]
    public void Remove_TakesItOutOfTheScene()
    {
        var scene = new GameScene();
        GameObject keep = scene.CreateObject("Queda");
        GameObject remove = scene.CreateObject("Sale");

        Assert.True(scene.Remove(remove));

        Assert.Same(keep, Assert.Single(scene.Objects));
        Assert.Null(remove.Scene);
    }

    [Fact]
    public void Remove_ReturnsFalseIfItIsNotThere()
    {
        var scene = new GameScene();
        GameObject gameObject = scene.CreateObject("A");
        scene.Remove(gameObject);

        Assert.False(scene.Remove(gameObject));
        Assert.False(scene.Remove(new GameScene().CreateObject("De otra escena")));
    }

    [Fact]
    public void Ids_AreNotReusedAfterRemoving()
    {
        var scene = new GameScene();
        GameObject removed = scene.CreateObject("A");
        scene.Remove(removed);

        Assert.NotEqual(removed.Id, scene.CreateObject("B").Id);
    }

    [Fact]
    public void CreateUniqueName_NumbersOnlyWhatIsTaken()
    {
        var scene = new GameScene();

        Assert.Equal("Cubo", scene.CreateUniqueName("Cubo"));
        scene.CreateObject("Cubo");
        Assert.Equal("Cubo 2", scene.CreateUniqueName("Cubo"));
        scene.CreateObject("Cubo 2");
        Assert.Equal("Cubo 3", scene.CreateUniqueName("Cubo"));
        Assert.Equal("Plano", scene.CreateUniqueName("Plano"));
    }

    [Fact]
    public void CreateUniqueName_ReusesAFreedName()
    {
        var scene = new GameScene();
        scene.CreateObject("Cubo");
        GameObject second = scene.CreateObject("Cubo 2");
        scene.Remove(second);

        Assert.Equal("Cubo 2", scene.CreateUniqueName("Cubo"));
    }

    [Fact]
    public void FindFreeSpot_UsesTheStartIfNothingIsNear()
    {
        var scene = new GameScene();
        scene.CreateObject("Lejos").Transform.Position = new Vector3(10f, 0f, 0f);

        Assert.Equal(Vector3.Zero, scene.FindFreeSpot(Vector3.Zero, Vector3.UnitX));
    }

    [Fact]
    public void FindFreeSpot_SkipsEveryOccupiedSpot()
    {
        var scene = new GameScene();
        scene.CreateObject("A").Transform.Position = Vector3.Zero;
        scene.CreateObject("B").Transform.Position = new Vector3(2f, 0f, 0f);

        Assert.Equal(new Vector3(4f, 0f, 0f), scene.FindFreeSpot(Vector3.Zero, new Vector3(2f, 0f, 0f)));
    }

    [Fact]
    public void FindFreeSpot_RejectsAZeroStep()
    {
        Assert.Throws<ArgumentException>(() => new GameScene().FindFreeSpot(Vector3.Zero, Vector3.Zero));
    }

    [Fact]
    public void CountTriangles_AddsOnlyWhatIsDrawn()
    {
        var scene = new GameScene();
        scene.CreateObject("Sin malla");
        scene.CreateObject("Cubo").AddComponent(new MeshRenderer(Primitives.CreateCube()));
        scene.CreateObject("Plano").AddComponent(new MeshRenderer(Primitives.CreatePlane()));

        Assert.Equal(14, scene.CountTriangles());
    }
}
