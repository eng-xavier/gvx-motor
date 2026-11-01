using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class ParentChildTests
{
    [Fact]
    public void New_HasNoParentAndIsARoot()
    {
        var scene = new GameScene();

        GameObject gameObject = scene.CreateObject("A");

        Assert.Null(gameObject.Parent);
        Assert.Empty(gameObject.Children);
        Assert.Same(gameObject, Assert.Single(scene.Roots));
    }

    [Fact]
    public void SetParent_LinksBothSidesAndLeavesTheRoots()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        GameObject child = scene.CreateObject("Hijo");

        child.SetParent(parent);

        Assert.Same(parent, child.Parent);
        Assert.Same(child, Assert.Single(parent.Children));
        Assert.Same(parent, Assert.Single(scene.Roots));
        Assert.Equal(2, scene.Objects.Count);
    }

    [Fact]
    public void SetParent_Null_MakesItARootAgain()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent);

        child.SetParent(null);

        Assert.Null(child.Parent);
        Assert.Empty(parent.Children);
        Assert.Equal(new[] { parent, child }, scene.Roots);
    }

    [Fact]
    public void SetParent_ToAnotherParent_LeavesTheOldOne()
    {
        var scene = new GameScene();
        GameObject first = scene.CreateObject("Primero");
        GameObject second = scene.CreateObject("Segundo");
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(first);

        child.SetParent(second);

        Assert.Empty(first.Children);
        Assert.Same(child, Assert.Single(second.Children));
    }

    [Fact]
    public void SetParent_SameParent_DoesNotChangeAnything()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(5f, 0f, 0f);
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent);
        child.Transform.Position = new Vector3(1f, 2f, 3f);

        child.SetParent(parent);

        Assert.Same(child, Assert.Single(parent.Children));
        Assert.Equal(new Vector3(1f, 2f, 3f), child.Transform.Position);
    }

    [Fact]
    public void Itself_IsNotAValidParent()
    {
        GameObject gameObject = new GameScene().CreateObject("A");

        Assert.False(gameObject.CanHaveParent(gameObject));
        Assert.Throws<InvalidOperationException>(() => gameObject.SetParent(gameObject));
    }

    [Fact]
    public void ADescendant_IsNotAValidParent()
    {
        var scene = new GameScene();
        GameObject top = scene.CreateObject("Arriba");
        GameObject middle = scene.CreateObject("Medio");
        GameObject bottom = scene.CreateObject("Abajo");
        middle.SetParent(top);
        bottom.SetParent(middle);

        Assert.False(top.CanHaveParent(middle));
        Assert.False(top.CanHaveParent(bottom));
        Assert.Throws<InvalidOperationException>(() => top.SetParent(bottom));
        Assert.Null(top.Parent);
    }

    [Fact]
    public void AnObjectFromAnotherScene_IsNotAValidParent()
    {
        GameObject gameObject = new GameScene().CreateObject("A");
        GameObject foreign = new GameScene().CreateObject("B");

        Assert.False(gameObject.CanHaveParent(foreign));
        Assert.Throws<InvalidOperationException>(() => gameObject.SetParent(foreign));
    }

    [Fact]
    public void ARemovedObject_CannotChangeParent()
    {
        var scene = new GameScene();
        GameObject gameObject = scene.CreateObject("A");
        scene.Remove(gameObject);

        Assert.False(gameObject.CanHaveParent(null));
    }

    [Fact]
    public void ASibling_IsAValidParent()
    {
        var scene = new GameScene();
        GameObject top = scene.CreateObject("Arriba");
        GameObject first = scene.CreateObject("Primero");
        GameObject second = scene.CreateObject("Segundo");
        first.SetParent(top);
        second.SetParent(top);

        Assert.True(first.CanHaveParent(second));
    }

    [Fact]
    public void WorldMatrix_WithoutParent_IsTheLocalOne()
    {
        GameObject gameObject = new GameScene().CreateObject("A");
        gameObject.Transform.Position = new Vector3(1f, 2f, 3f);

        Assert.Equal(gameObject.Transform.LocalMatrix, gameObject.WorldMatrix);
    }

    [Fact]
    public void Child_FollowsItsParent()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent);
        child.Transform.Position = new Vector3(1f, 0f, 0f);

        parent.Transform.Position = new Vector3(10f, 0f, 0f);

        TestMath.AssertClose(new Vector3(11f, 0f, 0f), child.WorldPosition);
    }

    [Fact]
    public void Child_GetsTheRotationAndScaleOfItsParent()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent);
        child.Transform.Position = new Vector3(1f, 0f, 0f);

        parent.Transform.RotationDegrees = new Vector3(0f, 90f, 0f);
        parent.Transform.Scale = new Vector3(2f);

        // (1,0,0) -> escala del padre -> (2,0,0) -> giro de 90 grados en Y -> (0,0,-2).
        TestMath.AssertClose(new Vector3(0f, 0f, -2f), child.WorldPosition);
    }

    [Fact]
    public void WorldPosition_CountsEveryAncestor()
    {
        var scene = new GameScene();
        GameObject top = scene.CreateObject("Arriba");
        GameObject middle = scene.CreateObject("Medio");
        GameObject bottom = scene.CreateObject("Abajo");
        middle.SetParent(top);
        bottom.SetParent(middle);
        top.Transform.Position = new Vector3(100f, 0f, 0f);
        middle.Transform.Position = new Vector3(10f, 0f, 0f);
        bottom.Transform.Position = new Vector3(1f, 0f, 0f);

        TestMath.AssertClose(new Vector3(111f, 0f, 0f), bottom.WorldPosition);
    }

    [Fact]
    public void SetParent_KeepsTheObjectWhereItIs()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(5f, 1f, 2f);
        parent.Transform.RotationDegrees = new Vector3(0f, 90f, 0f);
        parent.Transform.Scale = new Vector3(2f);
        GameObject child = scene.CreateObject("Hijo");
        child.Transform.Position = new Vector3(1f, 2f, 3f);
        child.Transform.RotationDegrees = new Vector3(30f, 0f, 0f);
        Vector3 pointBefore = Vector3.Transform(Vector3.One, child.WorldMatrix);

        child.SetParent(parent);

        TestMath.AssertClose(new Vector3(1f, 2f, 3f), child.WorldPosition, tolerance: 0.001f);
        TestMath.AssertClose(pointBefore, Vector3.Transform(Vector3.One, child.WorldMatrix), tolerance: 0.001f);
        Assert.NotEqual(new Vector3(1f, 2f, 3f), child.Transform.Position);
    }

    [Fact]
    public void SetParent_Null_AlsoKeepsTheObjectWhereItIs()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(5f, 0f, 0f);
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent, keepWorldTransform: false);
        child.Transform.Position = new Vector3(1f, 0f, 0f);

        child.SetParent(null);

        TestMath.AssertClose(new Vector3(6f, 0f, 0f), child.Transform.Position);
    }

    [Fact]
    public void SetParent_WithoutKeeping_KeepsTheValuesInstead()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(5f, 0f, 0f);
        GameObject child = scene.CreateObject("Hijo");
        child.Transform.Position = new Vector3(1f, 0f, 0f);

        child.SetParent(parent, keepWorldTransform: false);

        Assert.Equal(new Vector3(1f, 0f, 0f), child.Transform.Position);
        TestMath.AssertClose(new Vector3(6f, 0f, 0f), child.WorldPosition);
    }

    [Fact]
    public void SetParent_ToAParentWithZeroScale_KeepsTheValues()
    {
        // Esa matriz no tiene inversa: no hay valores que dejen al objeto en su sitio.
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Scale = new Vector3(0f, 1f, 1f);
        GameObject child = scene.CreateObject("Hijo");
        child.Transform.Position = new Vector3(1f, 0f, 0f);

        child.SetParent(parent);

        Assert.Same(parent, child.Parent);
        Assert.Equal(new Vector3(1f, 0f, 0f), child.Transform.Position);
    }

    [Fact]
    public void SetParent_WithZeroScaleInTheObject_KeepsItWhereItIs()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(5f, 0f, 0f);
        GameObject child = scene.CreateObject("Hijo");
        child.Transform.Position = new Vector3(1f, 0f, 0f);
        child.Transform.Scale = new Vector3(0f, 1f, 1f);

        child.SetParent(parent);

        TestMath.AssertClose(new Vector3(1f, 0f, 0f), child.WorldPosition);
    }

    [Fact]
    public void SetParent_RotatedInsideAnUnevenParent_KeepsItsPosition()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Scale = new Vector3(2f, 1f, 1f);
        GameObject child = scene.CreateObject("Hijo");
        child.Transform.Position = new Vector3(3f, 1f, 0f);
        child.Transform.RotationDegrees = new Vector3(0f, 45f, 0f);

        child.SetParent(parent);

        TestMath.AssertClose(new Vector3(3f, 1f, 0f), child.WorldPosition);
    }

    [Fact]
    public void Descendants_ListsTheWholeBranch()
    {
        var scene = new GameScene();
        GameObject top = scene.CreateObject("Arriba");
        GameObject middle = scene.CreateObject("Medio");
        GameObject bottom = scene.CreateObject("Abajo");
        GameObject other = scene.CreateObject("Otro");
        middle.SetParent(top);
        bottom.SetParent(middle);

        Assert.Equal(new[] { middle, bottom }, top.Descendants);
        Assert.Empty(other.Descendants);
    }

    [Fact]
    public void Remove_TakesTheWholeBranch()
    {
        var scene = new GameScene();
        GameObject top = scene.CreateObject("Arriba");
        GameObject middle = scene.CreateObject("Medio");
        GameObject bottom = scene.CreateObject("Abajo");
        GameObject other = scene.CreateObject("Otro");
        middle.SetParent(top);
        bottom.SetParent(middle);

        scene.Remove(top);

        Assert.Same(other, Assert.Single(scene.Objects));
        Assert.Same(other, Assert.Single(scene.Roots));
        Assert.Null(top.Scene);
        Assert.Null(middle.Scene);
        Assert.Null(bottom.Scene);
    }

    [Fact]
    public void Remove_AChild_LeavesTheParent()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent);

        scene.Remove(child);

        Assert.Empty(parent.Children);
        Assert.Same(parent, Assert.Single(scene.Objects));
    }

    [Fact]
    public void DeleteSelected_ForgetsASelectedDescendant()
    {
        var editor = new SceneEditor();
        GameObject parent = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject child = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        child.SetParent(parent);
        editor.Select(child);

        editor.Scene.Remove(parent);

        Assert.Null(editor.Selected);
    }

    [Fact]
    public void CreateEmpty_HasNoMeshAndIsSelected()
    {
        var editor = new SceneEditor();

        GameObject empty = editor.CreateEmpty(new Vector3(1f, 2f, 3f));

        Assert.Equal("Vacío", empty.Name);
        Assert.Equal(new Vector3(1f, 2f, 3f), empty.Transform.Position);
        Assert.Null(empty.GetComponent<MeshRenderer>());
        Assert.Same(empty, editor.Selected);
        Assert.Equal(0, editor.Scene.CountTriangles());
    }

    [Fact]
    public void FindFreeSpot_CountsTheWorldPositionOfChildren()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(10f, 0f, 0f);
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent, keepWorldTransform: false);

        // El hijo tiene su posición propia en 0, pero en el mundo está en X = 10.
        Assert.Equal(Vector3.Zero, scene.FindFreeSpot(Vector3.Zero, Vector3.UnitX));
    }
}
