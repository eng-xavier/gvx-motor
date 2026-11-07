using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class MaterialAndLightTests
{
    public static TheoryData<Vector3> InvalidColors => new()
    {
        new Vector3(1.01f, 0f, 0f),
        new Vector3(0f, -0.01f, 0f),
        new Vector3(0f, 0f, float.NaN),
        new Vector3(float.PositiveInfinity, 0f, 0f),
    };

    [Fact]
    public void ANewMaterial_IsWhiteAndSlightlyGlossy()
    {
        var material = new Material();

        Assert.Equal(Vector3.One, material.Color);
        Assert.Equal(Material.DefaultGlossiness, material.Glossiness);
    }

    [Theory]
    [MemberData(nameof(InvalidColors))]
    public void AMaterialColor_MustBeBetweenZeroAndOne(Vector3 color)
    {
        var material = new Material();

        Assert.Throws<ArgumentOutOfRangeException>(() => material.Color = color);
        Assert.Equal(Vector3.One, material.Color);
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    public void Glossiness_MustBeBetweenZeroAndOne(float glossiness)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Material().Glossiness = glossiness);
    }

    [Theory]
    [InlineData(0f, 0f, 2f)]
    [InlineData(0.5f, 0.5f, 22.627417f)]
    [InlineData(1f, 1f, 256f)]
    public void Glossiness_DecidesTheReflection(float glossiness, float strength, float exponent)
    {
        var material = new Material { Glossiness = glossiness };

        Assert.Equal(strength, material.SpecularStrength);
        Assert.Equal(exponent, material.SpecularExponent, 0.001f);
    }

    [Fact]
    public void AMaterial_GoesBackToACapturedState()
    {
        var material = new Material { Color = new Vector3(0.1f, 0.2f, 0.3f), Glossiness = 0.9f };
        MaterialState saved = material.Capture();
        material.Color = Vector3.Zero;
        material.Glossiness = 0f;

        material.Restore(saved);

        Assert.Equal(saved, material.Capture());
    }

    [Fact]
    public void EachMeshRenderer_HasItsOwnMaterial()
    {
        var first = new MeshRenderer(BuiltinMeshes.Cube);
        var second = new MeshRenderer(BuiltinMeshes.Cube);

        first.Material.Color = Vector3.Zero;

        Assert.NotSame(first.Material, second.Material);
        Assert.Equal(Vector3.One, second.Material.Color);
    }

    [Fact]
    public void ANewLight_IsWhiteWithNormalStrength()
    {
        var light = new Light(LightKind.Point);

        Assert.Equal(LightKind.Point, light.Kind);
        Assert.Equal(Vector3.One, light.Color);
        Assert.Equal(1f, light.Intensity);
        Assert.Equal(Light.DefaultRange, light.Range);
    }

    [Fact]
    public void AnUnknownKind_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Light((LightKind)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Light(LightKind.Point).Kind = (LightKind)7);
    }

    [Theory]
    [MemberData(nameof(InvalidColors))]
    public void ALightColor_MustBeBetweenZeroAndOne(Vector3 color)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Light(LightKind.Directional).Color = color);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(100.5f)]
    [InlineData(float.NaN)]
    public void Intensity_MustBeBetweenZeroAndTheMaximum(float intensity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Light(LightKind.Directional).Intensity = intensity);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(10_001f)]
    [InlineData(float.NaN)]
    public void Range_MustBePositiveAndAtMostTheMaximum(float range)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Light(LightKind.Point).Range = range);
    }

    [Fact]
    public void ALightWithoutObject_PointsDownFromTheOrigin()
    {
        var light = new Light(LightKind.Directional);

        Assert.Equal(-Vector3.UnitY, light.WorldDirection);
        Assert.Equal(Vector3.Zero, light.WorldPosition);
    }

    [Fact]
    public void ALight_GoesBackToACapturedState()
    {
        var light = new Light(LightKind.Point) { Color = new Vector3(0.5f), Intensity = 3f, Range = 2f };
        LightState saved = light.Capture();
        light.Kind = LightKind.Directional;
        light.Intensity = 0f;

        light.Restore(saved);

        Assert.Equal(saved, light.Capture());
    }

    [Fact]
    public void ANewScene_HasTheDefaultAmbient_AndRejectsInvalidOnes()
    {
        var scene = new GameScene();

        Assert.Equal(Lighting.DefaultAmbient, scene.AmbientColor);
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.AmbientColor = new Vector3(2f, 0f, 0f));
        Assert.Equal(Lighting.DefaultAmbient, scene.AmbientColor);
    }
}
