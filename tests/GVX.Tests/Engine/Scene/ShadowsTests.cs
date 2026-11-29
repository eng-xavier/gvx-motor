using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

// Las sombras (Fase 11A): qué luz da sombra, qué abarca el mapa y el cálculo de la sombra en C#.
public class ShadowsTests
{
    private static readonly Vector3 Down = -Vector3.UnitY;

    private static ActiveLight Directional(bool shadows, Vector3? direction = null) =>
        new(LightKind.Directional, Vector3.Normalize(direction ?? Down), Vector3.Zero, Vector3.One, 0f, shadows);

    private static ActiveLight Point(bool shadows) => new(LightKind.Point, Vector3.Zero, Vector3.One, Vector3.One, 10f, shadows);

    private static GameObject Add(GameScene scene, string name, MeshData mesh, Vector3 position, Vector3? scale = null)
    {
        GameObject gameObject = scene.CreateObject(name);
        gameObject.AddComponent(new MeshRenderer(mesh));
        gameObject.Transform.Position = position;
        gameObject.Transform.Scale = scale ?? Vector3.One;
        return gameObject;
    }

    // Un suelo de 10 x 10 en y = 0 y un cubo encima, con su centro en (0, 2, 0).
    private static (GameScene Scene, GameObject Floor, GameObject Cube) FloorAndCube()
    {
        var scene = new GameScene();
        GameObject floor = Add(scene, "Suelo", Primitives.CreatePlane(), Vector3.Zero, new Vector3(10f, 1f, 10f));
        GameObject cube = Add(scene, "Cubo", Primitives.CreateCube(), new Vector3(0f, 2f, 0f));
        return (scene, floor, cube);
    }

    [Fact]
    public void TheCaster_IsTheFirstDirectionalWithShadows()
    {
        Assert.Equal(2, Shadows.CasterIndex([Directional(false), Point(true), Directional(true), Directional(true)]));
        Assert.Null(Shadows.CasterIndex([Directional(false), Point(true)]));
        Assert.Null(Shadows.CasterIndex([]));
    }

    [Fact]
    public void ALightBeyondTheFourInUse_DoesNotCastShadows()
    {
        ActiveLight[] lights = [Point(false), Point(false), Point(false), Point(false), Directional(true)];

        Assert.Null(Shadows.CasterIndex(lights));
    }

    [Fact]
    public void TheDefaultLight_CastsShadows()
    {
        Assert.True(Lighting.DefaultLight.CastsShadows);
        Assert.Equal(0, Shadows.CasterIndex(Lighting.Collect(new GameScene(), out _)));
    }

    [Fact]
    public void Collect_KeepsWhetherEachLightCastsShadows()
    {
        var scene = new GameScene();
        scene.CreateObject("Sol").AddComponent(new Light(LightKind.Directional) { CastsShadows = true });
        scene.CreateObject("Luna").AddComponent(new Light(LightKind.Directional));

        IReadOnlyList<ActiveLight> lights = Lighting.Collect(scene, out _);

        Assert.Equal([true, false], lights.Select(light => light.CastsShadows));
    }

    [Fact]
    public void SceneBounds_CoversEveryMeshInTheWorld()
    {
        var scene = new GameScene();
        Add(scene, "A", Primitives.CreateCube(), new Vector3(5f, 0f, 0f));
        GameObject rotated = Add(scene, "B", Primitives.CreateCube(), new Vector3(-3f, 1f, 2f), new Vector3(2f, 1f, 1f));
        rotated.Transform.RotationDegrees = new Vector3(0f, 90f, 0f);
        scene.CreateObject("Sin malla").Transform.Position = new Vector3(100f, 100f, 100f);

        (Vector3 min, Vector3 max) = Shadows.SceneBounds(scene)!.Value;

        // B, girado 90 grados en Y, mide 1 de ancho en X y 2 en Z.
        Assert.Equal(new Vector3(-3.5f, -0.5f, -0.5f), min, new Vector3Comparer(1e-5f));
        Assert.Equal(new Vector3(5.5f, 1.5f, 3f), max, new Vector3Comparer(1e-5f));
        Assert.Null(Shadows.SceneBounds(new GameScene()));
    }

    [Theory]
    [InlineData(0f, -1f, 0f)]
    [InlineData(-0.439f, -0.643f, -0.628f)]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0.3f, 0.95f, 0f)]
    public void Fit_PutsTheWholeBoxInsideTheMap(float x, float y, float z)
    {
        var min = new Vector3(-3f, -1f, -2f);
        var max = new Vector3(4f, 2.5f, 6f);

        ShadowView view = Shadows.Fit(new Vector3(x, y, z), min, max);

        for (int corner = 0; corner < 8; corner++)
        {
            var point = new Vector3((corner & 1) == 0 ? min.X : max.X, (corner & 2) == 0 ? min.Y : max.Y, (corner & 4) == 0 ? min.Z : max.Z);
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), view.ViewProjection);
            Vector3 ndc = new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
            Assert.InRange(ndc.X, -1f, 1f);
            Assert.InRange(ndc.Y, -1f, 1f);
            Assert.InRange(ndc.Z, 0f, 1f);
        }
    }

    [Fact]
    public void Fit_UsesTheWholeDepthRange()
    {
        // La profundidad tiene una precisión limitada: lo más cercano de la caja debe quedar cerca de 0 y lo más lejano, de 1.
        var min = new Vector3(-3f, -1f, -2f);
        var max = new Vector3(4f, 2.5f, 6f);
        ShadowView view = Shadows.Fit(new Vector3(-0.439f, -0.643f, -0.628f), min, max);

        float nearest = float.PositiveInfinity;
        float farthest = float.NegativeInfinity;
        for (int corner = 0; corner < 8; corner++)
        {
            var point = new Vector3((corner & 1) == 0 ? min.X : max.X, (corner & 2) == 0 ? min.Y : max.Y, (corner & 4) == 0 ? min.Z : max.Z);
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), view.ViewProjection);
            nearest = MathF.Min(nearest, clip.Z / clip.W);
            farthest = MathF.Max(farthest, clip.Z / clip.W);
        }

        Assert.InRange(nearest, 0f, 0.05f);
        Assert.InRange(farthest, 0.95f, 1f);
    }

    [Fact]
    public void Fit_LooksAlongTheLight_AndCloserMeansLessDepth()
    {
        ShadowView view = Shadows.Fit(Down, new Vector3(-1f), new Vector3(1f));

        float Depth(Vector3 point)
        {
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), view.ViewProjection);
            return clip.Z / clip.W;
        }

        // La luz baja: lo de arriba está más cerca de ella.
        Assert.True(Depth(new Vector3(0f, 1f, 0f)) < Depth(new Vector3(0f, -1f, 0f)));

        // Dos puntos en la misma vertical caen en el mismo lugar del mapa.
        Vector4 high = Vector4.Transform(new Vector4(0.5f, 1f, 0.25f, 1f), view.ViewProjection);
        Vector4 low = Vector4.Transform(new Vector4(0.5f, -1f, 0.25f, 1f), view.ViewProjection);
        Assert.Equal(high.X, low.X, 4);
        Assert.Equal(high.Y, low.Y, 4);
    }

    [Fact]
    public void Fit_GivesTheSizeOfAMapPixel()
    {
        // Una caja de 2 x 2 vista desde arriba: el lado del mapa, con su margen, mide algo más de 2.
        ShadowView view = Shadows.Fit(Down, new Vector3(-1f), new Vector3(1f));

        Assert.InRange(view.TexelSize, 2f / Shadows.MapSize, 2.2f / Shadows.MapSize);
    }

    [Fact]
    public void Fit_AcceptsAFlatBox()
    {
        // Un plano solo no tiene grosor.
        ShadowView view = Shadows.Fit(Down, new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, 1f));

        Assert.True(float.IsFinite(view.ViewProjection.M11) && float.IsFinite(view.ViewProjection.M33));
        Assert.True(view.TexelSize > 0f);
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(float.NaN, -1f, 0f)]
    public void Fit_RejectsADirectionThatIsNotOne(float x, float y, float z)
    {
        Assert.Throws<ArgumentException>(() => Shadows.Fit(new Vector3(x, y, z), Vector3.Zero, Vector3.One));
    }

    [Fact]
    public void ACubeShadowsTheFloorBelowIt_AndNotBesideIt()
    {
        (GameScene scene, GameObject floor, _) = FloorAndCube();

        Assert.False(Shadows.IsLit(scene, Vector3.Zero, Down, 0.01f, floor));
        Assert.True(Shadows.IsLit(scene, new Vector3(2f, 0f, 0f), Down, 0.01f, floor));
    }

    [Fact]
    public void ASlantedLight_MovesTheShadow()
    {
        (GameScene scene, GameObject floor, _) = FloorAndCube();
        var slanted = new Vector3(1f, -1f, 0f);

        // Con la luz hacia +X y hacia abajo a 45 grados, la sombra del cubo (de y = 1,5 a 2,5) cae entre x = 1 y x = 3.
        Assert.True(Shadows.IsLit(scene, Vector3.Zero, slanted, 0.01f, floor));
        Assert.False(Shadows.IsLit(scene, new Vector3(2f, 0f, 0f), slanted, 0.01f, floor));
    }

    [Fact]
    public void ThePointItself_DoesNotShadowItself()
    {
        (GameScene scene, _, GameObject cube) = FloorAndCube();

        // La cara de arriba del cubo, mirando a la luz: el rayo la encuentra justo en el punto.
        Assert.True(Shadows.IsLit(scene, new Vector3(0f, 2.5f, 0f), Down, 0.01f));
        Assert.True(Shadows.IsLit(scene, new Vector3(0f, 2.5f, 0f), Down, 0.01f, cube));
    }

    [Fact]
    public void APlaneShadowsOnlyFromTheSideItFaces_UnlessItIsDoubleSided()
    {
        // Un plano mira hacia +Y: con la luz desde arriba la ve de frente y tapa; desde abajo la ve de espaldas y no tapa.
        var scene = new GameScene();
        GameObject plane = Add(scene, "Hoja", Primitives.CreatePlane(), new Vector3(0f, 1f, 0f));

        Assert.False(Shadows.IsLit(scene, Vector3.Zero, Down, 0.01f));
        Assert.True(Shadows.IsLit(scene, new Vector3(0f, 2f, 0f), Vector3.UnitY, 0.01f));

        plane.GetComponent<MeshRenderer>()!.Material.DoubleSided = true;

        Assert.False(Shadows.IsLit(scene, new Vector3(0f, 2f, 0f), Vector3.UnitY, 0.01f));
    }

    [Fact]
    public void AnEmptyScene_IsAllLit()
    {
        Assert.True(Shadows.IsLit(new GameScene(), Vector3.Zero, Down, 0.01f));
    }

    [Fact]
    public void Raycast_GivesTheDistance_AndCanIgnoreAnObject()
    {
        (GameScene scene, GameObject floor, GameObject cube) = FloorAndCube();
        var ray = new Ray(new Vector3(0f, 10f, 0f), Down);

        (GameObject Object, float Distance) first = ScenePicker.Raycast(scene, ray)!.Value;
        (GameObject Object, float Distance) second = ScenePicker.Raycast(scene, ray, cube)!.Value;

        Assert.Same(cube, first.Object);
        Assert.Equal(7.5f, first.Distance, 4);
        Assert.Same(floor, second.Object);
        Assert.Equal(10f, second.Distance, 4);
        Assert.Null(ScenePicker.Raycast(scene, new Ray(new Vector3(20f, 10f, 0f), Down)));
    }

    private sealed class Vector3Comparer(float tolerance) : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= tolerance;

        public int GetHashCode(Vector3 obj) => 0;
    }
}

// La sombra en el cálculo de la luz, la luz con sombra y su deshacer.
public class ShadowLightingTests
{
    private static readonly Vector3 Gray = new(0.5f, 0.5f, 0.5f);

    private static ActiveLight Sun(Vector3 radiance) => new(LightKind.Directional, -Vector3.UnitY, Vector3.Zero, radiance, 0f, true);

    [Fact]
    public void AtTheShadow_OnlyTheAmbientAndTheEmissionAreLeft()
    {
        var material = new Material { Glossiness = 0.5f };

        Vector3 shadowed = Lighting.Shade(Gray, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), material, new Vector3(0.2f), [Sun(Vector3.One)], new Vector3(0.1f, 0f, 0f), [0f]);
        Vector3 lit = Lighting.Shade(Gray, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), material, new Vector3(0.2f), [Sun(Vector3.One)], new Vector3(0.1f, 0f, 0f), [1f]);

        Assert.Equal(new Vector3(0.2f, 0.1f, 0.1f), shadowed, new ToleranceComparer(1e-5f));
        Assert.True(lit.Y > shadowed.Y + 0.3f);
    }

    [Fact]
    public void TheVisibility_IsPerLight_AndWithoutItEveryLightReaches()
    {
        ActiveLight[] lights = [Sun(new Vector3(0.5f)), Sun(new Vector3(0.25f))];
        var matte = new Material { Glossiness = 0f };

        Vector3 both = Lighting.Shade(Vector3.One, Vector3.UnitY, Vector3.Zero, Vector3.UnitY, matte, Vector3.Zero, lights);
        Vector3 second = Lighting.Shade(Vector3.One, Vector3.UnitY, Vector3.Zero, Vector3.UnitY, matte, Vector3.Zero, lights, default, [0f, 1f]);
        Vector3 half = Lighting.Shade(Vector3.One, Vector3.UnitY, Vector3.Zero, Vector3.UnitY, matte, Vector3.Zero, lights, default, [0.5f, 2f]);

        Assert.Equal(0.75f, both.X, 5);
        Assert.Equal(0.25f, second.X, 5);
        Assert.Equal(0.5f, half.X, 5); // 0,5 · 0,5 + 0,25 (2 se limita a 1)
    }

    [Fact]
    public void ANewLight_HasNoShadows_ButTheEditorGivesThemToDirectionals()
    {
        var editor = new SceneEditor();

        Assert.False(new Light(LightKind.Directional).CastsShadows);
        Assert.True(editor.CreateLight(LightKind.Directional, Vector3.Zero).GetComponent<Light>()!.CastsShadows);
        Assert.False(editor.CreateLight(LightKind.Point, Vector3.Zero).GetComponent<Light>()!.CastsShadows);
    }

    [Fact]
    public void Shadows_AreCapturedRestored_AndUndone()
    {
        var editor = new SceneEditor();
        GameObject sun = editor.CreateLight(LightKind.Directional, Vector3.Zero);
        Light light = sun.GetComponent<Light>()!;
        LightState before = light.Capture();
        editor.History.Clear();

        light.CastsShadows = false;
        editor.RecordLightChange(sun, before);

        Assert.True(before.CastsShadows);
        Assert.False(light.Capture().CastsShadows);
        editor.History.Undo();
        Assert.True(light.CastsShadows);
        editor.History.Redo();
        Assert.False(light.CastsShadows);
    }

    private sealed class ToleranceComparer(float tolerance) : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= tolerance;

        public int GetHashCode(Vector3 obj) => 0;
    }
}
