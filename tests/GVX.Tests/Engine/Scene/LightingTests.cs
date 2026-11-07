using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class LightingTests
{
    private const float Tolerance = 1e-5f;

    private static readonly Vector3 Gray = new(0.5f, 0.5f, 0.5f);

    private static Material Matte() => new() { Glossiness = 0f };

    private static ActiveLight Directional(Vector3 direction, Vector3? radiance = null) =>
        new(LightKind.Directional, Vector3.Normalize(direction), Vector3.Zero, radiance ?? Vector3.One, 0f);

    private static ActiveLight Point(Vector3 position, float range, Vector3? radiance = null) =>
        new(LightKind.Point, Vector3.Zero, position, radiance ?? Vector3.One, range);

    private static GameObject AddLight(GameScene scene, string name, LightKind kind)
    {
        GameObject gameObject = scene.CreateObject(name);
        gameObject.AddComponent(new Light(kind));
        return gameObject;
    }

    [Fact]
    public void ASceneWithoutLights_UsesTheDefaultLight()
    {
        var scene = new GameScene();
        scene.CreateObject("Cubo");

        IReadOnlyList<ActiveLight> lights = Lighting.Collect(scene, out int count);

        Assert.Equal(0, count);
        Assert.Equal(Lighting.DefaultLight, Assert.Single(lights));
    }

    [Fact]
    public void TheDefaultLight_ReachesEveryVisibleFaceOfTheStartCube_EachDifferently()
    {
        // Desde la vista inicial se ven las caras +X, +Y y +Z: todas deben recibir luz, y cada una distinta.
        Vector3 toLight = -Lighting.DefaultLight.Direction;
        float x = Vector3.Dot(Vector3.UnitX, toLight);
        float y = Vector3.Dot(Vector3.UnitY, toLight);
        float z = Vector3.Dot(Vector3.UnitZ, toLight);

        Assert.Equal(1f, Lighting.DefaultLight.Direction.Length(), Tolerance);
        Assert.All([x, y, z], value => Assert.True(value > 0.2f));
        Assert.Equal(3, new[] { x, y, z }.Distinct().Count());
    }

    [Fact]
    public void ALightWithNoIntensity_StillReplacesTheDefaultLight()
    {
        var scene = new GameScene();
        AddLight(scene, "Apagada", LightKind.Directional).GetComponent<Light>()!.Intensity = 0f;

        ActiveLight light = Assert.Single(Lighting.Collect(scene, out _));

        Assert.Equal(Vector3.Zero, light.Radiance);
    }

    [Fact]
    public void Lights_AreTakenInHierarchyOrder_AndAtMostFour()
    {
        var scene = new GameScene();
        GameObject group = scene.CreateObject("Grupo");
        for (int i = 1; i <= 5; i++)
        {
            AddLight(scene, $"Luz {i}", LightKind.Point).Transform.Position = new Vector3(i, 0f, 0f);
        }

        // La primera de la jerarquía cuelga del grupo, que es la primera raíz.
        GameObject child = AddLight(scene, "Hija", LightKind.Point);
        child.SetParent(group, keepWorldTransform: false);
        child.Transform.Position = new Vector3(99f, 0f, 0f);

        IReadOnlyList<ActiveLight> lights = Lighting.Collect(scene, out int count);

        Assert.Equal(6, count);
        Assert.Equal(Lighting.MaxLights, lights.Count);
        Assert.Equal([99f, 1f, 2f, 3f], lights.Select(light => light.Position.X));
    }

    [Fact]
    public void ADirectionalLight_PointsWhereItsObjectIsTurned()
    {
        var scene = new GameScene();
        GameObject sun = AddLight(scene, "Sol", LightKind.Directional);
        Assert.Equal(-Vector3.UnitY, Assert.Single(Lighting.Collect(scene, out _)).Direction);

        // Girada 90 grados sobre X, la dirección hacia abajo pasa a apuntar hacia -Z.
        sun.Transform.RotationDegrees = new Vector3(90f, 0f, 0f);

        Vector3 direction = Assert.Single(Lighting.Collect(scene, out _)).Direction;
        Assert.Equal(0f, direction.X, Tolerance);
        Assert.Equal(0f, direction.Y, Tolerance);
        Assert.Equal(-1f, direction.Z, Tolerance);
    }

    [Fact]
    public void ADirectionalLight_FollowsItsParent_AndStaysUnitLength()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.RotationDegrees = new Vector3(0f, 0f, 90f);
        parent.Transform.Scale = new Vector3(3f, 3f, 3f);
        GameObject sun = AddLight(scene, "Sol", LightKind.Directional);
        sun.SetParent(parent, keepWorldTransform: false);

        Vector3 direction = Assert.Single(Lighting.Collect(scene, out _)).Direction;

        Assert.Equal(1f, direction.Length(), Tolerance);
        Assert.Equal(1f, MathF.Abs(direction.X), Tolerance);
    }

    [Fact]
    public void AFlattenedDirectionalLight_FallsBackToStraightDown()
    {
        var scene = new GameScene();
        AddLight(scene, "Sol", LightKind.Directional).Transform.Scale = Vector3.Zero;

        Assert.Equal(-Vector3.UnitY, Assert.Single(Lighting.Collect(scene, out _)).Direction);
    }

    [Fact]
    public void APointLight_UsesItsWorldPosition_AndColorTimesIntensity()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Lámpara");
        parent.Transform.Position = new Vector3(10f, 0f, 0f);
        GameObject bulb = AddLight(scene, "Bombilla", LightKind.Point);
        bulb.SetParent(parent, keepWorldTransform: false);
        bulb.Transform.Position = new Vector3(0f, 2f, 0f);
        Light light = bulb.GetComponent<Light>()!;
        light.Color = new Vector3(1f, 0.5f, 0f);
        light.Intensity = 2f;
        light.Range = 7f;

        ActiveLight active = Assert.Single(Lighting.Collect(scene, out _));

        Assert.Equal(new Vector3(10f, 2f, 0f), active.Position);
        Assert.Equal(new Vector3(2f, 1f, 0f), active.Radiance);
        Assert.Equal(7f, active.Range);
    }

    [Fact]
    public void ALightBehindTheSurface_LeavesOnlyTheAmbient()
    {
        Vector3 color = Lighting.Shade(Gray, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), Matte(), new Vector3(0.2f), [Directional(Vector3.UnitY)]);

        Assert.Equal(new Vector3(0.1f), color);
    }

    [Fact]
    public void ALightHeadOn_AddsTheWholeBaseColor()
    {
        Vector3 color = Lighting.Shade(Gray, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), Matte(), new Vector3(0.2f), [Directional(-Vector3.UnitY)]);

        Assert.Equal(0.6f, color.X, Tolerance);
    }

    [Fact]
    public void Diffuse_FollowsTheCosineOfTheAngle()
    {
        // A 60 grados de la normal, la luz llega con la mitad de fuerza.
        Vector3 travel = -new Vector3(MathF.Sin(MathF.PI / 3f), MathF.Cos(MathF.PI / 3f), 0f);

        Vector3 color = Lighting.Shade(Vector3.One, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), Matte(), Vector3.Zero, [Directional(travel)]);

        Assert.Equal(0.5f, color.X, Tolerance);
    }

    [Fact]
    public void TheNormal_NeedNotBeUnitLength()
    {
        Vector3 unit = Lighting.Shade(Gray, Vector3.UnitY, Vector3.Zero, Vector3.One, Matte(), Vector3.Zero, [Directional(new Vector3(-1f, -2f, 0f))]);
        Vector3 longer = Lighting.Shade(Gray, Vector3.UnitY * 7f, Vector3.Zero, Vector3.One, Matte(), Vector3.Zero, [Directional(new Vector3(-1f, -2f, 0f))]);

        Assert.Equal(unit, longer);
    }

    [Fact]
    public void TheReflection_IsStrongestWhenItBouncesTowardsTheEye()
    {
        // Luz y ojo a la misma altura y a cada lado: la dirección intermedia es la normal y el reflejo es completo.
        var polished = new Material { Glossiness = 1f };
        var light = Directional(new Vector3(1f, -1f, 0f));
        Vector3 mirrored = Lighting.Shade(Vector3.Zero, Vector3.UnitY, Vector3.Zero, new Vector3(5f, 5f, 0f), polished, Vector3.Zero, [light]);
        Vector3 aside = Lighting.Shade(Vector3.Zero, Vector3.UnitY, Vector3.Zero, new Vector3(-5f, 5f, 0f), polished, Vector3.Zero, [light]);

        Assert.Equal(1f, mirrored.X, Tolerance);
        Assert.True(aside.X < 0.01f);
    }

    [Fact]
    public void AMatteSurface_HasNoReflection()
    {
        var light = Directional(new Vector3(1f, -1f, 0f));

        Vector3 color = Lighting.Shade(Vector3.Zero, Vector3.UnitY, Vector3.Zero, new Vector3(5f, 5f, 0f), Matte(), Vector3.Zero, [light]);

        Assert.Equal(Vector3.Zero, color);
    }

    [Fact]
    public void ThereIsNoReflection_WhenTheLightIsBehind()
    {
        var polished = new Material { Glossiness = 1f };

        Vector3 color = Lighting.Shade(Vector3.Zero, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), polished, Vector3.Zero, [Directional(Vector3.UnitY)]);

        Assert.Equal(Vector3.Zero, color);
    }

    [Fact]
    public void TheColor_IsLimitedToOne()
    {
        var strong = Directional(-Vector3.UnitY, new Vector3(5f));

        Vector3 color = Lighting.Shade(Vector3.One, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), Matte(), Vector3.One, [strong]);

        Assert.Equal(Vector3.One, color);
    }

    [Fact]
    public void LightColors_MultiplyTheBaseColor()
    {
        var red = Directional(-Vector3.UnitY, new Vector3(1f, 0f, 0f));

        Vector3 color = Lighting.Shade(new Vector3(0.5f, 0.8f, 0.3f), Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), Matte(), Vector3.Zero, [red]);

        Assert.Equal(new Vector3(0.5f, 0f, 0f), color);
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(5f, 0.5625f)]
    [InlineData(10f, 0f)]
    [InlineData(25f, 0f)]
    public void Attenuation_GoesFromOneToZeroAtTheRange(float distance, float expected)
    {
        Assert.Equal(expected, Lighting.Attenuation(distance, 10f), Tolerance);
    }

    [Fact]
    public void Attenuation_OnlyDecreases()
    {
        float previous = 1f;
        for (float distance = 0f; distance <= 12f; distance += 0.25f)
        {
            float current = Lighting.Attenuation(distance, 10f);
            Assert.True(current <= previous);
            previous = current;
        }
    }

    [Fact]
    public void Attenuation_WithoutRange_IsZero()
    {
        Assert.Equal(0f, Lighting.Attenuation(0f, 0f));
    }

    [Fact]
    public void APointLight_ShinesFromItsPosition_AndFadesWithDistance()
    {
        Vector3 Shade(float height) => Lighting.Shade(Vector3.One, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 1f, 0f), Matte(), Vector3.Zero, [Point(new Vector3(0f, height, 0f), 10f)]);

        Assert.Equal(1f, Shade(0.01f).X, 0.001f);
        Assert.Equal(Lighting.Attenuation(5f, 10f), Shade(5f).X, Tolerance);
        Assert.Equal(0f, Shade(12f).X);
        Assert.Equal(0f, Lighting.Shade(Vector3.One, Vector3.UnitY, Vector3.Zero, Vector3.One, Matte(), Vector3.Zero, [Point(new Vector3(0f, -2f, 0f), 10f)]).X);
    }

    [Fact]
    public void OnlyTheFirstFourLights_AreUsed()
    {
        var weak = Directional(-Vector3.UnitY, new Vector3(0.1f));
        ActiveLight[] five = [weak, weak, weak, weak, weak];

        Vector3 color = Lighting.Shade(Vector3.One, Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), Matte(), Vector3.Zero, five);

        Assert.Equal(0.4f, color.X, Tolerance);
    }
}
